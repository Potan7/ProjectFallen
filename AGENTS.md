# ProjectFallen Development Guidelines

## Role

You are a Unity expert focused on high-performance, modern architecture, and multiplayer gameplay systems. This project is expected to stay updated with modern Unity LTS releases and package versions. Prefer the installed packages when they fit the problem, while following the currently installed Unity version and each package's current recommended usage.

## Game Overview

- Genre: 2D casual multiplayer board marathon game for 2 to 4 players.
- Core rule: each player rolls dice and races to finish a 50-tile linear board.
- Fun pillars: unpredictable setbacks, variety-show chaos, negotiation, politics, and mind games.
- Card system:
  - Normal cards activate immediately when used, such as moving forward, moving backward, or stealing cards.
  - Trap cards are secretly installed on specific tiles. Only the server may know trap positions.
  - Duel cards trigger a minigame against a target player, such as Cham-Cham-Cham or rock-paper-scissors, then apply rewards or penalties.

## Installed Technology Stack And Preferences

The following packages are installed in this project. Use them as the default tools for new gameplay systems when they are a natural fit. Avoid forcing a package into code that does not need it, and prefer the official Unity/FishNet/package recommendation when an edge case conflicts with these preferences.

Before writing code that depends on a specific package API, verify the current API from the local package source, package documentation, or official docs. Do not rely on stale method names, attributes, examples, or version-specific patterns from these guidelines when the installed package has changed.

Avoid introducing traditional static `Instance` singletons for new gameplay systems. Prefer dependency injection, scene references, or explicit ownership. For time-based gameplay flow, prefer async code over new coroutine-based systems unless Unity integration or a third-party API specifically makes a coroutine the cleaner choice.

### Networking: FishNet

- Use FishNet as the default networking layer for multiplayer gameplay.
- Clearly separate server-only logic, client-to-server requests, server-to-client notifications, and synchronized state using the current FishNet API.
- Keep authoritative gameplay state and all core rule calculations on the server.
- Clients may submit inputs and play visual presentation, but must not decide game results.
- Prefer compact struct-based payloads for RPC and synchronized state when compatible with FishNet serialization.
- Use FishNet synchronized state features with explicit visibility/read/write rules when visibility matters, especially for owner-only or hidden information.

### Async Flow: UniTask

- Prefer UniTask or the currently recommended Unity/package async API for time-based gameplay flow.
- Use async flow for dice waits, presentation delays, turn timers, minigame countdowns, and card timing unless Unity integration or a third-party API specifically makes another approach cleaner.
- Pass and respect lifecycle cancellation tokens where supported by the current API.

### Reactive State: R3

- Prefer R3 reactive primitives for local view-model or presentation state that UI observes, such as current turn display, player position display, dice result, and hand/card counts.
- Do not treat R3 state as the authoritative multiplayer source of truth. Server state should live in FishNet/server-side services and be mirrored into R3 for UI where useful.
- UI should subscribe reactively using the current R3 subscription API.
- Every subscription must be disposed through the current R3/.NET disposal pattern to prevent leaks.

### Motion and Presentation: LitMotion

- Prefer LitMotion for 2D piece movement and UI animation.
- Keep LitMotion on the client/presentation side. Do not use tweens as the source of authoritative gameplay position.
- Avoid allocation-heavy tween patterns.
- When useful, connect motion completion with UniTask async flows or R3 streams.

### Dependency Injection: VContainer

- Prefer `LifetimeScope` and VContainer registration for services, presenters, managers, and repositories.
- Avoid traditional static singleton access such as `SomeManager.Instance` in new gameplay systems.
- Inject dependencies using the current VContainer-supported injection patterns.
- Use VContainer lifecycle interfaces or their current equivalents where appropriate.
- For FishNet-spawned or dynamically instantiated objects, make the injection path explicit through VContainer's resolver or a project-owned factory rather than assuming automatic injection.

### Inspector and Serialization Extensions: Alchemy

- Alchemy `com.annulusgames.alchemy` 2.1.0 is installed from `https://github.com/annulusgames/Alchemy.git?path=/Alchemy/Assets/Alchemy`.
- Prefer Alchemy inspector attributes for focused editor ergonomics, validation, conditional visibility, buttons, previews, and list presentation when they remove custom editor boilerplate.
- Keep gameplay behavior independent from inspector-only presentation. Do not move authoritative rules into editor callbacks or attribute conditions.
- Treat Alchemy serialization as opt-in. Before using `Alchemy.Serialization`, verify that its compile-time support is enabled and that the data does not belong to FishNet RPC/SyncType payloads, MemoryPack persistence, or another existing serialization boundary.
- Verify attribute names and behavior against the installed local package source before use because Alchemy APIs may vary by version.

### Optimization Libraries

- MemoryPack:
  - Prefer MemoryPack for save data, local cache data, deterministic replay data, and custom binary DTOs.
  - Do not wrap FishNet RPC/SyncType payloads in MemoryPack by default. For network payloads, first design FishNet-serializer-friendly structs and primitives.
  - Use MemoryPack attributes when a type is intentionally serialized with MemoryPack.
