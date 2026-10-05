using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using R3;
using Runtime.Game.Board;
using Runtime.Game.Card;
using Runtime.Game.Network;
using Runtime.Game.Presentation;
using Runtime.Game.Presentation.PlayerPiece;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;
using VContainer;

namespace Runtime.Game.UI.GamePlay
{
    public class UICardTargetSelector : MonoBehaviour, IBoardTargetSelectionHandler
    {
        [SerializeField] private Button leftButton;
        [SerializeField] private Button rightButton;
        [SerializeField] private Button confirmButton;
        [SerializeField] private TextMeshProUGUI targetPlayerNameText;
        [SerializeField] private GameObject selectorPanel;
        [Header("Common Choice")]
        [FormerlySerializedAs("prisonersDilemmaPanel")]
        [SerializeField] private GameObject choicePanel;
        [FormerlySerializedAs("cooperateButton")]
        [SerializeField] private Button firstChoiceButton;
        [FormerlySerializedAs("betrayButton")]
        [SerializeField] private Button secondChoiceButton;

        private GameUIState _uiState;
        private BoardGeneratorView _boardGenerator;
        private BoardInteractionController _boardInteractionController;

        private readonly List<PlayerPieceView> _playerPieces = new();
        private int _currentTargetIndex = 0;
        private int _selectionItemCount;
        private int _selectedTrackPlayerId;
        private int _minimumNumber;
        private bool _isSelectorActive = false;
        private SelectionMode _selectionMode;
        private Transform _tileSelectionFocus;
        
        private UniTaskCompletionSource<int> _selectionTcs;
        private UniTaskCompletionSource<BoardTileSelection> _tileSelectionTcs;
        private CancellationTokenSource _selectionCts;

        private enum SelectionMode
        {
            Player,
            Tile,
            Number,
            Phase4Choice,
        }
        
        [Inject]
        public void Construct(
            GameUIState uiState,
            BoardGeneratorView boardGenerator,
            BoardInteractionController boardInteractionController)
        {
            _uiState = uiState;
            _boardGenerator = boardGenerator;
            _boardInteractionController = boardInteractionController;
            _boardInteractionController.RegisterSelectionHandler(this);
        }

        public bool IsPlayerSelectionActive =>
            _isSelectorActive && _selectionMode == SelectionMode.Player;

        public bool IsTileSelectionActive =>
            _isSelectorActive && _selectionMode == SelectionMode.Tile;

        private void Awake()
        {
            leftButton.onClick.AddListener(OnLeftButtonClicked);
            rightButton.onClick.AddListener(OnRightButtonClicked);
            confirmButton.onClick.AddListener(OnConfirmButtonClicked);
            firstChoiceButton.onClick.AddListener(OnFirstChoiceButtonClicked);
            secondChoiceButton.onClick.AddListener(OnSecondChoiceButtonClicked);

            var focusObject = new GameObject("CardTileSelectionFocus");
            _tileSelectionFocus = focusObject.transform;
            _tileSelectionFocus.SetParent(transform, false);
            focusObject.SetActive(false);
            
            selectorPanel.SetActive(false);
            choicePanel.SetActive(false);
        }

        private void OnDestroy()
        {
            _boardInteractionController?.UnregisterSelectionHandler(this);
            leftButton?.onClick.RemoveListener(OnLeftButtonClicked);
            rightButton?.onClick.RemoveListener(OnRightButtonClicked);
            confirmButton?.onClick.RemoveListener(OnConfirmButtonClicked);
            firstChoiceButton?.onClick.RemoveListener(OnFirstChoiceButtonClicked);
            secondChoiceButton?.onClick.RemoveListener(OnSecondChoiceButtonClicked);
        }

        public async UniTask<int> SelectAsync(
            int excludedPlayerId = -1,
            CancellationToken cancellationToken = default)
        {
            if (_isSelectorActive)
            {
                Cancel();
            }

            // BoardGeneratorView에서 이미 생성해둔 PlayerPieceView들을 다이렉트로 가져와 정렬합니다.
            _playerPieces.Clear();
            var allPlayerBoardInfos = _boardGenerator.PlayerBoardInfos;
            foreach (var playerBoardInfo in allPlayerBoardInfos.Values)
            {
                if (playerBoardInfo.PlayerPiece != null &&
                    playerBoardInfo.PlayerPiece.PlayerId != excludedPlayerId)
                {
                    _playerPieces.Add(playerBoardInfo.PlayerPiece);
                }
            }
            // _playerPieces.AddRange(_boardGenerator.GetPlayerPieces());
            _playerPieces.Sort((a, b) => a.PlayerId.CompareTo(b.PlayerId));

            if (_playerPieces.Count <= 0)
            {
                throw new InvalidOperationException("No player pieces available for selection.");
            }

            _isSelectorActive = true;
            _selectionMode = SelectionMode.Player;
            _selectionItemCount = _playerPieces.Count;
            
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

        public async UniTask<BoardTileSelection> SelectTileAsync(
            CancellationToken cancellationToken = default)
        {
            if (_isSelectorActive)
                Cancel();

            _isSelectorActive = true;
            _selectionMode = SelectionMode.Tile;
            _selectionItemCount = 0;
            _selectedTrackPlayerId = -1;
            _currentTargetIndex = -1;

            _tileSelectionTcs = new UniTaskCompletionSource<BoardTileSelection>();
            _selectionCts = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                destroyCancellationToken);

            selectorPanel.SetActive(true);
            targetPlayerNameText.SetText("Select a tile");

            try
            {
                await using (_selectionCts.Token.RegisterWithoutCaptureExecutionContext(Cancel))
                {
                    return await _tileSelectionTcs.Task;
                }
            }
            finally
            {
                EndSelection();
            }
        }

