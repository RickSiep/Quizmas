using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.JSInterop;
using Quizmas.Shared;
using Quizmas.Shared.DTOs;

namespace Quizmas.Client.Services;

/// <summary>Owns the SignalR connection and the latest lobby state sent by the server.</summary>
public class GameConnectionService(IConfiguration configuration, IJSRuntime js, ILogger<GameConnectionService> logger) : IAsyncDisposable
{
    private const string SessionKey = "quizmas.activeGame";
    private HubConnection? _connection;
    private string? _sessionToken;

    public LobbyDto? Lobby { get; private set; }
    public GameDto? Round { get; private set; }
    public ResultsDto? Results { get; private set; }
    public Guid? PlayerId { get; private set; }

    /// <summary>Set when the lobby was closed or the connection was lost.</summary>
    public string? DisconnectReason { get; private set; }

    public bool IsInLobby => Lobby is not null && PlayerId is not null;
    public bool IsHost => Lobby?.Players.Any(p => p.Id == PlayerId && p.IsHost) == true;

    public event Action? Changed;
    public event Action? GameEnded;

    public Task<string?> StartGameAsync() => SendAsync(GameHubContract.StartGame);

    public Task<string?> EndGameAsync() => SendAsync(GameHubContract.EndGame);

    public async Task<string?> SavedSessionAsync()
    {
        try
        {
            return await js.InvokeAsync<string?>("localStorage.getItem", SessionKey);
        }
        catch (JSException ex)
        {
            logger.LogWarning(ex, "Browser storage is unavailable; game recovery is disabled.");
            return null;
        }
    }

    public async Task<string?> SaveSessionAsync()
    {
        if (_sessionToken is null)
            return null;
        try
        {
            await js.InvokeVoidAsync("localStorage.setItem", SessionKey, _sessionToken);
            return null;
        }
        catch (JSException ex)
        {
            logger.LogWarning(ex, "Could not save game session.");
            return "Browser storage is blocked. You won't be able to rejoin after a refresh.";
        }
    }

    public async Task ForgetSessionAsync(string token)
    {
        try
        {
            if (await SavedSessionAsync() == token)
                await js.InvokeVoidAsync("localStorage.removeItem", SessionKey);
        }
        catch (JSException ex)
        {
            logger.LogWarning(ex, "Could not clear the saved game session.");
        }
    }

    public Task<string?> ResumeAsync(string token) =>
        EnterLobbyAsync(connection => connection.InvokeAsync<LobbyResult>(GameHubContract.ResumeGame, token));

    public Task<string?> SubmitAnswerAsync(int questionNumber, int answerIndex) =>
        SendAsync(GameHubContract.SubmitAnswer, questionNumber, answerIndex);

    public Task<string?> NextQuestionAsync(int questionNumber) =>
        SendAsync(GameHubContract.NextQuestion, questionNumber);

    private async Task<string?> SendAsync(string method, params object?[] arguments)
    {
        if (_connection is not { State: HubConnectionState.Connected } connection)
            return "You are not connected to the game.";

        try
        {
            return await connection.InvokeCoreAsync<string?>(method, arguments);
        }
        catch (Exception ex) when (ex is HubException or InvalidOperationException or IOException
            or HttpRequestException or TimeoutException or OperationCanceledException)
        {
            return "Could not send your action to the server. Please check your connection.";
        }
    }

    public Task<string?> CreateLobbyAsync(string playerName) =>
        EnterLobbyAsync(connection => connection.InvokeAsync<LobbyResult>(GameHubContract.CreateLobby, playerName));

    public Task<string?> JoinLobbyAsync(string code, string playerName) =>
        EnterLobbyAsync(connection => connection.InvokeAsync<LobbyResult>(GameHubContract.JoinLobby, code, playerName));

