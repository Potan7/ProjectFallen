using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Runtime.Game.Presentation;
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
        [SerializeField] private float tileSpacingX = 1.2f;
        [SerializeField] private float trackSpacingY = 1.5f;

        private IBoardService _boardService;
        private IObjectResolver _container;

        private readonly Dictionary<int, PlayerPieceView> _playerPieces = new();

        [Inject]
        public void Construct(IBoardService boardService, IObjectResolver container)
        {
            _boardService = boardService;
            _container = container;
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
            // 훗날 외부에서 수정할 데이터
            int playerCount = 2;
            int trackLength = _boardService.TrackLength;
            
            // 맵 미리 생성하기
            int totalMapCount = playerCount * trackLength;
            Quaternion[] rotations = new Quaternion[totalMapCount];
            Array.Fill(rotations, Quaternion.identity);
            
            Vector3[] positions = new Vector3[totalMapCount];
            int index = 0;

            for (var player = 0; player < playerCount; player++)
            {
                for (var tile = 0; tile < trackLength; tile++)
                {
                    positions[index] = GetTileWorldPosition(player, tile);
                    index++;
                }
            }

            var op = InstantiateAsync(tilePrefab, totalMapCount, transform, positions, rotations);
            await op;
            
            for (var player = 0; player < playerCount; player++)
            {
                Vector3 pieceStartPos = GetTileWorldPosition(player, 0);
                PlayerPieceView newPiece = Instantiate(playerPiecePrefab, pieceStartPos, Quaternion.identity);
#if UNITY_EDITOR
                newPiece.name = $"Player_{player}";
#endif
                _container.InjectGameObject(newPiece.gameObject);
                newPiece.Initialize(player);
                
                _playerPieces[player] = newPiece;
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
            float posX = tileIndex * tileSpacingX;
            float posY = -playerId * trackSpacingY; 
            return new Vector3(posX, posY, 0f);
        }

        public IReadOnlyCollection<PlayerPieceView> GetPlayerPieces() => _playerPieces.Values;
        public PlayerPieceView GetPlayerPieceView(int playerId) => _playerPieces.GetValueOrDefault(playerId);
    }
}