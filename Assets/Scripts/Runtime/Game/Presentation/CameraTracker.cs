using System;
using Cysharp.Threading.Tasks;
using R3;
using Runtime.Game.Board;
using Runtime.Game.UI.GamePlay;
using Unity.Cinemachine;
using UnityEngine;
using VContainer;

namespace Runtime.Game.Presentation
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
                    Transform targetTransform = tracker._view.GetPlayerPieceView(id)?.transform;
                    tracker.cinemachineCamera.Target.TrackingTarget = targetTransform;
                })
                .AddTo(destroyCancellationToken);

            _uiState.CameraTargetTransform
                .Subscribe(this, (trans, tracker) =>
                {
                    tracker.cinemachineCamera.Target.TrackingTarget = trans;
                })
                .AddTo(destroyCancellationToken);
            
            UnityEngine.Debug.Log("Camera Tracker initialized");
        }
    }
}