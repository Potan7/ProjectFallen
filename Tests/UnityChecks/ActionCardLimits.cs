using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Runtime.Game.Card;
using Runtime.Game.Card.Packs;
using Runtime.Game.GameFlow;
using Runtime.Game.Network;
using Runtime.Game.UI.GamePlay;

// Unity CLI: command script run Tests/UnityChecks/ActionCardLimits.cs
public static class ActionCardLimits
{
    public static string Run()
    {
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var players = new NetworkPlayerRegistry();
        var game = new GameFlowService();
        game.StartGame(new List<int> { 0, 1 });
        var special = new Phase5CardStateService(players, null, game);
        var args = new object[typeof(CardFlowService).GetConstructors().Single().GetParameters().Length];
        args[0] = game;
        args[args.Length - 1] = special;
        var flow = (CardFlowService)Activator.CreateInstance(typeof(CardFlowService), args);
        var used = typeof(CardFlowService).GetField("_actionCardsUsedThisTurn", flags);
        var canUse = typeof(CardFlowService).GetMethod("ServerCanUseActionCard", flags);
        var normal = new CardData { cardType = CardType.Normal };
        var broadcast = new Broadcaster();
        bool Allowed(CardData card) => (bool)canUse.Invoke(flow, new object[] { card });
        Check(flow.ActionCardLimitThisTurn == 1 && Allowed(normal), "Default must allow one action card.");
        used.SetValue(flow, 1);
        Check(flow.IsActionCardLimitReached && !Allowed(normal), "Default limit was not enforced.");
        flow.ServerChangeActionCardLimit(2, broadcast);
        Check(flow.ActionCardsUsedThisTurn == 1 && flow.ActionCardLimitThisTurn == 3 && Allowed(normal) && !broadcast.Reached,
            "Raising the cap must preserve usage, unlock actions and publish the new restriction state.");
        foreach (int count in new[] { 1, 2, 3, 4 })
        {
            used.SetValue(flow, count);
            Check(Allowed(normal) == (count < 3), "Server did not enforce the numeric cap at usage " + count);
        }
        used.SetValue(flow, 1);
        flow.ServerChangeActionCardLimit(-2, broadcast);
        Check(!Allowed(normal) && broadcast.Reached, "Reducing the cap below usage must restrict further actions.");
        flow.ServerChangeActionCardLimit(int.MinValue, broadcast);
        Check(flow.ActionCardLimitThisTurn == 0 && !Allowed(normal), "Cap must clamp to zero.");
        foreach (var card in new[] {
            new CardData { cardType = CardType.Normal, actionCardLimitBehavior = ActionCardLimitBehavior.Ignore },
            new CardData { cardType = CardType.Normal, actionCardLimitBehavior = ActionCardLimitBehavior.DisableForTurn },
            new CardData { cardType = CardType.Wild }, new CardData { cardType = CardType.Trap } })
            Check(Allowed(card), "Non-consuming cards must remain usable when capped.");
        flow.ServerChangeActionCardLimit(int.MaxValue, broadcast);
        flow.ServerChangeActionCardLimit(int.MaxValue, broadcast);
        Check(flow.ActionCardLimitThisTurn == int.MaxValue && flow.ActionCardsUsedThisTurn == 1,
            "Large modifiers overflowed the cap or reset usage.");
        flow.ServerResetActionCardLimit();
        Check(flow.ActionCardLimitThisTurn == 1 && flow.ActionCardsUsedThisTurn == 0 && Allowed(normal), "Next-turn reset failed.");
        used.SetValue(flow, 1);
        special.ArmLawless(0);
        Check(!flow.IsActionCardLimitReached && Allowed(normal), "Lawless must still override counted limits.");
        game.MoveToNextTurn();
        Check(flow.IsActionCardLimitReached && !Allowed(normal), "Lawless leaked to another player's turn.");
        typeof(CardFlowService).GetField("_actionCardLimitDisabledThisTurn", flags).SetValue(flow, true);
        Check(!flow.IsActionCardLimitReached && Allowed(normal), "DisableForTurn must still bypass the cap.");
        flow.ServerResetActionCardLimit();
        Check(Allowed(normal), "Reset failed to clear the unlimited flag and usage.");

        var json = JsonConvert.DeserializeObject<CardJson>(@"{
            'name':'Extra action', 'description':'Increase this turn cap by two',
            'logDescription':'Increase this turn cap by two',
            'type':'Normal','pools':['effect_draw'], 'actionCardLimitBehavior':'Ignore',
            'actionCardLimitChange':2, 'target':{'kind':'self'}, 'effects':[]
        }");
        var loaded = new LoadedCardJson("Temp/action-limits/cards/normal/boost.json", "normal", "limits:boost", json);
        var pack = new LoadedCardPackJson("Temp/action-limits", "limits", new CardPackJson { displayName = "Limits" });
        pack.Cards.Add(loaded);
        var report = new CardJsonImportReport();
        CardJsonValidator.Validate(new[] { pack }, report);
        Check(report.Succeeded, report.ToString());
        var data = CardPackLoader.CreateCardData(loaded);
        Check(data.actionCardLimitChange == 2 && data.actionCardLimitBehavior == ActionCardLimitBehavior.Ignore,
            "JSON limit metadata was not loaded.");
        var resolver = new CardEffectResolver(null);
        Check(resolver.CanPlayCard(1, new CardUseSelection(1), data), "Limit-only cards must pass server rule validation.");
        flow.ServerChangeActionCardLimit(data.actionCardLimitChange, broadcast);
        Check(flow.ActionCardLimitThisTurn == 3 && !broadcast.Reached, "Loaded card modifier failed to raise the cap.");
        json.actionCardLimitChange = -1;
        Check(CardPackLoader.CreateCardData(loaded).actionCardLimitChange == -1, "Negative modifiers were lost.");
        json.type = "Counter";
        json.responseConditions.Add(new CardRuleJson { kind = "anyCard" });
        json.responseEffects.Add(new CardRuleJson { kind = "cancelCard" });
        report = new CardJsonImportReport();
        CardJsonValidator.Validate(new[] { pack }, report);
        Check(report.Errors.Any(error => error.Contains("actionCardLimitChange")), "Unsupported counter metadata was accepted.");
        using var builtIn = CardPackLoader.Load(new[] { CardPackLoader.BuiltInFolder });
        Check(builtIn.Cards.Count > 0, "Existing card packs failed validation.");
        return "PASS: numeric caps, increases/decreases, zero/overflow, usage preservation, turn reset, exemption/unlimited compatibility, restriction broadcasts and JSON-only modifiers.";
    }

    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }

    private sealed class Broadcaster : INetworkGameStateBroadcaster
    {
        public bool Reached;
        public void BroadcastActionCardLimitReached(bool reached) => Reached = reached;
        public void SetLastDiceResult(int value) => throw new NotSupportedException();
        public void BroadcastDiceRoll(int player, int raw, int resolved) => throw new NotSupportedException();
        public UniTask PlayDicePresentationAsync(int result, int count) => throw new NotSupportedException();
        public UniTask PlayDicePresentationAsync(int[] results, int count) => throw new NotSupportedException();
        public UniTask AdjustDicePresentationAsync(int result, int count) => throw new NotSupportedException();
        public void BroadcastCardUseStarted(int play, int entry, int player, ulong card, bool concealed, bool waits,
            CardUseSelection selection, int rootEntry, int rootPlayer, ulong rootCard, bool rootConcealed,
            CardUseSelection rootSelection, bool rootTrap, float timeout) => throw new NotSupportedException();
        public void BroadcastCardUseResolved(int play) => throw new NotSupportedException();
        public void BroadcastCardChainResolved(int play, string summary, string result) => throw new NotSupportedException();
        public void BroadcastGameLog(string message) => throw new NotSupportedException();
        public void BroadcastBoardSlotTriggered(int presentation, int player, int tile, string description) => throw new NotSupportedException();
        public void BroadcastTrapPlacement(ArmedTrapInstance trap) => throw new NotSupportedException();
        public void BroadcastTrapRemoval(ArmedTrapInstance trap) => throw new NotSupportedException();
        public void BroadcastVictory(int player) => throw new NotSupportedException();
    }
}
