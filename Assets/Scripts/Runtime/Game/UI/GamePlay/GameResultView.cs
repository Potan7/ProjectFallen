using System;
using R3;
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
            resultPanel.SetActive(false);
            hostOnlyPanel.SetActive(false);
            userOnlyPanel.SetActive(false);
        }

        public void Show(bool isWinner, bool isHost)
        {
            // 이후 승패별 연출은 게임 HUD를 건드리지 않고 이 View 안에서 확장합니다.
            resultText.SetText(isWinner ? "승리!" : "패배");
            // returnToLobbyButton.gameObject.SetActive(isHost);
            // waitingForHostText.gameObject.SetActive(!isHost);
            // if (!isHost)
            //     waitingForHostText.SetText("방장이 로비로 돌아갈 때까지 기다려 주세요.");
            
            
            hostOnlyPanel.SetActive(isHost);
            userOnlyPanel.SetActive(!isHost);
            
            resultPanel.SetActive(true);
        }
    }
}
