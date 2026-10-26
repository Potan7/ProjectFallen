using Runtime.MainMenu;
using Runtime.Shared;
using UnityEngine;
using VContainer;
using VContainer.Unity;

public class MainMenuLifetimeScope : LifetimeScope
{
    [SerializeField] private MainMenuManager mainMenuManager;
    [SerializeField] private OptionsWindow optionsWindow;

    protected override void Configure(IContainerBuilder builder)
    {
        builder.RegisterComponent(mainMenuManager);
        builder.RegisterComponent(optionsWindow);
    }
}
