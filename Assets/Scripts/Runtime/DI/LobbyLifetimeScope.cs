using Potan.CoreUtils;
using Runtime.Lobby;
using Runtime.Lobby.UI;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Runtime.DI
{
    public class LobbyLifetimeScope : LifetimeScope
    {
        [SerializeField] private LobbyUIManager lobbyUIManager;
        [SerializeField] private LobbyNetworkManager lobbyNetworkManager;
        
        protected override void Configure(IContainerBuilder builder)
        {
            DevLog.Log("Configure is called! Registering services...", this);
            
            // Lobby 관련 서비스 등록
            builder.RegisterComponent(lobbyUIManager);
            builder.RegisterComponent(lobbyNetworkManager);
        }
    }
}