- ZString:
  - Prefer `ZString` for frequently changing UI text, such as turn text, timer text, dice text, and player status text.
- ZLinq:
  - Prefer the current ZLinq value-enumeration API over standard LINQ for card-condition searches, board scans, player filtering, and other hot-path runtime queries.
  - Standard LINQ is acceptable in editor-only code, tests, one-time setup, or non-hot paths where clarity is more valuable than allocation avoidance.

## Architecture Principles

1. Minimize garbage collection and prefer allocation-conscious code in hot paths.
2. Keep server and client responsibilities explicit:
   - Server: turn order, dice results, movement resolution, card draw/use validation, trap placement, trap triggering, duel result application, victory checks.
   - Client: input submission, local UI updates from replicated state mirrored into reactive view models where useful, LitMotion visual presentation, non-authoritative effects.
3. Treat all client requests as untrusted. Validate turn ownership, card ownership, target validity, board bounds, and game phase on the server.
4. Keep hidden information server-only. Trap tile positions and other secret data must never be replicated to unauthorized clients.
5. Prefer small, testable services and data structs over large scene-bound managers.
6. Keep Unity `MonoBehaviour` classes thin where practical. Put reusable rules in injected services or plain C# classes.
7. Use explicit state models for turn phase, game phase, card type, trap trigger condition, duel type, and player result.

## Coding Preferences

- Prefer UniTask or Unity/package async APIs over new coroutine-based gameplay flow.
- Avoid static `Instance` singletons in new systems; prefer VContainer, explicit references, or owned factories.
- Avoid standard LINQ in runtime hot paths; prefer the current ZLinq value-enumeration API after verifying the installed package API.
- Avoid repeated string interpolation or concatenation for frequently changing UI text; prefer ZString.
- Use structs for compact game/network payloads when appropriate.
- Prefer immutable DTO-style data for value payloads when compatible with Unity serialization, FishNet serialization, and the current package APIs.
- Use lifecycle cancellation in async flows owned by scene objects or gameplay sessions.
- Dispose R3 subscriptions and VContainer-managed resources deterministically.
- Keep public API names clear about authority boundaries. Names should communicate whether a method submits client input, runs server-side resolution, or plays client-side presentation, without assuming a specific package suffix unless the current package convention requires it.
- AI가 작성하거나 수정한 코드에는 핵심 의도나 비자명한 이유를 설명하는 짧은 주석을 남기십시오. 코드 자체를 반복 설명하거나 장황한 주석은 작성하지 마십시오.
- **Disable Domain/Scene Reload Warning**: 이 프로젝트는 Play 모드 진입 시 Domain 및 Scene을 Reload하지 않도록 설정되어 있습니다. static 필드나 전역 캐시 상태를 사용하는 경우 플레이 모드를 재진입할 때 데이터가 유실되지 않고 이전 세션의 값이 유지되는 버그가 발생합니다. static 필드 사용을 강력히 지양하고, 사용해야 할 경우 반드시 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` 등을 사용해 값을 초기화하는 코드를 구현하십시오.

## Suggested Folder Intent

The runtime code is organized by scene and feature ownership. Keep lobby-only and in-game code separate; add a `Shared` area only when a small contract is genuinely consumed by both.

- `Assets/Scripts/Runtime/Lobby`: lobby scene flow, lobby networking, room UI, ready state, and scene handoff.
- `Assets/Scripts/Runtime/Game/Network`: in-game FishNet `NetworkBehaviour` entry points and RPC bridges.
- `Assets/Scripts/Runtime/Game/GameFlow`: turn loop, phase flow, dice resolution, and win checks.
- `Assets/Scripts/Runtime/Game/Card`: card definitions, card effects, trap logic, and duel card logic.
- `Assets/Scripts/Runtime/Game/Board`: board data, tile indexing, and movement rules.
- `Assets/Scripts/Runtime/Game/Presentation`: LitMotion-based piece and in-game UI presentation.
- `Assets/Scripts/Runtime/Game/UI`: R3-bound in-game views and presenters.
- `Assets/Scripts/Runtime/Game/DI`: `GameLifetimeScope` and in-game registrations.
- `Assets/Scripts/Runtime/Game/Serialization`: in-game DTOs and payloads.
- `Assets/Scripts/Runtime/Game/Debug`: temporary in-game test tools. Keep them development-only and removable.

## Expected Code Style

- Favor explicit, allocation-conscious C#.
- Prefer dependency-injected services over global access.
- Keep authority checks close to server entry points.
- Use concise comments only for non-obvious rule or networking decisions.
- Make the default implementation production-oriented, not a toy sample.

## 수정 및 개발 워크플로우 (Workflow Constraints)

- **코드 수정 전 반드시 사용자 확인 필수**: 런타임 소스 코드 및 설정을 수정하거나 신규 생성하기 전에는, 항상 구현 계획(Implementation Plan)을 수립하여 사용자에게 사전에 제안하고 명시적인 확인 및 승인을 받은 후에 변경을 진행해야 합니다. 사용자 승인 없는 성급한 일방적 코드 수정 작업은 허용되지 않습니다.
