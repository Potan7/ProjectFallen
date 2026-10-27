using Runtime.Shared;
using Potan.CoreUtils;
using Runtime.Lobby;
using Runtime.Lobby.UI;
using Runtime.Shared.Chat;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Runtime.DI
{
    public class LobbyLifetimeScope : LifetimeScope
    {
        [SerializeField] private LobbyUIManager lobbyUIManager;
        [SerializeField] private LobbyNetworkManager lobbyNetworkManager;
        [SerializeField] private ChatNetworkManager chatNetworkManager;
        [SerializeField] private LobbyColorPicker colorPicker;
        
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterComponentInHierarchy<CardEncyclopediaWindow>();
            DevLog.Log("Configure is called! Registering services...", this);
            
            // Lobby 관련 서비스 등록
            builder.RegisterComponent(lobbyUIManager);
            builder.RegisterComponent(lobbyNetworkManager);
            builder.RegisterComponent(chatNetworkManager);
            builder.RegisterComponent(colorPicker);
        }
    }
}
