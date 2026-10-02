using System;
using ObservableCollections;
using R3;
using Runtime.Game.Board;
using Runtime.Game.Card;
using Runtime.Game.Network;
using Runtime.Game.Presentation;
using Runtime.Game.Presentation.PlayerPiece;
using Runtime.Game.UI.GamePlay;
using Runtime.Shared;
using UnityEngine;
using VContainer.Unity;

namespace Runtime.Game.UI.Player
{
    public sealed class PlayerProfilePresenter : IStartable, IDisposable
    {
        private readonly PlayerProfileContainerView _containerView;
        private readonly NetworkSession _networkSession;
        private readonly GameUIState _gameUIState;
        private readonly BoardGeneratorView _boardGeneratorView;
        private readonly Action<PlayerPieceView> _playerPieceClickAction;
        private readonly Action<int> _profileClickAction;
        private readonly LocalPlayerContext _localPlayerContext;
        private readonly NetworkGameManager _networkGameManager;
        private readonly GameUIView _gameUIView;
        private readonly ICardDatabase _cardDatabase;
        private readonly System.Collections.Generic.List<TrapCardDisplayData> _profileCards = new();

        private DisposableBag _disposableBag = new();
        private PlayerInfo[] _orderedPlayers = Array.Empty<PlayerInfo>();

        public PlayerProfilePresenter(
            PlayerProfileContainerView containerView,
            NetworkSession networkSession,
            GameUIState gameUIState,
            BoardGeneratorView boardGeneratorView,
            BoardInteractionController interactionController,
            LocalPlayerContext localPlayerContext,
            NetworkGameManager networkGameManager,
            GameUIView gameUIView,
            ICardDatabase cardDatabase)
        {
            _containerView = containerView;
            _networkSession = networkSession;
            _gameUIState = gameUIState;
            _boardGeneratorView = boardGeneratorView;
            _playerPieceClickAction = interactionController.PlayerPieceClickAction;

            // 모든 프로필이 같은 콜백을 공유해 플레이어별 델리게이트 생성을 피합니다.
            _profileClickAction = HandleProfileClicked;
            _localPlayerContext = localPlayerContext;
            _networkGameManager = networkGameManager;
            _gameUIView = gameUIView;
            _cardDatabase = cardDatabase;
        }

        public void Start()
        {
            PlayerInfo[] playerInfos = _networkSession.PlayerInfos;
            if (playerInfos == null || playerInfos.Length == 0)
            {
                Debug.LogError("[PlayerProfilePresenter] 확정된 플레이어 로스터가 없습니다.");
                return;
            }

            _orderedPlayers = (PlayerInfo[])playerInfos.Clone();
            Array.Sort(
                _orderedPlayers,
                static (left, right) => left.PlayOrder.CompareTo(right.PlayOrder));

            for (int i = 0; i < _orderedPlayers.Length; i++)
            {
                PlayerInfo player = _orderedPlayers[i];
                if (!_containerView.TryAddPlayerProfile(
                        player.PlayerId,
                        player.PlayerName,
                        null,
                        _profileClickAction,
                        HandleEmoteWheelRequested,
                        HandleEmoteSelected,
                        _gameUIView.ShowTrapDetail,
                        _gameUIView.HideTrapDetail))
                {
                    continue;
                }

                // 위치 이벤트 구독 전에 수신된 상태도 프로필 생성 직후 반영합니다.
                if (_gameUIState.PlayerPositions.TryGetValue(
                        player.PlayerId,
                        out int position))
                {
                    UpdatePlayerPosition(player.PlayerId, position);
                }

                UpdateProfileTraps(player.PlayerId);
            }

            _gameUIState.CurrentTurnPlayerId
                .Subscribe(this, static (playerId, presenter) =>
                    presenter.UpdateTurnHighlight(playerId))
                .AddTo(ref _disposableBag);

            // 핫시트에서도 현재 조작하는 플레이어의 '나' 표시를 함께 전환합니다.
            _localPlayerContext.ActivePlayerId
                .Subscribe(this, static (playerId, presenter) =>
                    presenter.UpdateLocalPlayer(playerId))
                .AddTo(ref _disposableBag);

            _gameUIState.PlayerPositions
                .ObserveDictionaryAdd()
                .Subscribe(this, static (change, presenter) =>
                    presenter.UpdatePlayerPosition(change.Key, change.Value))
                .AddTo(ref _disposableBag);

            _gameUIState.PlayerPositions
                .ObserveDictionaryReplace()
                .Subscribe(this, static (change, presenter) =>
                    presenter.UpdatePlayerPosition(change.Key, change.NewValue))
                .AddTo(ref _disposableBag);

            _gameUIState.OnEmoteShown
                .Subscribe(this, static (playerId, presenter) =>
                    presenter.ShowEmote(playerId))
                .AddTo(ref _disposableBag);

            _gameUIState.OnProfileTrapsChanged
                .Subscribe(this, static (playerId, presenter) =>
                    presenter.UpdateProfileTraps(playerId))
                .AddTo(ref _disposableBag);

            _gameUIState.OnPersistentEffectsChanged
                .Subscribe(this, static (_, presenter) =>
                {
                    foreach (PlayerInfo player in presenter._orderedPlayers)
                        presenter.UpdateProfileTraps(player.PlayerId);
                })
                .AddTo(ref _disposableBag);
        }

