using System.Threading.Channels;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Quizmas.Server.Services;
using Quizmas.Shared;
using Quizmas.Shared.DTOs;

namespace Quizmas.Tests;

public class GameHubTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task RejoiningRestoresScoreAndDelayAndEndingInvalidatesTheSession()
    {
        await using var app = CreateApp(new ManualClock());
        await using var host = await ConnectAsync(app);
        await using var guest = await ConnectAsync(app);
        await using var returning = await ConnectAsync(app);
        var hostRounds = Events<GameDto>(host, GameHubContract.GameUpdated);
        var restoredRounds = Events<GameDto>(returning, GameHubContract.GameUpdated);
        var hostResults = Events<ResultsDto>(host, GameHubContract.GameEnded);
        var guestResults = Events<ResultsDto>(returning, GameHubContract.GameEnded);
        var questions = app.Services.GetRequiredService<QuestionService>();

        var created = await host.InvokeAsync<LobbyResult>(GameHubContract.CreateLobby, "Holly");
        Assert.Null(created.SessionToken);
        var joined = await guest.InvokeAsync<LobbyResult>(GameHubContract.JoinLobby, created.Lobby!.Code, "Noel");
        Assert.NotNull(joined.SessionToken);
        Assert.NotNull(await guest.InvokeAsync<string?>(GameHubContract.StartGame));
        Assert.Null(await host.InvokeAsync<string?>(GameHubContract.StartGame));
        var first = await ReadAsync(hostRounds);
        Assert.Null(first.CorrectAnswerIndex);
        var question = Enumerable.Range(1, questions.Count).Select(questions.Get)
            .Single(q => q.Text == first.Question && q.Answers.SequenceEqual(first.Answers));
        Assert.False((await returning.InvokeAsync<LobbyResult>(GameHubContract.ResumeGame, joined.SessionToken)).Success);
        Assert.Null(await guest.InvokeAsync<string?>(GameHubContract.SubmitAnswer, 1, question.CorrectAnswerIndex));
        Assert.Equal(joined.PlayerId, (await ReadAsync(hostRounds)).WinnerId);
        Assert.Null(await host.InvokeAsync<string?>(GameHubContract.NextQuestion, 1));
        Assert.Equal(joined.PlayerId, (await ReadAsync(hostRounds)).DelayedPlayerId);
        Assert.NotNull(await guest.InvokeAsync<string?>(GameHubContract.SubmitAnswer, 2, 0));

        await guest.StopAsync();
        Assert.False((await ReadAsync(hostRounds)).Players[1].IsConnected);
        Assert.False((await returning.InvokeAsync<LobbyResult>(GameHubContract.ResumeGame, created.Lobby.Code + "invalid")).Success);
        var restored = await returning.InvokeAsync<LobbyResult>(GameHubContract.ResumeGame, joined.SessionToken);
        Assert.Equal(joined.PlayerId, restored.PlayerId);
        var current = await ReadAsync(restoredRounds);
        Assert.Equal(joined.PlayerId, current.DelayedPlayerId);
        Assert.Equal(1, current.Players[1].Points);
        Assert.True((await ReadAsync(hostRounds)).Players[1].IsConnected);
        Assert.NotNull(await returning.InvokeAsync<string?>(GameHubContract.EndGame));
        Assert.Null(await host.InvokeAsync<string?>(GameHubContract.EndGame));
        var final = await ReadAsync(hostResults);
        Assert.Equal(final.Players.ToArray(), (await ReadAsync(guestResults)).Players.ToArray());
        Assert.Equal(1, final.CompletedQuestions);
        Assert.Equal(joined.PlayerId, final.Players[0].Id);
        Assert.False((await returning.InvokeAsync<LobbyResult>(GameHubContract.ResumeGame, joined.SessionToken)).Success);
    }

    [Fact]
    public async Task TimerBroadcastsClosureAndHostDisconnectSendsResultsToGuests()
    {
        var clock = new ManualClock();
        await using var app = CreateApp(clock);
        await using var host = await ConnectAsync(app);
        await using var guest = await ConnectAsync(app);
        var rounds = Events<GameDto>(guest, GameHubContract.GameUpdated);
        var results = Events<ResultsDto>(guest, GameHubContract.GameEnded);
        var created = await host.InvokeAsync<LobbyResult>(GameHubContract.CreateLobby, "Holly");
        await guest.InvokeAsync<LobbyResult>(GameHubContract.JoinLobby, created.Lobby!.Code, "Noel");
        Assert.Null(await host.InvokeAsync<string?>(GameHubContract.StartGame));
        Assert.False((await ReadAsync(rounds)).IsClosed);
        clock.Expire();
        var closed = await ReadAsync(rounds);
        Assert.True(closed.IsClosed);
        Assert.Null(closed.WinnerId);
        Assert.Equal(0, closed.Clock.SecondsLeft);
        Assert.Null(await host.InvokeAsync<string?>(GameHubContract.NextQuestion, 1));
        Assert.Equal(2, (await ReadAsync(rounds)).Clock.QuestionNumber);
        await host.StopAsync();
        var final = await ReadAsync(results);
        Assert.True(final.HostDisconnected);
        Assert.Equal(1, final.CompletedQuestions);
        Assert.All(final.Players, p => Assert.Equal(1, p.Unanswered));
    }

    private static WebApplicationFactory<Program> CreateApp(ManualClock clock) =>
        new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));

    private static async Task<HubConnection> ConnectAsync(WebApplicationFactory<Program> app)
    {
        var connection = new HubConnectionBuilder().WithUrl(new Uri(app.Server.BaseAddress, GameHubContract.Path), options =>
        {
            options.Transports = HttpTransportType.LongPolling;
            options.HttpMessageHandlerFactory = _ => app.Server.CreateHandler();
        }).Build();
        await connection.StartAsync().WaitAsync(Timeout);
        return connection;
    }

    private static ChannelReader<T> Events<T>(HubConnection connection, string name)
    {
        var channel = Channel.CreateUnbounded<T>();
        connection.On<T>(name, value => { channel.Writer.TryWrite(value); });
        return channel.Reader;
    }

    private static Task<T> ReadAsync<T>(ChannelReader<T> reader) => reader.ReadAsync().AsTask().WaitAsync(Timeout);

    private sealed class ManualClock : TimeProvider
    {
        private long _seconds;
        public override long TimestampFrequency => 1;
        public override long GetTimestamp() => Interlocked.Read(ref _seconds);
        public void Expire() => Interlocked.Add(ref _seconds, 30);
    }
}
