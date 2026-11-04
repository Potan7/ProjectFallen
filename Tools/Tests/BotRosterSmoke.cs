using System;
using System.Linq;
using System.Reflection;
using Runtime.Shared;

public static class BotRosterSmoke
{
    private static void Assert(bool value, string message) { if (!value) throw new Exception(message); }
    public static string Run()
    {
        var session = new NetworkSession();
        var lobby = new[]
        {
            new LobbyPlayerInfo(7, "Human"),
            new LobbyPlayerInfo(int.MaxValue - 1, "봇 1") { IsBot = true, IsReady = true, IsCardCatalogValid = true },
            new LobbyPlayerInfo(int.MaxValue - 2, "봇 2") { IsBot = true, IsReady = true, IsCardCatalogValid = true },
            new LobbyPlayerInfo(int.MaxValue - 3, "봇 3") { IsBot = true, IsReady = true, IsCardCatalogValid = true },
        };
        var roster = lobby.Select((player, order) => new PlayerInfo(player, order)).ToArray();
        typeof(NetworkSession).GetMethod("SetPlayerInfos", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(session, new object[] { roster, GameSessionMode.Online });
        var controls = new PlayerControlRegistry(); controls.Configure(roster);
        Assert(session.ExpectedClientCount == 1 && !session.IsExpectedClient(-1), "Bots counted as clients.");
        Assert(!session.AreAllClientsLoaded(), "Human load was skipped.");
        typeof(NetworkSession).GetMethod("MarkClientLoaded", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(session, new object[] { 7 });
        Assert(session.AreAllClientsLoaded(), "Waited for nonexistent bot connections.");
        Assert(controls.GetControlledPlayerIds(7).SequenceEqual(new[] { 7 }), "Host controls bot.");
        Assert(controls.GetControlledPlayerIds(-1).Count == 0, "Bot exposed as hotseat controller.");
        foreach (PlayerInfo bot in roster.Where(player => player.IsBot))
        {
            Assert(bot.ControllerClientId == -1 && !controls.CanControl(7, bot.PlayerId) &&
                !controls.CanControl(-1, bot.PlayerId), "Bot control escaped server.");
            string token = session.IssueReconnectToken(bot.PlayerId);
            Assert(!session.TryBindReconnect(token, 7, out _, out _), "Bot can be claimed via reconnect.");
        }
        Assert(!session.MarkDisconnected(-1) && !session.IsWaitingForReconnect, "Bots caused reconnect pause.");
        Assert(session.FormatBotReferences($"P{int.MaxValue} → P{int.MaxValue - 1}") == "봇 1 → 봇 2", "Internal bot IDs leaked into labels.");
        Assert(session.GetPlayerLabel(7) == "P1", "Human label used connection ID.");
        Assert(session.MarkDisconnected(7) && session.GetReconnectWaitingNames() == "Human", "Human reconnect lost.");
        return "PASS: one real client + three server bots, load barrier, human ownership, reconnect isolation, readable labels.";
    }
}
