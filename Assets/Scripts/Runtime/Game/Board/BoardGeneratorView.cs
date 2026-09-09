using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Runtime.Game.Presentation;
using Runtime.Game.Presentation.PlayerPiece;
using Runtime.Shared;
using Runtime.Game.UI.GamePlay;
using TMPro;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Runtime.Game.Board
{
    public class BoardGeneratorView : MonoBehaviour
    {
        
        [Header("Prefabs & Layouts")] 
        [SerializeField] private TileObject tilePrefab;
        [SerializeField] private PlayerPieceView playerPiecePrefab;
        [SerializeField] private MeshRenderer fieldBasePrefab;
        
        [SerializeField] private Transform boardParent;
        [SerializeField] private float tileSpacingX = 1.2f;
        [SerializeField] private float trackSpacingZ = 1.5f;

        [Header("Slot Description")]
        [SerializeField] private GameObject slotDescriptionRoot;
        [SerializeField] private TextMeshProUGUI slotDescriptionText;
        [SerializeField] private Vector3 slotDescriptionOffset = new(0f, 1.1f, -0.3f);

        private IBoardService _boardService;
        private IObjectResolver _container;
        private NetworkSession _networkSession;
        private Action<TileObject> _tileClickAction;
        private Action<PlayerPieceView> _playerPieceClickAction;
        private Action<TrapCardDisplayData> _trapHoverAction;
        private Action<TrapCardDisplayData> _trapExitAction;

        // private readonly Dictionary<int, PlayerPieceView> _playerPieces = new();
        // private readonly Dictionary<int, int> _playerLineIndices = new();

        private TileObject[] _tileObjects;
        
        public readonly Dictionary<int, PlayerBoardInfo> PlayerBoardInfos = new();
        public PlayerBoardInfo GetPlayerBoardInfo(int playerId)
        {
            return PlayerBoardInfos.TryGetValue(playerId, out PlayerBoardInfo info) ? info : PlayerBoardInfo.Empty;
        }
        public PlayerPieceView GetPlayerPiece(int playerId)
        {
            var playerBoardInfo = GetPlayerBoardInfo(playerId);
            return playerBoardInfo.PlayerPiece;
        }

        public bool TryGetTileTransform(
            int playerId,
            int tileIndex,
            out Transform tileTransform)
        {
            PlayerBoardInfo boardInfo = GetPlayerBoardInfo(playerId);
            if (!boardInfo.IsEmpty &&
                tileIndex >= 0 &&
                tileIndex < boardInfo.TileSpan.Length)
            {
                tileTransform = boardInfo.TileSpan[tileIndex].transform;
                return true;
            }

            tileTransform = null;
            return false;
        }

        public bool TryGetTrapCardTransform(
            int playerId,
            int tileIndex,
            out Transform trapCardTransform)
        {
            PlayerBoardInfo boardInfo = GetPlayerBoardInfo(playerId);
            if (!boardInfo.IsEmpty &&
                tileIndex >= 0 &&
                tileIndex < boardInfo.TileSpan.Length)
            {
                return boardInfo.TileSpan[tileIndex]
                    .TryGetTrapCardTransform(out trapCardTransform);
            }

            trapCardTransform = null;
            return false;
        }

        public void ShowSlotDescription(TileObject tile)
        {
            string description = tile?.Slot?.Description;
            if (string.IsNullOrWhiteSpace(description))
            {
                HideSlotDescription();
                return;
            }

            slotDescriptionRoot.transform.position = tile.transform.position + slotDescriptionOffset;
            slotDescriptionText.SetText(description);
            slotDescriptionRoot.SetActive(true);
        }

        public void HideSlotDescription()
        {
            slotDescriptionRoot.SetActive(false);
        }

        [Inject]
        public void Construct(
            IBoardService boardService,
            IObjectResolver container,
            NetworkSession networkSession,
            BoardInteractionController interactionController,
            GameUIView gameUIView)
        {
            _boardService = boardService;
            _container = container;
            _networkSession = networkSession;
            _tileClickAction = interactionController.TileClickAction;
            _playerPieceClickAction = interactionController.PlayerPieceClickAction;
            _trapHoverAction = gameUIView.ShowTrapDetail;
            _trapExitAction = gameUIView.HideTrapDetail;
        }

        private async void Start()
        {
            try
            {
                await GenerateBoardAndPiecesAsync();
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogError(e);
            }
        }

        private async UniTask GenerateBoardAndPiecesAsync()
        {
            await UniTask.WaitUntil(() => _boardService.IsInitialized);

            PlayerInfo[] playerInfos = _networkSession.PlayerInfos;
            if (playerInfos == null || playerInfos.Length == 0)
                throw new InvalidOperationException("[BoardGeneratorView] 확정된 플레이어 로스터가 없습니다.");

            PlayerInfo[] orderedPlayers = (PlayerInfo[])playerInfos.Clone();
            Array.Sort(orderedPlayers, static (left, right) => left.PlayOrder.CompareTo(right.PlayOrder));

            PlayerBoardInfos.Clear();
            for (int lineIndex = 0; lineIndex < orderedPlayers.Length; lineIndex++)
            {
                int playerId = orderedPlayers[lineIndex].PlayerId;
                if (!PlayerBoardInfos.TryAdd(playerId, new PlayerBoardInfo() { PlayerId = playerId, PlayerLine = lineIndex }))
                {
                    throw new InvalidOperationException($"[BoardGeneratorView] 플레이어 ID {playerId}에 대한 보드 정보 추가에 실패했습니다.");
                }
            }

            int playerCount = orderedPlayers.Length;
            int trackLength = _boardService.TrackLength;

            MeshRenderer fieldBase = Instantiate(fieldBasePrefab, boardParent);
            float fieldWidth = (trackLength - 1) * tileSpacingX + 1.4f;
            float fieldDepth = (playerCount - 1) * trackSpacingZ + 1.4f;
            fieldBase.transform.position = new Vector3(
                (trackLength - 1) * tileSpacingX * 0.5f,
                -0.3f,
                -(playerCount - 1) * trackSpacingZ * 0.5f);
            fieldBase.transform.localScale = new Vector3(fieldWidth, 0.12f, fieldDepth);
            fieldBase.material.color = Color.white;
            
            // 맵 미리 생성하기
            int totalMapCount = playerCount * trackLength;
            Quaternion[] rotations = new Quaternion[totalMapCount];
            Array.Fill(rotations, Quaternion.identity);
            
            Vector3[] positions = new Vector3[totalMapCount];
            int index = 0;

            for (var playerIndex = 0; playerIndex < playerCount; playerIndex++)
            {
                int playerId = orderedPlayers[playerIndex].PlayerId;
                for (var tile = 0; tile < trackLength; tile++)
                {
                    positions[index] = GetTileWorldPosition(playerId, tile);
                    index++;
                }
            }

            var op = InstantiateAsync(tilePrefab, totalMapCount, boardParent, positions, rotations);

            for (var playerIndex = 0; playerIndex < playerCount; playerIndex++)
            {
                int playerId = orderedPlayers[playerIndex].PlayerId;
                Vector3 pieceStartPos = GetTileWorldPosition(playerId, 0);
                PlayerPieceView newPiece = Instantiate(playerPiecePrefab, pieceStartPos, Quaternion.identity);
#if UNITY_EDITOR
                newPiece.name = $"Player_{playerId}";
#endif
                _container.InjectGameObject(newPiece.gameObject);
                newPiece.Initialize(playerId, _playerPieceClickAction);
                
                // _playerPieces[playerId] = newPiece;
                var playerBoardInfo = PlayerBoardInfos[playerId];
                playerBoardInfo.PlayerPiece = newPiece;
                PlayerBoardInfos[playerId] = playerBoardInfo;
            }

            await op;
            _tileObjects = op.Result;

            // 생성에 사용한 플레이어-타일 순서로 각 슬롯의 식별 정보를 설정합니다.
            for (int playerIndex = 0; playerIndex < playerCount; playerIndex++)
            {
                int playerId = orderedPlayers[playerIndex].PlayerId;
                
                Memory<TileObject> tileMemory = _tileObjects.AsMemory(playerIndex * trackLength, trackLength);
                var playerBoardInfo = PlayerBoardInfos[playerId];
                playerBoardInfo.PlayerTiles = tileMemory;
                PlayerBoardInfos[playerId] = playerBoardInfo;
                
                for (int tileIndex = 0; tileIndex < trackLength; tileIndex++)
                {
                    int flatIndex = playerIndex * trackLength + tileIndex;
                    BoardSlotDefinition slot = _boardService.GetSlot(tileIndex);
                    _tileObjects[flatIndex].Initialize(
                        playerId,
                        tileIndex,
                        slot,
                        _tileClickAction,
                        _trapHoverAction,
                        _trapExitAction);
                    _tileObjects[flatIndex].SetTileColor(
                        slot?.DisplayColor ?? Color.white);
                }
            }
        }
        
        /// <summary>
        /// id와 인덱스를 받으면 3D 위치를 반환하는 메소드
        /// </summary>
        /// <param name="playerId"></param>
        /// <param name="tileIndex"></param>
        /// <returns></returns>
        public Vector3 GetTileWorldPosition(int playerId, int tileIndex)
        {
            var playerBoardInfo = GetPlayerBoardInfo(playerId);
            if (playerBoardInfo.IsEmpty)
            {
                throw new InvalidOperationException($"[BoardGeneratorView] 플레이어 ID {playerId}에 대한 보드 정보가 존재하지 않습니다.");
            }
            
            float posX = tileIndex * tileSpacingX;
            float posZ = -playerBoardInfo.PlayerLine * trackSpacingZ;
            return new Vector3(posX, 0f, posZ);
        }
    }
}
