void Check(bool condition, string message)
{
    if (!condition) throw new System.Exception(message);
}
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var players = new Runtime.Game.Network.NetworkPlayerRegistry();
var flow = new Runtime.Game.GameFlow.GameFlowService();
var state = new Runtime.Game.Card.Phase5CardStateService(players, null, flow);
var effects = new System.Collections.Generic.List<Runtime.Game.Serialization.PersistentCardEffectState>();
var root = new UnityEngine.GameObject("Wild card state checks");
root.SetActive(false);
try
{
    var player = root.AddComponent<Runtime.Game.Network.NetworkPlayer>();
    var registered = (System.Collections.Generic.Dictionary<int, Runtime.Game.Network.NetworkPlayer>)players.GetType().GetField("_players", flags).GetValue(players);
    registered.Add(0, player);
    registered.Add(1, player);
    flow.StartGame(new System.Collections.Generic.List<int> { 0, 1 });
    state.ArmLawless(0);
    Check(state.IsLawless(0) && !state.IsLawless(1), "Lawless must only affect its caster.");
    state.ArmLawless(0);
    state.CollectPersistentEffects(effects);
    Check(effects.Count == 1 && effects[0].CardNamespaceId == "core:lawless_zone", "Lawless must persist without duplicate markers.");
    state.ArmButton(0);
    state.ProcessArrival(0, 0);
    state.ProcessArrival(1, 1);
    for (int i = 0; i < 4; i++)
    {
        flow.MoveToNextTurn();
        Check(!state.ProcessTurnStarted(null) && !flow.IsGameOver, "Button won before five global turns.");
        effects.Clear(); state.CollectPersistentEffects(effects);
        Check(effects.Find(effect => effect.Kind == Runtime.Game.Serialization.PersistentCardEffectKind.RedButton).RemainingTurns == 4 - i,
            "Public countdown differs from server countdown.");
    }
    state.ProcessArrival(1, 0);
    flow.MoveToNextTurn();
    Check(!state.ProcessTurnStarted(null) && !flow.IsGameOver, "Start arrival on final turn must defuse the button.");
    state.ArmButton(0);
    for (int i = 0; i < 5; i++)
    {
        flow.MoveToNextTurn();
        Check(state.ProcessTurnStarted(null) == (i == 4), "Button expiration is off by one.");
    }
    Check(flow.WinnerPlayerId == 0 && flow.CurrentTurnPlayerId.CurrentValue == -1, "Button must end the real game flow.");
    state.Clear(); effects.Clear(); state.CollectPersistentEffects(effects);
    Check(effects.Count == 0 && !state.IsLawless(0), "Scenario reset must remove every wild effect.");
    flow.StartGame(new System.Collections.Generic.List<int> { 0, 1 });
    state.ArmButton(0);
    players.Unregister(0);
    Check(!state.ProcessTurnStarted(null) && !flow.IsGameOver, "Disconnected caster must not win.");
    effects.Clear(); state.CollectPersistentEffects(effects);
    Check(effects.Count == 0, "Disconnected caster's button remains active.");
    registered.Add(0, player);
    state.ArmLawless(0);
    // 실제 서버의 행동 제한 경로로 연속 사용과 타인에게의 제한 유지 여부를 검사합니다.
    var arguments = new object[typeof(Runtime.Game.Card.CardFlowService).GetConstructors()[0].GetParameters().Length];
    arguments[0] = flow;
    arguments[arguments.Length - 1] = state;
    var cardFlow = (Runtime.Game.Card.CardFlowService)System.Activator.CreateInstance(typeof(Runtime.Game.Card.CardFlowService), arguments);
    typeof(Runtime.Game.Card.CardFlowService).GetField("_actionCardUsedThisTurn", flags).SetValue(cardFlow, true);
    var canUse = typeof(Runtime.Game.Card.CardFlowService).GetMethod("ServerCanUseActionCard", flags);
    var normal = new Runtime.Game.Card.CardData { cardType = Runtime.Game.Card.CardType.Normal };
    Check((bool)canUse.Invoke(cardFlow, new object[] { normal }), "Lawless caster must be able to reuse action cards.");
    flow.MoveToNextTurn();
    Check(!(bool)canUse.Invoke(cardFlow, new object[] { normal }), "Lawless must not remove another player's action limit.");
    Check((bool)canUse.Invoke(cardFlow, new object[] { new Runtime.Game.Card.CardData { cardType = Runtime.Game.Card.CardType.Wild } }),
        "Wild cards must remain usable after an action card.");
    var services = new Runtime.Game.Card.CardRuleServices(null, null, null, players, null, flow, null, null, null, null, null, null, state);
    var context = new Runtime.Game.Card.CardRuleContext(new Runtime.Game.Card.CardRuleRequest(0, new Runtime.Game.Card.CardUseSelection(0), null), services, null);
    var startCondition = new Runtime.Game.Card.AtStartTileCondition();
    player.CurrentPosition.Value = 1;
    Check(!startCondition.IsSatisfied(context), "Button must reject a caster away from start.");
    player.CurrentPosition.Value = 0;
    Check(startCondition.IsSatisfied(context), "Button must accept a caster on start.");
    var selector = new Runtime.Game.Card.PotatoDirectionTargetSelector();
    Check(selector.SelectionMode == Runtime.Game.Card.CardTargetSelector.CardTargetSelectionMode.SelectDirection,
        "Potato must use a two-direction choice.");
    var coordinator = new Runtime.Game.Card.CardResponseCoordinator(null, players, null, null, null, null);
    var potato = new Runtime.Game.Card.CardData { targetSelector = selector };
    foreach (int direction in new[] { -1, 1 })
        Check(coordinator.IsSelectionValid(0, new Runtime.Game.Card.CardUseSelection(0, direction), potato), "Valid potato direction rejected.");
    foreach (int direction in new[] { -2, 0, 2, 6 })
        Check(!coordinator.IsSelectionValid(0, new Runtime.Game.Card.CardUseSelection(0, direction), potato), "Forged potato distance accepted.");
    Check(!coordinator.IsSelectionValid(0, new Runtime.Game.Card.CardUseSelection(1, 1), potato), "Potato cannot move another player.");
}
finally { UnityEngine.Object.DestroyImmediate(root); }
return "PASS: Lawless action limits, button start condition/countdown/defusal/victory, forged potato inputs, disconnect and reset.";
