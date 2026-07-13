using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using R3;
using Runtime.Board;
using Runtime.Network;
using Runtime.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Runtime.UI.GamePlay
{
    public class CardTargetSelector : MonoBehaviour
    {
        [SerializeField] private Button leftButton;
        [SerializeField] private Button rightButton;
        [SerializeField] private Button confirmButton;
        [SerializeField] private TextMeshProUGUI targetPlayerNameText;
        [SerializeField] private GameObject selectorPanel;

        private GameUIState _uiState;
        private BoardGeneratorView _boardGenerator;

        private readonly List<PlayerPieceView> _playerPieces = new();
        private int _currentTargetIndex = 0;
        private bool _isSelectorActive = false;
        
        private UniTaskCompletionSource<int> _selectionTcs;
        private CancellationTokenSource _selectionCts;
        
        [Inject]
        public void Construct(GameUIState uiState, BoardGeneratorView boardGenerator)
        {
            _uiState = uiState;
            _boardGenerator = boardGenerator;
        }

        private void Awake()
        {
            leftButton.onClick.AddListener(OnLeftButtonClicked);
            rightButton.onClick.AddListener(OnRightButtonClicked);
            confirmButton.onClick.AddListener(OnConfirmButtonClicked);
            
            selectorPanel.SetActive(false);
        }

        public async UniTask<int> SelectAsync(CancellationToken cancellationToken = default)
        {
            if (_isSelectorActive)
            {
                Cancel();
            }

            // BoardGeneratorView에서 이미 생성해둔 PlayerPieceView들을 다이렉트로 가져와 정렬합니다.
            _playerPieces.Clear();
            _playerPieces.AddRange(_boardGenerator.GetPlayerPieces());
            _playerPieces.Sort((a, b) => a.PlayerId.CompareTo(b.PlayerId));

            if (_playerPieces.Count <= 0)
            {
                throw new InvalidOperationException("No player pieces available for selection.");
            }

            _isSelectorActive = true;
            
            // 현재 활성화된 턴인 플레이어 ID의 인덱스로 초기 위치 설정
            int currentTurnPlayerId = _uiState.CurrentTurnPlayerId.CurrentValue;
            int startIdx = -1;
            for (int i = 0; i < _playerPieces.Count; i++)
            {
                if (_playerPieces[i].PlayerId == currentTurnPlayerId)
                {
                    startIdx = i;
                    break;
                }
            }
            _currentTargetIndex = startIdx >= 0 ? startIdx : 0;

            _selectionTcs = new UniTaskCompletionSource<int>();
            _selectionCts = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                destroyCancellationToken
            );
            
            selectorPanel.SetActive(true);
            UpdatePlayer();

            try
            {
                await using (_selectionCts.Token.RegisterWithoutCaptureExecutionContext(Cancel))
                {
                    return await _selectionTcs.Task;
                }
            }
            finally
            {
                EndSelection();
            }
        }

        public void Cancel()
        {
            if (!_isSelectorActive)
            {
                return;
            }

            _selectionTcs?.TrySetCanceled();
        }

        public void SelectByPlayerId(int playerId)
        {
            int index = -1;
            for (int i = 0; i < _playerPieces.Count; i++)
            {
                if (_playerPieces[i].PlayerId == playerId)
                {
                    index = i;
                    break;
                }
            }
            if (index == -1)
            {
                Debug.LogError($"Player with ID {playerId} not found in selection list.");
                return;
            }

            _currentTargetIndex = index;
            UpdatePlayer();
        }

        private void EndSelection()
        {
            _isSelectorActive = false;
            
            _selectionCts?.Dispose();
            _selectionCts = null;
            _selectionTcs = null;
            
            _uiState.CameraTargetTransform.Value = _boardGenerator.GetPlayerPieceView(_uiState.CurrentTurnPlayerId.CurrentValue).transform; 
            
            selectorPanel.SetActive(false);
        }

        private void OnLeftButtonClicked()
        {
            _currentTargetIndex = (_currentTargetIndex - 1 + _playerPieces.Count) % _playerPieces.Count;
            UpdatePlayer();
        }

        private void OnRightButtonClicked()
        {
            _currentTargetIndex = (_currentTargetIndex + 1) % _playerPieces.Count;
            UpdatePlayer();
        }

        private void UpdatePlayer()
        {
            if (_currentTargetIndex < 0 || _currentTargetIndex >= _playerPieces.Count)
            {
                Debug.LogError($"Target index {_currentTargetIndex} is out of bounds.");
                return;
            }

            PlayerPieceView playerPiece = _playerPieces[_currentTargetIndex];

            // TODO: Update the UI to show the selected player's name
            targetPlayerNameText.SetText(ZString.Format("Target Player: {0}", playerPiece.PlayerId));
            _uiState.CameraTargetTransform.Value = playerPiece.transform;
        }

        private void OnConfirmButtonClicked()
        {
            if (!_isSelectorActive)
            {
                return;
            }

            _selectionTcs.TrySetResult(_playerPieces[_currentTargetIndex].PlayerId);
        }

    }
}