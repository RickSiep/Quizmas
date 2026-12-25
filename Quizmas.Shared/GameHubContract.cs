namespace Quizmas.Shared;

/// <summary>Names of the SignalR hub endpoint, methods and events shared by server and client.</summary>
public static class GameHubContract
{
    public const string Path = "/gamehub";

    public const string CreateLobby = "CreateLobby";
    public const string JoinLobby = "JoinLobby";
    public const string StartGame = "StartGame";
    public const string SubmitAnswer = "SubmitAnswer";
    public const string NextQuestion = "NextQuestion";
    public const string EndGame = "EndGame";
    public const string ResumeGame = "ResumeGame";

    public const string LobbyUpdated = "LobbyUpdated";
    public const string LobbyClosed = "LobbyClosed";
    public const string GameUpdated = "GameUpdated";
    public const string ClockUpdated = "ClockUpdated";
    public const string GameEnded = "GameEnded";

    public const int LobbyCodeLength = 4;
    public const int MaxPlayerNameLength = 20;
}
