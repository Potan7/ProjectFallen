using System;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using Runtime.Game.Card;
using Runtime.Game.GameFlow;
using Runtime.Game.Serialization;
using VContainer;

namespace Runtime.Game.Network
{
    public sealed partial class NetworkGameManager
    {
        private readonly SyncVar<PersistentCardEffectState[]> _syncPersistentEffects = new(Array.Empty<PersistentCardEffectState>());
        private Phase2CardStateService _phase2CardState;
        private MovementRangeEffectService _rangeEffects;
        private Phase5CardStateService _phase5CardState;

        [Inject]
        public void ConstructPersistentEffects(Phase2CardStateService phase2CardState, MovementRangeEffectService rangeEffects, Phase5CardStateService phase5CardState)
        {
            if (_phase2CardState != null)
                _phase2CardState.PersistentEffectsChanged -= OnPersistentEffectsChanged;
            if (_rangeEffects != null)
                _rangeEffects.Changed -= OnPersistentEffectsChanged;
            if (_phase5CardState != null)
                _phase5CardState.Changed -= OnPersistentEffectsChanged;
            _phase2CardState = phase2CardState;
            _rangeEffects = rangeEffects;
            _phase5CardState = phase5CardState;
            _phase2CardState.PersistentEffectsChanged += OnPersistentEffectsChanged;
            _rangeEffects.Changed += OnPersistentEffectsChanged;
            _phase5CardState.Changed += OnPersistentEffectsChanged;
        }

        [Server]
        public void ServerRefreshPersistentEffects()
        {
            var effects = new List<PersistentCardEffectState>();
            _phase2CardState?.CollectPersistentEffects(effects);
            _rangeEffects?.CollectPersistentEffects(effects);
            _phase5CardState?.CollectPersistentEffects(effects);
            foreach (int playerId in _playerRegistry.GetSortedPlayerIds())
                if (_playerRegistry.TryGet(playerId, out NetworkPlayer player))
                    player.CollectPersistentEffects(effects);
            // 전체 공개 스냅샷으로 동기화해 재접속에도 종료된 효과가 남지 않습니다.
            _syncPersistentEffects.Value = effects.ToArray();
        }

        private void OnPersistentEffectsChanged()
        {
            if (IsServerInitialized)
                ServerRefreshPersistentEffects();
        }

        private void OnPersistentEffectsSynced(
            PersistentCardEffectState[] previous,
            PersistentCardEffectState[] next,
            bool asServer)
        {
            if (IsClientInitialized)
                _stateBridge.ApplyPersistentEffects(next);
        }
    }
}
