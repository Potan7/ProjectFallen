using System;
using Runtime.Presentation;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Runtime.Board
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

        [Inject]
        public void Construct(IBoardService boardService, IObjectResolver container)
        {
            _boardService = boardService;
            _container = container;
        }

        private void Start()
        {
            GenerateBoard();
        }

        private void GenerateBoard()
        {
            int playerCount = 2;
            int trackLength = _boardService.TrackLength;
            
            for (int player = 0; player < playerCount; player++)
            {
                // 타일 생성
                for (int tile = 0; tile < trackLength; tile++)
                {
                    Vector3 spawnPos = GetTileWorldPosition(player, tile);
                    GameObject newTile = Instantiate(tilePrefab, spawnPos, Quaternion.identity, transform);
                    #if UNITY_EDITOR
                    newTile.name = $"Tile_P{player}_{tile}";
                    #endif
                }
                
                // 플레이어 생성
                Vector3 pieceStartPos = GetTileWorldPosition(player, 0);
                PlayerPieceView newPiece = Instantiate(playerPiecePrefab, pieceStartPos, Quaternion.identity);
                #if UNITY_EDITOR
                newPiece.name = $"Player_{player}";
                #endif

                _container.InjectGameObject(newPiece.gameObject);
                
                newPiece.Initialize(player);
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
    }
}