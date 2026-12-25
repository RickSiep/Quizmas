using System.Text.Json;
using Quizmas.Server.Services;
using Quizmas.Shared.DTOs;

namespace Quizmas.Tests;

public class GameServiceTests
{
    private readonly LobbyService _lobbies = new();
    private readonly TestClock _time = new();
    private readonly QuestionService _questions = new(Path.Combine(AppContext.BaseDirectory, "Data", "questions.json"));
    private readonly GameService _games;
    private readonly string _code;
    private int _correctIndex;

    public GameServiceTests()
    {
        _games = new GameService(_lobbies, _questions, _time);
        _code = _lobbies.CreateLobby("host", "Holly").Lobby!.Code;
    }

    private GameDto Start()
    {
        Assert.True(_lobbies.JoinLobby("guest", _code, "Noel").Success);
        return TrackQuestion(_games.StartGame("host").Update!).State!;
    }

    private GameUpdate Next(int number) => TrackQuestion(_games.NextQuestion("host", number).Update!);

    private GameUpdate TrackQuestion(GameUpdate update)
    {
        var state = update.State!;
        var question = Enumerable.Range(1, _questions.Count).Select(_questions.Get)
            .Single(q => q.Text == state.Question && q.Answers.SequenceEqual(state.Answers));
        _correctIndex = question.CorrectAnswerIndex;
        return update;
    }

    private GameResult Correct(string connection, int number) =>
        _games.SubmitAnswer(connection, number, _correctIndex);

    [Fact]
    public void StartRequiresHostAndTwoPlayersAndLocksMembership()
    {
        Assert.NotNull(_games.StartGame("host").Error);
        Assert.True(_lobbies.JoinLobby("guest", _code, "Noel").Success);
        Assert.NotNull(_games.StartGame("guest").Error);
        Assert.NotNull(_games.StartGame("stranger").Error);

        var update = _games.StartGame("host").Update!;
        Assert.Equal(["host", "guest"], update.Connections);
        Assert.Equal(4, update.State!.Answers.Count);
        Assert.Equal(30, update.Clock.SecondsLeft);
        Assert.DoesNotContain("correctAnswerIndex", JsonSerializer.Serialize(update.State, JsonSerializerOptions.Web));
        Assert.NotNull(_games.StartGame("host").Error);
        Assert.False(_lobbies.JoinLobby("late", _code, "Robin").Success);
        Assert.NotNull(Correct("late", 1).Error);
    }

    [Fact]
    public void InvalidInputDoesNotSpendAGuessButWrongAnswerDoes()
    {
        Start();
        Assert.NotNull(_games.SubmitAnswer("guest", 1, -1).Error);
        Assert.NotNull(_games.SubmitAnswer("guest", 1, 4).Error);
        Assert.NotNull(Correct("guest", 2).Error);

        var wrong = (_correctIndex + 1) % 4;
        var open = _games.SubmitAnswer("guest", 1, wrong).Update!.State!;
        Assert.False(open.IsClosed);
        Assert.Null(open.CorrectAnswerIndex);
        Assert.Equal(open.Players[1].Id, Assert.Single(open.Answered));
        Assert.NotNull(Correct("guest", 1).Error);

        var closed = Correct("host", 1).Update!.State!;
        Assert.Equal(_correctIndex, closed.CorrectAnswerIndex);
        Assert.Equal(closed.Players[0].Id, closed.WinnerId);
        Assert.Equal([1, 0], closed.Players.Select(p => p.Points));
        Assert.NotNull(Correct("host", 1).Error);
        Assert.All(open.Players, player => Assert.Equal(0, player.Points));
    }

    [Fact]
    public void AllWrongAnswersAllowImmediateHostAdvanceWithoutAwardingPoints()
    {
        Start();
        Assert.False(Wrong("host", 1).Update!.State!.IsClosed);
        Assert.NotNull(_games.NextQuestion("host", 1).Error);

        var closed = Wrong("guest", 1).Update!.State!;
        Assert.Equal(_correctIndex, closed.CorrectAnswerIndex);
        Assert.Null(closed.WinnerId);
        Assert.NotNull(_games.NextQuestion("guest", 1).Error);
        Assert.Null(Next(1).State!.DelayedPlayerId);

        var results = _games.EndGame("host").Update!.Results!;
        Assert.All(results.Players, p => Assert.Equal((0, 1), (p.Points, p.Incorrect)));
    }

