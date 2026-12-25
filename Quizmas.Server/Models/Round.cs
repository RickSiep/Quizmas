namespace Quizmas.Server.Models;

public class Round(int number, long startedAt, Guid? previousWinnerId)
{
    public int Number { get; } = number;
    public long StartedAt { get; } = startedAt;
    public Guid? PreviousWinnerId { get; } = previousWinnerId;
    public HashSet<Guid> Answered { get; } = [];
    public Guid? WinnerId { get; set; }
    public int SecondsLeft { get; set; } = Duration;
    public bool NoGuessesLeft { get; set; }
    public bool IsClosed => WinnerId.HasValue || SecondsLeft == 0 || NoGuessesLeft;

    public const int Duration = 30;
    public const int WinnerDelay = 5;
}
