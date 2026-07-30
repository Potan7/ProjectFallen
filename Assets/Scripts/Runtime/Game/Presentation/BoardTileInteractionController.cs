using System;
using Runtime.Game.Board;
using Runtime.Game.UI.GamePlay;

namespace Runtime.Game.Presentation
{
    public sealed class BoardTileInteractionController : IBoardTileClickHandler
    {
        private readonly GameUIState _uiState;
        private readonly CameraNavigationController _cameraNavigationController;
        private IBoardTileSelectionHandler _tileSelectionHandler;

        public BoardTileInteractionController(
            GameUIState uiState,
            CameraNavigationController cameraNavigationController)
        {
            _uiState = uiState;
            _cameraNavigationController = cameraNavigationController;
        }

        public void RegisterTileSelectionHandler(IBoardTileSelectionHandler handler)
        {
            if (handler == null)
                throw new ArgumentNullException(nameof(handler));

            if (_tileSelectionHandler != null &&
                !ReferenceEquals(_tileSelectionHandler, handler))
            {
                throw new InvalidOperationException(
                    "[BoardTileInteractionController] A tile selection handler is already registered.");
            }

            _tileSelectionHandler = handler;
        }

        public void UnregisterTileSelectionHandler(IBoardTileSelectionHandler handler)
        {
            if (ReferenceEquals(_tileSelectionHandler, handler))
                _tileSelectionHandler = null;
        }

        public void HandleTileClick(TileObject tile)
        {
            if (tile == null || _cameraNavigationController.WasDraggedThisPress)
                return;

            // 배치 모드에서는 잘못된 타일도 일반 포커스 클릭으로 넘기지 않습니다.
            if (_tileSelectionHandler?.IsTileSelectionActive == true)
            {
                _tileSelectionHandler.PrepareTileSelection(tile.PlayerId, tile.TileIndex);
                return;
            }

            _uiState.CameraTargetTransform.Value = tile.transform;
        }
    }
}
