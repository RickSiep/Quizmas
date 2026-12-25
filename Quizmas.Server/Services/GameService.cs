using Quizmas.Server.Models;
using Quizmas.Shared.DTOs;

namespace Quizmas.Server.Services;

public record GameUpdate(string[] Connections, ClockDto Clock, GameDto? State, ResultsDto? Results = null);
public record GameResult(string? Error, GameUpdate? Update = null);

public class GameService(LobbyService lobbies, QuestionService questions, TimeProvider time)
{
    public (LobbyResult Result, GameUpdate? Update) ResumeGame(string connectionId, string? token)
    {
        lock (lobbies.SyncRoot)
        {
            var result = lobbies.ResumeGame(connectionId, token);
            if (!result.Success)
                return (result, null);

            var lobby = lobbies.FindByConnection(connectionId)!;
            var round = lobby.Round!;
            if (!round.IsClosed)
            {
                round.SecondsLeft = SecondsLeft(round);
                if (round.IsClosed)
                    return (result, CloseRound(lobby));
            }
            return (result, Snapshot(lobby));
        }
    }

    public (LeaveResult? Left, GameUpdate? Update) Disconnect(string connectionId)
    {
        lock (lobbies.SyncRoot)
        {
            var lobby = lobbies.FindByConnection(connectionId);
            if (lobby?.Round is null)
                return (lobbies.Leave(connectionId), null);

            var player = lobby.Players.Single(p => p.ConnectionId == connectionId);
            if (player.IsHost)
            {
                player.IsConnected = false;
                return (null, EndEarly(lobby, hostDisconnected: true));
            }
            lobbies.Leave(connectionId);
            return (null, CheckRemainingGuesses(lobby));
        }
    }

    public GameResult EndGame(string connectionId) => ForPlayer(connectionId, (lobby, player) =>
    {
        if (!player.IsHost || lobby.Round is null)
            return new GameResult("Only the host can end an active game.");

        return new GameResult(null, EndEarly(lobby, hostDisconnected: false));
    });

    public GameResult StartGame(string connectionId) => ForPlayer(connectionId, (lobby, player) =>
    {
        if (!player.IsHost)
            return new GameResult("Only the host can start the game.");
        if (lobby.Round is not null)
            return new GameResult("The game has already started.");
        if (!lobby.CanStart)
            return new GameResult("At least two players are needed to start.");

        lobby.QuestionOrder = Enumerable.Range(1, questions.Count).ToArray();
        Random.Shared.Shuffle(lobby.QuestionOrder);
        lobby.Round = new Round(1, time.GetTimestamp(), null);
        return new GameResult(null, Snapshot(lobby));
    });

    public GameResult NextQuestion(string connectionId, int questionNumber) => ForPlayer(connectionId, (lobby, player) =>
    {
        if (!player.IsHost)
            return new GameResult("Only the host can advance the game.");
        if (lobby.Round is not { } round || round.Number != questionNumber || !round.IsClosed)
            return new GameResult("Wait for the current question to close.");
        if (round.Number >= questions.Count)
            return new GameResult("There are no more questions.");

        lobby.Round = new Round(round.Number + 1, time.GetTimestamp(), round.WinnerId);
        return new GameResult(null, Snapshot(lobby));
    });

    public GameResult SubmitAnswer(string connectionId, int questionNumber, int answerIndex) =>
        ForPlayer(connectionId, (lobby, player) =>
        {
            if (lobby.Round is not { } round || round.Number != questionNumber || round.IsClosed)
                return new GameResult("That question is not open.");

            // Enforce the deadline even when the timer worker hasn't run yet.
            var remaining = SecondsLeft(round);
            if (remaining == 0)
            {
                round.SecondsLeft = 0;
                return new GameResult("Time is up.", CloseRound(lobby));
            }
            if (round.PreviousWinnerId == player.Id && DelayLeft(round, remaining) > 0)
                return new GameResult("Your five-second winner delay is still active.");

            var question = questions.Get(lobby.QuestionOrder[round.Number - 1]);
            if (answerIndex < 0 || answerIndex >= question.Answers.Length)
                return new GameResult("Choose one of the four answers.");
            if (!round.Answered.Add(player.Id))
                return new GameResult("You already answered this question.");

            round.SecondsLeft = remaining;
            if (question.CorrectAnswerIndex == answerIndex)
            {
                round.WinnerId = player.Id;
                player.Points++;
                return new GameResult(null, CloseRound(lobby));
            }

            return new GameResult(null, CheckRemainingGuesses(lobby));
        });