    [Fact]
    public void LastUnansweredPlayerDisconnectingClosesRoundOnlyOnce()
    {
        Start();
        Wrong("host", 1);
        Assert.True(_games.Disconnect("guest").Update!.State!.IsClosed);
        _time.Advance(30000);
        Assert.Empty(_games.Tick());
        var results = _games.EndGame("host").Update!.Results!;
        Assert.Equal(1, results.Players.Single(p => p.Name == "Holly").Incorrect);
        Assert.Equal(1, results.Players.Single(p => p.Name == "Noel").Unanswered);
    }

    [Fact]
    public async Task SimultaneousCorrectAnswersAwardExactlyOnePoint()
    {
        Start();
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<GameResult> Answer(string connection)
        {
            await ready.Task;
            return Correct(connection, 1);
        }

        var host = Answer("host");
        var guest = Answer("guest");
        ready.SetResult();
        var results = await Task.WhenAll(host, guest);

        var accepted = Assert.Single(results, r => r.Error is null);
        var final = accepted.Update!.State!;
        Assert.Equal(1, final.Players.Sum(p => p.Points));
        Assert.Equal(final.WinnerId, Assert.Single(_lobbies.GetLobby(_code)!.Players, p => p.Points == 1).Id);
        Assert.Single(final.Answered);
    }

    [Fact]
    public void OnlyHostCanAdvanceClosedQuestionAndOnlyPreviousWinnerWaits()
    {
        var first = Start();
        Assert.NotNull(_games.NextQuestion("host", 1).Error);
        Assert.Null(Correct("host", 1).Error);
        Assert.NotNull(_games.NextQuestion("guest", 1).Error);

        var second = Next(1).State!;
        Assert.Equal(first.Players[0].Id, second.DelayedPlayerId);
        Assert.Equal(new ClockDto(2, 30, 5), second.Clock);
        Assert.Empty(second.Answered);
        Assert.NotNull(Correct("guest", 1).Error);
        Assert.NotNull(Correct("host", 2).Error);
        var won = Correct("guest", 2).Update!.State!;
        Assert.Equal([1, 1], won.Players.Select(p => p.Points));
        Assert.NotNull(_games.NextQuestion("host", 1).Error);
        var third = Next(2).State!;
        Assert.Equal(first.Players[1].Id, third.DelayedPlayerId);
        Assert.Null(Correct("host", 3).Error);
    }

    [Fact]
    public void WinnerCanAnswerAtExactlyFiveSecondsWithoutWaitingForATick()
    {
        Start();
        Correct("guest", 1);
        Next(1);
        _time.Advance(4999);
        Assert.Equal(new ClockDto(2, 26, 1), Assert.Single(_games.Tick()).Clock);
        Assert.NotNull(Correct("guest", 2).Error);
        _time.Advance(1);
        var won = Correct("guest", 2).Update!.State!;
        Assert.Equal(25, won.Clock.SecondsLeft);
        Assert.Equal(2, won.Players[1].Points);
    }

    [Fact]
    public void TimerClosesAnIdleQuestionWithoutAdvancingOrCarryingOverThePenalty()
    {
        Start();
        Correct("host", 1);
        Next(1);
        _time.Advance(5000);
        Assert.Equal(new ClockDto(2, 25, 0), Assert.Single(_games.Tick()).Clock);
        _time.Advance(25000);
        var expired = Assert.Single(_games.Tick()).State!;
        Assert.True(expired.IsClosed);
        Assert.Equal(0, expired.Clock.SecondsLeft);
        Assert.Null(expired.WinnerId);
        Assert.Equal([1, 0], expired.Players.Select(p => p.Points));
        _time.Advance(60000);
        Assert.Empty(_games.Tick());
        Assert.NotNull(Correct("guest", 2).Error);
        var third = Next(2).State!;
        Assert.Null(third.DelayedPlayerId);
        Assert.Null(Correct("host", 3).Error);
    }

    [Theory]
    [InlineData(29999, true)]
    [InlineData(30000, false)]
    [InlineData(30001, false)]
    public void DeadlineIsEnforcedEvenBeforeTheNextTick(int elapsedMs, bool wins)
    {
        Start();
        _time.Advance(elapsedMs);
        var result = Correct("host", 1);
        Assert.Equal(wins, result.Error is null);
        var state = result.Update!.State!;
        Assert.True(state.IsClosed);
        Assert.Equal(wins ? 1 : 0, state.Players[0].Points);
        Assert.Empty(_games.Tick());
    }

