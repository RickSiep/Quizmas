using Microsoft.AspNetCore.SignalR;
using Quizmas.Server.Services;
using Quizmas.Shared;
using Quizmas.Shared.DTOs;

namespace Quizmas.Server.Hubs;

public class GameHub(LobbyService lobbies, GameService games) : Hub
{
    public Task<string?> StartGame() => PublishAsync(games.StartGame(Context.ConnectionId));

    public Task<string?> EndGame() => PublishAsync(games.EndGame(Context.ConnectionId));

    public async Task<LobbyResult> ResumeGame(string sessionToken)
    {
        var (result, update) = games.ResumeGame(Context.ConnectionId, sessionToken);
        if (update is not null)
            await BroadcastAsync(Clients, update);
        return result;
    }

    public Task<string?> SubmitAnswer(int questionNumber, int answerIndex) =>
        PublishAsync(games.SubmitAnswer(Context.ConnectionId, questionNumber, answerIndex));

    public Task<string?> NextQuestion(int questionNumber) =>
        PublishAsync(games.NextQuestion(Context.ConnectionId, questionNumber));

    private async Task<string?> PublishAsync(GameResult result)
    {
        if (result.Update is not null)
            await BroadcastAsync(Clients, result.Update);
        return result.Error;
    }

    internal static Task BroadcastAsync(IHubClients<IClientProxy> clients, GameUpdate update, CancellationToken token = default)
    {
        var recipients = clients.Clients(update.Connections);
        if (update.Results is { } results)
            return recipients.SendAsync(GameHubContract.GameEnded, results, token);
        return update.State is { } state
            ? recipients.SendAsync(GameHubContract.GameUpdated, state, token)
            : recipients.SendAsync(GameHubContract.ClockUpdated, update.Clock, token);
    }

    public async Task<LobbyResult> CreateLobby(string playerName)
    {
        var result = lobbies.CreateLobby(Context.ConnectionId, playerName);
        if (result.Success)
            await Groups.AddToGroupAsync(Context.ConnectionId, result.Lobby!.Code);
        return result;
    }

    public async Task<LobbyResult> JoinLobby(string code, string playerName)
    {
        var result = lobbies.JoinLobby(Context.ConnectionId, code, playerName);
        if (!result.Success)
            return result;

        await Groups.AddToGroupAsync(Context.ConnectionId, result.Lobby!.Code);
        await Clients.OthersInGroup(result.Lobby.Code).SendAsync(GameHubContract.LobbyUpdated, result.Lobby);
        return result;
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var (left, update) = games.Disconnect(Context.ConnectionId);
        if (update is not null)
            await BroadcastAsync(Clients, update);
        else if (left is not null)
        {
            if (left.LobbyClosed)
                await Clients.Group(left.Code).SendAsync(GameHubContract.LobbyClosed, "The host left, so the lobby was closed.");
            else
                await Clients.Group(left.Code).SendAsync(GameHubContract.LobbyUpdated, left.Lobby);
        }

        await base.OnDisconnectedAsync(exception);
    }
}
