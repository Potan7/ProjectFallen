# 카드 시나리오 러너

3인 로컬 호스트 게임에서 치트 콘솔을 열고 다음 명령으로 실행한다.

```text
scenario all
scenario move_card_basic
scenario target_move_cancelled
scenario backward_trap_trigger
scenario phase1_all
scenario phase2_all
scenario phase3_all
scenario phase4_all
scenario phase5_all
```

`scenario all`은 기본 이동·카운터·카드 강탈과 1~5단계의 **32개 시나리오**를 순서대로 실행하고 통합 PASS/FAIL을 출력한다. 각 시나리오는 상태를 초기화해 독립적으로 검증하며, 빨간 버튼 승리는 마지막에 실행한다. 모든 개별 시나리오도 이제 3인 기준이다. 실행 중 카드 대응·드래프트·주사위 입력을 직접 조작하지 않는다.

시나리오는 `Assets/Resources/CardScenarios/<name>.json`에 둔다. 실행 시 서버가 진행 중인 드래프트를 닫고, 모든 손패와 함정을 초기화한 뒤 JSON 상태를 적용한다. 실제 `CardFlowService`와 네트워크 브로드캐스트를 사용하므로 카드 소비, 카운터, 이동 연출, 함정과 승리 판정까지 기존 게임 경로를 통과한다.

완료 후 치트 콘솔에는 상태 초기화, 플레이어별 초기값, 카드와 카운터 사용, 주사위 결과, 최종 위치·손패 검증 과정이 순서대로 출력된다. 카드와 카운터 사이에는 연출 확인을 위한 0.6초 대기가 적용되며 일반 게임 속도에는 영향을 주지 않는다.

`phase1_all`은 1단계 카드 5종의 독립 시나리오를 차례로 초기화·실행하고 마지막에 전체 PASS/FAIL을 출력한다. 개별 확인은 `phase1_kidnap`, `phase1_classic_trap`, `phase1_reverse_direction`, `phase1_no_choice`, `phase1_dead_cat`을 실행한다.

`phase2_all`은 2단계 카드 5종의 독립 시나리오 6개(도박 적중/실패 분리)를 실행한다. 히히 못가의 `nextTurn.dice`는 3개 주사위 합을 고정하고, 도박의 `selection.number`는 예측값을 지정한다.

`phase3_all`은 3단계 카드 5종을, `phase4_all`은 죄수의 딜레마 3개 결과와 홀짝 타일 적중/실패를 실행한다. 4단계 시나리오의 `choice`는 액션 플레이어 선택(`0`: 협력/짝수, `1`: 배신/홀수), `targetChoice`는 죄수의 딜레마 대상 선택, `miniGameDice`는 홀짝 판정용 서버 주사위를 고정한다.

## 형식

`phase5_all`은 **3인 로컬 호스트 게임**에서 대공황 손패 교체(빈 손패 포함), 병든 감자의 전진/후퇴, 무법지대의 즉시 행동 제한 해제·다음 턴 손패 5장 교체, 빨간 버튼의 납치 해제·5턴 승리를 검사한다. 병든 감자 방향은 `selection.number`에 `-1` 또는 `1`을 지정한다.

와일드 카드는 일반 드래프트에 섞지 않는다. 보라색 와일드 획득 타일을 밟으면 서버가 `wild_only` 풀에서 무작위로 1장을 지급한다. 기본 맵은 와일드 타일 3개를 고른 간격으로 배치하며, `BoardMapSettings` Inspector의 `Wild Tile Count`로 개수를 조절한다. `Wild Draw`의 가중치는 사용하지 않는다. 치트 콘솔의 `give core:great_depression`, `give core:lawless_zone`, `give core:big_red_button`으로도 지급해 테스트한다. 빨간 버튼은 시작 칸에서만 사용할 수 있고, 사용 후 모든 플레이어의 턴 전환마다 1씩 줄어든다. 이미 시작 칸에 있던 타인은 다시 도착해야 해제할 수 있다. 무법지대는 다음 자기 턴부터 드래프트 대신 5장을 받으며, 사용 즉시 행동 카드 제한이 해제된다.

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

무작위 대상에게 함정을 복사하는 수난이대는 두 상대가 복사 위치를 밟은 뒤 `expect.totalHandCount`로 전체 손패 합계를 검사한다. 3인 턴 순환에 맞춰 히히 못가의 대기 액션도 조정되어 있다.

와일드 획득 타일은 출발·결승을 제외한 이동 구간에 지정한 개수만 배치한다. 출발부터 결승까지의 간격을 고르게 나누며, 나머지 슬롯은 기존 가중치에 따라 랜덤 배치한다. 52칸 맵의 기본 3개 위치는 화면 번호 기준 13·26·39번 칸이다. 개수는 0부터 이동 구간의 칸 수까지 제한한다. 같은 시드는 서버와 클라이언트에서 같은 배치를 만든다.

와일드 획득 타일의 맵 설정·생성·추첨 검증은 Unity CLI의 `command eval_file --file Tests/UnityChecks/WildDrawTile.cs --project-path E:/Unity/Projects/ProjectFallen`로 실행한다. `scenario all`은 카드 규칙 회귀 테스트이며 메뉴·로비·재접속 검증은 포함하지 않는다.

## 중도 이탈 처리

호스트가 종료되면 참가자는 메뉴로 복귀한다. 일반 참가자가 이탈하면 게임과 대응·선택 제한 시간을 멈추고 시간 제한 없이 재접속을 기다린다. 호스트는 대기 화면의 `대기 취소 · 로비로` 버튼으로 해당 판을 종료할 수 있다. 끊긴 참가자는 메뉴에서 같은 서버 주소로 다시 참가한다. 같은 PC에 저장한 비공개 재접속 키로 기존 자리·손패·함정·드래프트·선택을 복원한다. 호스트 이전은 지원하지 않는다.

Edit Mode에서 `command script eval_file --file Tests/UnityChecks/DisconnectHandling.cs --project-path E:/Unity/Projects/ProjectFallen`로 재접속 인증·복수 이탈·제어권·대기 시간 정지·메뉴 참조를 확인한다. 실제 다중 클라이언트에서는 현재 턴, 카운터, 드래프트, 협력/배신 선택, 로딩 중 각각 한 명을 종료하고 재접속 복원·호스트 대기 취소·호스트 종료를 확인한다.