        public void Dispose()
        {
            _disposableBag.Dispose();
        }

        private void HandleProfileClicked(int playerId)
        {
            PlayerPieceView playerPiece = _boardGeneratorView.GetPlayerPiece(playerId);
            if (playerPiece == null)
                return;

            // 프로필도 말 클릭과 같은 선택 정책을 사용하도록 기존 진입점으로 전달합니다.
            _playerPieceClickAction(playerPiece);
        }

        private void HandleEmoteWheelRequested(int playerId)
        {
            if (playerId == _localPlayerContext.CurrentPlayerId &&
                _containerView.TryGetPlayerProfile(playerId, out PlayerProfileView profileView))
            {
                profileView.SetEmoteWheelActive(true);
            }
        }

        private void HandleEmoteSelected(int playerId)
        {
            if (playerId != _localPlayerContext.CurrentPlayerId)
                return;

            _networkGameManager.RequestEmoteFromLocalPlayer();
        }

        private void ShowEmote(int playerId)
        {
            if (_containerView.TryGetPlayerProfile(playerId, out PlayerProfileView profileView))
                profileView.ShowEmote();
        }

        private void UpdateLocalPlayer(int localPlayerId)
        {
            for (int i = 0; i < _orderedPlayers.Length; i++)
            {
                int playerId = _orderedPlayers[i].PlayerId;
                if (_containerView.TryGetPlayerProfile(playerId, out PlayerProfileView profileView))
                    profileView.SetLocalPlayer(playerId == localPlayerId);
            }
        }

        private void UpdateTurnHighlight(int currentTurnPlayerId)
        {
            for (int i = 0; i < _orderedPlayers.Length; i++)
            {
                int playerId = _orderedPlayers[i].PlayerId;
                if (_containerView.TryGetPlayerProfile(
                        playerId,
                        out PlayerProfileView profileView))
                {
                    profileView.SetHighlightActive(playerId == currentTurnPlayerId);
                }
            }
        }

        private void UpdatePlayerPosition(int playerId, int position)
        {
            int leaderPosition = 0;
            foreach (var player in _orderedPlayers)
            {
                if (_gameUIState.PlayerPositions.TryGetValue(player.PlayerId, out int current))
                    leaderPosition = System.Math.Max(leaderPosition, current);
            }
            // 선두가 이동하면 다른 플레이어의 격차도 함께 갱신합니다.
            foreach (var player in _orderedPlayers)
            {
                _gameUIState.PlayerPositions.TryGetValue(player.PlayerId, out int current);
                if (_containerView.TryGetPlayerProfile(player.PlayerId, out PlayerProfileView profileView))
                    profileView.SetRaceProgress(_boardGeneratorView.GetSectionName(current), current, leaderPosition - current);
            }
        }

        private void UpdateProfileTraps(int playerId)
        {
            _gameUIState.ProfileTraps.TryGetValue(playerId, out var traps);
            UpdateProfileTraps(playerId, traps);
        }

        private void UpdateProfileTraps(
            int playerId,
            System.Collections.Generic.IReadOnlyList<TrapCardDisplayData> traps)
        {
            _profileCards.Clear();
            if (traps != null)
                _profileCards.AddRange(traps);
            for (int i = 0; i < _gameUIState.PersistentEffects.Count; i++)
            {
                var effect = _gameUIState.PersistentEffects[i];
                if (effect.PlayerId == playerId)
                    _profileCards.Add(new TrapCardDisplayData(
                        -2000000 - i, playerId, effect.CardNamespaceId, true, effect.StatusText));
            }
            if (_containerView.TryGetPlayerProfile(
                    playerId,
                    out PlayerProfileView profileView))
            {
                profileView.SetGlobalTraps(_profileCards, _cardDatabase);
            }
        }
    }
}
