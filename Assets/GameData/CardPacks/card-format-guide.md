# 카드 데이터팩 형식

`Assets/GameData/CardPacks` 바로 아래의 폴더 하나가 데이터팩 하나입니다.
폴더명은 변경할 수 없는 Namespace이며 소문자 영문, 숫자, `-`, `_`만 사용합니다.

```text
CardPacks/
  core/
    pack.json
    cards/
      normal/
        cards.json
      trap/
        backward_tile_trap.json
```

- `pack.json`: `schemaVersion`, 표시용 `displayName`, 변경 시 증가시키는 `version`을 기록합니다.
- `cards/<category>`: 첫 번째 하위 폴더명이 카드 분류용 Category입니다. Category는 ID에 포함되지 않습니다.
- 객체형 JSON: 파일명이 카드의 로컬 ID입니다. `id` 필드를 쓰지 않습니다.
- 배열형 JSON: 각 객체의 `id` 필드가 로컬 ID입니다.
- 최종 Namespace ID: `<데이터팩 폴더명>:<로컬 ID>` 형식입니다.
- `pools`: 카드가 포함될 카드 풀 ID 배열입니다. 기본 풀은 매 턴 후보용 `turn_draft`, 카드 효과용 `effect_draw`입니다.
- 풀은 Category와 별개이므로 한 카드를 여러 풀에 넣을 수 있습니다. 와일드카드처럼 나오면 안 되는 카드는 해당 풀 ID를 넣지 않습니다.
- `drawCard` 효과는 `drawPool`, `drawCount`를 사용합니다. `useDraft: true`이면 `draftCandidateCount`장의 후보 중 한 장을 `drawCount`회 선택합니다.
- 1단계 효과 kind: `teleportToCaster`, `discardRandomCard`, `reverseNextDiceMovement`, `enableAutoDraftPick`.
- 4단계 효과 kind: `resolvePrisonersDilemma`, `armEvenTile`.
- `teleportToCaster`는 `triggerTraps: true`가 필수이며 `triggerTileAction`으로 기본 발판 발동 여부를 정합니다.
- `discardRandomCard`는 1 이상의 `count`를 사용합니다. `selectedPlayerIsOther` 조건은 시전자 자신을 대상 후보에서 제외하고 서버에서도 거부합니다.
- 런타임 로직과 편집 데이터는 Namespace ID를 사용합니다. FishNet 통신 경계에서만 결정적 `ulong` 해시로 변환합니다.
- 해시 충돌이나 Namespace ID 중복이 있으면 Import가 중단되므로 ID를 수정해야 합니다.

## 직접 JSON 로딩

게임은 JSON을 직접 읽습니다. **Import All이나 CardDataSheet 재생성 없이** JSON 수정 후 게임을 재시작하면 반영됩니다.

- 기본 팩: `Assets/GameData/CardPacks/<팩 ID>/` (빌드에 자동 포함).
- 추가 팩: 에디터에서는 프로젝트 루트의 `CardPacks/<팩 ID>/`, 빌드에서는 실행 파일 옆 `CardPacks/<팩 ID>/`.
- 팩 ID는 폴더명입니다. 예를 들어 `CardPacks/trick/cards/normal/push.json`의 ID는 `trick:push`입니다.
- `Docs/CardPackExample`을 `CardPacks/example`로 복사하면 `example:quick_step` 카드가 추가됩니다.
- `Assets/StreamingAssets/CardPacks`는 빌드용 자동 생성 복사본이므로 직접 수정하지 않습니다.
- 수정 사항은 실행 중인 게임에 자동 반영되지 않습니다. 로비부터 게임 종료까지 동일한 스냅샷을 사용합니다.
- 모든 설치 팩을 사용하며, 참가자의 실제 데이터 해시가 다르면 기존 로비 검사가 시작을 차단합니다.
- Unity 메뉴 `Tools > Project Fallen > Card Data > Validate JSON`으로 기본 팩을 검증할 수 있습니다.
- 기존 `Import All`은 이전 검사 도구용 캐시 생성 메뉴로 남아 있지만 실제 게임에서는 사용하지 않습니다.

## 턴당 행동 카드 한도

