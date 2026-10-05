using System;
using Runtime.Game.Card;
using Runtime.Game.Serialization;
using UnityEditor;

namespace ProjectFallen.Editor.Card.Import
{
    internal static class CardJsonRuleFactory
    {
        public static CardCondition CreateCondition(CardRuleJson json)
        {
            return json.kind.ToLowerInvariant() switch
            {
                "always" => new AlwaysCardCondition(),
                "selectedplayerisother" => new SelectedPlayerIsOtherCondition(),
                "cooperationready" => new CooperationReadyCondition(),
                "atstarttile" => new AtStartTileCondition(),
                _ => throw new ArgumentOutOfRangeException(nameof(json.kind), json.kind, null),
            };
        }

        public static CardTargetSelector CreateTarget(CardRuleJson json)
        {
            return json.kind.ToLowerInvariant() switch
            {
                "self" => new SelfTargetSelector(),
                "selectedplayer" => new SelectedPlayerTargetSelector(),
                "selectedboardtile" => new SelectedBoardTileTargetSelector(),
                "diceprediction" => new DicePredictionTargetSelector(),
                "potatodirection" => new PotatoDirectionTargetSelector(),
                _ => throw new ArgumentOutOfRangeException(nameof(json.kind), json.kind, null),
            };
        }

        public static CardEffect CreateEffect(CardRuleJson json)
        {
            return json.kind.ToLowerInvariant() switch
            {
                "move" => new MoveCardEffect(),
                "drawcard" => new DrawCardEffect(),
                "armtrap" => new ArmTrapEffect(),
                "overridediceresult" => new OverrideDiceResultEffect(),
                "teleporttocaster" => new TeleportToCasterEffect(),
                "discardrandomcard" => new DiscardRandomCardEffect(),
                "reversenextdicemovement" => new ReverseNextDiceMovementEffect(),
                "enableautodraftpick" => new EnableAutoDraftPickEffect(),
                "armcantgo" => new ArmCantGoEffect(),
                "armgamble" => new ArmGambleEffect(),
                "reactivatelastneutralizedtrap" => new ReactivateLastNeutralizedTrapEffect(),
                "preserveandduplicatelandedtrap" => new PreserveAndDuplicateLandedTrapEffect(),
                "discardmatchingallothers" => new DiscardMatchingAllOthersEffect(),
                "resolvecooperation" => new ResolveCooperationEffect(),
                "armpopstar" => new ArmPopstarEffect(),
                "retreatbyemotecount" => new RetreatByEmoteCountEffect(),
                "stealrandomhostcard" => new StealRandomHostCardEffect(),
                "armtoiletghost" => new ArmToiletGhostEffect(),
                "resolveprisonersdilemma" => new ResolvePrisonersDilemmaEffect(),
                "armeventile" => new ArmEvenTileEffect(),
                "stealtargetplayercard" => new StealTargetPlayerCardEffect(),
                "greatdepression" => new GreatDepressionEffect(),
                "armlawless" => new ArmLawlessEffect(),
                "armredbutton" => new ArmRedButtonEffect(),
                "movepotato" => new MovePotatoEffect(),
                _ => throw new ArgumentOutOfRangeException(nameof(json.kind), json.kind, null),
            };
        }

        public static CardResponseCondition CreateResponseCondition(CardRuleJson json)
        {
            return json.kind.ToLowerInvariant() switch
            {
                "anycard" => new AnyCardResponseCondition(),
                "rootcardtargetsresponder" => new RootCardTargetsResponderCondition(),
                "rootistraptrigger" => new RootIsTrapTriggerCondition(),
                _ => throw new ArgumentOutOfRangeException(nameof(json.kind), json.kind, null),
            };
        }

        public static CardResponseEffect CreateResponseEffect(CardRuleJson json)
        {
            return json.kind.ToLowerInvariant() switch
            {
                "cancelcard" => new CancelCardResponseEffect(),
                "redirectcard" => new RedirectCardResponseEffect(),
                _ => throw new ArgumentOutOfRangeException(nameof(json.kind), json.kind, null),
            };
        }

        public static TrapBindingDefinition CreateBinding(CardRuleJson json)
        {
            return json.kind.ToLowerInvariant() switch
            {
                "selectedplayer" => new SelectedPlayerTrapBinding(),
                "global" => new GlobalTrapBinding(json.includeOwner),
                "selectedboardtile" => new SelectedBoardTileTrapBinding(),
                _ => throw new ArgumentOutOfRangeException(nameof(json.kind), json.kind, null),
            };
        }

        public static TrapTriggerCondition CreateTrigger(CardRuleJson json)
        {
            return json.kind.ToLowerInvariant() switch
            {
                "playerlandedonboundtile" => new PlayerLandedOnBoundTileCondition(),
                "dicerollrange" => new DiceRollRangeCondition(),
                "playerlandedonarmedtiletrap" => new PlayerLandedOnArmedTileTrapCondition(),
                "carddiscarded" => new CardDiscardedCondition(),
                _ => throw new ArgumentOutOfRangeException(nameof(json.kind), json.kind, null),
            };
        }

        public static void ConfigureEffect(
            SerializedProperty effectProperty,
            CardRuleJson json)
        {
            if (json.kind.Equals("move", StringComparison.OrdinalIgnoreCase))
            {
                effectProperty.FindPropertyRelative("moveCount").intValue = json.amount;
                CardJsonValidator.TryParseEnum(json.movementType, out MovementType movementType);
                effectProperty.FindPropertyRelative("movementType").enumValueIndex = (int)movementType;
                return;
            }

            if (json.kind.Equals("drawCard", StringComparison.OrdinalIgnoreCase))
            {
                effectProperty.FindPropertyRelative("drawCount").intValue = json.drawCount;
                effectProperty.FindPropertyRelative("drawPoolId").stringValue = json.drawPool;
                effectProperty.FindPropertyRelative("useDraft").boolValue = json.useDraft;
                effectProperty.FindPropertyRelative("draftCandidateCount").intValue =
                    json.draftCandidateCount;

                return;
            }

            if (json.kind.Equals("overrideDiceResult", StringComparison.OrdinalIgnoreCase))
                effectProperty.FindPropertyRelative("value").intValue = json.value;

            if (json.kind.Equals("teleportToCaster", StringComparison.OrdinalIgnoreCase))
            {
                effectProperty.FindPropertyRelative("triggerTileAction").boolValue =
                    json.triggerTileAction;
            }

            if (json.kind.Equals("discardRandomCard", StringComparison.OrdinalIgnoreCase))
                effectProperty.FindPropertyRelative("count").intValue = json.count;
        }

        public static void ConfigureTrigger(
            SerializedProperty triggerProperty,
            CardRuleJson json)
        {
            if (!json.kind.Equals("diceRollRange", StringComparison.OrdinalIgnoreCase))
                return;

            triggerProperty.FindPropertyRelative("minimum").intValue = json.minimum;
            triggerProperty.FindPropertyRelative("maximum").intValue = json.maximum;
        }
    }
}
