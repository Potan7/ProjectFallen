using System;
using System.Collections.Generic;
using System.Threading;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using Runtime.Board;
using Runtime.GameFlow;
using Runtime.UI.GamePlay;
using Runtime.Serialization;
using Cysharp.Threading.Tasks;
using UnityEngine;
using VContainer;

namespace Runtime.Network
{
    /// <summary>
    /// FishNet의 NetworkBehaviour를 상속받는 네트워크 중재 컴포넌트입니다.
    /// VContainer를 통해 비즈니스 서비스(IDiceService, IGameFlowService)를 주입받아,
    /// 클라이언트로부터 들어오는 RPC 요청을 처리하고 상태(SyncVar)를 동기화합니다.
    /// </summary>
    public class NetworkGameManager : NetworkBehaviour, INetworkGameManager
    {
        // VContainer 의존성 주입을 받을 멤버 필드
        private IDiceService _diceService;
        private IGameFlowService _gameFlowService;
        private GameUIState _gameUIState;
        private IBoardService _boardService;

        [SerializeField] private int minimumPlayerCount = 2;

        private readonly Dictionary<int, NetworkPlayer> _players = new();
        private bool _gameStarted;
        
        // 현재 누구의 턴인지 모든 클라이언트에 동기화할 상태 변수 (기본값 -1)
        private readonly SyncVar<int> _syncCurrentPlayerId = new SyncVar<int>(-1);
        
        // 마지막으로 굴려진 주사위 결과값을 동기화할 상태 변수 (기본값 0)
        private readonly SyncVar<int> _syncLastDiceRolled = new SyncVar<int>(0);

        // 로컬 클라이언트들의 연출 완료 보고를 수집하기 위한 셋
        private readonly HashSet<int> _readyPlayersForPresentation = new();

        private int _requireClientCount = -1;
        
        /// <summary>
        /// VContainer에 의해 씬 로딩/초기화 시점에 자동으로 호출되는 의존성 주입 메서드입니다.
        /// </summary>
        [Inject]
        public void Construct(IDiceService diceService, IGameFlowService gameFlowService, GameUIState gameUIState, IBoardService boardService)
        {
            _diceService = diceService;
            _gameFlowService = gameFlowService;
            _gameUIState = gameUIState;
            _boardService = boardService;
            Debug.Log("[NetworkGameManager] Services injected successfully.");
        }

        private void Awake()
        {
            // SyncVar의 값이 바뀌었을 때 로컬 연출 및 처리를 트리거하기 위한 콜백 함수를 연결합니다.
            _syncCurrentPlayerId.OnChange += OnCurrentPlayerChanged;
            _syncLastDiceRolled.OnChange += OnLastDiceRolledChanged;
        }

        /// <summary>
        /// 서버(호스트 포함)가 작동을 시작했을 때 호출되는 FishNet 가상 메서드입니다.
        /// </summary>
        public override void OnStartServer()
        {
            base.OnStartServer();
            Debug.Log("[NetworkGameManager] OnStartServer called.");
            
            ServerRegisterExistingPlayers();
            ServerTryStartGame();
        }
        
        [Server]
        private void ServerRegisterExistingPlayers()
        {
            var players = FindObjectsByType<NetworkPlayer>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);

            foreach (var player in players)
            {
                ServerRegisterPlayer(player);
            }
        }
        
        [Server]
        private void ServerTryStartGame()
        {
            if (_gameStarted) return;
            
            if (_players.Count < 2)
            {
                Debug.Log("[NetworkGameManager] Waiting for more players.");
                return;
            }

            var playerIdList = new List<int>(_players.Keys);

            _gameFlowService.StartGame(playerIdList);
            _syncCurrentPlayerId.Value = _gameFlowService.CurrentTurnPlayerId;
            Debug.Log("[NetworkGameManager] Game started.", this);

            _gameStarted = true;
        }

