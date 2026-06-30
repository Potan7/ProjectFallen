using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using ProjectFallen.Runtime.GameFlow;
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

        /// <summary>
        /// VContainer에 의해 씬 로딩/초기화 시점에 자동으로 호출되는 의존성 주입 메서드입니다.
        /// </summary>
        [Inject]
        public void Construct(IDiceService diceService, IGameFlowService gameFlowService)
        {
            _diceService = diceService;
            _gameFlowService = gameFlowService;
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
        /// 서버(호스트 포함)가 작동을 시작했을 때 호출되는 FishNet 가상 메서드입니다.
        /// </summary>
        public override void OnStartServer()
        {
            base.OnStartServer();
            Debug.Log("[NetworkGameManager] OnStartServer called.");
            
            // 임시로 두 플레이어(ID: 1, 2)의 턴 순서 정보를 가지고 게임을 시작합니다.
            _gameFlowService.StartGame(new List<int> { 1, 2 });
            
            // 서버 권한으로 동기화 변수의 값을 최초 할당합니다 (자동으로 클라이언트에 동기화됨)
            _syncCurrentPlayerId.Value = _gameFlowService.CurrentTurnPlayerId;
        }

        /// <summary>
        /// 클라이언트가 서버 접속 후 씬 내 네트워크 오브젝트 조립이 완료되었을 때 실행되는 가상 메서드입니다.
        /// </summary>
        public override void OnStartClient()
        {
            base.OnStartClient();
            Debug.Log($"[NetworkGameManager] OnStartClient called. NetworkObject ObjectId: {ObjectId}, IsClientInitialized: {IsClientInitialized}", this);
        }

        /// <summary>
        /// UI Button의 OnClick 등에서 클라이언트가 직접 클릭하여 호출하는 일반 퍼블릭 메서드입니다.
        /// 직접 ServerRpc를 호출하면 네트워크 비접속 시 에러를 가로채지 못하므로, 사전 검사를 위한 프록시(대리) 역할을 합니다.
        /// </summary>
        public void RequestRollDiceFromClient()
        {
            int playerId = LocalConnection.ClientId;
            Debug.Log($"[NetworkGameManager] RequestRollDiceFromClient called. PlayerId: {playerId}, IsClientInitialized: {IsClientInitialized}, IsServerInitialized: {IsServerInitialized}", this);
            
            // 네트워크가 시작되지 않은 상태에서 RPC 송신을 막아 예외적인 런타임 크래시를 방지합니다.
            if (!IsClientInitialized)
            {
                Debug.LogError("[NetworkGameManager] Cannot call ServerRpc: Client is not initialized on this object. Make sure you clicked Start Client / Start Host.", this);
                return;
            }

            // 클라이언트가 정상 활성화되어 있다면 서버에 RPC 요청을 전달합니다.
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
            if (asServer) return;
            Debug.Log($"[NetworkGameManager] Current turn changed from player {prev} to player: {next}");
        }

        /// <summary>
        /// _syncLastDiceRolled(주사위 눈 결과) 값이 변경되었을 때, 클라이언트단에서 실행되는 이벤트 핸들러입니다.
        /// </summary>
        private void OnLastDiceRolledChanged(int prev, int next, bool asServer)
        {
            if (asServer) return;
            // 굴러간 주사위 눈금에 따라 LitMotion 등을 트리거하여 2D 애니메이션 연출을 적용할 수 있습니다.
            Debug.Log($"[NetworkGameManager] Player rolled dice: {next}");
        }
    }
}