    [Fact]
    public void DisconnectedPlayerKeepsPointsAndHostDepartureStopsTimer()
    {
        Start();
        Correct("guest", 1);
        _games.Disconnect("guest");
        var next = Next(1);
        Assert.Equal("host", Assert.Single(next.Connections));
        Assert.False(next.State!.Players[1].IsConnected);
        Assert.Equal(1, next.State.Players[1].Points);
        var results = _games.Disconnect("host").Update!.Results!;
        Assert.True(results.HostDisconnected);
        Assert.Equal(1, results.CompletedQuestions);
        Assert.Equal("Noel", results.Players[0].Name);
        _time.Advance(30000);
        Assert.Empty(_games.Tick());
        Assert.Null(_lobbies.GetLobby(_code));
    }

    [Fact]
    public void EndExcludesUnfinishedAnswersAndRanksTiesWithoutBreakingThem()
    {
        _lobbies.JoinLobby("other", _code, "Robin");
        Start();
        Assert.NotNull(_games.EndGame("guest").Error);
        Assert.Null(Wrong("guest", 1).Error);
        Correct("host", 1);
        Next(1);
        Correct("guest", 2);
        Next(2);
        Assert.Null(Wrong("host", 3).Error);

        var results = _games.EndGame("host").Update!.Results!;
        Assert.Equal(2, results.CompletedQuestions);
        Assert.Equal([1, 1, 3], results.Players.Select(p => p.Rank));
        var host = results.Players.Single(p => p.Name == "Holly");
        var guest = results.Players.Single(p => p.Name == "Noel");
        var other = results.Players.Single(p => p.Name == "Robin");
        Assert.True(host.IsTied && guest.IsTied && host.MostCorrect && guest.MostCorrect);
        Assert.Equal((1, 0, 1, 100m), (host.Correct, host.Incorrect, host.Unanswered, host.CorrectPercentage));
        Assert.Equal((1, 1, 0, 50m), (guest.Correct, guest.Incorrect, guest.Unanswered, guest.CorrectPercentage));
        Assert.Equal((0, 0, 2, 0m), (other.Correct, other.Incorrect, other.Unanswered, other.CorrectPercentage));
        Assert.False(other.MostCorrect || other.IsTied);
        Assert.Null(_lobbies.GetLobby(_code));
        Assert.NotNull(_games.EndGame("host").Error);
    }

    [Theory]
    [InlineData(29999, 0)]
    [InlineData(30000, 1)]
    public void EndRespectsActualDeadlineEvenBeforeTimerTick(int milliseconds, int counted)
    {
        Start();
        Wrong("guest", 1);
        _time.Advance(milliseconds);
        var results = _games.EndGame("host").Update!.Results!;
        Assert.Equal(counted, results.CompletedQuestions);
        Assert.Equal(counted, results.Players.Single(p => p.Name == "Noel").Incorrect);
        Assert.All(results.Players, p => Assert.False(p.MostCorrect));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LastQuestionFinishesOnceOnWinOrTimeout(bool win)
    {
        var seen = new List<string> { Start().Question };
        for (var number = 1; number < _questions.Count; number++)
        {
            _time.Advance(30000);
            Assert.Single(_games.Tick());
            seen.Add(Next(number).State!.Question);
        }
        var original = Enumerable.Range(1, _questions.Count).Select(n => _questions.Get(n).Text).ToArray();
        Assert.Equal(original.Order(), seen.Order());
        Assert.NotEqual(original, seen.ToArray());
        Wrong("guest", _questions.Count);
        if (!win) _time.Advance(30000);
        var final = win ? Correct("host", _questions.Count).Update! : Assert.Single(_games.Tick());
        Assert.Equal(_questions.Count, final.Results!.CompletedQuestions);
        Assert.Equal(1, final.Results.Players.Single(p => p.Name == "Noel").Incorrect);
        Assert.Equal(win ? 1 : 0, final.Results.Players.Sum(p => p.Points));
        Assert.Empty(_games.Tick());
        Assert.Null(_lobbies.GetLobby(_code));
    }

    private GameResult Wrong(string connection, int number) =>
        _games.SubmitAnswer(connection, number, (_correctIndex + 1) % 4);

    private sealed class TestClock : TimeProvider
    {
        private long _milliseconds;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => _milliseconds;
        public void Advance(int milliseconds) => _milliseconds += milliseconds;
    }
}