    private GameUpdate CheckRemainingGuesses(Lobby lobby)
    {
        var round = lobby.Round!;
        if (round.IsClosed || lobby.Players.Any(p => p.IsConnected && !round.Answered.Contains(p.Id)))
            return Snapshot(lobby);

        round.NoGuessesLeft = true;
        return CloseRound(lobby);
    }

    public List<GameUpdate> Tick()
    {
        var updates = new List<GameUpdate>();
        lock (lobbies.SyncRoot)
        {
            foreach (var lobby in lobbies.Lobbies.ToArray())
            {
                if (lobby.Round is not { IsClosed: false } round)
                    continue;

                var remaining = SecondsLeft(round);
                if (remaining == round.SecondsLeft)
                    continue;

                round.SecondsLeft = remaining;
                updates.Add(round.IsClosed ? CloseRound(lobby) : Snapshot(lobby, clockOnly: true));
            }
        }
        return updates;
    }

    private GameUpdate CloseRound(Lobby lobby)
    {
        RecordAnswers(lobby);
        return lobby.Round!.Number == questions.Count ? Finish(lobby, hostDisconnected: false) : Snapshot(lobby);
    }

    private static void RecordAnswers(Lobby lobby)
    {
        var round = lobby.Round!;
        foreach (var player in lobby.Players)
        {
            if (round.Answered.Contains(player.Id) && player.Id != round.WinnerId)
                player.Incorrect++;
        }
    }

    private GameUpdate EndEarly(Lobby lobby, bool hostDisconnected)
    {
        var round = lobby.Round!;
        // The deadline may already have passed even though the next timer tick hasn't run.
        if (!round.IsClosed && SecondsLeft(round) == 0)
        {
            round.SecondsLeft = 0;
            RecordAnswers(lobby);
        }
        return Finish(lobby, hostDisconnected);
    }

    private GameUpdate Finish(Lobby lobby, bool hostDisconnected)
    {
        var round = lobby.Round!;
        var completed = round.IsClosed ? round.Number : round.Number - 1;
        var results = new List<PlayerResultDto>();
        foreach (var group in lobby.Players.GroupBy(p => p.Points).OrderByDescending(g => g.Key))
        {
            var rank = results.Count + 1;
            foreach (var player in group)
            {
                // Each correct answer closes the question and is worth exactly one point.
                var correct = player.Points;
                var answered = correct + player.Incorrect;
                results.Add(new PlayerResultDto(player.Id, player.Name, rank, group.Count() > 1, player.Points,
                    correct, player.Incorrect, completed - answered,
                    answered == 0 ? 0 : Math.Round(100m * correct / answered, 1), rank == 1 && correct > 0));
            }
        }

        var update = Snapshot(lobby, clockOnly: true) with { Results = new ResultsDto(completed, results, hostDisconnected) };
        lobbies.RemoveLobby(lobby);
        return update;
    }

    private int SecondsLeft(Round round) =>
        Math.Max(0, Round.Duration - (int)time.GetElapsedTime(round.StartedAt).TotalSeconds);

    private static int DelayLeft(Round round, int remaining) =>
        round.PreviousWinnerId is null || round.IsClosed ? 0 : Math.Max(0, remaining - (Round.Duration - Round.WinnerDelay));

    private GameResult ForPlayer(string connectionId, Func<Lobby, Player, GameResult> action)
    {
        lock (lobbies.SyncRoot)
        {
            var lobby = lobbies.FindByConnection(connectionId);
            if (lobby is null)
                return new GameResult("You are not in a lobby.");

            var player = lobby.Players.Single(p => p.ConnectionId == connectionId);
            return action(lobby, player);
        }
    }

    private GameUpdate Snapshot(Lobby lobby, bool clockOnly = false)
    {
        var round = lobby.Round!;
        var clock = new ClockDto(round.Number, round.SecondsLeft, DelayLeft(round, round.SecondsLeft));
        var connections = lobby.Players.Where(p => p.IsConnected).Select(p => p.ConnectionId).ToArray();
        if (clockOnly)
            return new GameUpdate(connections, clock, null);

        var question = questions.Get(lobby.QuestionOrder[round.Number - 1]);
        var state = new GameDto(++lobby.Revision, clock, question.Text, question.Answers,
            LobbyService.ToDto(lobby).Players, round.Answered.ToArray(), round.PreviousWinnerId,
            round.WinnerId, round.Number < questions.Count, round.IsClosed ? question.CorrectAnswerIndex : null);
        return new GameUpdate(connections, clock, state);
    }
}
