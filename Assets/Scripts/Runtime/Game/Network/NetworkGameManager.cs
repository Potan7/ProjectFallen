using System;
using Cysharp.Threading.Tasks;
using Eflatun.SceneReference;
using FishNet;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using R3;
using Runtime.Game.Board;
using Runtime.Game.Card;
using Runtime.Game.GameFlow;
using Runtime.Game.Presentation;
using Runtime.Game.Serialization;
using Runtime.Game.UI.GamePlay;
using Runtime.Shared;
using UnityEngine;
using VContainer;

namespace Runtime.Game.Network
{
    public sealed partial class NetworkGameManager : NetworkBehaviour, INetworkGameManager, INetworkGameStateBroadcaster, INetworkMovementBroadcaster
    {
        private readonly SyncVar<int> _syncCurrentPlayerId = new(-1);
        private readonly SyncVar<GameTurnPhase> _syncTurnPhase = new(GameTurnPhase.CardSelection);
        private TurnFlowService _turnFlowService;
        private readonly SyncVar<int> _syncLastDiceRolled = new(0);
        private readonly SyncVar<int> _syncBoardSeed = new(0);

        [SerializeField] private SceneReference mainMenuScene;
        [SerializeField] private DicePresentationView dicePresentationView;

        private IGameFlowService _gameFlowService;
        private MovementPresentationCoordinator _movementPresentationCoordinator;
        private NetworkGameStateBridge _stateBridge;
        private LocalPlayerContext _localPlayerContext;
        private ServerGameSessionService _sessionService;
        private ServerPlayerCommandService _playerCommandService;
        private DraftService _draftService;
        private NetworkPlayerRegistry _playerRegistry;
        private GameLaunchCoordinator _gameLaunchCoordinator;
        private IBoardService _boardService;
        private GameLogService _gameLogService;
        private PlayerStatisticsService _statistics;
        private CardUseVisualPresenter _cardUseVisualPresenter;

        private IDisposable _currentPlayerIdDisposable;

        public NetworkGameStateBridge StateBridge => _stateBridge;
        public bool IsLocalHost => IsServerInitialized && IsClientInitialized;
        public bool IsCardEnabled(string namespaceId) => _networkSession.RoomSettings.IsCardEnabled(namespaceId);

        [Inject]
        public void Construct(
            IGameFlowService gameFlowService,
            MovementPresentationCoordinator movementPresentationCoordinator,
            NetworkGameStateBridge stateBridge,
            LocalPlayerContext localPlayerContext,
            ServerGameSessionService sessionService,
            ServerPlayerCommandService playerCommandService,
            DraftService draftService,
            NetworkPlayerRegistry playerRegistry,
            GameLaunchCoordinator gameLaunchCoordinator,
            IBoardService boardService,
            GameLogService gameLogService,
            PlayerStatisticsService statistics,
            CardUseVisualPresenter cardUseVisualPresenter,
            TurnFlowService turnFlowService)
        {
            _turnFlowService = turnFlowService;
            _gameFlowService = gameFlowService;
            _movementPresentationCoordinator = movementPresentationCoordinator;
            _stateBridge = stateBridge;
            _localPlayerContext = localPlayerContext;
            _sessionService = sessionService;
            _playerCommandService = playerCommandService;
            _draftService = draftService;
            _playerRegistry = playerRegistry;
            _gameLaunchCoordinator = gameLaunchCoordinator;
            _boardService = boardService;
            _gameLogService = gameLogService;
            _statistics = statistics;
            _cardUseVisualPresenter = cardUseVisualPresenter;

            UnityEngine.Debug.Log("[NetworkGameManager] Services injected successfully.", this);
        }

        private void Awake()
        {
            _syncCurrentPlayerId.OnChange += OnCurrentPlayerChanged;
            _syncTurnPhase.OnChange += OnTurnPhaseChanged;
            _syncLastDiceRolled.OnChange += OnLastDiceRolledChanged;
            _syncBoardSeed.OnChange += OnBoardSeedChanged;
            _syncPersistentEffects.OnChange += OnPersistentEffectsSynced;
            InstanceFinder.ClientManager.OnClientConnectionState += OnClientConnectionState;
        }

