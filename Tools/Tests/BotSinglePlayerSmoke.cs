using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Runtime.DI;
using Runtime.Game.Card;
using Runtime.Game.GameFlow;
using Runtime.Game.Network;
using Runtime.Game.UI.GamePlay;
using Runtime.Lobby;
using Runtime.MainMenu;
using Runtime.Shared;
using UnityEditor;
using UnityEngine;
using VContainer;

// Run in Play Mode at MainMenu or in a host lobby. Configures a small card pool and a 16-tile board.
// Uses the real host RPCs for human inputs; never drives the bots or bypasses presentation acknowledgements.
public static class BotSinglePlayerSmoke
{
    [Serializable] private class Report
    {
        public string status = "RUNNING";
        public string error;
        public int completedMatches;
        public int botCardsUsed;
        public int botDistance;
        public List<string> events = new();
    }
    private static Report _report;
    private static double _startedAt, _nextTick;
    private static bool _seeded, _hostUsedCard, _returning, _configured, _botsRequested;
    private static int _expectedBots = 3;
    private const string Output = "Tools/Tests/Results/BotSinglePlayerSmoke.json";
    private static void Assert(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Output));
        File.WriteAllText(Output, JsonUtility.ToJson(_report, true));
    }
    public static string Run()
    {
        Assert(Application.isPlaying, "Enter Play Mode and host a lobby first.");
        EditorApplication.update -= Update;
        _report = new Report(); _startedAt = EditorApplication.timeSinceStartup;
        _nextTick = 0; _seeded = _hostUsedCard = _returning = false; _expectedBots = 3;
        _configured = _botsRequested = false;
        EditorApplication.update += Update;
        Application.logMessageReceived -= OnLog;
        Application.logMessageReceived += OnLog;
        Save();
        var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuManager>();
        if (menu != null) menu.ActionStartHost();
        return "Started real single-player smoke: 1 human + 3 bots, then 1 human + 1 bot. Poll " + Output;
    }
    private static void OnLog(string message, string stack, LogType type)
    {
        if (_report.status != "RUNNING" || (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)) return;
        _report.status = "FAIL"; _report.error = message + "\n" + stack; Save();
        EditorApplication.update -= Update;
        Application.logMessageReceived -= OnLog;
    }
    private static void Update()
    {
        if (EditorApplication.timeSinceStartup < _nextTick) return;
        _nextTick = EditorApplication.timeSinceStartup + .25;
        try
        {
            Assert(Application.isPlaying, "Play Mode stopped before completion.");
            Assert(EditorApplication.timeSinceStartup - _startedAt < 240, "Match stalled or exceeded four minutes.");
            var lobby = UnityEngine.Object.FindFirstObjectByType<LobbyNetworkManager>();
            if (lobby != null)
            {
                if (!lobby.CanEditRoomSettings) return;
                int bots = lobby.PlayerInfos.Count(player => player.IsBot);
                if (_returning)
                {
                    Assert(bots == _expectedBots, "Bot roster did not survive return to lobby.");
                    _report.events.Add($"Returned to lobby with {bots} bots.");
                    Save();
                    if (_report.completedMatches == 2)
                    {
                        Assert(_report.botCardsUsed > 0 && _report.botDistance > 0, "Bots did not act.");
                        _report.status = "PASS"; Save(); EditorApplication.update -= Update;
                        Application.logMessageReceived -= OnLog; return;
                    }
                    foreach (LobbyPlayerInfo bot in lobby.PlayerInfos.Where(player => player.IsBot).Skip(1).ToArray())
                        lobby.KickPlayer(bot.PlayerId);
                    _expectedBots = 1; _returning = false; _seeded = _hostUsedCard = false;
                    _startedAt = EditorApplication.timeSinceStartup;
                    return;
                }
                if (bots != _expectedBots)
                {
                    if (!_botsRequested && _report.completedMatches == 0 && lobby.CanAddBot)
                    {
                        // Ask for one excess bot to exercise the four-seat limit as well.
                        for (int i = bots; i < 4; i++) lobby.AddBot();
                        _botsRequested = true;
                    }
                    return;
                }
                Assert(lobby.PlayerInfos.Count == _expectedBots + 1, "Bot exceeded room capacity.");
                if (!_configured)
                {
                    var allowed = new HashSet<string> { "core:draw_card", "core:move_card", "core:target_move_card", "core:classic_trap",
                        "core:cancel_any_card", "core:cancel_targeting_me", "core:cancel_triggered_trap", "core:redirect_targeted_card" };
                    var rules = lobby.CurrentRoomSettings;
                    rules.MapLength = 16; rules.WildTileCount = 0; rules.CardResponseSeconds = 5;
                    rules.TurnDrawCount = 1; rules.UseTurnDraft = true;
                    rules.DisabledPacks = Array.Empty<string>();
                    rules.DisabledCards = lobby.CardCatalog.Cards.Where(card => !allowed.Contains(card.namespaceId)).Select(card => card.namespaceId).ToArray();
                    Assert(lobby.ApplyRoomSettings(rules), "Test settings rejected: " + lobby.RoomSettingsError);
                    _configured = true; return;
                }
                if (!lobby.PlayerInfos.All(player => player.IsReady)) { lobby.ToggleReady(); return; }
                Assert(lobby.LoadGameScene(), "Launch rejected."); return;
            }
            var scope = UnityEngine.Object.FindFirstObjectByType<GameLifetimeScope>();
            if (scope == null) return;
            var game = scope.Container.Resolve<IGameFlowService>();
            var session = scope.Container.Resolve<NetworkSession>();
            var launch = scope.Container.Resolve<GameLaunchCoordinator>();
            if (launch.LaunchState != GameLaunchState.Running) return;
            var players = scope.Container.Resolve<NetworkPlayerRegistry>();
            var controls = scope.Container.Resolve<PlayerControlRegistry>();
            var ui = scope.Container.Resolve<GameUIState>();
            var handStore = scope.Container.Resolve<ClientPlayerHandStore>();
            var network = scope.Container.Resolve<NetworkGameManager>();
            var turns = scope.Container.Resolve<TurnFlowService>();
            var responses = scope.Container.Resolve<CardResponseCoordinator>();
            var cardFlow = scope.Container.Resolve<CardFlowService>();
            var stats = scope.Container.Resolve<PlayerStatisticsService>();
            int hostId = session.PlayerInfos.Single(player => !player.IsBot).PlayerId;
            if (!_seeded)
            {
                Assert(players.Count == _expectedBots + 1 && session.ExpectedClientCount == 1 && session.AreAllClientsLoaded(), "Bot launch waited for fictitious clients.");
                foreach (PlayerInfo bot in session.PlayerInfos.Where(player => player.IsBot))
                {
                    Assert(!controls.CanControl(hostId, bot.PlayerId) && !controls.TryGetControllerClientId(bot.PlayerId, out _), "Human can control bot.");
                    Assert(players.TryGet(bot.PlayerId, out NetworkPlayer actor) && actor.IsBot && !actor.Owner.IsValid, "Bot has a client owner.");
                    Assert(!handStore.TryGetHand(bot.PlayerId, out _), "Bot hand leaked to client store.");
                    actor.ServerAddCard("core:cancel_any_card");
                    actor.ServerAddCard("core:draw_card");
                }
                players.TryGet(hostId, out NetworkPlayer host);
                host.ServerAddCard("core:draw_card");
                _seeded = true;
                _report.events.Add($"Started {_expectedBots + 1}-player game with one connection. Bot ownership/private hand checks passed."); Save();
            }
            if (game.IsGameOver)
            {
                int used = 0, distance = 0;
                foreach (PlayerInfo bot in session.PlayerInfos.Where(player => player.IsBot))
                {
                    used += stats.Get(bot.PlayerId, PlayerStatistic.CardsUsed);
                    distance += stats.Get(bot.PlayerId, PlayerStatistic.ForwardDistance);
                    Assert(!handStore.TryGetHand(bot.PlayerId, out _), "Bot hand leaked after gameplay.");
                }
                _report.botCardsUsed += used; _report.botDistance += distance; _report.completedMatches++;
                _report.events.Add($"Match {_report.completedMatches} ended. Winner={game.WinnerPlayerId}, bot cards={used}, forward distance={distance}."); Save();
                _returning = true; network.RequestReturnToLobby(); return;
            }
            if (ui.PendingDraft.HasValue)
            {
                Assert(ui.PendingDraft.Value.PlayerId == hostId, "Bot draft sent to human.");
                network.RequestDraftSelection(ui.PendingDraft.Value.DraftId, 0); return;
            }
            if (responses.WaitsForCounter)
            {
                network.RequestNoCardResponseFromLocalPlayer(responses.PendingCardPlayId, responses.PendingEntryId); return;
            }
            if (game.CurrentTurnPlayerId.CurrentValue == hostId && turns.Phase == GameTurnPhase.Action && !cardFlow.IsCardUsePending)
            {
                if (!_hostUsedCard && players.TryGet(hostId, out NetworkPlayer host) &&
                    host.ServerTryGetHandCard("core:draw_card", out HandCard card))
                {
                    _hostUsedCard = true;
                    network.RequestUseCardFromLocalPlayer(card.InstanceId, new CardUseSelection(hostId));
                }
                else network.RequestRollDiceFromLocalPlayer();
            }
        }
        catch (Exception exception)
        {
            _report.status = "FAIL"; _report.error = exception.ToString(); Save();
            EditorApplication.update -= Update;
            Application.logMessageReceived -= OnLog;
            UnityEngine.Debug.LogError("Bot smoke failed: " + exception);
        }
    }
}
