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
    [DefaultExecutionOrder(1000)]
    public class BoardGeneratorView : MonoBehaviour
    {
        
        [Header("Prefabs & Layouts")] 
        [SerializeField] private TileObject tilePrefab;
        [SerializeField] private PlayerPieceView playerPiecePrefab;
        [SerializeField] private MeshRenderer fieldBasePrefab;
        
        [SerializeField] private Transform boardParent;
        [SerializeField] private float tileSpacingX = 1f;
        [Min(0f)] [SerializeField] private float stepHeight = 0.08f;
        [SerializeField] private GameObject sectionGatePrefab;
        private static readonly Color[] SectionColors =
        {
            new(0.35f, 0.7f, 0.46f), new(0.86f, 0.64f, 0.32f),
            new(0.45f, 0.62f, 0.82f), new(0.77f, 0.48f, 0.68f),
        };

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
        [SerializeField] private CanvasGroup slotDescriptionGroup;
        [SerializeField] private Vector3 slotDescriptionOffset = new(0f, 1.1f, -0.3f);
        private Camera _descriptionCamera;
        private Vector3 _descriptionScale;
        private Vector3 _descriptionPosition;
        private float _descriptionElapsed;

        private IBoardService _boardService;
        private IObjectResolver _container;
        private NetworkSession _networkSession;
        private GameUIState _gameUIState;
        private Action<TileObject> _tileClickAction;
        private Action<PlayerPieceView> _playerPieceClickAction;
        private Action<TrapCardDisplayData> _trapHoverAction;
        private Action<TrapCardDisplayData> _trapExitAction;

        // private readonly Dictionary<int, PlayerPieceView> _playerPieces = new();
        // private readonly Dictionary<int, int> _playerLineIndices = new();

        private TileObject[] _tileObjects;
        public Vector3 BoardCenter { get; private set; }
        public float BoardTopHeight { get; private set; }
        public float FieldSize { get; private set; }
        public float CourtyardSize { get; private set; }
        public bool IsReady { get; private set; }
        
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
            if (tile?.Slot == null || tile.Slot is NormalBoardSlotDefinition ||
                string.IsNullOrWhiteSpace(tile.Slot.Description))
            {
                HideSlotDescription();
                return;
            }

            string description = tile.Slot.Description;
            int remaining = _boardService.TrackLength - 1 - tile.TileIndex;
            string position = tile.TileIndex == 0 ? "출발" : remaining == 0 ? "결승" : $"{tile.TileIndex + 1}번 칸";

            string accent = ColorUtility.ToHtmlStringRGB(Color.Lerp(tile.Slot.DisplayColor, Color.white, 0.3f));
            string title = tile.Slot is DrawBoardSlotDefinition draw
                ? draw.IsWildDraw ? "와일드 카드" : "카드 획득"
                : "이동 효과";
            slotDescriptionText.SetText(
                $"<size=70%><color=#ADB9CC>{position}  ·  결승까지 {remaining}칸</color></size>\n" +
                $"<line-height=135%><b><color=#{accent}>{title}</color></b>\n</line-height>" +
                $"<size=85%>{description}</size>");
            _descriptionPosition = tile.transform.position + slotDescriptionOffset;
            _descriptionElapsed = 0f;
            slotDescriptionGroup.alpha = 0f;
            slotDescriptionRoot.transform.localScale = _descriptionScale * 0.88f;
            slotDescriptionRoot.transform.position = _descriptionPosition;
            slotDescriptionRoot.SetActive(true);
            UpdateSlotDescription();
        }

        public void HideSlotDescription()
        {
            slotDescriptionRoot.SetActive(false);
        }

        private void Awake()
        {
            _descriptionCamera = Camera.main;
            _descriptionScale = slotDescriptionRoot.transform.localScale;
            HideSlotDescription();
        }

        private void UpdateSlotDescription()
        {
            if (!slotDescriptionRoot.activeSelf)
                return;

            if (_descriptionCamera == null)
                _descriptionCamera = Camera.main;
            // Canvas의 앞면(-Z)을 화면과 평행하게 유지해 직교/원근 카메라 모두 정면으로 읽습니다.
            if (_descriptionCamera != null)
                slotDescriptionRoot.transform.rotation = _descriptionCamera.transform.rotation;

            _descriptionElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_descriptionElapsed / 0.2f);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            slotDescriptionGroup.alpha = eased;
            slotDescriptionRoot.transform.localScale = _descriptionScale * Mathf.Lerp(0.88f, 1f, eased);
            slotDescriptionRoot.transform.position = _descriptionPosition + Vector3.down * (0.15f * (1f - eased));
        }

        [Inject]
        public void Construct(
            IBoardService boardService,
            IObjectResolver container,
            NetworkSession networkSession,
            BoardInteractionController interactionController,
            GameUIView gameUIView,
            GameUIState gameUIState)
        {
            _boardService = boardService;
            _container = container;
            _networkSession = networkSession;
            _gameUIState = gameUIState;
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

        private void LateUpdate()
        {
            UpdateSlotDescription();
            if (_gameUIState == null)
                return;

            // 서버의 도착 좌표보다 이동 연출 위치를 따라가며 코너에서도 앞뒤 칸을 표시합니다.
            foreach (PlayerBoardInfo info in PlayerBoardInfos.Values)
            {
                PlayerPieceView piece = info.PlayerPiece;
                if (piece == null)
                    continue;
                bool isCaster = false;
                bool isAffected = false;
                foreach (var effect in _gameUIState.PersistentEffects)
                {
                    if (effect.BlockRadius <= 0)
                        continue;
                    PlayerPieceView caster = GetPlayerPiece(effect.PlayerId);
                    if (caster == null)
                        continue;
                    isCaster |= effect.PlayerId == info.PlayerId;
                    isAffected |= effect.PlayerId != info.PlayerId &&
                        effect.ContainsPosition(caster.VisualTilePosition, piece.VisualTilePosition);
                }
                piece.SetRangeEffectIndicators(isCaster, isAffected);
            }

            if (_tileObjects == null)
                return;
            foreach (TileObject tile in _tileObjects)
            {
                bool inRange = false;
                foreach (var effect in _gameUIState.PersistentEffects)
                {
                    PlayerPieceView caster = effect.BlockRadius > 0 ? GetPlayerPiece(effect.PlayerId) : null;
                    if (caster != null && effect.ContainsPosition(Mathf.RoundToInt(caster.VisualTilePosition), tile.TileIndex))
                    {
                        inRange = true;
                        break;
                    }
                }
                tile.SetEffectRangeVisible(inRange);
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

            BoardCenter = new Vector3(bounds.center.x, -0.24f, bounds.center.z);
            BoardTopHeight = bounds.max.y;
            // 바깥 레인 너머에도 주사위가 굴러갈 여유 공간을 둡니다.
            FieldSize = Mathf.Max(bounds.size.x, bounds.size.z) + 40f;

            GenerateTableEnvironment(bounds, trackLength);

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
                newPiece.Initialize(playerId, orderedPlayers[playerIndex].PlayerColor, _playerPieceClickAction);
                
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
                    // 네 개의 4×1 스트립이 꼭짓점의 4×4 영역을 빈틈없이 채웁니다.
                    _tileObjects[flatIndex].SetFootprint(GetTileWidth(tileIndex), tileSpacingX);
                    _tileObjects[flatIndex].Initialize(
                        playerId,
                        tileIndex,
                        slot,
                        _tileClickAction,
                        _trapHoverAction,
                        _trapExitAction);
                    // 짝수·홀수 칸에 미세한 명도 차이를 두어 긴 직선 구간에서도 칸 구분이 선명하게 보이도록 합니다.
                    Color baseLaneColor = laneColors[playerIndex];
                    float shade = (tileIndex & 1) == 0 ? 1.04f : 0.92f;
                    Color shadedColor = new(
                        Mathf.Clamp01(baseLaneColor.r * shade),
                        Mathf.Clamp01(baseLaneColor.g * shade),
                        Mathf.Clamp01(baseLaneColor.b * shade),
                        baseLaneColor.a);
                    _tileObjects[flatIndex].SetTileColor(shadedColor);
                }
            }
            IsReady = true;
        }
        
        // 같은 공통 칸 안에 플레이어별 가상 자리를 두어 함정과 선택 대상을 분리합니다.
        public Vector3 GetTileWorldPosition(int playerId, int tileIndex)
        {
            PlayerBoardInfo info = GetPlayerBoardInfo(playerId);
            if (info.IsEmpty)
                throw new InvalidOperationException($"Unknown player: {playerId}");

            return GetLaneWorldPosition(info.PlayerLine, tileIndex);
        }

        private static readonly string[] SectionGateTitles =
        {
            "START",
            "STAGE 2",
            "STAGE 3",
            "STAGE 4",
        };

        private void GenerateTableEnvironment(Bounds bounds, int trackLength)
        {
            var propBlock = new MaterialPropertyBlock();
            Vector3 center = new(bounds.center.x, 0f, bounds.center.z);
            float trackOuterSpan = Mathf.Max(bounds.size.x, bounds.size.z) + tileSpacingX * 2f;
            float innerCourtyardSpan = Mathf.Max(4f, Mathf.Min(bounds.size.x, bounds.size.z) - tileSpacingX * 6f);
            CourtyardSize = innerCourtyardSpan - 1.4f;

            // 1. 주사위 물리 경계와 일치하는 메인 테이블탑 매트 (Y 상단 = -0.24)
            SpawnBlock(
                "TableSurface",
                new Vector3(center.x, -0.36f, center.z),
                new Vector3(FieldSize, 0.24f, FieldSize),
                Quaternion.identity,
                new Color(0.18f, 0.22f, 0.30f),
                propBlock);

            // 2. 테이블 하단 받침대 (두께감 있는 보드판 베이스)
            SpawnBlock(
                "TableUnderBase",
                new Vector3(center.x, -0.85f, center.z),
                new Vector3(FieldSize + 2.4f, 0.74f, FieldSize + 2.4f),
                Quaternion.identity,
                new Color(0.11f, 0.13f, 0.19f),
                propBlock);

            // 3. 테이블 외곽 액자형 우드 프레임 + 골드 인레이 라인 (주사위 착지 영역 바깥쪽에 배치)
            const float rimWidth = 2.2f;
            const float rimHeight = 0.52f;
            float rimOffset = FieldSize * 0.5f + rimWidth * 0.5f - 0.2f;
            float rimLength = FieldSize + rimWidth * 2f - 0.4f;
            Color woodFrameColor = new(0.42f, 0.27f, 0.17f);
            Color goldTrimColor = new(0.92f, 0.75f, 0.32f);

            Vector3[] rimDirs = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
            foreach (Vector3 dir in rimDirs)
            {
                bool isZ = Mathf.Abs(dir.z) > 0.5f;
                Vector3 rimSize = isZ
                    ? new Vector3(rimLength, rimHeight, rimWidth)
                    : new Vector3(rimWidth, rimHeight, rimLength);
                Vector3 rimPos = new(center.x + dir.x * rimOffset, -0.22f, center.z + dir.z * rimOffset);
                SpawnBlock("TableRim", rimPos, rimSize, Quaternion.identity, woodFrameColor, propBlock);

                Vector3 trimPos = new(
                    center.x + dir.x * (FieldSize * 0.5f - 0.35f),
                    -0.232f,
                    center.z + dir.z * (FieldSize * 0.5f - 0.35f));
                Vector3 trimSize = isZ
                    ? new Vector3(FieldSize - 0.4f, 0.02f, 0.28f)
                    : new Vector3(0.28f, 0.02f, FieldSize - 0.4f);
                SpawnBlock("TableRimTrim", trimPos, trimSize, Quaternion.identity, goldTrimColor, propBlock);
            }

            // 네 모서리 범퍼 캡
            float[] signs = { -1f, 1f };
            foreach (float sx in signs)
            {
                foreach (float sz in signs)
                {
                    Vector3 capPos = new(center.x + sx * rimOffset, -0.18f, center.z + sz * rimOffset);
                    SpawnBlock("TableCornerCap", capPos, new Vector3(rimWidth + 0.5f, rimHeight + 0.1f, rimWidth + 0.5f),
                        Quaternion.identity, goldTrimColor, propBlock);
                }
            }

            // 4. 트랙 하부 보드 데크 & 골드 테두리 (트랙이 테이블 위에 얹힌 입체 보드판처럼 보이도록 구성)
            float deckOuter = trackOuterSpan + 1.6f;
            SpawnBlock(
                "TrackDeckBorder",
                new Vector3(center.x, -0.232f, center.z),
                new Vector3(deckOuter + 0.5f, 0.02f, deckOuter + 0.5f),
                Quaternion.identity,
                goldTrimColor * 0.9f,
                propBlock);
            SpawnBlock(
                "TrackDeckBase",
                new Vector3(center.x, -0.225f, center.z),
                new Vector3(deckOuter, 0.03f, deckOuter),
                Quaternion.identity,
                new Color(0.25f, 0.30f, 0.40f),
                propBlock);

            // 5. 보드 중앙 광장 & 나침반 엠블럼 아레나
            SpawnBlock(
                "CentralCourtyardOuter",
                new Vector3(center.x, -0.212f, center.z),
                new Vector3(innerCourtyardSpan, 0.03f, innerCourtyardSpan),
                Quaternion.identity,
                new Color(0.14f, 0.18f, 0.25f),
                propBlock);
            SpawnBlock(
                "CentralCourtyardFrame",
                new Vector3(center.x, -0.202f, center.z),
                new Vector3(innerCourtyardSpan - 0.8f, 0.025f, innerCourtyardSpan - 0.8f),
                Quaternion.identity,
                goldTrimColor * 0.85f,
                propBlock);
            SpawnBlock(
                "CentralCourtyardInner",
                new Vector3(center.x, -0.192f, center.z),
                new Vector3(innerCourtyardSpan - 1.4f, 0.03f, innerCourtyardSpan - 1.4f),
                Quaternion.identity,
                new Color(0.20f, 0.26f, 0.36f),
                propBlock);

            // 중앙 스타버스트(8각 별) 및 코너 포인트 장식
            float starSize = Mathf.Max(2.2f, innerCourtyardSpan * 0.42f);
            SpawnBlock(
                "CenterEmblemRingA",
                new Vector3(center.x, -0.175f, center.z),
                new Vector3(starSize, 0.03f, starSize),
                Quaternion.identity,
                goldTrimColor,
                propBlock);
            SpawnBlock(
                "CenterEmblemRingB",
                new Vector3(center.x, -0.172f, center.z),
                new Vector3(starSize, 0.032f, starSize),
                Quaternion.Euler(0f, 45f, 0f),
                new Color(0.28f, 0.62f, 0.78f),
                propBlock);
            SpawnBlock(
                "CenterEmblemCore",
                new Vector3(center.x, -0.162f, center.z),
                new Vector3(starSize * 0.58f, 0.04f, starSize * 0.58f),
                Quaternion.Euler(0f, 45f, 0f),
                new Color(0.96f, 0.88f, 0.64f),
                propBlock);

            // 중앙 대각선 라인 & 4방위 포인트 블록
            float diagLength = innerCourtyardSpan - 2.2f;
            SpawnBlock(
                "CenterCrossLineA",
                new Vector3(center.x, -0.18f, center.z),
                new Vector3(diagLength, 0.015f, 0.22f),
                Quaternion.identity,
                goldTrimColor * 0.75f,
                propBlock);
            SpawnBlock(
                "CenterCrossLineB",
                new Vector3(center.x, -0.18f, center.z),
                new Vector3(0.22f, 0.015f, diagLength),
                Quaternion.identity,
                goldTrimColor * 0.75f,
                propBlock);

            float innerCornerOffset = innerCourtyardSpan * 0.5f - 1.3f;
            for (int section = 0; section < 4; section++)
            {
                float sx = section is 1 or 2 ? 1f : -1f;
                float sz = section is 2 or 3 ? 1f : -1f;
                Vector3 jewelPos = new(center.x + sx * innerCornerOffset, -0.16f, center.z + sz * innerCornerOffset);
                SpawnBlock(
                    $"CourtyardCornerAccent_{section}",
                    jewelPos,
                    new Vector3(0.85f, 0.06f, 0.85f),
                    Quaternion.Euler(0f, 45f, 0f),
                    SectionColors[section],
                    propBlock);
            }

            // 6. 계단식 트랙 하부 교각(Bridge Pier) 및 코너 타워 받침대
            int stepsPerSide = trackLength / 4;
            for (int section = 0; section < 4; section++)
            {
                int cornerTile = section * stepsPerSide;
                Vector3 corner = GetSharedTileWorldPosition(cornerTile);
                Color sectionColor = SectionColors[section];
                float pillarHeight = Mathf.Max(0.12f, corner.y + 0.08f);
                float pillarCenterY = (corner.y - 0.24f) * 0.5f;
                float baseSpan = tileSpacingX * 4f;

                // 코너 메인 타워 기둥 + 상·하단 캡 몰딩
                SpawnBlock(
                    $"CornerTower_{section}",
                    new Vector3(corner.x, pillarCenterY, corner.z),
                    new Vector3(baseSpan + 0.16f, pillarHeight, baseSpan + 0.16f),
                    Quaternion.identity,
                    sectionColor * 0.72f,
                    propBlock);
                SpawnBlock(
                    $"CornerTowerBase_{section}",
                    new Vector3(corner.x, -0.19f, corner.z),
                    new Vector3(baseSpan + 0.55f, 0.10f, baseSpan + 0.55f),
                    Quaternion.identity,
                    sectionColor * 0.52f,
                    propBlock);
                SpawnBlock(
                    $"CornerTowerCapital_{section}",
                    new Vector3(corner.x, corner.y - 0.20f, corner.z),
                    new Vector3(baseSpan + 0.36f, 0.08f, baseSpan + 0.36f),
                    Quaternion.identity,
                    goldTrimColor * 0.9f,
                    propBlock);

                // 직선 구간 중간 교각 (공중에 떠 있는 트랙을 받쳐주는 아케이드 브릿지 기둥)
                for (int step = 3; step < stepsPerSide - 1; step += 3)
                {
                    int tileIndex = section * stepsPerSide + step;
                    Vector3 tilePos = GetSharedTileWorldPosition(tileIndex);
                    if (tilePos.y <= 0.05f)
                        continue;

                    Quaternion heading = GetHeading(tileIndex);
                    float pierHeight = tilePos.y + 0.08f;
                    float pierCenterY = (tilePos.y - 0.24f) * 0.5f;
                    SpawnBlock(
                        $"BridgePier_{tileIndex}",
                        new Vector3(tilePos.x, pierCenterY, tilePos.z),
                        new Vector3(tileSpacingX * 0.75f, pierHeight, baseSpan * 0.92f),
                        heading,
                        sectionColor * 0.58f,
                        propBlock);
                    SpawnBlock(
                        $"BridgePierFoot_{tileIndex}",
                        new Vector3(tilePos.x, -0.20f, tilePos.z),
                        new Vector3(tileSpacingX * 1.05f, 0.08f, baseSpan * 1.02f),
                        heading,
                         new Color(0.22f, 0.26f, 0.35f),
                        propBlock);
                }

                // 각 코너 구역 관문 게이트
                CreateGate(cornerTile, SectionGateTitles[section], sectionColor);
            }

            CreateGate(trackLength - 1, "FINISH", new Color(1f, 0.8f, 0.25f));
        }

        private MeshRenderer SpawnBlock(
            string objectName,
            Vector3 position,
            Vector3 scale,
            Quaternion rotation,
            Color color,
            MaterialPropertyBlock propBlock)
        {
            MeshRenderer block = Instantiate(fieldBasePrefab, position, rotation, boardParent);
#if UNITY_EDITOR
            block.name = objectName;
#endif
            block.transform.localScale = scale;
            block.GetPropertyBlock(propBlock);
            propBlock.SetColor("_BaseColor", color);
            propBlock.SetColor("_Color", color);
            block.SetPropertyBlock(propBlock);
            return block;
        }

        private void CreateGate(int tileIndex, string title, Color color)
        {
            if (sectionGatePrefab == null)
                return;
            var gate = Instantiate(sectionGatePrefab, GetSharedTileWorldPosition(tileIndex),
                GetHeading(tileIndex), boardParent);
            gate.transform.localScale = Vector3.one * (tileSpacingX / 0.8f);
            foreach (TMP_Text label in gate.GetComponentsInChildren<TMP_Text>())
                label.text = title;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            foreach (MeshRenderer renderer in gate.GetComponentsInChildren<MeshRenderer>())
                if (renderer.GetComponent<TMP_Text>() == null)
                    renderer.SetPropertyBlock(block);
        }

        private float GetTileWidth(int tileIndex) => tileIndex % (_boardService.TrackLength / 4) == 0
            ? tileSpacingX * 4f : tileSpacingX;

        private Vector3 GetLaneWorldPosition(int lane, int tileIndex)
        {
            float z = (lane - 1.5f) * tileSpacingX;
            return GetSharedTileWorldPosition(tileIndex) + GetTileRotation(tileIndex) * new Vector3(0f, 0f, z);
        }

        private Quaternion GetTileRotation(int tileIndex)
        {
            return GetHeading(tileIndex);
        }

        private Quaternion GetHeading(int tileIndex)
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
            float height = Mathf.Max(0f, stepHeight) * tileIndex;
            return side switch
            {
                0 => new Vector3(distance, height, 0f),
                1 => new Vector3(sideLength, height, distance),
                2 => new Vector3(sideLength - distance, height, sideLength),
                _ => new Vector3(0f, height, sideLength - distance),
            };
        }

        public Vector3 GetMovementWorldPosition(int playerId, float tilePosition)
        {
            tilePosition = Mathf.Clamp(tilePosition, 0f, _boardService.TrackLength - 1);
            int from = Mathf.FloorToInt(tilePosition);
            int to = Mathf.CeilToInt(tilePosition);
            Vector3 start = GetTileWorldPosition(playerId, from);
            Vector3 end = GetTileWorldPosition(playerId, to);
            float progress = tilePosition - from;
            if (Mathf.Approximately(start.y, end.y))
                return Vector3.Lerp(start, end, progress);

            // 단차 앞에서 먼저 올라선 뒤 이동해 꼭짓점 받침대를 관통하지 않습니다.
            // 인덱스를 역으로 보간하면 후진도 같은 경로를 따라 내려옵니다.
            Vector3 position = Vector3.Lerp(start, end, Mathf.Clamp01((progress - 0.35f) / 0.65f));
            position.y = Mathf.Lerp(start.y, end.y, Mathf.SmoothStep(0f, 1f, progress / 0.35f));
            position.y += Mathf.Sin(progress * Mathf.PI) * 0.15f;
            return position;
        }
    }
}