        private void OnDestroy()
        {
            if (InstanceFinder.ClientManager != null)
                InstanceFinder.ClientManager.OnClientConnectionState -= OnClientConnectionState;
            if (_phase3CardState != null)
            {
                _phase3CardState.ToiletGhostCountChanged -= OnToiletGhostCountChanged;
            }
            if (_phase2CardState != null)
                _phase2CardState.PersistentEffectsChanged -= OnPersistentEffectsChanged;
            if (_rangeEffects != null)
                _rangeEffects.Changed -= OnPersistentEffectsChanged;
            _syncPersistentEffects.OnChange -= OnPersistentEffectsSynced;
            if (_phase5CardState != null)
                _phase5CardState.Changed -= OnPersistentEffectsChanged;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            StartReconnectServer();
            _turnFlowService.PhaseChanged += OnServerTurnPhaseChanged;

            UnityEngine.Debug.Log("[NetworkGameManager] OnStartServer called.");

            if (IsServerInitialized)
            {
                _statistics.Changed -= OnPlayerStatisticsChanged;
                _statistics.Changed += OnPlayerStatisticsChanged;

                // 슬롯 종류 대신 seed만 공유해 모든 클라이언트가 같은 맵을 재현합니다.
                int seed = Environment.TickCount;
                if (seed == 0)
                    seed = 1;
                _boardService.Initialize(seed);
                _syncBoardSeed.Value = seed;

                _currentPlayerIdDisposable?.Dispose();
                _currentPlayerIdDisposable = _gameFlowService.CurrentTurnPlayerId
                    .Where(id => id >= 0)
                    .Subscribe(this, (id, manager) => manager._syncCurrentPlayerId.Value = id);
            }

        }

        public override void OnStartClient()
        {
            base.OnStartClient();

            JoinGameSessionAsync().Forget();
            _stateBridge.ApplyPersistentEffects(_syncPersistentEffects.Value);
            _stateBridge.ApplyTurnPhase(_syncTurnPhase.Value);
            UnityEngine.Debug.Log($"[NetworkGameManager] OnStartClient called. NetworkObject ObjectId: {ObjectId}, IsClientInitialized: {IsClientInitialized}");
        }

        public override void OnStopServer()
        {
            StopReconnectServer();
            _turnFlowService.PhaseChanged -= OnServerTurnPhaseChanged;
            _statistics.Changed -= OnPlayerStatisticsChanged;
            _currentPlayerIdDisposable?.Dispose();
            _currentPlayerIdDisposable = null;

            base.OnStopServer();
        }

        public void RequestRollDiceFromLocalPlayer()
        {
            int localPlayerId = _localPlayerContext.CurrentPlayerId;

            UnityEngine.Debug.Log($"[NetworkGameManager] RequestRollDiceFromLocalPlayer called. Auto-detected PlayerId: {localPlayerId}, IsClientInitialized: {IsClientInitialized}, IsServerInitialized: {IsServerInitialized}");

            if (!IsClientInitialized)
            {
                UnityEngine.Debug.LogError("[NetworkGameManager] Cannot call ServerRpc: Client is not initialized on this object. Make sure you clicked Start Client / Start Host.");
                return;
            }

            if (localPlayerId < 0)
                return;

            CmdRequestRollDice(localPlayerId);
        }

        public void RequestReturnToLobby()
        {
            if (IsLocalHost)
                CmdRequestReturnToLobby();
        }

        public void LeaveRoom()
        {
            _gameLaunchCoordinator.PrepareToLeaveRoom();
            if (IsServerInitialized)
            {
                // FishNet이 종료 메시지를 전원에게 전송한 뒤 서버를 닫습니다.
                ServerManager.StopConnection(true);
            }
            else if (IsClientInitialized)
            {
                ClientManager.StopConnection();
            }

            LoadMainMenuScene();
        }

        public void RequestUseCardFromLocalPlayer(int cardInstanceId, CardUseSelection selection)
        {
            if (!IsClientInitialized)
                return;

            int localPlayerId = _localPlayerContext.CurrentPlayerId;
            if (localPlayerId < 0)
                return;

            CmdRequestUseCard(localPlayerId, cardInstanceId, selection);
        }

        public void RequestUseCounterFromLocalPlayer(
            int cardInstanceId,
            int cardPlayId,
            int entryId,
            CardUseSelection selection)
        {
            if (!IsClientInitialized)
                return;

            int localPlayerId = _localPlayerContext.CurrentPlayerId;
            if (localPlayerId >= 0)
            {
                CmdRequestUseCounter(
                    localPlayerId,
                    cardInstanceId,
                    cardPlayId,
                    entryId,
                    selection);
            }
        }