        /// <summary>
        /// 클라이언트가 서버 접속 후 씬 내 네트워크 오브젝트 조립이 완료되었을 때 실행되는 가상 메서드입니다.
        /// </summary>
        public override void OnStartClient()
        {
            base.OnStartClient();
            Debug.Log($"[NetworkGameManager] OnStartClient called. NetworkObject ObjectId: {ObjectId}, IsClientInitialized: {IsClientInitialized}");
        }

        /// <summary>
        /// 인자 없이 UI 버튼에 바로 연결하여 사용할 수 있는 로컬 테스트용 프록시 메서드입니다.
        /// 내부적으로 현재 인스턴스의 ClientId를 자동으로 감지하여 서버에 주사위 요청을 보냅니다.
        /// </summary>
        public void RequestRollDiceFromLocalPlayer()
        {
            // 이 로컬 클라이언트의 고유 접속 ID를 획득합니다 (호스트는 0, 두 번째 접속자는 1...)
            int localPlayerId = ClientManager.Connection.ClientId;

            Debug.Log($"[NetworkGameManager] RequestRollDiceFromLocalPlayer called. Auto-detected PlayerId: {localPlayerId}, IsClientInitialized: {IsClientInitialized}, IsServerInitialized: {IsServerInitialized}");
            
            if (!IsClientInitialized)
            {
                Debug.LogError("[NetworkGameManager] Cannot call ServerRpc: Client is not initialized on this object. Make sure you clicked Start Client / Start Host.");
                return;
            }

            CmdRequestRollDice(localPlayerId);
        }

        /// <summary>
        /// Client -> Server: 클라이언트가 서버 측의 코드를 원격 실행하게 만드는 ServerRpc입니다.
        /// RequireOwnership = false 설정을 통해 이 오브젝트의 소유권(Ownership)을 갖지 않은 일반 게스트 클라이언트도 요청을 보낼 수 있게 합니다.
        /// </summary>
        [ServerRpc(RequireOwnership = false)]
        public void CmdRequestRollDice(int playerId)
        {
            // FishNet의 ServerRpc는 직접 async를 사용할 수 없으므로,
            // 동기 메서드로 받은 후 비동기 UniTask 헬퍼 메서드를 위임 실행합니다.
            HandleRequestRollDiceAsync(playerId).Forget();
        }

        /// <summary>
        /// 실제 주사위 롤 결과 계산 및 각 클라이언트들의 이동 연출 완료를 대기하고 턴을 전환하는 비동기 헬퍼 메서드입니다.
        /// </summary>
        private async UniTaskVoid HandleRequestRollDiceAsync(int playerId)
        {
            if (!_gameFlowService.IsPlayerTurn(playerId))
                return;

            if (!TryGetPlayer(playerId, out var player))
                return;

            // 2. 비즈니스 로직 수행 (서버 권한): 무작위 주사위 결과를 굴립니다.
            int diceResult = _diceService.RollDice();
            
            // 3. 상태 변경 및 자동 동기화: 동기화 값을 할당하면 모든 클라이언트의 OnChange 이벤트가 작동합니다.
            _syncLastDiceRolled.Value = diceResult;

            // 다음 위치를 구해 업데이트
            int currentPos = player.currentPosition.Value;
            int nextPos = _boardService.CalculateNextPosition(currentPos, diceResult);
            
            player.ServerSetPosition(nextPos);
            Debug.Log($"[NetworkGameManager] Player {playerId} rolled {diceResult}. Moved {currentPos} -> {nextPos}");

            // [동적 이동 연출 완료 대기 처리]
            _readyPlayersForPresentation.Clear();

            var movementData = new PlayerMovementData
            {
                PlayerId = playerId,
                FromIndex = currentPos,
                ToIndex = nextPos,
                MoveType = MovementType.WalkAndJump
            };
            
            // 모든 클라이언트에 연출 명령 패킷 발송
            RpcPlayMovementPresentation(movementData);

            // 접속된 모든 클라이언트로부터 완료 수집 대기 (최대 5초 타임아웃)
            using var cts = new CancellationTokenSource();
            cts.CancelAfter(TimeSpan.FromSeconds(5.0));

            _requireClientCount = ServerManager.Clients.Count;

            try
            {
                await UniTask.WaitUntil(this, (t) => t._readyPlayersForPresentation.Count >= t._requireClientCount, 
                    cancellationToken: cts.Token);
            }
            catch (OperationCanceledException)
            {
                Debug.LogWarning("[NetworkGameManager] Movement presentation timeout. Forcing turn transition.");
            }
            
            // 4. 다음 플레이어로 턴 스위칭
            _gameFlowService.EndTurn();
            _syncCurrentPlayerId.Value = _gameFlowService.CurrentTurnPlayerId;
        }

