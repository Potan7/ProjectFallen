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
        private LobbyNetworkManager _networkManager;

        private bool _isServer;
        
        [Inject]
        public void Initialize(LobbyUIManager uiManager, LobbyNetworkManager networkManager)
        {
            _uiManager = uiManager;
            _networkManager = networkManager;

            _isServer = InstanceFinder.NetworkManager.IsServerStarted;

            _uiManager.OnStartButtonClicked
                .Subscribe(this, (_, man) =>
                {
                    man._uiManager.SetLoadingScreenActive(true);
                    if (!man._networkManager.LoadGameScene())
                        man._uiManager.SetLoadingScreenActive(false);
                })
                .AddTo(destroyCancellationToken);

            _uiManager.OnExitButtonClicked
                .Subscribe(this, (_, man) => { man._networkManager.ExitLobby(); })
                .AddTo(destroyCancellationToken);

            _uiManager.SetStartButtonActive(_isServer);

            DevLog.Log("LobbyManager initialized with UI and Network Bridge.", this);
        }
    }
}
