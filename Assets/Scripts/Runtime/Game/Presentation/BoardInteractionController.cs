using System;
using Runtime.Game.Board;
using Runtime.Game.Presentation.PlayerPiece;
using Runtime.Game.UI.GamePlay;

namespace Runtime.Game.Presentation
{
    public sealed class BoardInteractionController
    {
        private readonly GameUIState _uiState;
        private readonly CameraNavigationController _cameraNavigationController;
        private IBoardTargetSelectionHandler _selectionHandler;

        public Action<TileObject> TileClickAction { get; }
        public Action<PlayerPieceView> PlayerPieceClickAction { get; }

        public BoardInteractionController(
            GameUIState uiState,
            CameraNavigationController cameraNavigationController)
        {
            _uiState = uiState;
            _cameraNavigationController = cameraNavigationController;

            // 모든 동적 View가 같은 델리게이트 인스턴스를 공유하도록 한 번만 생성합니다.
            TileClickAction = HandleTileClick;
            PlayerPieceClickAction = HandlePlayerPieceClick;
        }

        public void RegisterSelectionHandler(IBoardTargetSelectionHandler handler)
        {
            if (handler == null)
                throw new ArgumentNullException(nameof(handler));

            if (_selectionHandler != null &&
                !ReferenceEquals(_selectionHandler, handler))
            {
                throw new InvalidOperationException(
                    "[BoardInteractionController] A target selection handler is already registered.");
            }

            _selectionHandler = handler;
        }

        public void UnregisterSelectionHandler(IBoardTargetSelectionHandler handler)
        {
            if (ReferenceEquals(_selectionHandler, handler))
                _selectionHandler = null;
        }

        public void HandleTileClick(TileObject tile)
        {
            if (tile == null || _cameraNavigationController.WasDraggedThisPress)
                return;

            // 배치 모드에서는 잘못된 타일도 일반 포커스 클릭으로 넘기지 않습니다.
            if (_selectionHandler?.IsTileSelectionActive == true)
            {
                _selectionHandler.PrepareTileSelection(tile.PlayerId, tile.TileIndex);
                return;
            }

            _uiState.CameraTargetTransform.Value = tile.transform;
        }

        public void HandlePlayerPieceClick(PlayerPieceView playerPiece)
        {
            if (playerPiece == null || _cameraNavigationController.WasDraggedThisPress)
                return;

            // 말의 콜라이더가 아래 타일을 가리므로 현재 서 있는 타일 클릭으로 전달합니다.
            if (_selectionHandler?.IsTileSelectionActive == true)
            {
                _selectionHandler.PrepareTileSelection(
                    playerPiece.PlayerId,
                    playerPiece.CurrentTileIndex);
                return;
            }

            if (_selectionHandler?.IsPlayerSelectionActive == true)
            {
                _selectionHandler.PreparePlayerSelection(playerPiece.PlayerId);
                return;
            }

            _uiState.CameraTargetTransform.Value = playerPiece.transform;
        }
    }
}
