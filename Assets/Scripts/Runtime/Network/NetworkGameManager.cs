using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using ProjectFallen.Runtime.GameFlow;
using ProjectFallen.Runtime.UI.GamePlay;
using UnityEngine;
using VContainer;

namespace ProjectFallen.Runtime.Network
{
    /// <summary>
    /// FishNet의 NetworkBehaviour를 상속받는 네트워크 중재 컴포넌트입니다.
    /// VContainer를 통해 비즈니스 서비스(IDiceService, IGameFlowService)를 주입받아,
    /// 클라이언트로부터 들어오는 RPC 요청을 처리하고 상태(SyncVar)를 동기화합니다.
    /// </summary>
    public class NetworkGameManager : NetworkBehaviour
    {
        // VContainer 의존성 주입을 받을 멤버 필드
        private IDiceService _diceService;
        private IGameFlowService _gameFlowService;
        private GameUIState _gameUIState;

        /// <summary>
        /// VContainer에 의해 씬 로딩/초기화 시점에 자동으로 호출되는 의존성 주입 메서드입니다.
        /// </summary>
        [Inject]
        public void Construct(IDiceService diceService, IGameFlowService gameFlowService, GameUIState gameUIState)
        {
            _diceService = diceService;
            _gameFlowService = gameFlowService;
            _gameUIState = gameUIState;
            Debug.Log("[NetworkGameManager] Services injected successfully.");
        }

        // ==========================================
        // FishNet v4+ 상태 동기화 변수 (SyncVar<T>)
        // ==========================================
        
        // 현재 누구의 턴인지 모든 클라이언트에 동기화할 상태 변수 (기본값 -1)
        private readonly SyncVar<int> _syncCurrentPlayerId = new SyncVar<int>(-1);
        
        // 마지막으로 굴려진 주사위 결과값을 동기화할 상태 변수 (기본값 0)
        private readonly SyncVar<int> _syncLastDiceRolled = new SyncVar<int>(0);

        private void Awake()
        {
            // SyncVar의 값이 바뀌었을 때 로컬 연출 및 처리를 트리거하기 위한 콜백 함수를 연결합니다.
            _syncCurrentPlayerId.OnChange += OnCurrentPlayerChanged;
            _syncLastDiceRolled.OnChange += OnLastDiceRolledChanged;
        }

        /// <summary>
        /// UI 버튼 클릭 시 호출하여 서버 및 로컬 클라이언트를 동시에 구동(Host 모드 시작)하는 단축 메서드입니다.
        /// </summary>
        public void StartHostConnection()
        {
            if (NetworkManager == null)
            {
                Debug.LogError("[NetworkGameManager] NetworkManager is null. Cannot start host.");
                return;
            }

            Debug.Log("[NetworkGameManager] Starting Host connection...");
            // 1. 서버 구동 시작
            NetworkManager.ServerManager.StartConnection();
            // 2. 로컬 클라이언트 접속 시작
            NetworkManager.ClientManager.StartConnection();
        }

        /// <summary>
        /// UI 버튼 클릭 시 호출하여 원격 서버에 클라이언트로 접속을 시도하는 단축 메서드입니다.
        /// </summary>
        public void StartClientConnection()
        {
            if (NetworkManager == null)
            {
                Debug.LogError("[NetworkGameManager] NetworkManager is null. Cannot start client.");
                return;
            }

            Debug.Log("[NetworkGameManager] Starting Client connection...");
            // 클라이언트 접속 시작
            NetworkManager.ClientManager.StartConnection();
        }

        /// <summary>
        /// 서버(호스트 포함)가 작동을 시작했을 때 호출되는 FishNet 가상 메서드입니다.
        /// </summary>
        public override void OnStartServer()
        {
            base.OnStartServer();
            Debug.Log("[NetworkGameManager] OnStartServer called.");
            // FishNet의 실제 ClientId(0번부터 순차 부여)에 맞춰 임시로 0, 1번 플레이어로 게임을 시작합니다.
            _gameFlowService.StartGame(new List<int> { 0, 1 });
            _syncCurrentPlayerId.Value = _gameFlowService.CurrentTurnPlayerId;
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

        // UI 버튼에 연결할 일반 퍼블릭 메서드 (디버깅용 프록시)
        public void RequestRollDiceFromClient(int playerId)
        {
            Debug.Log($"[NetworkGameManager] RequestRollDiceFromClient called. PlayerId: {playerId}, IsClientInitialized: {IsClientInitialized}, IsServerInitialized: {IsServerInitialized}");
            
            if (!IsClientInitialized)
            {
                Debug.LogError("[NetworkGameManager] Cannot call ServerRpc: Client is not initialized on this object. Make sure you clicked Start Client / Start Host.");
                return;
            }

            CmdRequestRollDice(playerId);
        }

        /// <summary>
        /// Client -> Server: 클라이언트가 서버 측의 코드를 원격 실행하게 만드는 ServerRpc입니다.
        /// RequireOwnership = false 설정을 통해 이 오브젝트의 소유권(Ownership)을 갖지 않은 일반 게스트 클라이언트도 요청을 보낼 수 있게 합니다.
        /// </summary>
        [ServerRpc(RequireOwnership = false)]
        public void CmdRequestRollDice(int playerId)
        {
            // 1. 유효성 검사 (서버 권한): 요청을 보낸 플레이어가 현재 실제 자기 턴인지 검증합니다.
            if (!_gameFlowService.IsPlayerTurn(playerId))
            {
                // 해킹, 지연 패킷 전송 등으로 인한 비정상적인 플레이어 턴 개입을 서버에서 원천 차단합니다.
                Debug.LogWarning($"[NetworkGameManager] Player {playerId} tried to roll dice out of turn. Current turn player is {_gameFlowService.CurrentTurnPlayerId}", this);
                return;
            }

            // 2. 비즈니스 로직 수행 (서버 권한): 무작위 주사위 결과를 굴립니다.
            int diceResult = _diceService.RollDice();
            
            // 3. 상태 변경 및 자동 동기화: 동기화 값을 할당하면 모든 클라이언트의 OnChange 이벤트가 작동합니다.
            _syncLastDiceRolled.Value = diceResult;
            Debug.Log($"[NetworkGameManager] Server: Player {playerId} rolled {diceResult}.");

            // 4. 다음 플레이어로 턴 스위칭
            _gameFlowService.EndTurn();
            _syncCurrentPlayerId.Value = _gameFlowService.CurrentTurnPlayerId;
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
    }
}
