using Runtime.MainMenu;
using UnityEngine;
using VContainer;
using VContainer.Unity;

public class MainMenuLifetimeScope : LifetimeScope
{
    [SerializeField] private MainMenuManager mainMenuManager;

    protected override void Configure(IContainerBuilder builder)
    {
        builder.RegisterComponent(mainMenuManager);
    }
}
