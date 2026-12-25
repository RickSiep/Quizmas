namespace Quizmas.Server.Models;

public class Player
{
    public Guid Id { get; } = Guid.NewGuid();
    public required string ConnectionId { get; set; }
    public string? SessionToken { get; init; }
    public required string Name { get; init; }
    public bool IsHost { get; init; }
    public int Points { get; set; }
    public int Incorrect { get; set; }
    public bool IsConnected { get; set; } = true;
}

public class Lobby
{
    public required string Code { get; init; }
    public List<Player> Players { get; } = [];
    public int[] QuestionOrder { get; set; } = [];
    public Round? Round { get; set; }
    public bool CanStart => Round is null && Players.Count >= 2;
    public int Revision { get; set; }
}
