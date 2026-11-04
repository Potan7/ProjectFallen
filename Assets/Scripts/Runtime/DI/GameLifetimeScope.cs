using Runtime.Game.Card;
using Runtime.Game.Board;
using Runtime.Game.GameFlow;
using Runtime.Game.Network;
using Runtime.Game.Presentation;
using Runtime.Game.UI.GamePlay;
using Runtime.Game.UI.Player;
using Runtime.Shared.Chat;
using Runtime.Shared;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Runtime.Game.Debugging;
#endif
using FishNet.Object;
using Potan.CoreUtils;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Runtime.DI
{
    /// <summary>
    /// VContainer의 DI 컨테이너 범위를 결정하는 LifetimeScope 컴포넌트입니다.
    /// 이 오브젝트가 속한 씬 범위 내에서 사용될 비즈니스 서비스들을 생성/등록하고,
    /// 씬 내의 콤포넌트들에 의존성을 주입(Injection)하는 허브 역할을 담당합니다.
    /// </summary>
    public class GameLifetimeScope : LifetimeScope
    {
        // 씬 내에 미리 생성되어 배치되어 있는 NetworkGameManager의 레퍼런스를 인스펙터에서 받아옵니다.
        [Header("Manager")]
        [SerializeField] private NetworkGameManager networkGameManager;
        [SerializeField] private NetworkObject networkPlayerPrefab;
        [SerializeField] private ChatNetworkManager chatNetworkManager;

        [Header("Game Settings")]
        [SerializeField] private int minimumPlayerCount = 2;
        [SerializeField] private BoardMapSettings boardMapSettings;
        
        [Header("UI")]
        [SerializeField] private GameUIView gameUIView;
        [SerializeField] private GameMenuView gameMenuView;
        [SerializeField] private OptionsWindow optionsWindow;
        [SerializeField] private DraftWindowView draftWindowView;
        [SerializeField] private GameResultView gameResultView;
        [SerializeField] private UICardTargetSelector uiCardTargetSelector;
        [SerializeField] private PlayerProfileContainerView playerProfileContainerView;
        [SerializeField] private ChatView chatView;
        [SerializeField] private GameChatController gameChatController;
        
        [Header("World")]
        [SerializeField] private BoardGeneratorView boardGeneratorView;
        [SerializeField] private CameraNavigationController cameraNavigationController;

        /// <summary>
        /// 의존성을 바인딩하고 컨테이너를 구축하기 위해 VContainer가 자동으로 호출하는 핵심 설정 메서드입니다.
        /// </summary>
        protected override void Configure(IContainerBuilder builder)
        {
            if (boardMapSettings == null)
                throw new System.InvalidOperationException("BoardMapSettings is not assigned.");

            DevLog.Log("[GameLifetimeScope] Configure is called! Registering services...");
            builder.Register(resolver =>
                new GameSessionSettings(
                    minimumPlayerCount,
                    resolver.Resolve<NetworkSession>().RoomSettings.CardResponseSeconds,
                    destroyCancellationToken,
                    resolver.Resolve<NetworkSession>()), Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.RegisterInstance(new GamePlayerSpawnSettings(networkPlayerPrefab));
            builder.RegisterInstance(boardMapSettings);
            
            // C# 클래스 등록
            builder.Register<IDiceService, DiceService>(Lifetime.Singleton);
            builder.Register<IGameFlowService, GameFlowService>(Lifetime.Singleton);
            builder.Register<IBoardService>(resolver => new BoardService(boardMapSettings,
                resolver.Resolve<NetworkSession>()), Lifetime.Singleton);
            builder.Register<BoardSlotResolver>(Lifetime.Singleton);
            builder.Register<ICardService>(resolver => new CardService(resolver.Resolve<ICardDatabase>(),
                resolver.Resolve<NetworkSession>()), Lifetime.Singleton);
            builder.Register<DraftService>(Lifetime.Singleton);
            builder.Register<ITrapRegistry, TrapRegistry>(Lifetime.Singleton);
            builder.Register<CardRuleServices>(Lifetime.Singleton);
            builder.Register<TrapTriggerResolver>(Lifetime.Singleton);
            builder.Register<ICardEffectResolver, CardEffectResolver>(Lifetime.Singleton);
            builder.Register<IPlayerMovementService, PlayerMovementService>(Lifetime.Singleton);
            builder.Register<IMovementPresentationDispatcher, MovementPresentationDispatcher>(Lifetime.Singleton);
            
            // 인터페이스 알아서 찾기
            builder.Register<CardDatabase>(Lifetime.Singleton).AsImplementedInterfaces();
            
            // 인터페이스 없는 C# 클래스 등록
            builder.Register<NetworkPlayerRegistry>(Lifetime.Singleton);
            builder.Register<MovementPresentationCoordinator>(Lifetime.Singleton);
            builder.Register<DiceTurnService>(Lifetime.Singleton);
            builder.Register<VictoryService>(Lifetime.Singleton);
            builder.Register<TurnFlowService>(Lifetime.Singleton);
            builder.Register<TurnStartService>(Lifetime.Singleton);
            builder.Register<NetworkGameStateBridge>(Lifetime.Singleton);
            builder.Register<LocalPlayerContext>(Lifetime.Singleton)
                .AsImplementedInterfaces()
                .AsSelf();
            builder.Register<ClientPlayerHandStore>(Lifetime.Singleton)
                .AsImplementedInterfaces()
                .AsSelf();
            builder.Register<CardResponseCoordinator>(Lifetime.Singleton);
            builder.Register<CardFlowService>(Lifetime.Singleton);
            builder.Register<GameLogService>(Lifetime.Singleton);
            builder.Register<PlayerStatisticsService>(Lifetime.Singleton);
            builder.Register<Phase2CardStateService>(Lifetime.Singleton);
            builder.Register<Phase3CardStateService>(Lifetime.Singleton);
            builder.Register<MovementRangeEffectService>(Lifetime.Singleton);
            builder.Register<Phase4CardStateService>(Lifetime.Singleton);
            builder.Register<Phase5CardStateService>(Lifetime.Singleton);
            builder.Register<ServerGameSessionService>(Lifetime.Singleton);
            builder.Register<ServerPlayerCommandService>(Lifetime.Singleton);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            builder.Register<ServerCheatCommandService>(Lifetime.Singleton);
#endif
            
            // UI MVP 적용
            builder.Register<GameUIState>(Lifetime.Singleton);
            builder.Register<CardUseVisualPresenter>(Lifetime.Singleton);
            builder.Register<BoardInteractionController>(Lifetime.Singleton)
                .AsSelf();
            
            // 모노 등록 (인터페이스 주입 지원 및 자기 자신 구체 타입도 함께 지원하도록 AsImplementedInterfaces & AsSelf 적용)
            builder.RegisterComponent(networkGameManager).AsImplementedInterfaces().AsSelf();
            builder.RegisterComponent(chatNetworkManager);
            builder.RegisterComponent(chatView);
            builder.RegisterComponent(gameChatController);
            builder.RegisterComponent(gameUIView);
            builder.RegisterComponent(gameMenuView);
            builder.RegisterComponent(optionsWindow);
            builder.RegisterComponent(draftWindowView);
            builder.RegisterComponent(gameResultView);
            builder.RegisterComponent(uiCardTargetSelector);
            builder.RegisterComponent(playerProfileContainerView);
            
            builder.RegisterComponent(boardGeneratorView);

            if (cameraNavigationController != null)
                builder.RegisterComponent(cameraNavigationController);
            
            // IStartable 등록
            builder.RegisterEntryPoint<GameUIPresenter>();
            builder.RegisterEntryPoint<PlayerProfilePresenter>();
            builder.RegisterEntryPoint<GameServerBootstrap>();
            builder.RegisterEntryPoint<ServerBotService>();
        }
    }
}