        public void RequestNoCardResponseFromLocalPlayer(int cardPlayId, int entryId)
        {
            if (IsClientInitialized && cardPlayId > 0)
                CmdNoCardResponse(cardPlayId, entryId);
        }

        public void RequestDraftSelection(int draftId, int optionIndex)
        {
            if (!IsClientInitialized || draftId <= 0 || optionIndex < 0)
                return;

            int playerId = _localPlayerContext.CurrentPlayerId;
            if (playerId >= 0)
                CmdRequestDraftSelection(playerId, draftId, optionIndex);
        }

        public void RequestEmoteFromLocalPlayer()
        {
            if (!IsClientInitialized)
                return;

            int playerId = _localPlayerContext.CurrentPlayerId;
            if (playerId >= 0)
                CmdRequestEmote(playerId);
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdRequestRollDice(
            int playerId,
            NetworkConnection caller = null)
        {
            if (!CanAcceptGameInput(caller)) return;
            _playerCommandService
                .HandleRollDiceAsync(
                    caller,
                    playerId,
                    ServerManager.Clients.Count,
                    this,
                    this)
                .Forget();
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdRequestReturnToLobby(NetworkConnection caller = null)
        {
            // 로컬 호스트만 연결을 유지한 전체 로비 복귀를 결정할 수 있습니다.
            if (_gameFlowService.IsGameOver && caller is { IsLocalClient: true })
                _gameLaunchCoordinator.TryReturnToLobby();
        }

        private void OnClientConnectionState(ClientConnectionStateArgs args)
        {
            // 방장이 방을 닫은 경우 남은 클라이언트도 게임 씬에 머물지 않습니다.
            if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                _gameLaunchCoordinator.RecordConnectionEnd();
                LoadMainMenuScene();
            }
        }

        private void LoadMainMenuScene()
        {
            if (mainMenuScene != null &&
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != mainMenuScene.Name)
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(mainMenuScene.Name);
            }
        }

