using System.Security.Cryptography;
using Quizmas.Server.Models;
using Quizmas.Shared;
using Quizmas.Shared.DTOs;

namespace Quizmas.Server.Services;

/// <summary>Result of a connection leaving a lobby. When the host leaves, the whole lobby is closed.</summary>
public record LeaveResult(string Code, bool LobbyClosed, LobbyDto? Lobby);

/// <summary>In-memory lobbies. All access is serialized with a single lock.</summary>
public class LobbyService
{
    private const int MaxLobbyCodes = 10_000;

    // Membership and round transitions must be atomic with respect to each other.
    internal object SyncRoot { get; } = new();
    private readonly Dictionary<string, Lobby> _lobbies = [];
    private readonly Dictionary<string, string> _codeByConnection = [];

    internal IEnumerable<Lobby> Lobbies => _lobbies.Values;
    internal Lobby? FindByCode(string code) => _lobbies.GetValueOrDefault(code);

    internal Lobby? FindByConnection(string connectionId) =>
        _codeByConnection.TryGetValue(connectionId, out var code) ? _lobbies[code] : null;

    public LobbyResult CreateLobby(string connectionId, string? playerName)
    {
        lock (SyncRoot)
        {
            if (_codeByConnection.ContainsKey(connectionId))
                return LobbyResult.Failure("You are already in a lobby.");

            var name = NormalizeName(playerName);
            if (name is null)
                return LobbyResult.Failure(NameError);

            if (_lobbies.Count >= MaxLobbyCodes)
                return LobbyResult.Failure("No lobby codes are available right now. Please try again later.");

            string code;
            do
            {
                code = Random.Shared.Next(MaxLobbyCodes).ToString($"D{GameHubContract.LobbyCodeLength}");
            }
            while (_lobbies.ContainsKey(code));

            var lobby = new Lobby { Code = code };
            var host = new Player { ConnectionId = connectionId, Name = name, IsHost = true };
            lobby.Players.Add(host);
            _lobbies[code] = lobby;
            _codeByConnection[connectionId] = code;

            return LobbyResult.Succeeded(ToDto(lobby), host.Id);
        }
    }

    public LobbyResult JoinLobby(string connectionId, string? code, string? playerName)
    {
        lock (SyncRoot)
        {
            if (_codeByConnection.ContainsKey(connectionId))
                return LobbyResult.Failure("You are already in a lobby.");

            var name = NormalizeName(playerName);
            if (name is null)
                return LobbyResult.Failure(NameError);

            var trimmedCode = code?.Trim() ?? string.Empty;
            if (trimmedCode.Length != GameHubContract.LobbyCodeLength || !trimmedCode.All(char.IsAsciiDigit))
                return LobbyResult.Failure($"The lobby code must be {GameHubContract.LobbyCodeLength} digits.");

            if (!_lobbies.TryGetValue(trimmedCode, out var lobby))
                return LobbyResult.Failure("No lobby found with that code.");

            if (lobby.Round is not null)
                return LobbyResult.Failure("This game has already started.");

            if (lobby.Players.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
                return LobbyResult.Failure("That name is already taken in this lobby.");

            var player = new Player
            {
                ConnectionId = connectionId,
                Name = name,
                SessionToken = lobby.Code + RandomNumberGenerator.GetHexString(64)
            };
            lobby.Players.Add(player);
            _codeByConnection[connectionId] = lobby.Code;

            return LobbyResult.Succeeded(ToDto(lobby), player.Id, player.SessionToken);
        }
    }

    internal LobbyResult ResumeGame(string connectionId, string? token)
    {
        if (_codeByConnection.ContainsKey(connectionId))
            return LobbyResult.Failure("You are already in a lobby.");

        var lobby = token is { Length: > GameHubContract.LobbyCodeLength }
            ? FindByCode(token[..GameHubContract.LobbyCodeLength]) : null;
        var player = lobby?.Players.SingleOrDefault(p => !p.IsHost && p.SessionToken == token);
        if (lobby?.Round is null || player is null)
            return LobbyResult.Failure("This game session is no longer available.");
        if (player.IsConnected)
            return LobbyResult.Failure("You are still connected. Close the other tab or retry in a moment.");

        player.ConnectionId = connectionId;
        player.IsConnected = true;
        _codeByConnection.Add(connectionId, lobby.Code);
        return LobbyResult.Succeeded(ToDto(lobby), player.Id, player.SessionToken);
    }

    internal void RemoveLobby(Lobby lobby)
    {
        foreach (var player in lobby.Players)
            _codeByConnection.Remove(player.ConnectionId);
        _lobbies.Remove(lobby.Code);
    }

    /// <summary>Removes a connection from its lobby. Returns null if the connection was not in a lobby.</summary>
    public LeaveResult? Leave(string connectionId)
    {
        lock (SyncRoot)
        {
            if (!_codeByConnection.Remove(connectionId, out var code) || !_lobbies.TryGetValue(code, out var lobby))
                return null;

            var player = lobby.Players.First(p => p.ConnectionId == connectionId);

            // The host leaving ends the lobby for everyone (MVP rule).
            if (player.IsHost)
            {
                RemoveLobby(lobby);
                return new LeaveResult(code, true, null);
            }

            if (lobby.Round is null)
                lobby.Players.Remove(player);
            else
                player.IsConnected = false;

            return new LeaveResult(code, false, ToDto(lobby));
        }
    }

    public LobbyDto? GetLobby(string code)
    {
        lock (SyncRoot)
        {
            return _lobbies.TryGetValue(code, out var lobby) ? ToDto(lobby) : null;
        }
    }

    private static string NameError => $"Please enter a name (1-{GameHubContract.MaxPlayerNameLength} characters).";

    private static string? NormalizeName(string? name)
    {
        var trimmed = name?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > GameHubContract.MaxPlayerNameLength ? null : trimmed;
    }

    internal static LobbyDto ToDto(Lobby lobby) =>
        new(lobby.Code, lobby.Players.Select(p => new PlayerDto(p.Id, p.Name, p.IsHost, p.Points, p.IsConnected)).ToArray(),
            lobby.CanStart);
}