    /// <summary>Leaves the current lobby by closing the connection; the server removes the player.</summary>
    public async Task LeaveAsync()
    {
        await DisposeConnectionAsync();
        Lobby = null;
        Round = null;
        Results = null;
        _sessionToken = null;
        PlayerId = null;
        DisconnectReason = null;
        Changed?.Invoke();
    }

    /// <returns>An error message, or null on success.</returns>
    private async Task<string?> EnterLobbyAsync(Func<HubConnection, Task<LobbyResult>> action)
    {
        await LeaveAsync();

        var backendUrl = configuration["BackendUrl"];
        if (!Uri.TryCreate(backendUrl, UriKind.Absolute, out var backend) || backend.Scheme is not ("http" or "https"))
            return "The server address is not configured.";

        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(backend, GameHubContract.Path))
            .Build();

        // Free hosting can take a while to wake the server up.
        connection.HandshakeTimeout = TimeSpan.FromSeconds(60);
        connection.On<LobbyDto>(GameHubContract.LobbyUpdated, lobby =>
        {
            if (connection != _connection || Results is not null)
                return;
            Lobby = lobby;
            Changed?.Invoke();
        });
        connection.On<GameDto>(GameHubContract.GameUpdated, state =>
        {
            if (connection != _connection || Results is not null || Round?.Revision >= state.Revision)
                return;

            // Concurrent hub calls may finish broadcasting out of order.
            if (!state.IsClosed && Round?.Clock.QuestionNumber == state.Clock.QuestionNumber &&
                Round.Clock.SecondsLeft < state.Clock.SecondsLeft)
                state = state with { Clock = Round.Clock };

            Round = state;
            Changed?.Invoke();
        });
        connection.On<ClockDto>(GameHubContract.ClockUpdated, clock =>
        {
            if (connection != _connection || Round is not { IsClosed: false } current ||
                current.Clock.QuestionNumber != clock.QuestionNumber || current.Clock.SecondsLeft <= clock.SecondsLeft)
                return;

            Round = current with { Clock = clock };
            Changed?.Invoke();
        });
        connection.On<ResultsDto>(GameHubContract.GameEnded, async results =>
        {
            if (connection != _connection)
                return;

            Results = results;
            Round = null;
            Lobby = null;
            GameEnded?.Invoke();
            if (_sessionToken is { } token)
                await ForgetSessionAsync(token);
            if (connection == _connection)
                await DisposeConnectionAsync();
        });
        connection.On<string>(GameHubContract.LobbyClosed, reason =>
        {
            if (connection == _connection && Results is null)
                EndSession(reason);
        });
        connection.Closed += _ =>
        {
            if (connection == _connection && Results is null)
                EndSession("The connection to the server was lost.");
            return Task.CompletedTask;
        };

        _connection = connection;
        try
        {
            await connection.StartAsync();
            var result = await action(connection);
            if (!result.Success)
            {
                await DisposeConnectionAsync();
                return result.Error ?? "Something went wrong. Please try again.";
            }

            if (Results is not null)
                return null;
            if (connection != _connection)
                return DisconnectReason ?? "The connection was closed.";
            Lobby ??= result.Lobby;
            PlayerId = result.PlayerId;
            _sessionToken = result.SessionToken;
            Changed?.Invoke();
            return null;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or TimeoutException or InvalidOperationException or HubException or OperationCanceledException)
        {
            if (Results is not null)
                return null;
            await DisposeConnectionAsync();
            return "Could not reach the server. Please check your connection and try again.";
        }
    }

    private void EndSession(string reason)
    {
        Lobby = null;
        Round = null;
        PlayerId = null;
        DisconnectReason = reason;
        Changed?.Invoke();
        _ = DisposeConnectionAsync();
    }

    private async Task DisposeConnectionAsync()
    {
        var connection = _connection;
        _connection = null;
        if (connection is not null)
            await connection.DisposeAsync();
    }

    public ValueTask DisposeAsync() => new(DisposeConnectionAsync());
}