        public async UniTask<int> SelectNumberAsync(
            int minimum,
            int maximum,
            CancellationToken cancellationToken = default)
        {
            if (_isSelectorActive)
                Cancel();
            if (minimum > maximum)
                throw new ArgumentOutOfRangeException(nameof(minimum));

            _isSelectorActive = true;
            _selectionMode = SelectionMode.Number;
            _minimumNumber = minimum;
            _selectionItemCount = maximum - minimum + 1;
            _currentTargetIndex = 0;
            _selectionTcs = new UniTaskCompletionSource<int>();
            _selectionCts = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                destroyCancellationToken);
            selectorPanel.SetActive(true);
            UpdateNumber();

            try
            {
                await using (_selectionCts.Token.RegisterWithoutCaptureExecutionContext(Cancel))
                    return await _selectionTcs.Task;
            }
            finally
            {
                EndSelection();
            }
        }

        public async UniTask<int> SelectChoiceAsync(
            Phase4ChoicePrompt prompt,
            CancellationToken cancellationToken = default)
        {
            if (_isSelectorActive)
                Cancel();

            _isSelectorActive = true;
            _selectionMode = SelectionMode.Phase4Choice;
            _selectionItemCount = 2;
            _currentTargetIndex = 0;
            _minimumNumber = (int)prompt;
            _selectionTcs = new UniTaskCompletionSource<int>();
            _selectionCts = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                destroyCancellationToken);
            SetChoiceLabels(prompt);
            choicePanel.SetActive(true);

            try
            {
                await using (_selectionCts.Token.RegisterWithoutCaptureExecutionContext(Cancel))
                    return await _selectionTcs.Task;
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

            if (_selectionMode == SelectionMode.Tile)
                _tileSelectionTcs?.TrySetCanceled();
            else
                _selectionTcs?.TrySetCanceled();
        }

        public void SelectByPlayerId(int playerId)
        {
            if (!IsPlayerSelectionActive)
                return;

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
                UnityEngine.Debug.LogError($"Player with ID {playerId} not found in selection list.");
                return;
            }

