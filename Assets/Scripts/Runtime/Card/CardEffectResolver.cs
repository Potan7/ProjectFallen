using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Runtime.Board;
using Runtime.GameFlow;
using Runtime.Network;

namespace Runtime.Card
{
    /// <summary>
    /// 효과 스택 상에 적재되어 대기 중인 개별 카드 효과 정보입니다.
    /// </summary>
    public class PendingEffect
    {
        public int OwnerPlayerId;
        public int TargetPlayerId;
        public CardData Card;
        public bool IsCancelled;
    }

    /// <summary>
    /// 카드 데이터의 원자적 효과(Atomic Effect) 배열을 해석하고 실행 상태를 관리하는 스택 해결자 구현체입니다.
    /// </summary>
    public class CardEffectResolver : ICardEffectResolver
    {
        private readonly IBoardService _boardService;
        private readonly IGameFlowService _gameFlowService;
        private readonly INetworkGameManager _networkGameManager;
        
        // 카드 효과 체인을 관리할 LIFO 스택
        private readonly Stack<PendingEffect> _effectStack = new();
        
        // 인터럽트(카운터) 카드 입력 대기 타이머 제어용 Token
        private CancellationTokenSource _interruptCts;
        private const float InterruptWaitSeconds = 2.5f;

        public CardEffectResolver(
            IBoardService boardService,
            IGameFlowService gameFlowService,
            INetworkGameManager networkGameManager)
        {
            _boardService = boardService;
            _gameFlowService = gameFlowService;
            _networkGameManager = networkGameManager;
        }

        public async UniTask PlayCardAsync(int ownerPlayerId, int targetPlayerId, CardData cardData)
        {
            _effectStack.Clear();
            
            // 1. 최초 시전된 카드를 스택에 push
            PushToStack(ownerPlayerId, targetPlayerId, cardData);

            // 2. 다른 플레이어들이 끼어들 카드(카운터 등) 수집 대기
            await WaitForInterruptsAsync();

            // 3. 체인에 등록된 카드 효과를 역순으로 최종 해결
            await ResolveStackAsync();
        }

        public void PushInterruptCard(int interruptPlayerId, CardData interruptCardData)
        {
            Debug.Log($"[CardEffectResolver] Interrupt Card Played! Player: {interruptPlayerId}, Card: {interruptCardData.cardName}");
            
            // 인터럽트 카드의 타겟은 스택의 최상단에 있는 이전 시전자에게 자동으로 지정
            int targetId = _effectStack.Count > 0 ? _effectStack.Peek().OwnerPlayerId : interruptPlayerId;
            
            PushToStack(interruptPlayerId, targetId, interruptCardData);

            // 카운터 카드가 유효하게 발동했으므로, 기존 대기 타이머를 리셋하고 다시 처음부터 대기 시작 (체인 추가)
            _interruptCts?.Cancel();
        }

        private void PushToStack(int ownerId, int targetId, CardData card)
        {
            var pending = new PendingEffect
            {
                OwnerPlayerId = ownerId,
                TargetPlayerId = targetId,
                Card = card,
                IsCancelled = false
            };
            _effectStack.Push(pending);
        }

        private async UniTask WaitForInterruptsAsync()
        {
            while (true)
            {
                _interruptCts = new CancellationTokenSource();
                try
                {
                    // TODO: 네트워크 매니저를 통해 모든 클라이언트에 카운터 타이머 연출 트리거 브로드캐스트
                    Debug.Log($"[CardEffectResolver] Interrupt Window Open for {InterruptWaitSeconds} seconds...");
                    
                    await UniTask.Delay(TimeSpan.FromSeconds(InterruptWaitSeconds), cancellationToken: _interruptCts.Token);
                    
                    // 타이머 완료 시 대기 종료
                    break;
                }
                catch (OperationCanceledException)
                {
                    // 새로운 인터럽트가 쌓여 타이머가 취소되면 루프를 돌며 다시 타이머 개시
                    Debug.Log("[CardEffectResolver] Interrupt timer reset because a new interrupt card was played.");
                }
                finally
                {
                    _interruptCts.Dispose();
                    _interruptCts = null;
                }
            }
            Debug.Log("[CardEffectResolver] Interrupt Window Closed.");
        }

