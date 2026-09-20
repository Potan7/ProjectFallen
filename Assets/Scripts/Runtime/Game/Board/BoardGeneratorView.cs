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
        [SerializeField] private float tileSpacingX = 0.8f;
        [SerializeField] private Color[] laneColors =
        {
            new(0.95f, 0.60f, 0.32f),
            new(0.36f, 0.76f, 0.82f),
            new(0.70f, 0.52f, 0.87f),
            new(0.62f, 0.79f, 0.55f),
        };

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
            int totalMapCount = 4 * trackLength;
            Quaternion[] rotations = new Quaternion[totalMapCount];
            
            Vector3[] positions = new Vector3[totalMapCount];
            int index = 0;

            for (var playerIndex = 0; playerIndex < 4; playerIndex++)
            {
                for (var tile = 0; tile < trackLength; tile++)
                {
                    positions[index] = GetLaneWorldPosition(playerIndex, tile);
                    rotations[index] = GetTileRotation(tile);
                    index++;
                }
            }

            var bounds = new Bounds(positions[0], Vector3.zero);
            foreach (Vector3 position in positions)
                bounds.Encapsulate(position);

            MeshRenderer fieldBase = Instantiate(fieldBasePrefab, boardParent);
            fieldBase.transform.position = new Vector3(bounds.center.x, -0.3f, bounds.center.z);
            float boardSize = Mathf.Max(bounds.size.x, bounds.size.z) + 1.4f;
            fieldBase.transform.localScale = new Vector3(boardSize, 0.12f, boardSize);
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
            for (int playerIndex = 0; playerIndex < 4; playerIndex++)
            {
                int playerId = playerIndex < playerCount ? orderedPlayers[playerIndex].PlayerId : -1;
                
                Memory<TileObject> tileMemory = _tileObjects.AsMemory(playerIndex * trackLength, trackLength);
                if (playerId >= 0)
                {
                    var playerBoardInfo = PlayerBoardInfos[playerId];
                    playerBoardInfo.PlayerTiles = tileMemory;
                    PlayerBoardInfos[playerId] = playerBoardInfo;
                }
                
                for (int tileIndex = 0; tileIndex < trackLength; tileIndex++)
                {
                    int flatIndex = playerIndex * trackLength + tileIndex;
                    BoardSlotDefinition slot = _boardService.GetSlot(tileIndex);
                    bool corner = tileIndex % (trackLength / 4) == 0;
                    // 네 개의 4×1 스트립이 꼭짓점의 4×4 영역을 빈틈없이 채웁니다.
                    _tileObjects[flatIndex].SetFootprint(tileSpacingX * (corner ? 4f : 1f), tileSpacingX);
                    _tileObjects[flatIndex].Initialize(
                        playerId,
                        tileIndex,
                        slot,
                        playerId >= 0 ? _tileClickAction : null,
                        _trapHoverAction,
                        _trapExitAction);
                    _tileObjects[flatIndex].SetTileColor(
                        laneColors[playerIndex]);
                }
            }
        }
        
        // 같은 공통 칸 안에 플레이어별 가상 자리를 두어 함정과 선택 대상을 분리합니다.
        public Vector3 GetTileWorldPosition(int playerId, int tileIndex)
        {
            PlayerBoardInfo info = GetPlayerBoardInfo(playerId);
            if (info.IsEmpty)
                throw new InvalidOperationException($"Unknown player: {playerId}");

            return GetLaneWorldPosition(info.PlayerLine, tileIndex);
        }

        private Vector3 GetLaneWorldPosition(int lane, int tileIndex)
        {
            float z = (lane - 1.5f) * tileSpacingX;
            return GetSharedTileWorldPosition(tileIndex) + GetTileRotation(tileIndex) * new Vector3(0f, 0f, z);
        }

        private Quaternion GetTileRotation(int tileIndex)
        {
            int stepsPerSide = _boardService.TrackLength / 4;
            return Quaternion.Euler(0f, -90f * (tileIndex / stepsPerSide), 0f);
        }

        private Vector3 GetSharedTileWorldPosition(int tileIndex)
        {
            // 플레이어 수와 무관한 하나의 사각 경로입니다. 결승에서 출발로 순환하지 않습니다.
            int stepsPerSide = _boardService.TrackLength / 4;
            // 각 변의 첫 칸은 큰 꼭짓점 타일이며 나머지 칸은 두 꼭짓점 사이에 배치합니다.
            float cornerMargin = tileSpacingX * 2.5f;
            float sideLength = cornerMargin * 2f + (stepsPerSide - 2) * tileSpacingX;
            int side = tileIndex / stepsPerSide;
            int step = tileIndex % stepsPerSide;
            float distance = step == 0 ? 0f : cornerMargin + (step - 1) * tileSpacingX;
            return side switch
            {
                0 => new Vector3(distance, 0f, 0f),
                1 => new Vector3(sideLength, 0f, distance),
                2 => new Vector3(sideLength - distance, 0f, sideLength),
                _ => new Vector3(0f, 0f, sideLength - distance),
            };
        }
    }
}