        /// <summary>
        /// Client -> Server: 각 클라이언트가 로컬 화면 연출 완료 시 호출하여 완료를 보고하는 ServerRpc입니다.
        /// </summary>
        [ServerRpc(RequireOwnership = false)]
        public void CmdNotifyMovementComplete(int connectionId)
        {
            _readyPlayersForPresentation.Add(connectionId);
        }

        /// <summary>
        /// Server -> Client: 서버에서 모든 클라이언트에 이동 연출 재생을 브로드캐스트하는 ObserversRpc입니다.
        /// </summary>
        [ObserversRpc]
        public void RpcPlayMovementPresentation(PlayerMovementData data)
        {
            if (_gameUIState != null)
            {
                _gameUIState.OnPlayMovementPresentation.OnNext(data);
            }
        }

        /// <summary>
        /// _syncCurrentPlayerId(현재 턴 소유자) 값이 변경되었을 때, 클라이언트단에서 호출되는 이벤트 핸들러입니다.
        /// </summary>
        private void OnCurrentPlayerChanged(int prev, int next, bool asServer)
        {
            // 이 처리는 클라이언트 화면을 갱신하기 위한 것이므로, 서버 단독 구동 모드에서는 굳이 연출용 로그를 찍지 않습니다.
            if (asServer || _gameUIState == null) return;
            // Debug.Log($"[NetworkGameManager] Current turn changed from player {prev} to player: {next}");
            _gameUIState.CurrentTurnPlayerId.Value = next;
        }

        /// <summary>
        /// _syncLastDiceRolled(주사위 눈 결과) 값이 변경되었을 때, 클라이언트단에서 실행되는 이벤트 핸들러입니다.
        /// </summary>
        private void OnLastDiceRolledChanged(int prev, int next, bool asServer)
        {
            if (asServer || _gameUIState == null) return;
            // 굴러간 주사위 눈금에 따라 LitMotion 등을 트리거하여 2D 애니메이션 연출을 적용할 수 있습니다.
            // Debug.Log($"[NetworkGameManager] Player rolled dice: {next}");
            _gameUIState.LastDiceResult.Value = next;
        }
        
        [Server]
        public void ServerRegisterPlayer(NetworkPlayer player)
        {
            if (player == null || !player.Owner.IsValid)
                return;

            int playerId = player.Owner.ClientId;

            if (_players.TryGetValue(playerId, out var current) && current == player)
                return;

            _players[playerId] = player;

            if (player.PlayerId < 0)
                player.ServerInitialize(playerId, startPosition: 0);

            player.currentPosition.OnChange += (prev, next, asServer) => OnPlayerPositionChanged(playerId, prev, next, asServer);
            
            ServerTryStartGame();

            Debug.Log($"[NetworkGameManager] Player registered: {playerId}");
        }

        [Server]
        public void ServerUnregisterPlayer(NetworkPlayer player)
        {
            int playerId = player.PlayerId;

            if (_players.TryGetValue(playerId, out var current) && current == player)
            {
                _players.Remove(playerId);
            }
        }
        
        private void OnPlayerPositionChanged(int playerId, int prev, int next, bool asServer)
        {
            if (asServer) return;
            if (prev != next)
            {
                _gameUIState.PlayerPositions[playerId] = next;
            }
            
        }

        private bool TryGetPlayer(int playerId, out NetworkPlayer player)
        {
            return _players.TryGetValue(playerId, out player);
        }
    }
}
