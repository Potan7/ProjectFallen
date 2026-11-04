using System.Collections.Generic;
using R3;
using ObservableCollections;
using Runtime.Game.Card;
using Runtime.Game.GameFlow;
using Runtime.Game.Serialization;
using UnityEngine;

namespace Runtime.Game.UI.GamePlay
{
    public readonly struct BoardSlotAnnouncement
    {
        public readonly int PresentationId;
        public readonly int PlayerId;
        public readonly int TileIndex;
        public readonly string Description;
        public readonly string PlayerLabel;

        public BoardSlotAnnouncement(int presentationId, int playerId, int tileIndex, string description, string playerLabel = null)
        {
            PresentationId = presentationId;
            PlayerId = playerId;
            TileIndex = tileIndex;
            Description = description;
            PlayerLabel = playerLabel;
        }
    }

    public readonly struct TrapCardDisplayData
    {
        public readonly int InstanceId;
        public readonly int OwnerPlayerId;
        public readonly string CardNamespaceId;
        public readonly bool IsPersistentEffect;
        public readonly string StatusText;

        public TrapCardDisplayData(
            int instanceId,
            int ownerPlayerId,
            string cardNamespaceId,
            bool isPersistentEffect = false,
            string statusText = null)
        {
            InstanceId = instanceId;
            OwnerPlayerId = ownerPlayerId;
            CardNamespaceId = cardNamespaceId;
            IsPersistentEffect = isPersistentEffect;
            StatusText = statusText;
        }
    }

    public readonly struct DraftOffer
    {
        public readonly int DraftId;
        public readonly int PlayerId;
        public readonly string[] CandidateNamespaceIds;

        public DraftOffer(int draftId, int playerId, string[] candidateNamespaceIds)
        {
            DraftId = draftId;
            PlayerId = playerId;
            CandidateNamespaceIds = candidateNamespaceIds;
        }
    }

    public readonly struct CardUseAnnouncement
    {
        public readonly int CardPlayId;
        public readonly int EntryId;
        public readonly int PlayerId;
        public readonly string NamespaceId;
        public readonly bool IsConcealed;
        public readonly bool WaitsForCounter;
        public readonly CardUseSelection Selection;
        public readonly bool CanLocalRespond;
        public readonly int RootEntryId;
        public readonly int RootPlayerId;
        public readonly string RootNamespaceId;
        public readonly bool RootIsConcealed;
        public readonly CardUseSelection RootSelection;
        public readonly bool RootIsTrapTrigger;
        public readonly float ResponseTimeoutSeconds;

        public CardUseAnnouncement(
            int cardPlayId,
            int entryId,
            int playerId,
            string namespaceId,
            bool isConcealed,
            bool waitsForCounter,
            CardUseSelection selection,
            bool canLocalRespond,
            int rootEntryId,
            int rootPlayerId,
            string rootNamespaceId,
            bool rootIsConcealed,
            CardUseSelection rootSelection,
            bool rootIsTrapTrigger,
            float responseTimeoutSeconds)
        {
            CardPlayId = cardPlayId;
            EntryId = entryId;
            PlayerId = playerId;
            NamespaceId = namespaceId;
            IsConcealed = isConcealed;
            WaitsForCounter = waitsForCounter;
            Selection = selection;
            CanLocalRespond = canLocalRespond;
            RootEntryId = rootEntryId;
            RootPlayerId = rootPlayerId;
            RootNamespaceId = rootNamespaceId;
            RootIsConcealed = rootIsConcealed;
            RootSelection = rootSelection;
            RootIsTrapTrigger = rootIsTrapTrigger;
            ResponseTimeoutSeconds = responseTimeoutSeconds;
        }
    }

    // UI가 관찰할 데이터
    public class GameUIState
    {
        // 현재 턴인 플레이어
        public readonly ReactiveProperty<int> CurrentTurnPlayerId = new(-1);
        public readonly ReactiveProperty<GameTurnPhase> TurnPhase = new(GameTurnPhase.CardSelection);
        
        public readonly ReactiveProperty<Transform> CameraTargetTransform = new(null);
        
        // 마지막 주사위 롤 결과 
        public readonly ReactiveProperty<int> LastDiceResult = new(-1);

        public readonly ReactiveProperty<int> WinnerPlayerId = new(-1);
        public readonly ReactiveProperty<bool> ActionCardLimitReached = new(false);

        public readonly ObservableDictionary<int, int> PlayerPositions = new();
        public readonly Dictionary<int, List<TrapCardDisplayData>> ProfileTraps = new();
        public readonly List<PersistentCardEffectState> PersistentEffects = new();
        public readonly Dictionary<int, PlayerStatisticsData> PlayerStatistics = new();

        // 현재 대응 창을 카드 클릭 처리에서도 동일하게 참조합니다.
        public CardUseAnnouncement? PendingCardUse { get; set; }
        public DraftOffer? PendingDraft { get; set; }

        // 네트워크 매니저로부터 클라이언트 RPC를 받아 연출 뷰들에게 전달하는 반응형 서브젝트
        public readonly Subject<Game.Serialization.PlayerMovementData> OnPlayMovementPresentation = new();
        public readonly Subject<CardUseAnnouncement> OnCardUseAnnounced = new();
        public readonly Subject<BoardSlotAnnouncement> OnBoardSlotTriggered = new();
        public readonly Subject<int> OnCardUseResolved = new();
        public readonly Subject<(int CardPlayId, string Result)> OnCardChainResolved = new();
        public readonly Subject<string> OnGameLogAdded = new();
        public readonly Subject<DraftOffer> OnDraftStarted = new();
        public readonly Subject<int> OnDraftCompleted = new();
        public readonly Subject<int> OnEmoteShown = new();
        public readonly Subject<int> OnToiletGhostTriggered = new();
        public readonly Subject<int> OnProfileTrapsChanged = new();
        public readonly Subject<Unit> OnPersistentEffectsChanged = new();
        
    }
}
