using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using Runtime.Game.Card;
using Runtime.Game.Serialization;
using UnityEngine;

namespace Runtime.Game.Network
{
    public class NetworkPlayer : NetworkBehaviour
    {
        private readonly SyncVar<int> _playerId = new(-1);
        public readonly SyncVar<int> CurrentPosition = new(0);
        public readonly SyncVar<int> HandCount = new(0);
        private readonly SyncVar<NetworkGameManager> _gameManager = new();

        private readonly List<HandCard> _hand = new();
        private int _nextHandCardInstanceId = 1;
        private bool _reverseNextDiceMovement;
        private bool _autoDraftPick;
        private NetworkGameStateBridge _stateBridge;

        public int PlayerId => _playerId.Value;
        public bool IsBot => _isBot.Value;
        private readonly SyncVar<bool> _isBot = new(false);
        // 봇 응답은 실제 Connection ID와 겹치지 않는 서버 내부 키를 사용합니다.
        public int ResponseParticipantId => IsBot ? -PlayerId : Owner.ClientId;
        internal IReadOnlyList<HandCard> ServerHand => _hand;

        private void Awake()
        {
            _playerId.OnChange += OnPlayerIdChanged;
            CurrentPosition.OnChange += OnCurrentPositionChanged;
            _gameManager.OnChange += OnGameManagerChanged;
        }

        private void OnDestroy()
        {
            _playerId.OnChange -= OnPlayerIdChanged;
            CurrentPosition.OnChange -= OnCurrentPositionChanged;
            _gameManager.OnChange -= OnGameManagerChanged;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();

            BindGameManager(_gameManager.Value);
            TryApplyClientPosition();
        }

        [Server]
        public void ServerBindGameManager(NetworkGameManager gameManager)
        {
            if (gameManager == null)
            {
                UnityEngine.Debug.LogError("[NetworkPlayer] Cannot bind a null NetworkGameManager.");
                return;
            }

            _gameManager.Value = gameManager;
            BindGameManager(gameManager);
        }

        public override void OnStopServer()
        {
            NetworkGameManager gameManager = _gameManager.Value;
            if (gameManager != null)
                gameManager.ServerUnregisterPlayer(this);

            base.OnStopServer();
        }

        public override void OnStopClient()
        {
            _stateBridge = null;
            base.OnStopClient();
        }

        [Server]
        public void ServerInitialize(int playerId, int startPosition, bool isBot = false)
        {
            _hand.Clear();
            _nextHandCardInstanceId = 1;
            _isBot.Value = isBot;
            _playerId.Value = playerId;
            CurrentPosition.Value = startPosition;
            _reverseNextDiceMovement = false;
            _autoDraftPick = false;
            HandCount.Value = _hand.Count;
        }

        [Server]
        public void ServerSetPosition(int position)
        {
            CurrentPosition.Value = position;
        }

        public void SetStateBridge(NetworkGameStateBridge stateBridge)
        {
            _stateBridge = stateBridge;
            TryApplyClientPosition();
        }

        [Server]
        public void ServerAddCard(string namespaceId, int sourcePlayerId = -1)
        {
            if (string.IsNullOrWhiteSpace(namespaceId))
                return;
            // 추첨 외에 카드 효과가 직접 생성하는 카드에도 제외 규칙을 적용합니다.
            if (_gameManager.Value != null && !_gameManager.Value.IsCardEnabled(namespaceId)) return;

            var handCard = new HandCard(_nextHandCardInstanceId++, namespaceId);
            _hand.Add(handCard);
            HandCount.Value = _hand.Count;
            ServerSyncHand(sourcePlayerId);
            _gameManager.Value?.BroadcastCardAcquired(PlayerId);
        }

        [Server]
        public bool ServerTransferCardTo(NetworkPlayer recipient, bool random = false)
        {
            if (recipient == null || recipient == this || _hand.Count == 0)
                return false;

            int index = random ? Random.Range(0, _hand.Count) : 0;
            string namespaceId = _hand[index].NamespaceId;
            _hand.RemoveAt(index);
            // 이동 상대와 손패를 같은 RPC에 담아 연출과 상태의 수신 순서를 보장합니다.
            ServerSyncHand(recipient.PlayerId);
            recipient.ServerAddCard(namespaceId, PlayerId);
            return true;
        }

