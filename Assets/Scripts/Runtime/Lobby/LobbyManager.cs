using Cysharp.Threading.Tasks;
using FishNet;
using FishNet.Managing.Scened;
using Potan.CoreUtils;
using R3;
using Runtime.Lobby.UI;
using UnityEngine;
using VContainer;

namespace Runtime.Lobby
{
    public class LobbyManager : MonoBehaviour
    {
        private LobbyUIManager _uiManager;
        private LobbyNetworkBridge _networkManager;
        
        [Inject]
        public void Initialize(LobbyUIManager uiManager, LobbyNetworkBridge networkManager)
        {
            _uiManager = uiManager;
            _networkManager = networkManager;

            _uiManager.OnStartButtonClicked
                .Subscribe(this, (_, man) =>
                {
                    man._networkManager.LoadGameScene();
                })
                .AddTo(destroyCancellationToken);
            
            DevLog.Log("LobbyManager initialized with UI and Network Bridge.", this);
        }
    }
}