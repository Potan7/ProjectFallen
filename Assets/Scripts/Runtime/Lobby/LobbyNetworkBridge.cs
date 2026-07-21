using Eflatun.SceneReference;
using FishNet;
using FishNet.Managing.Scened;
using FishNet.Object;
using UnityEngine;

namespace Runtime.Lobby
{
    public class LobbyNetworkBridge : NetworkBehaviour
    {
        [Header("Lobby Settings")] [SerializeField]
        private SceneReference gameScene;
        
        [Server]
        public void LoadGameScene()
        {
            if (!IsServerInitialized)
            {
                Debug.LogWarning("[LobbyNetworkBridge] Only the server can initiate scene loading.");
                return;
            }

            if (gameScene == null)
            {
                Debug.LogError("[LobbyNetworkBridge] Game scene reference is not set.");
                return;
            }

            SceneLoadData loadData = new SceneLoadData(gameScene.Name);
            loadData.ReplaceScenes = ReplaceOption.All;
            InstanceFinder.SceneManager.LoadGlobalScenes(loadData);
        }
    }
}