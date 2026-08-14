using System;
using System.Collections.Generic;
using System.Text;
using R3;
using Runtime.Game.GameFlow;
using Runtime.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Runtime.Game.UI.GamePlay
{
    public sealed class GameResultView : MonoBehaviour
    {
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private TextMeshProUGUI resultText;
        [SerializeField] private Button returnToLobbyButton;
        [SerializeField] private Button leaveRoomHostButton;
        [SerializeField] private Button leaveRoomUserButton;
        [SerializeField] private GameObject hostOnlyPanel;
        [SerializeField] private GameObject userOnlyPanel;

        public Observable<Unit> OnReturnToLobbyClicked =>
            returnToLobbyButton.onClick.AsObservable();
        
        public Observable<Unit> OnLeaveRoomClicked =>
            Observable.Merge(
                leaveRoomHostButton.onClick.AsObservable(),
                leaveRoomUserButton.onClick.AsObservable()
            );

        private void Awake()
        {
            RectTransform resultRect = resultText.rectTransform;
            resultRect.anchoredPosition = new Vector2(0f, 20f);
            resultRect.sizeDelta = new Vector2(760f, 480f);
            resultText.enableAutoSizing = true;
            resultText.fontSizeMin = 20f;
            resultText.fontSizeMax = 42f;
            resultText.fontStyle = FontStyles.Normal;

            resultPanel.SetActive(false);
            hostOnlyPanel.SetActive(false);
            userOnlyPanel.SetActive(false);
        }

        public void Show(
            bool isWinner,
            bool isHost,
            int winnerPlayerId,
            PlayerInfo[] players,
            IReadOnlyDictionary<int, PlayerStatisticsData> statistics)
        {
            resultText.SetText(BuildResultText(
                isWinner,
                winnerPlayerId,
                players,
                statistics));
            hostOnlyPanel.SetActive(isHost);
            userOnlyPanel.SetActive(!isHost);
            resultPanel.SetActive(true);
        }

        private static string BuildResultText(
            bool isWinner,
            int winnerPlayerId,
            PlayerInfo[] players,
            IReadOnlyDictionary<int, PlayerStatisticsData> statistics)
        {
            var text = new StringBuilder(isWinner ? "승리!" : "패배");
            if (players == null)
                return text.ToString();

            PlayerInfo[] orderedPlayers = (PlayerInfo[])players.Clone();
            Array.Sort(
                orderedPlayers,
                static (left, right) => left.PlayOrder.CompareTo(right.PlayOrder));

            for (int i = 0; i < orderedPlayers.Length; i++)
            {
                PlayerInfo player = orderedPlayers[i];
                statistics.TryGetValue(player.PlayerId, out PlayerStatisticsData value);
                text.Append("\n\nP").Append(i + 1).Append(' ')
                    .Append(player.PlayerName);
                if (player.PlayerId == winnerPlayerId)
                    text.Append(" [승자]");

                text.Append("\n전진 ").Append(value.ForwardDistance).Append("칸 · 후진 ")
                    .Append(value.BackwardDistance).Append("칸 · 카드 ")
                    .Append(value.CardsUsed).Append("회 · 감정표현 ")
                    .Append(value.EmotesUsed).Append("회");
            }

            return text.ToString();
        }
    }
}