        [ServerRpc(RequireOwnership = false)]
        public void CmdNotifyMovementComplete(int presentationId, NetworkConnection caller = null)
        {
            if (caller == null || !caller.IsValid)
                return;

            _movementPresentationCoordinator.NotifyComplete(presentationId, caller.ClientId);
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdRequestUseCard(
            int playerId,
            int handCardInstanceId,
            CardUseSelection selection,
            NetworkConnection caller = null)
        {
            if (!CanAcceptGameInput(caller)) return;
            _playerCommandService.HandleUseCardAsync(
                    caller,
                    playerId,
                    handCardInstanceId,
                    selection,
                    ServerManager.Clients.Count,
                    this,
                    this)
                .Forget();
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdNoCardResponse(
            int cardPlayId,
            int entryId,
            NetworkConnection caller = null)
        {
            if (!CanAcceptGameInput(caller)) return;
            _playerCommandService.HandleNoCardResponse(caller, cardPlayId, entryId);
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdRequestUseCounter(
            int playerId,
            int handCardInstanceId,
            int cardPlayId,
            int entryId,
            CardUseSelection selection,
            NetworkConnection caller = null)
        {
            if (!CanAcceptGameInput(caller)) return;
            _playerCommandService.HandleUseCounterCard(
                caller,
                playerId,
                handCardInstanceId,
                cardPlayId,
                entryId,
                selection,
                this);
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdRequestDraftSelection(
            int playerId,
            int draftId,
            int optionIndex,
            NetworkConnection caller = null)
        {
            if (!CanAcceptGameInput(caller)) return;
            if (!_draftService.TrySelect(caller, playerId, draftId, optionIndex))
            {
                UnityEngine.Debug.LogWarning(
                    $"[NetworkGameManager] Draft selection rejected. " +
                    $"PlayerId: {playerId}, DraftId: {draftId}, Option: {optionIndex}");
            }
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdRequestEmote(int playerId, NetworkConnection caller = null)
        {
            if (!CanAcceptGameInput(caller)) return;
            // 표시 전에 실제 Connection의 플레이어 제어권을 서버에서 검증합니다.
            if (_playerCommandService.HandleEmote(caller, playerId))
                RpcShowEmote(playerId);
        }

        [ObserversRpc]
        public void RpcPlayMovementPresentation(PlayerMovementData data)
        {
            _movementPresentationCoordinator.PlayClientPresentation(data);
        }

        [Server]
        public void ServerRegisterPlayer(NetworkPlayer player)
        {
            _sessionService.RegisterPlayer(player);
        }

        [Server]
        public void ServerUnregisterPlayer(NetworkPlayer player)
        {
            _sessionService.UnregisterPlayer(player);
        }

        public void SetLastDiceResult(int diceResult)
        {
            _syncLastDiceRolled.Value = diceResult;
        }

        [Server]
        public void BroadcastDiceRoll(int playerId, int rawResult, int resolvedResult)
        {
            BroadcastGameLog(_gameLogService.DiceRolled(
                playerId,
                rawResult,
                resolvedResult));
        }

        [Server]
        public void BroadcastCardUseStarted(
            int cardPlayId,
            int entryId,
            int playerId,
            ulong networkCardId,
            bool isAnnouncementConcealed,
            bool waitsForCounter,
            CardUseSelection selection,
            int rootEntryId,
            int rootPlayerId,
            ulong rootNetworkCardId,
            bool isRootAnnouncementConcealed,
            CardUseSelection rootSelection,
            bool rootIsTrapTrigger,
            float responseTimeoutSeconds)
        {
            TryGetPlayerConnection(playerId, out NetworkConnection sourceOwner);
            TryGetPlayerConnection(rootPlayerId, out NetworkConnection rootOwner);

            foreach (NetworkConnection target in ServerManager.Clients.Values)
            {
                bool revealSource = !isAnnouncementConcealed ||
                                    sourceOwner != null && target.ClientId == sourceOwner.ClientId;
                bool revealRoot = !isRootAnnouncementConcealed ||
                                  rootOwner != null && target.ClientId == rootOwner.ClientId;

                TargetRpcCardUseStarted(
                    target,
                    cardPlayId,
                    entryId,
                    playerId,
                    revealSource ? networkCardId : 0UL,
                    isAnnouncementConcealed,
                    waitsForCounter,
                    selection,
                    rootEntryId,
                    rootPlayerId,
                    revealRoot ? rootNetworkCardId : 0UL,
                    isRootAnnouncementConcealed,
                    rootSelection,
                    rootIsTrapTrigger,
                    responseTimeoutSeconds);
            }
        }

        [Server]
        public void BroadcastCardUseResolved(int cardPlayId)
        {
            RpcCardUseResolved(cardPlayId);
        }

        [Server]
        public void BroadcastCardChainResolved(int cardPlayId, string summary, string result)
        {
            RpcCardChainResolved(cardPlayId, summary, result);
        }

        [Server]
        public void BroadcastActionCardLimitReached(bool reached)
        {
            RpcActionCardLimitReached(reached);
        }

        [Server]
        public void BroadcastGameLog(string message)
        {
            RpcGameLog(message);
        }

        [Server]
        public UniTask PlayDicePresentationAsync(int result, int requiredClientCount)
        {
            return PresentDiceAsync(new[] { result }, requiredClientCount, isAdjustment: false);
        }

        [Server]
        public UniTask PlayDicePresentationAsync(int[] results, int requiredClientCount)
        {
            return PresentDiceAsync(results, requiredClientCount, isAdjustment: false);
        }

        [Server]
        public UniTask AdjustDicePresentationAsync(int result, int requiredClientCount)
        {
            return PresentDiceAsync(new[] { result }, requiredClientCount, isAdjustment: true);
        }

        private async UniTask PresentDiceAsync(int[] results, int requiredClientCount, bool isAdjustment)
        {
            int presentationId = _movementPresentationCoordinator.BeginNext();
            RpcPlayDicePresentation(presentationId, results, isAdjustment);
            await _movementPresentationCoordinator.WaitForAllClientsAsync(
                presentationId,
                Mathf.Min(requiredClientCount, ServerManager.Clients.Count),
                destroyCancellationToken,
                timeoutSeconds: 7.0);
        }

        [ObserversRpc]
        private void RpcPlayDicePresentation(int presentationId, int[] results, bool isAdjustment)
        {
            PlayDicePresentationOnClientAsync(presentationId, results, isAdjustment).Forget();
        }

        private async UniTaskVoid PlayDicePresentationOnClientAsync(
            int presentationId,
            int[] results,
            bool isAdjustment)
        {
            try
            {
                if (dicePresentationView != null)
                {
                    // 카드 굴림도 카드 사용 연출이 끝난 뒤 결과를 보여줍니다.
                    await UniTask.WaitUntil(
                        () => !_cardUseVisualPresenter.IsPresentationActive && !dicePresentationView.IsPlaying,
                        cancellationToken: destroyCancellationToken);
                    if (isAdjustment)
                    {
                        await dicePresentationView.AdjustAsync(results[0]);
                    }
                    else
                        await dicePresentationView.PlayAsync(results);
                }
            }
            catch (OperationCanceledException)
            {
                // 씬 종료 중에는 서버의 타임아웃이 진행을 복구합니다.
            }
            finally
            {
                if (IsClientInitialized)
                    CmdNotifyMovementComplete(presentationId);
            }
        }

        [Server]
        public void BroadcastBoardSlotTriggered(int presentationId, int playerId, int tileIndex, string description)
        {
            RpcBoardSlotTriggered(presentationId, playerId, tileIndex, description);
        }

        [Server]
        public void BroadcastCardAcquired(int playerId)
        {
            BroadcastGameLog(_gameLogService.CardAcquired(playerId));
        }

        [Server]
        public void BroadcastVictory(int winnerPlayerId)
        {
            BroadcastGameLog(_gameLogService.Victory(winnerPlayerId));
            RpcShowVictory(
                winnerPlayerId,
                _statistics.CreateSnapshot(_playerRegistry.GetSortedPlayerIds()));
        }

        private void OnPlayerStatisticsChanged(PlayerStatisticsData statistics)
        {
            if (IsServerInitialized)
                RpcUpdatePlayerStatistics(statistics);
        }

        [Server]
        public void BroadcastTrapPlacement(ArmedTrapInstance trap)
        {
            if (trap == null)
                return;

            BroadcastGameLog(_gameLogService.TrapPlaced(trap));

            // 설치 위치는 모두에게 카드 뒷면으로 표시하되, 카드 정체는 소유자에게만 전송합니다.
            RpcUpsertTrapCard(
                trap.InstanceId,
                trap.OwnerPlayerId,
                trap.Binding.Kind == TrapBindingKind.BoardTile,
                trap.Binding.PlayerId,
                trap.Binding.TileIndex);

            if (TryGetTrapOwnerConnection(trap, out NetworkConnection owner))
            {
                TargetUpsertTrapCard(
                    owner,
                    trap.InstanceId,
                    trap.OwnerPlayerId,
                    trap.Binding.Kind == TrapBindingKind.BoardTile,
                    trap.Binding.PlayerId,
                    trap.Binding.TileIndex,
                    trap.SourceCard.namespaceId);
            }
        }

        [Server]
        public void BroadcastTrapRemoval(ArmedTrapInstance trap)
        {
            if (trap == null)
                return;

            BroadcastGameLog(_gameLogService.TrapRemoved(trap));

            RpcRemoveTrapCard(
                trap.InstanceId,
                trap.Binding.Kind == TrapBindingKind.BoardTile,
                trap.Binding.PlayerId,
                trap.Binding.TileIndex,
                trap.OwnerPlayerId);
        }

        public void BroadcastMovementPresentation(PlayerMovementData data)
        {
            BroadcastGameLog(_gameLogService.Movement(data));
            RpcPlayMovementPresentation(data);
        }

        private void OnCurrentPlayerChanged(int prev, int next, bool asServer)
        {
            if (asServer)
            {
                BroadcastGameLog(_gameLogService.TurnStarted(next));
                return;
            }

            _stateBridge.ApplyCurrentTurnPlayer(next);
        }

        private void OnLastDiceRolledChanged(int prev, int next, bool asServer)
        {
            if (asServer)
                return;

            _stateBridge.ApplyLastDiceResult(next);
        }

        private void OnServerTurnPhaseChanged(GameTurnPhase phase) => _syncTurnPhase.Value = phase;

        private void OnTurnPhaseChanged(GameTurnPhase previous, GameTurnPhase next, bool asServer)
        {
            if (!asServer)
                _stateBridge.ApplyTurnPhase(next);
        }

        private void OnBoardSeedChanged(int prev, int next, bool asServer)
        {
            if (!asServer && _clientSessionReady && next != 0)
                _boardService.Initialize(next);
        }

        [ObserversRpc]
        public void RpcShowVictory(
            int winnerPlayerId,
            PlayerStatisticsData[] statistics)
        {
            _stateBridge.ApplyVictory(winnerPlayerId, statistics);
        }

        [ObserversRpc]
        private void RpcUpdatePlayerStatistics(PlayerStatisticsData statistics)
        {
            _stateBridge.ApplyPlayerStatistics(statistics);
        }

        [TargetRpc]
        private void TargetRpcCardUseStarted(
            NetworkConnection target,
            int cardPlayId,
            int entryId,
            int playerId,
            ulong networkCardId,
            bool isAnnouncementConcealed,
            bool waitsForCounter,
            CardUseSelection selection,
            int rootEntryId,
            int rootPlayerId,
            ulong rootNetworkCardId,
            bool isRootAnnouncementConcealed,
            CardUseSelection rootSelection,
            bool rootIsTrapTrigger,
            float responseTimeoutSeconds)
        {
            bool hasCounterCard = _stateBridge.ApplyCardUseStarted(
                cardPlayId,
                entryId,
                playerId,
                networkCardId,
                isAnnouncementConcealed,
                waitsForCounter,
                selection,
                rootEntryId,
                rootPlayerId,
                rootNetworkCardId,
                isRootAnnouncementConcealed,
                rootSelection,
                rootIsTrapTrigger,
                responseTimeoutSeconds,
                ClientManager.Connection.ClientId);

            // 대응 가능한 카드가 없는 클라이언트는 별도 입력 없이 즉시 패스합니다.
            if (waitsForCounter && !hasCounterCard)
                CmdNoCardResponse(cardPlayId, entryId);
        }

        [ObserversRpc]
        private void RpcCardUseResolved(int cardPlayId)
        {
            _stateBridge.ApplyCardUseResolved(cardPlayId);
        }

        [ObserversRpc]
        private void RpcCardChainResolved(int cardPlayId, string summary, string result)
        {
            _stateBridge.ApplyCardChainResolved(cardPlayId, summary, result);
        }

        [ObserversRpc]
        private void RpcActionCardLimitReached(bool reached)
        {
            _stateBridge.ApplyActionCardLimitReached(reached);
        }

        [ObserversRpc]
        private void RpcGameLog(string message)
        {
            _stateBridge.ApplyGameLog(message);
        }

        [ObserversRpc]
        private void RpcBoardSlotTriggered(int presentationId, int playerId, int tileIndex, string description)
        {
            _stateBridge.ApplyBoardSlotTriggered(presentationId, playerId, tileIndex, description);
        }

        [ObserversRpc]
        private void RpcShowEmote(int playerId)
        {
            _stateBridge.ApplyEmote(playerId);
        }

        [ObserversRpc]
        public void RpcSetVisibleTrapIndicator(int linePlayerId, int tileIndex, bool visible)
        {
            _stateBridge.ApplyTrapIndicator(linePlayerId, tileIndex, visible, isSecret: false);
        }

        [TargetRpc]
        public void TargetRpcSetSecretTrapIndicator(
            NetworkConnection target,
            int linePlayerId,
            int tileIndex,
            bool visible)
        {
            _stateBridge.ApplyTrapIndicator(linePlayerId, tileIndex, visible, isSecret: true);
        }

        [ObserversRpc]
        private void RpcUpsertTrapCard(
            int instanceId,
            int ownerPlayerId,
            bool isBoardTrap,
            int linePlayerId,
            int tileIndex)
        {
            _stateBridge.ApplyTrapCardUpsert(
                instanceId,
                ownerPlayerId,
                string.Empty,
                isBoardTrap,
                linePlayerId,
                tileIndex);
        }

        [TargetRpc]
        private void TargetUpsertTrapCard(
            NetworkConnection target,
            int instanceId,
            int ownerPlayerId,
            bool isBoardTrap,
            int linePlayerId,
            int tileIndex,
            string cardNamespaceId)
        {
            _stateBridge.ApplyTrapCardUpsert(
                instanceId,
                ownerPlayerId,
                cardNamespaceId,
                isBoardTrap,
                linePlayerId,
                tileIndex);
        }

        [ObserversRpc]
        private void RpcRemoveTrapCard(
            int instanceId,
            bool isBoardTrap,
            int linePlayerId,
            int tileIndex,
            int ownerPlayerId)
        {
            _stateBridge.ApplyTrapCardRemoval(
                instanceId,
                ownerPlayerId,
                isBoardTrap,
                linePlayerId,
                tileIndex);
        }

        private bool TryGetTrapOwnerConnection(
            ArmedTrapInstance trap,
            out NetworkConnection owner)
        {
            return TryGetPlayerConnection(trap.OwnerPlayerId, out owner);
        }

        private bool TryGetPlayerConnection(
            int playerId,
            out NetworkConnection connection)
        {
            connection = null;
            if (!_playerRegistry.TryGet(playerId, out NetworkPlayer player) ||
                !player.Owner.IsValid)
            {
                return false;
            }

            connection = player.Owner;
            return true;
        }

    }
}
