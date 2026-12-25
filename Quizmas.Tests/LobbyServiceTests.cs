using Quizmas.Server.Services;

namespace Quizmas.Tests;

public class LobbyServiceTests
{
    private readonly LobbyService _lobbies = new();

    [Fact]
    public void CreateLobby_ReturnsFourDigitCodeAndHostPlayer()
    {
        var result = _lobbies.CreateLobby("c1", "  Holly ");

        Assert.True(result.Success);
        Assert.Matches(@"^\d{4}$", result.Lobby!.Code);
        var host = Assert.Single(result.Lobby.Players);
        Assert.Equal("Holly", host.Name);
        Assert.True(host.IsHost);
        Assert.Equal(host.Id, result.PlayerId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("A name that is much too long")]
    public void CreateLobby_RejectsInvalidName(string? name)
    {
        Assert.False(_lobbies.CreateLobby("c1", name).Success);
    }

    [Fact]
    public void CreateLobby_GeneratesUniqueCodes()
    {
        var codes = Enumerable.Range(0, 200)
            .Select(i => _lobbies.CreateLobby($"c{i}", "Host").Lobby!.Code)
            .ToList();

        Assert.Equal(codes.Count, codes.Distinct().Count());
    }

    [Fact]
    public void JoinLobby_AddsPlayerAsNonHost()
    {
        var code = _lobbies.CreateLobby("c1", "Holly").Lobby!.Code;

        var result = _lobbies.JoinLobby("c2", code, "Noel");

        Assert.True(result.Success);
        Assert.Equal(["Holly", "Noel"], result.Lobby!.Players.Select(p => p.Name));
        Assert.False(result.Lobby.Players.Single(p => p.Id == result.PlayerId).IsHost);
    }

    [Theory]
    [InlineData("12")]
    [InlineData("abcd")]
    [InlineData("")]
    public void JoinLobby_RejectsMalformedCode(string code)
    {
        Assert.False(_lobbies.JoinLobby("c1", code, "Noel").Success);
    }

    [Fact]
    public void JoinLobby_RejectsUnknownCode()
    {
        var result = _lobbies.JoinLobby("c1", "0000", "Noel");

        Assert.False(result.Success);
        Assert.Equal("No lobby found with that code.", result.Error);
    }

    [Fact]
    public void JoinLobby_RejectsDuplicateNameIgnoringCase()
    {
        var code = _lobbies.CreateLobby("c1", "Holly").Lobby!.Code;

        Assert.False(_lobbies.JoinLobby("c2", code, "holly").Success);
    }

    [Fact]
    public void JoinLobby_RejectsConnectionAlreadyInLobby()
    {
        var code = _lobbies.CreateLobby("c1", "Holly").Lobby!.Code;

        Assert.False(_lobbies.JoinLobby("c1", code, "Other").Success);
        Assert.False(_lobbies.CreateLobby("c1", "Other").Success);
    }

    [Fact]
    public void Leave_RegularPlayer_RemovesThemAndKeepsLobby()
    {
        var code = _lobbies.CreateLobby("c1", "Holly").Lobby!.Code;
        _lobbies.JoinLobby("c2", code, "Noel");

        var left = _lobbies.Leave("c2");

        Assert.False(left!.LobbyClosed);
        Assert.Equal(["Holly"], left.Lobby!.Players.Select(p => p.Name));
        Assert.NotNull(_lobbies.GetLobby(code));
    }

    [Fact]
    public void Leave_Host_ClosesLobbyAndFreesCode()
    {
        var code = _lobbies.CreateLobby("c1", "Holly").Lobby!.Code;
        _lobbies.JoinLobby("c2", code, "Noel");

        var left = _lobbies.Leave("c1");

        Assert.True(left!.LobbyClosed);
        Assert.Null(_lobbies.GetLobby(code));
        Assert.Null(_lobbies.Leave("c2"));
        Assert.True(_lobbies.CreateLobby("c2", "Noel").Success);
    }

    [Fact]
    public void Leave_UnknownConnection_ReturnsNull()
    {
        Assert.Null(_lobbies.Leave("nobody"));
    }
}