- 기본 한도는 턴당 1장입니다. 서버가 사용 횟수와 현재 턴의 총 한도를 관리하며 다음 턴에 초기화합니다.
- `actionCardLimitBehavior`: `Consume`(일반 행동 카드 사용 횟수 소모), `Ignore`(소모하지 않음), `DisableForTurn`(성공적으로 해결되면 이번 턴 무제한). 함정·와일드 카드는 기본적으로 행동 카드 사용 횟수를 소모하지 않습니다.
- `actionCardLimitChange`: 성공적으로 해결된 카드가 **현재 턴의 총 한도**를 증감하는 정수입니다. 생략하면 `0`, `2`이면 2장 증가, `-1`이면 1장 감소합니다. 이미 사용한 횟수는 유지하고 한도는 0 미만으로 내려가지 않습니다.
- 사용이 무효화되거나 효과 해결에 실패한 카드는 한도를 바꾸지 않습니다. 일반 행동 카드의 사용 횟수 소모는 기존처럼 무효화 여부와 별개입니다.
- 한도가 소진된 뒤에도 한도를 늘리는 카드를 쓰려면 `actionCardLimitBehavior: "Ignore"`를 지정합니다. `Consume` 카드 자체가 사용하는 1장도 별도로 계산됩니다.
- 한도만 바꾸는 카드는 `effects: []`로 작성할 수 있습니다. Counter 카드에는 `actionCardLimitChange`를 지정할 수 없습니다.
- 이 값은 카드의 선택 대상과 무관하게 **현재 턴에만** 적용됩니다. 상대의 다음 턴을 제한하는 지속 효과와는 별개입니다.

```json
{
  "name": "추가 행동",
  "description": "이번 턴의 행동 카드 사용 한도가 2장 증가합니다.",
  "logDescription": "이번 턴의 행동 카드 사용 한도가 2장 증가합니다.",
  "type": "Normal",
  "pools": ["turn_draft", "effect_draw"],
  "actionCardLimitBehavior": "Ignore",
  "actionCardLimitChange": 2,
  "target": { "kind": "self" },
  "effects": []
}
```

## 이미지

`"image": "images/quick_step.png"`처럼 **팩 폴더 안의 상대 경로**를 사용합니다. 생략하거나 빈 문자열이면 이미지 없이 표시합니다.
PNG는 최대 4096×4096, 파일 크기는 16 MB까지 지원합니다. 외부 경로와 링크는 거부합니다.
기존 `imageAssetPath`도 상대 경로로는 읽지만, 새 카드는 `image`를 사용하세요. Unity `Assets/...` 경로는 런타임 이미지 경로로 쓰지 않습니다.
카드 이미지 내용도 카탈로그 해시에 포함됩니다.

## 기본 규칙 작성 예시

```json
{
  "name": "빠른 발걸음",
  "description": "앞으로 3칸 이동합니다.",
  "logDescription": "앞으로 3칸 이동합니다.",
  "type": "Normal",
  "pools": ["turn_draft", "effect_draw"],
  "target": { "kind": "self" },
  "effects": [
    { "kind": "move", "amount": 3, "movementType": "WalkAndJump", "triggerTileAction": false }
  ]
}
```

- `move`: `amount`(후퇴는 음수), `movementType`(`WalkAndJump`, `Teleport`, `Slide`), `triggerTileAction`(도착 칸 기본 효과).
- `drawCard`: `drawCount`, `drawPool`, `useDraft`, `draftCandidateCount`.
- `teleportToCaster`: `triggerTraps: true`, `triggerTileAction`.
- `discardRandomCard`: `count`.
- `overrideDiceResult`: `value`(1~6, 주사위 함정에서 사용).
- `diceRollRange` 발동 조건: `minimum`, `maximum`(1~6).
- 대상: `self`, `selectedPlayer`, `selectedBoardTile`, `dicePrediction`, `potatoDirection`.
- 효과 종류는 현재 게임 코드가 지원하는 이름만 사용합니다. 새 C# 효과를 JSON만으로 만들거나 실행할 수는 없습니다.
- 특수 카드의 고정 보상/지속 시간은 아직 코드에 있으므로 기존 효과의 모든 숫자가 JSON으로 조절되는 것은 아닙니다.
- 드로우 풀 존재 여부와 후보 수, 카드/팩 ID 중복, 알 수 없는 필드/효과 이름, 이미지 경로는 로딩 전에 검증합니다.
- 복합 효과는 같은 대상에 순서대로 실행되며 이동/버림에 따른 함정 체크는 효과 실행 뒤 처리됩니다.
