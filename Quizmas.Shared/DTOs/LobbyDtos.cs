namespace Quizmas.Shared.DTOs;

public record PlayerDto(Guid Id, string Name, bool IsHost, int Points = 0, bool IsConnected = true);

public record LobbyDto(string Code, IReadOnlyList<PlayerDto> Players, bool CanStart);

/// <summary>Response to CreateLobby and JoinLobby. On success, Lobby and PlayerId are set; otherwise Error is set.</summary>
public record LobbyResult(bool Success, string? Error, LobbyDto? Lobby, Guid? PlayerId, string? SessionToken = null)
{
    public static LobbyResult Failure(string error) => new(false, error, null, null);

    public static LobbyResult Succeeded(LobbyDto lobby, Guid playerId, string? sessionToken = null) =>
        new(true, null, lobby, playerId, sessionToken);
}
