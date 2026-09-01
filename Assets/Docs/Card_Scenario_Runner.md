# 카드 시나리오 러너

로컬 호스트 게임에서 치트 콘솔을 열고 다음 명령으로 실행한다.

```text
scenario move_card_basic
scenario target_move_cancelled
scenario backward_trap_trigger
scenario phase1_all
scenario phase2_all
scenario phase3_all
scenario phase4_all
```

시나리오는 `Assets/Resources/CardScenarios/<name>.json`에 둔다. 실행 시 서버가 진행 중인 드래프트를 닫고, 모든 손패와 함정을 초기화한 뒤 JSON 상태를 적용한다. 실제 `CardFlowService`와 네트워크 브로드캐스트를 사용하므로 카드 소비, 카운터, 이동 연출, 함정과 승리 판정까지 기존 게임 경로를 통과한다.

완료 후 치트 콘솔에는 상태 초기화, 플레이어별 초기값, 카드와 카운터 사용, 주사위 결과, 최종 위치·손패 검증 과정이 순서대로 출력된다. 카드와 카운터 사이에는 연출 확인을 위한 0.6초 대기가 적용되며 일반 게임 속도에는 영향을 주지 않는다.

`phase1_all`은 1단계 카드 5종의 독립 시나리오를 차례로 초기화·실행하고 마지막에 전체 PASS/FAIL을 출력한다. 개별 확인은 `phase1_kidnap`, `phase1_classic_trap`, `phase1_reverse_direction`, `phase1_no_choice`, `phase1_dead_cat`을 실행한다.

`phase2_all`은 2단계 카드 5종의 독립 시나리오 6개(도박 적중/실패 분리)를 실행한다. 히히 못가의 `nextTurn.dice`는 3개 주사위 합을 고정하고, 도박의 `selection.number`는 예측값을 지정한다.

`phase3_all`은 3단계 카드 5종을, `phase4_all`은 죄수의 딜레마 3개 결과와 홀짝 타일 적중/실패를 실행한다. 4단계 시나리오의 `choice`는 액션 플레이어 선택(`0`: 협력/짝수, `1`: 배신/홀수), `targetChoice`는 죄수의 딜레마 대상 선택, `miniGameDice`는 홀짝 판정용 서버 주사위를 고정한다.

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

`draft` 액션은 `선택권 없음`처럼 자동 드래프트 상태가 설정된 플레이어의 다음 드래프트를 서버에서 즉시 실행한다.
