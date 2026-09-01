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

Unity 메뉴 `Tools > Project Fallen > Card Data > Validate JSON`에서 검증하고,
`Import All`로 팩별 `CardDataSheet`와 전체 카탈로그 Manifest를 생성합니다.