            _currentTargetIndex = index;
            UpdatePlayer();
        }

        public void PreparePlayerSelection(int playerId)
        {
            // 말 클릭은 후보와 포커스만 바꾸고 확인 버튼에서 최종 확정합니다.
            SelectByPlayerId(playerId);
        }

        public void PrepareTileSelection(int playerId, int tileIndex)
        {
            if (!IsTileSelectionActive)
                return;

            PlayerBoardInfo boardInfo = _boardGenerator.GetPlayerBoardInfo(playerId);
            if (boardInfo.IsEmpty ||
                tileIndex < 0 ||
                tileIndex >= boardInfo.TileSpan.Length)
            {
                return;
            }

            // 클릭한 타일을 후보로 저장하고 확인 전까지 포커스만 이동합니다.
            _selectedTrackPlayerId = playerId;
            _selectionItemCount = boardInfo.TileSpan.Length;
            _currentTargetIndex = tileIndex;
            UpdateTile();
        }

        private void EndSelection()
        {
            _isSelectorActive = false;
            
            _selectionCts?.Dispose();
            _selectionCts = null;
            _selectionTcs = null;
            _tileSelectionTcs = null;

            if (_tileSelectionFocus != null)
                _tileSelectionFocus.gameObject.SetActive(false);
            
            PlayerPieceView currentPlayer = _boardGenerator.GetPlayerPiece(
                _uiState.CurrentTurnPlayerId.CurrentValue);
            if (currentPlayer != null)
                _uiState.CameraTargetTransform.Value = currentPlayer.transform;
            
            selectorPanel.SetActive(false);
            choicePanel.SetActive(false);
        }

        private void OnFirstChoiceButtonClicked()
        {
            if (_isSelectorActive && _selectionMode == SelectionMode.Phase4Choice)
            {
                _selectionTcs?.TrySetResult(0);
            }
        }

        private void OnSecondChoiceButtonClicked()
        {
            if (_isSelectorActive && _selectionMode == SelectionMode.Phase4Choice)
            {
                _selectionTcs?.TrySetResult(1);
            }
        }

        private void OnLeftButtonClicked()
        {
            if (_selectionItemCount <= 0)
                return;

            _currentTargetIndex = (_currentTargetIndex - 1 + _selectionItemCount) % _selectionItemCount;
            UpdateSelection();
        }

        private void OnRightButtonClicked()
        {
            if (_selectionItemCount <= 0)
                return;

            _currentTargetIndex = (_currentTargetIndex + 1) % _selectionItemCount;
            UpdateSelection();
        }

        private void UpdateSelection()
        {
            if (_selectionMode == SelectionMode.Tile)
            {
                UpdateTile();
                return;
            }

            if (_selectionMode == SelectionMode.Number)
            {
                UpdateNumber();
                return;
            }

            UpdatePlayer();
        }

        private void UpdatePlayer()
        {
            if (_currentTargetIndex < 0 || _currentTargetIndex >= _playerPieces.Count)
            {
                UnityEngine.Debug.LogError($"Target index {_currentTargetIndex} is out of bounds.");
                return;
            }

            PlayerPieceView playerPiece = _playerPieces[_currentTargetIndex];

            // TODO: Update the UI to show the selected player's name
            targetPlayerNameText.SetText(ZString.Format("Target Player: {0}", playerPiece.PlayerId));
            _uiState.CameraTargetTransform.Value = playerPiece.transform;
        }

        private void UpdateTile()
        {
            if (_currentTargetIndex < 0 || _currentTargetIndex >= _selectionItemCount)
            {
                UnityEngine.Debug.LogError($"Target tile {_currentTargetIndex} is out of bounds.");
                return;
            }

            targetPlayerNameText.SetText(ZString.Format(
                "Player {0} / Tile {1}",
                _selectedTrackPlayerId,
                _currentTargetIndex));

            _tileSelectionFocus.position = _boardGenerator.GetTileWorldPosition(
                _selectedTrackPlayerId,
                _currentTargetIndex);
            _tileSelectionFocus.gameObject.SetActive(true);
            _uiState.CameraTargetTransform.Value = _tileSelectionFocus;
        }

        private void UpdateNumber()
        {
            targetPlayerNameText.SetText(ZString.Format(
                "주사위 예측: {0}",
                _minimumNumber + _currentTargetIndex));
        }

        private void SetChoiceLabels(Phase4ChoicePrompt prompt)
        {
            (string title, string rules, string firstChoice, string secondChoice) = prompt switch
            {
                Phase4ChoicePrompt.PrisonersDilemma => (
                    "죄수의 딜레마",
                    "상대도 지금 선택하고 있습니다.\n두 사람의 선택이 끝날 때까지 비밀로 유지됩니다.\n\n둘 다 협력    +2 / +2\n한 명만 배신  +4 / -3\n둘 다 배신    -2 / -2\n\n10초 안에 선택하지 않으면 협력합니다.",
                    "협력",
                    "배신"),
                Phase4ChoicePrompt.OddEven => (
                    "홀짝 선택",
                    "주사위 결과의 홀짝을 예측하세요.\n\n적중  +3칸 이동 및 카드 1장 획득\n실패  -2칸 이동 및 카드 1장 버림\n\n10초 안에 선택하지 않으면 짝수를 선택합니다.",
                    "짝수",
                    "홀수"),
                Phase4ChoicePrompt.PotatoDirection => (
                    "병든 감자",
                    "이동 방향을 선택하세요. 도착한 칸의 함정은 발동합니다.",
                    "-1칸 후퇴",
                    "+1칸 전진"),
                _ => throw new ArgumentOutOfRangeException(nameof(prompt), prompt, null),
            };

            choicePanel.transform.Find("Title").GetComponent<TextMeshProUGUI>().SetText(title);
            choicePanel.transform.Find("Rules").GetComponent<TextMeshProUGUI>().SetText(rules);
            firstChoiceButton.GetComponentInChildren<TextMeshProUGUI>(true).SetText(
                firstChoice);
            secondChoiceButton.GetComponentInChildren<TextMeshProUGUI>(true).SetText(
                secondChoice);
        }

        private void OnConfirmButtonClicked()
        {
            if (!_isSelectorActive)
                return;

            if (_selectionMode == SelectionMode.Tile)
            {
                if (_selectedTrackPlayerId < 0 ||
                    _currentTargetIndex < 0 ||
                    _currentTargetIndex >= _selectionItemCount)
                {
                    return;
                }

                // 확인 버튼에서만 저장된 타일 후보를 최종 선택으로 완료합니다.
                _tileSelectionTcs?.TrySetResult(
                    new BoardTileSelection(
                        _selectedTrackPlayerId,
                        _currentTargetIndex));
                return;
            }

            if (_selectionMode == SelectionMode.Number)
            {
                _selectionTcs?.TrySetResult(_minimumNumber + _currentTargetIndex);
                return;
            }

            if (_selectionMode == SelectionMode.Phase4Choice)
            {
                _selectionTcs?.TrySetResult(_currentTargetIndex);
                return;
            }

            int playerId = _playerPieces[_currentTargetIndex].PlayerId;
            _selectionTcs?.TrySetResult(playerId);
        }

    }
}
