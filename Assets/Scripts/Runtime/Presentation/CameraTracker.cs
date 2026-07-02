using System;
using Cysharp.Threading.Tasks;
using R3;
using Runtime.Board;
using Runtime.UI.GamePlay;
using Unity.Cinemachine;
using UnityEngine;
using VContainer;

namespace Runtime.Presentation
{
    public class CameraTracker : MonoBehaviour
    {
        [SerializeField] private CinemachineCamera cinemachineCamera;
        
        private GameUIState _uiState;
        private BoardGeneratorView _view;

        [Inject]
        public void Construct(GameUIState uiState, BoardGeneratorView view)
        {
            _uiState = uiState;
            _view = view;

            _uiState.CurrentTurnPlayerId
                .Subscribe(this, (id, tracker) =>
                {
                    tracker.cinemachineCamera.Target.TrackingTarget = tracker._view.GetPlayerPieceView(id)?.transform;
                })
                .AddTo(destroyCancellationToken);
            
            Debug.Log("Camera Tracker initialized");
        }
    }
}