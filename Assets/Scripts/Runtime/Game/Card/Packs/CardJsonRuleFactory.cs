using System;
using Runtime.Game.Card;
using Runtime.Game.Serialization;

namespace Runtime.Game.Card.Packs
{
    public static class CardJsonRuleFactory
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
                "move" => new MoveCardEffect(json.amount, ParseMovement(json.movementType), json.triggerTileAction),
                "drawcard" => new DrawCardEffect(json.drawCount, json.drawPool, json.useDraft, json.draftCandidateCount),
                "armtrap" => new ArmTrapEffect(),
                "overridediceresult" => new OverrideDiceResultEffect(json.value),
                "teleporttocaster" => new TeleportToCasterEffect(json.triggerTileAction),
                "discardrandomcard" => new DiscardRandomCardEffect(json.count),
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
                "dicerollrange" => new DiceRollRangeCondition(json.minimum, json.maximum),
                "playerlandedonarmedtiletrap" => new PlayerLandedOnArmedTileTrapCondition(),
                "carddiscarded" => new CardDiscardedCondition(),
                _ => throw new ArgumentOutOfRangeException(nameof(json.kind), json.kind, null),
            };
        }

        private static MovementType ParseMovement(string value)
        {
            if (!CardJsonValidator.TryParseEnum(value, out MovementType result))
                throw new ArgumentException("Invalid movementType: " + value);
            return result;
        }
    }
}