        private async UniTask ResolveStackAsync()
        {
            Debug.Log($"[CardEffectResolver] Start resolving effect stack. Chain count: {_effectStack.Count}");

            while (_effectStack.Count > 0)
            {
                var current = _effectStack.Pop();
                if (current.IsCancelled)
                {
                    Debug.Log($"[CardEffectResolver] Card '{current.Card.cardName}' (by Player {current.OwnerPlayerId}) is canceled and skipped.");
                    continue;
                }

                Debug.Log($"[CardEffectResolver] Resolving Card '{current.Card.cardName}' by Player {current.OwnerPlayerId}");

                // 카드 내에 리스트업 된 원자적 효과(Composite)들을 순차 처리
                foreach (var effect in current.Card.effects)
                {
                    if (effect == null) continue;

                    switch (effect.actionType)
                    {
                        // 1. 체인 및 흐름 조작용 액션(Counter, Redirect, Reflect)을 먼저 가로채서 처리
                        case ActionType.Counter:
                        {
                            if (_effectStack.Count > 0)
                            {
                                var targetEffect = _effectStack.Peek();
                                targetEffect.IsCancelled = true;
                                Debug.Log($"[CardEffectResolver] Counter Action: Canceled next pending card in stack: '{targetEffect.Card.cardName}'");
                            }
                            else
                            {
                                Debug.LogWarning("[CardEffectResolver] Counter action triggered but no cards are pending in stack.");
                            }
                            continue;
                        }
                        case ActionType.Redirect:
                        {
                            if (_effectStack.Count > 0)
                            {
                                var targetEffect = _effectStack.Peek();
                                int newTarget = EvaluateTarget(current.OwnerPlayerId, current.TargetPlayerId, effect.targetType);
                                targetEffect.TargetPlayerId = newTarget;
                                Debug.Log($"[CardEffectResolver] Redirect Action: Changed target of '{targetEffect.Card.cardName}' to Player {newTarget}");
                            }
                            continue;
                        }
                        case ActionType.Reflect:
                        {
                            if (_effectStack.Count > 0)
                            {
                                var targetEffect = _effectStack.Peek();
                                targetEffect.TargetPlayerId = targetEffect.OwnerPlayerId;
                                Debug.Log($"[CardEffectResolver] Reflect Action: Redirected '{targetEffect.Card.cardName}' target back to its Owner (Player {targetEffect.OwnerPlayerId})");
                            }
                            continue;
                        }
                    }

                    // 2. 일반 물리/상태 변경 액션 실행
                    int finalTargetId = EvaluateTarget(current.OwnerPlayerId, current.TargetPlayerId, effect.targetType);
                    int calculatedValue = EvaluateValue(current.OwnerPlayerId, finalTargetId, effect.valueSource, effect.constantValue);

                    await ExecuteActionAsync(current.OwnerPlayerId, finalTargetId, effect.actionType, calculatedValue);
                }
            }
            
            Debug.Log("[CardEffectResolver] Resolve stack completed.");
        }

        private int EvaluateTarget(int ownerId, int targetId, TargetType targetType)
        {
            switch (targetType)
            {
                case TargetType.Self:
                    return ownerId;
                case TargetType.SelectedPlayer:
                    return targetId;
                // TODO: 꼴찌, 1등, 전체 등 상세 타겟 조회 기능 개발 시 실제 구현 연동
                case TargetType.LowestPositionPlayer:
                case TargetType.HighestPositionPlayer:
                case TargetType.AllPlayers:
                case TargetType.AllExceptSelf:
                default:
                    return targetId;
            }
        }

        private int EvaluateValue(int ownerId, int targetId, ValueSourceType valueSource, int constantValue)
        {
            switch (valueSource)
            {
                case ValueSourceType.Constant:
                    return constantValue;
                // TODO: 실제 런타임 데이터(플레이어 위치, 패 개수, 롤 결과) 바인딩 연동
                case ValueSourceType.MyCurrentTileIndex:
                case ValueSourceType.TargetHandCardCount:
                case ValueSourceType.LastDiceResult:
                default:
                    return constantValue;
            }
        }

        private async UniTask ExecuteActionAsync(int ownerId, int targetId, ActionType action, int value)
        {
            Debug.Log($"[CardEffectResolver] Applying Action '{action}' on Player {targetId} (Value: {value})");
            
            // TODO: 각 서비스(IBoardService, INetworkGameManager 등) 연동을 통한 실제 룰 적용 개발
            switch (action)
            {
                case ActionType.Move:
                    // 예시: 보드 인덱스 조율
                    break;
                case ActionType.DrawCard:
                    // 드로우 처리
                    break;
                case ActionType.DiscardCard:
                    // 디스카드 처리
                    break;
                case ActionType.StealCard:
                    // 패 스틸 처리
                    break;
                case ActionType.SwapHand:
                    // 패 스왑 처리
                    break;
                case ActionType.ApplyBuff:
                    // 상태 이상(행동 제한 등) 처리
                    break;
            }

            await UniTask.Yield();
        }
    }
}
