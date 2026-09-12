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
            if (tile == null)
            {
                HideSlotDescription();
                return;
            }

            string description = tile?.Slot?.Description;
            int remaining = _boardService.TrackLength - 1 - tile.TileIndex;
            string position = tile.TileIndex == 0 ? "출발" : remaining == 0 ? "결승" : $"{tile.TileIndex + 1}번 칸";

            slotDescriptionRoot.transform.position = tile.transform.position + slotDescriptionOffset;
            slotDescriptionText.SetText($"{position} · 결승까지 {remaining}칸\n{description}");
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

        private async UniTaskVoid Start()
        {
            try
            {
                await GenerateBoardAndPiecesAsync();
            }
            catch (OperationCanceledException)
            {
                // 씬 언로드 또는 오브젝트 파괴 시 취소는 정상 흐름입니다.
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogError(e);
            }
        }

        private async UniTask GenerateBoardAndPiecesAsync()
        {
            await UniTask.WaitUntil(() => _boardService.IsInitialized, cancellationToken: destroyCancellationToken);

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

            var bounds = new Bounds(positions[0], Vector3.zero);
            foreach (Vector3 position in positions)
                bounds.Encapsulate(position);

            MeshRenderer fieldBase = Instantiate(fieldBasePrefab, boardParent);
            fieldBase.transform.position = new Vector3(bounds.center.x, -0.3f, bounds.center.z);
            fieldBase.transform.localScale = new Vector3(bounds.size.x + 1.4f, 0.12f, bounds.size.z + 1.4f);
            var fieldBasePropBlock = new MaterialPropertyBlock();
            fieldBase.GetPropertyBlock(fieldBasePropBlock);
            fieldBasePropBlock.SetColor("_BaseColor", Color.white);
            fieldBasePropBlock.SetColor("_Color", Color.white);
            fieldBase.SetPropertyBlock(fieldBasePropBlock);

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
        /// 플레이어 ID와 타일 인덱스를 기반으로 보드 상의 3D 월드 좌표를 계산합니다.
        /// 전체 트랙을 4변(Square Loop)으로 분할(하단->우측->상단->좌측)하며, 플레이어 라인별 간격(trackSpacingZ)만큼 외곽 레인으로 확장됩니다.
        /// </summary>
        public Vector3 GetTileWorldPosition(int playerId, int tileIndex)
        {
            var playerBoardInfo = GetPlayerBoardInfo(playerId);
            if (playerBoardInfo.IsEmpty)
            {
                throw new InvalidOperationException($"[BoardGeneratorView] 플레이어 ID {playerId}에 대한 보드 정보가 존재하지 않습니다.");
            }
            
            // 같은 칸 수의 개인 레인을 바깥으로 확장한다. 마지막 칸은 출발과 연결하지 않는다.
            int stepsPerSide = Mathf.CeilToInt(_boardService.TrackLength / 4f);
            float laneOffset = playerBoardInfo.PlayerLine * trackSpacingZ;
            float sideLength = stepsPerSide * tileSpacingX + laneOffset * 2f;
            float progress = tileIndex / (float)stepsPerSide;
            int side = Mathf.FloorToInt(progress);
            float distance = (progress - side) * sideLength;
            Vector3 position = side switch
            {
                0 => new Vector3(distance, 0f, 0f),
                1 => new Vector3(sideLength, 0f, distance),
                2 => new Vector3(sideLength - distance, 0f, sideLength),
                _ => new Vector3(0f, 0f, sideLength - distance),
            };
            return position - new Vector3(laneOffset, 0f, laneOffset);
        }
    }
}
