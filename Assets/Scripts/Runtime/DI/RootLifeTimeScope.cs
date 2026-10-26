using Runtime.Shared;
using Runtime.Shared.Input;
using VContainer;
using VContainer.Unity;

namespace Runtime.DI
{
    /// <summary>
    /// NetworkManager의 자식으로 붙어 있는 RootLifeTimeScope는 게임 전체에서 공유되는 싱글톤 서비스를 등록하는 역할을 합니다.
    /// </summary>
    public class RootLifeTimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterEntryPoint<GameOptionsService>().AsSelf();
            builder.Register<NetworkSession>(Lifetime.Singleton);
            builder.Register<PlayerControlRegistry>(Lifetime.Singleton);
            builder.Register<GameLaunchCoordinator>(Lifetime.Singleton);
            builder.Register<CardCatalogService>(Lifetime.Singleton)
                .AsImplementedInterfaces()
                .AsSelf();
            builder.Register<InputSystemManager>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
        }
    }
}
