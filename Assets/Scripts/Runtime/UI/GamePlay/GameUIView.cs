using System;
using Cysharp.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Runtime.UI.GamePlay
{
    // 데이터를 UI에 업데이트하는 클래스
    public class GameUIView : MonoBehaviour
    {
        [Header("UI Elements")]
        [SerializeField] private TextMeshProUGUI playerIdText;
        [SerializeField] private TextMeshProUGUI currentPlayerIdText;
        [SerializeField] private TextMeshProUGUI diceResultText;
        [SerializeField] private Button rollDiceButton;

        public event Action OnRollDiceClicked;

        private int _playerId;

        private void Awake()
        {
            rollDiceButton.onClick.AddListener(() => OnRollDiceClicked?.Invoke());
        }

        public void UpdateTurnText(int playerId)
        {
            currentPlayerIdText.SetText(ZString.Format("Current Player: {0}", playerId));

            rollDiceButton.interactable = playerId == _playerId;
        }

        public void UpdateDiceResultText(int result)
        {
            diceResultText.SetText(ZString.Format("Dice: {0}", result));
        }

        public void SetPlayerId(int playerId)
        {
            _playerId = playerId;
            playerIdText.SetText(ZString.Format("Player ID: {0}", playerId));
        }
    }
}