        [Server]
        public bool ServerHasCard(string namespaceId)
        {
            for (int i = 0; i < _hand.Count; i++)
            {
                if (string.Equals(
                        _hand[i].NamespaceId,
                        namespaceId,
                        System.StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        [Server]
        public int ServerDiscardRandomCards(int count)
        {
            int discardCount = Mathf.Min(Mathf.Max(0, count), _hand.Count);
            for (int i = 0; i < discardCount; i++)
                _hand.RemoveAt(Random.Range(0, _hand.Count));

            if (discardCount > 0)
            {
                HandCount.Value = _hand.Count;
                ServerSyncHand();
            }

            return discardCount;
        }

        [Server]
        public int ServerRemoveCards(string namespaceId, int count)
        {
            int removed = 0;
            for (int i = _hand.Count - 1; i >= 0 && removed < count; i--)
            {
                if (!string.Equals(
                        _hand[i].NamespaceId,
                        namespaceId,
                        System.StringComparison.Ordinal))
                {
                    continue;
                }

                _hand.RemoveAt(i);
                removed++;
            }

            if (removed > 0)
                ServerSyncHand();
            return removed;
        }

        [Server]
        public void ServerTakeAllCards(List<string> destination)
        {
            for (int i = 0; i < _hand.Count; i++)
                destination.Add(_hand[i].NamespaceId);

            if (_hand.Count == 0)
                return;
            _hand.Clear();
            ServerSyncHand();
        }

        [Server]
        public bool ServerTakeRandomCard(out string namespaceId)
        {
            if (_hand.Count == 0)
            {
                namespaceId = null;
                return false;
            }

            int index = Random.Range(0, _hand.Count);
            namespaceId = _hand[index].NamespaceId;
            _hand.RemoveAt(index);
            ServerSyncHand();
            return true;
        }

        [Server]
        public void ServerSetReverseNextDiceMovement()
        {
            _reverseNextDiceMovement = true;
            _gameManager.Value?.ServerRefreshPersistentEffects();
        }

        [Server]
        public bool ServerConsumeReverseNextDiceMovement()
        {
            if (!_reverseNextDiceMovement)
                return false;

            _reverseNextDiceMovement = false;
            _gameManager.Value?.ServerRefreshPersistentEffects();
            return true;
        }

        [Server]
        public void ServerSetAutoDraftPick()
        {
            _autoDraftPick = true;
            _gameManager.Value?.ServerRefreshPersistentEffects();
        }

        [Server]
        public bool ServerHasAutoDraftPick()
        {
            return _autoDraftPick;
        }

        [Server]
        public bool ServerConsumeAutoDraftPick()
        {
            if (!_autoDraftPick)
                return false;

            _autoDraftPick = false;
            _gameManager.Value?.ServerRefreshPersistentEffects();
            return true;
        }

        [Server]
        public void CollectPersistentEffects(List<Serialization.PersistentCardEffectState> effects)
        {
            if (_reverseNextDiceMovement)
                effects.Add(new Serialization.PersistentCardEffectState
                {
                    Kind = Serialization.PersistentCardEffectKind.ReverseDice,
                    PlayerId = PlayerId,
                });
            if (_autoDraftPick)
                effects.Add(new Serialization.PersistentCardEffectState
                {
                    Kind = Serialization.PersistentCardEffectKind.AutoDraft,
                    PlayerId = PlayerId,
                });
        }

        [Server]
        public bool ServerTryGetHandCard(
            string namespaceId,
            out HandCard handCard)
        {
            for (int i = 0; i < _hand.Count; i++)
            {
                if (!string.Equals(
                        _hand[i].NamespaceId,
                        namespaceId,
                        System.StringComparison.Ordinal))
                {
                    continue;
                }

                handCard = _hand[i];
                return true;
            }

            handCard = default;
            return false;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [Server]
        public void ServerDebugClearHand()
        {
            _hand.Clear();
            _reverseNextDiceMovement = false;
            _autoDraftPick = false;
            _gameManager.Value?.ServerRefreshPersistentEffects();
            HandCount.Value = 0;
            ServerSyncHand();
        }
#endif

        [Server]
        public bool ServerTryGetHandCard(int instanceId, out HandCard handCard)
        {
            foreach (var card in _hand)
            {
                if (card.InstanceId != instanceId) continue;
                handCard = card;
                return true;
            }  
            
            handCard = default;
            return false;
        }

        [Server]
        public bool ServerTryRemoveCardByInstanceId(
            int instanceId,
            out string namespaceId)
        {
            for (int i = 0; i < _hand.Count; i++)
            {
                HandCard handCard = _hand[i];
                if (handCard.InstanceId != instanceId)
                    continue;

                namespaceId = handCard.NamespaceId;
                _hand.RemoveAt(i);
                HandCount.Value = _hand.Count;
                ServerSyncHand();
                return true;
            }

            namespaceId = null;
            return false;
        }

        [TargetRpc]
        private void TargetUpdateHand(
            NetworkConnection conn,
            int playerId,
            NetworkHandCard[] handCards,
            int transferPlayerId = -1)
        {
            UnityEngine.Debug.Log($"My hand updated. Count: {handCards.Length}");

            // TargetRpc 수신 Connection이 여러 플레이어를 소유할 수 있으므로 PlayerId를 함께 전달한다.
            _stateBridge?.ApplyNetworkPlayerHand(playerId, handCards, transferPlayerId);
        }

        [TargetRpc]
        public void TargetShowDraft(
            NetworkConnection connection,
            int draftId,
            ulong[] candidateCardIds)
        {
            _stateBridge?.ApplyDraftStarted(PlayerId, draftId, candidateCardIds);
        }

        [TargetRpc]
        public void TargetCompleteDraft(
            NetworkConnection connection,
            int draftId)
        {
            _stateBridge?.ApplyDraftCompleted(draftId);
        }

        private NetworkHandCard[] CreateNetworkHandPayload()
        {
            var payload = new NetworkHandCard[_hand.Count];
            for (int i = 0; i < _hand.Count; i++)
                payload[i] = new NetworkHandCard(_hand[i]);

            return payload;
        }

        [Server]
        public void ServerSyncHand(int transferPlayerId = -1)
        {
            HandCount.Value = _hand.Count;
            if (!IsBot && Owner.IsValid)
                TargetUpdateHand(Owner, PlayerId, CreateNetworkHandPayload(), transferPlayerId);
        }

        private void OnGameManagerChanged(
            NetworkGameManager previous,
            NetworkGameManager next,
            bool asServer)
        {
            BindGameManager(next);
        }

        private void OnPlayerIdChanged(int previous, int next, bool asServer)
        {
            if (asServer && !IsClientInitialized)
                return;

            TryApplyClientPosition();
        }

        private void OnCurrentPositionChanged(int previous, int next, bool asServer)
        {
            if (previous == next ||
                (asServer && !IsClientInitialized))
                return;

            // 호스트는 로컬 복제 콜백이 생략될 수 있어 서버 콜백에서도 클라이언트 UI를 갱신합니다.
            TryApplyClientPosition();
        }

        private void BindGameManager(NetworkGameManager gameManager)
        {
            if (gameManager == null)
            {
                _stateBridge = null;
                return;
            }

            SetStateBridge(gameManager.StateBridge);
        }

        private void TryApplyClientPosition()
        {
            if (!IsClientInitialized || _stateBridge == null || PlayerId < 0)
                return;

            // SyncVar와 GameManager의 수신 순서가 달라도 준비된 현재 스냅샷을 UI에 반영합니다.
            _stateBridge.ApplyPlayerPosition(PlayerId, CurrentPosition.Value);
        }
    }
}
