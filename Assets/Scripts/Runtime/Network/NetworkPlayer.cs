using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace Runtime.Network
{
    public class NetworkPlayer : NetworkBehaviour
    {
        public int PlayerId { get; private set; } = -1;

        public readonly SyncVar<int> currentPosition = new(0);
        public readonly SyncVar<int> handCount = new(0);

        private readonly List<int> _hand = new();

        public override void OnStartServer()
        {
            base.OnStartServer();

            TryRegisterToGameManager();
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
            currentPosition.Value = startPosition;
            handCount.Value = _hand.Count;
        }

        [Server]
        public void ServerSetPosition(int position)
        {
            currentPosition.Value = position;
        }

        [Server]
        public void ServerUpdateHand(IReadOnlyList<int> newHand)
        {
            _hand.Clear();

            foreach (var card in newHand)
                _hand.Add(card);

            handCount.Value = _hand.Count;
            
            TargetUpdateHand(Owner, _hand);
        }

        [Server]
        public bool ServerHasCard(int cardId)
        {
            return _hand.Contains(cardId);
        }

        [Server]
        public bool ServerRemoveCard(int cardId)
        {
            bool removed = _hand.Remove(cardId);
            if (!removed)
                return false;

            handCount.Value = _hand.Count;
            TargetUpdateHand(Owner, _hand);
            return true;
        }

        [TargetRpc]
        private void TargetUpdateHand(NetworkConnection conn, List<int> cardIds)
        {
            Debug.Log($"My hand updated. Count: {cardIds.Count}");
            // TODO: UI 업데이트
        }
    }
}