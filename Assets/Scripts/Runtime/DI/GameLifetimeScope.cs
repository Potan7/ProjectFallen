using ProjectFallen.Runtime.GameFlow;
using ProjectFallen.Runtime.Network;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace ProjectFallen.Runtime.DI
{
    /// <summary>
    /// VContainer의 DI 컨테이너 범위를 결정하는 LifetimeScope 컴포넌트입니다.
    /// 이 오브젝트가 속한 씬 범위 내에서 사용될 비즈니스 서비스들을 생성/등록하고,
    /// 씬 내의 콤포넌트들에 의존성을 주입(Injection)하는 허브 역할을 담당합니다.
    /// </summary>
    public class GameLifetimeScope : LifetimeScope
    {
        // 씬 내에 미리 생성되어 배치되어 있는 NetworkGameManager의 레퍼런스를 인스펙터에서 받아옵니다.
        [SerializeField] private NetworkGameManager networkGameManager;

        /// <summary>
        /// 의존성을 바인딩하고 컨테이너를 구축하기 위해 VContainer가 자동으로 호출하는 핵심 설정 메서드입니다.
        /// </summary>
        protected override void Configure(IContainerBuilder builder)
        {
            Debug.Log("[GameLifetimeScope] Configure is called! Registering services...");

            // ----------------------------------------------------
            // 1. 순수 C# 도메인 서비스 등록 (Lifetime.Singleton)
            // ----------------------------------------------------
            
            // IDiceService 인터페이스 요청 시, DiceService 단일 객체(Singleton)를 생성 및 반환합니다.
            builder.Register<IDiceService, DiceService>(Lifetime.Singleton);
            
            // IGameFlowService 인터페이스 요청 시, GameFlowService 단일 객체를 반환합니다.
            builder.Register<IGameFlowService, GameFlowService>(Lifetime.Singleton);

            // ----------------------------------------------------
            // 2. 씬 상에 이미 존재하는 MonoBehaviour 컴포넌트 등록
            // ----------------------------------------------------
            if (networkGameManager != null)
            {
                // 인스펙터 상에 드래그하여 등록한 networkGameManager를 DI 컨테이너에 매핑해 줍니다.
                // 이를 통해 다른 스크립트에서 [Inject] private NetworkGameManager 를 선언했을 때 정상 주입이 가능합니다.
                builder.RegisterComponent(networkGameManager);
            }
            else
            {
                // 씬에 컴포넌트가 배치되었으나 인스펙터 할당이 누락되었을 경우 경고를 띄웁니다.
                Debug.LogWarning("[GameLifetimeScope] NetworkGameManager is not assigned in the inspector!");
            }
        }
    }
}
