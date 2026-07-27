using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Runtime.Game.Presentation;
using Runtime.Shared;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Runtime.Game.Board
{
    public class BoardGeneratorView : MonoBehaviour
    {
        [Header("Prefabs & Layouts")] 
        [SerializeField] private GameObject tilePrefab;
        [SerializeField] private PlayerPieceView playerPiecePrefab;
        
        [SerializeField] private Transform boardParent;
        [SerializeField] private float tileSpacingX = 1.2f;
        [SerializeField] private float trackSpacingY = 1.5f;

        private IBoardService _boardService;
        private IObjectResolver _container;
        private NetworkSession _networkSession;

        private readonly Dictionary<int, PlayerPieceView> _playerPieces = new();
        private readonly Dictionary<int, int> _playerLineIndices = new();

        [Inject]
        public void Construct(
            IBoardService boardService,
            IObjectResolver container,
            NetworkSession networkSession)
        {
            _boardService = boardService;
            _container = container;
            _networkSession = networkSession;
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
            PlayerInfo[] playerInfos = _networkSession.PlayerInfos;
            if (playerInfos == null || playerInfos.Length == 0)
                throw new InvalidOperationException("[BoardGeneratorView] 확정된 플레이어 로스터가 없습니다.");

            PlayerInfo[] orderedPlayers = (PlayerInfo[])playerInfos.Clone();
            Array.Sort(orderedPlayers, static (left, right) => left.PlayOrder.CompareTo(right.PlayOrder));

            _playerLineIndices.Clear();
            for (int lineIndex = 0; lineIndex < orderedPlayers.Length; lineIndex++)
            {
                int playerId = orderedPlayers[lineIndex].PlayerId;
                if (!_playerLineIndices.TryAdd(playerId, lineIndex))
                {
                    throw new InvalidOperationException(
                        $"[BoardGeneratorView] 중복된 PlayerId가 로스터에 존재합니다: {playerId}");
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

            var op = InstantiateAsync(tilePrefab, totalMapCount, boardParent, positions, rotations);
            await op;
            
            for (var playerIndex = 0; playerIndex < playerCount; playerIndex++)
            {
                int playerId = orderedPlayers[playerIndex].PlayerId;
                Vector3 pieceStartPos = GetTileWorldPosition(playerId, 0);
                PlayerPieceView newPiece = Instantiate(playerPiecePrefab, pieceStartPos, Quaternion.identity);
#if UNITY_EDITOR
                newPiece.name = $"Player_{playerId}";
#endif
                _container.InjectGameObject(newPiece.gameObject);
                newPiece.Initialize(playerId);
                
                _playerPieces[playerId] = newPiece;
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
            if (!_playerLineIndices.TryGetValue(playerId, out int lineIndex))
                throw new KeyNotFoundException($"[BoardGeneratorView] PlayerId {playerId}에 해당하는 라인이 없습니다.");

            float posX = tileIndex * tileSpacingX;
            float posY = -lineIndex * trackSpacingY; 
            return new Vector3(posX, posY, 0f);
        }

        public IReadOnlyCollection<PlayerPieceView> GetPlayerPieces() => _playerPieces.Values;
        public PlayerPieceView GetPlayerPieceView(int playerId) => _playerPieces.GetValueOrDefault(playerId);
    }
}
