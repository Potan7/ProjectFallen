using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using Runtime.Card;
using UnityEngine;

namespace Runtime.Network
{
    public class NetworkPlayer : NetworkBehaviour
    {
        public int PlayerId { get; private set; } = -1;

        public readonly SyncVar<int> CurrentPosition = new(0);
        public readonly SyncVar<int> HandCount = new(0);

        private readonly List<HandCard> _hand = new();
        private int _nextHandCardInstanceId = 1;
        private NetworkGameStateBridge _stateBridge;

        public override void OnStartServer()
        {
            base.OnStartServer();

            TryRegisterToGameManager();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();

            TryConnectStateBridge();
        }

        [Server]
        private void TryRegisterToGameManager()
        {
            var manager = FindFirstObjectByType<NetworkGameManager>();
            if (manager == null)
            {
                Debug.Log("[NetworkPlayer] NetworkGameManager not found yet. It will register this player when the scene is ready.");
                return;
            }

            manager.ServerRegisterPlayer(this);
        }

        public override void OnStopServer()
        {
            var manager = FindFirstObjectByType<NetworkGameManager>();
            if (manager != null)
                manager.ServerUnregisterPlayer(this);

            base.OnStopServer();
        }

        [Server]
        public void ServerInitialize(int playerId, int startPosition)
        {
            PlayerId = playerId;
            CurrentPosition.Value = startPosition;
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
        }

        [Server]
        public void ServerAddCard(int cardId)
        {
            var handCard = new HandCard(_nextHandCardInstanceId++, cardId);
            _hand.Add(handCard);
            HandCount.Value = _hand.Count;
            TargetUpdateHand(Owner, _hand);
        }

        [Server]
        public bool ServerHasCard(int cardId)
        {
            for (int i = 0; i < _hand.Count; i++)
            {
                if (_hand[i].CardId == cardId)
                    return true;
            }

            return false;
        }

        [Server]
        public bool ServerRemoveCard(int cardId)
        {
            for (int i = 0; i < _hand.Count; i++)
            {
                if (_hand[i].CardId != cardId)
                    continue;

                _hand.RemoveAt(i);
                HandCount.Value = _hand.Count;
                TargetUpdateHand(Owner, _hand);
                return true;
            }

            return false;
        }

        [Server]
        public bool ServerTryRemoveCardByInstanceId(int instanceId, out int cardId)
        {
            for (int i = 0; i < _hand.Count; i++)
            {
                HandCard handCard = _hand[i];
                if (handCard.InstanceId != instanceId)
                    continue;

                cardId = handCard.CardId;
                _hand.RemoveAt(i);
                HandCount.Value = _hand.Count;
                TargetUpdateHand(Owner, _hand);
                return true;
            }

            cardId = -1;
            return false;
        }

        [TargetRpc]
        private void TargetUpdateHand(NetworkConnection conn, List<HandCard> handCards)
        {
            Debug.Log($"My hand updated. Count: {handCards.Count}");

            _hand.Clear();
            _hand.AddRange(handCards);

            if (!IsOwner)
                return;

            if (_stateBridge == null)
                TryConnectStateBridge();

            _stateBridge?.ApplyLocalHand(handCards);
        }

        private void TryConnectStateBridge()
        {
            var manager = FindFirstObjectByType<NetworkGameManager>();
            if (manager == null)
                return;

            SetStateBridge(manager.StateBridge);
        }
    }
}
