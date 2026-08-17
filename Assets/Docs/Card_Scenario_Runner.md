# 카드 시나리오 러너

로컬 호스트 게임에서 치트 콘솔을 열고 다음 명령으로 실행한다.

```text
scenario move_card_basic
scenario target_move_cancelled
scenario backward_trap_trigger
```

시나리오는 `Assets/Resources/CardScenarios/<name>.json`에 둔다. 실행 시 서버가 진행 중인 드래프트를 닫고, 모든 손패와 함정을 초기화한 뒤 JSON 상태를 적용한다. 실제 `CardFlowService`와 네트워크 브로드캐스트를 사용하므로 카드 소비, 카운터, 이동 연출, 함정과 승리 판정까지 기존 게임 경로를 통과한다.

## 형식

```json
{
  "name": "설명",
  "turnPlayerId": 0,
  "players": [
    { "playerId": 0, "position": 2, "hand": ["core:move_card"] },
    { "playerId": 1, "position": 5, "hand": [] }
  ],
  "actions": [
    { "type": "useCard", "playerId": 0, "card": "core:move_card" },
    { "type": "nextTurn" },
    { "type": "roll", "playerId": 1, "dice": 6 }
  ],
  "expect": {
    "turnPlayerId": 1,
    "winnerPlayerId": -1,
    "players": [
      { "playerId": 0, "position": 4, "handCount": 0 }
    ]
  }
}
```

`useCard`의 대상 선택이 필요하면 `selection`을 추가한다.

```json
"selection": { "playerId": 1, "tileIndex": 5 }
```

카운터는 해당 `useCard` 액션에 순서대로 선언한다.

```json
"counters": [
  { "playerId": 1, "card": "core:cancel_any_card" }
]
```

`expect.players`의 각 항목은 `position`과 `handCount`를 검증한다. 필요하면 `hasCards`와 `missingCards`도 사용할 수 있다. `roll`은 시나리오가 다음 액션을 계속 실행할 수 있도록 자동으로 턴을 넘기지 않는다. 턴 전환은 `nextTurn`으로 명시한다.
