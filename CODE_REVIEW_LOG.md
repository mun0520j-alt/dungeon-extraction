# 코드 리뷰 & 기술부채 로그 (Code Review Log)

## 2026-12-16 — 리뷰 대상: M12 방 조사·비밀 보상 방

- 기존 `FloorLayout`과 `DungeonRoomRegistry`에 조사 시점의 비밀 방 청크를 등록해 이동 판정·Room ID·지도 연결이 같은 데이터를 사용한다.
- 비밀 방 위치·보상 수는 Run Seed와 층 Seed에서 결정하며 보스층은 계획 단계에서 제외한다.
- 지도는 방문(`visited`)과 조사 미리보기(`surveyedPreview`)를 분리해 미방문 방은 흐리게 표시하고 Enemy 정보는 캐시하지 않는다.
- E 입력은 문·상자·더미·계단을 먼저 검사하고, 조사 수치와 비밀 방 확률은 `m12_room_survey.csv`가 소유한다.

## 2026-12-15 — 리뷰 대상: M12 계절·장신구

- 영구 계절 카운터는 `M12SeasonState`, 층별 환경 타일은 씬 수명 `M12SeasonFloorEffects`, 수치는 `m12_seasons.csv`가 각각 소유한다.
- 이동 비용 합성은 Player 이동 완료 지점 한 곳에서 진흙·동상·미끄러짐 순으로 처리하고 공격 비용은 변경하지 않았다.
- 장신구는 아이템 타입당 하나인 기존 장비 딕셔너리에 억지로 넣지 않고 `EquipmentSlotType`별 별도 상태로 저장해 반지 2칸을 보존한다.
- 계절 색조는 본체 SpriteRenderer에만 곱하고 엘리트·심야 외곽선은 별도 렌더러를 유지한다. Play에서 색 대비와 빗줄기 가독성 확인이 필요하다.

## 2026-12-01 — 리뷰 대상: BUG-055 강제 종료 MIA 저장 순서

- `PrepareForExpedition`의 MIA 마커를 `BeginNewRun`보다 먼저 쓰면 장비·포션 지급 `Changed`가 비활성 원정 자동 저장으로 덮어쓴다.
- 출격 초기화를 먼저 완료하고 MIA 마커를 마지막에 저장하도록 순서를 변경했다. 씬 전환 실패·강제 종료도 보수적으로 MIA로 판정한다.
- 세이브 구조와 MIA 손실 규칙은 변경하지 않았다. 강제 종료 재실행 Play 회귀가 필요하다.

## 2026-12-01 — 리뷰 대상: BUG-054 심야 런타임 Enemy 시간축

- `RegisterActor`는 초기 절대 시각을 선택적으로 받으며 기존 Player·초기 Enemy 호출은 기본값 0으로 동작한다.
- `CreateRuntimeEnemy`는 Clock 바인딩 전 초기 층 생성에서는 0, 심야·F9 런타임 생성에서는 현재 `ElapsedTicks`를 전달한다.
- 전역 시간과 액터 예약 시각의 소유자는 계속 `DungeonClock`·`TickManager`이며 새 시간 상태를 만들지 않았다.
- 1799→1800 경계에서 심야몹 2마리의 첫 `actorTime`이 1800인지 Play 회귀가 필요하다.

## 2026-12-01 — 리뷰 대상: M8·M9 자동 검증 최신 스키마 호환

- M8 검증은 전체 퀘스트 수를 9로 고정하지 않고, M8 회귀 대상 ID 9개를 전체 데이터에서 골라 당시 분기·우호도·납품 규칙을 검사한다.
- 복수 선행 조건(`q06a|q06b`)은 `|`로 분리해 각 ID의 존재를 검사한다.
- M9 판매 바구니는 Stash 폭이 아니라 현재 판매 바구니 CSV의 5×20과 비교한다.
- M9 세이브 검증은 현재 버전을 v6 이상으로 허용하되 v5 백업·임시 보관함·좌표·회전·평면 `bag_contents` 계약을 계속 검사한다.

## 2026-11-27 — 리뷰 대상: M11 상인·퀘스트·궁수 goblin

- 상인 정의·가격 태그·상인별 우호도는 각각 CSV/런타임 상태로 분리하고, 기존 공용 우호도는 v9 마이그레이션에서 방어구상으로 옮긴다.
- 핵심 퀘스트 40개와 보호 주머니 퀘스트 2개는 같은 CSV 스키마를 사용하되 핵심 완료 수 집계 여부를 명시적으로 분리했다.
- 궁수는 기존 `EnemyTurnActor`의 partial 확장으로 구현해 일반 추적·문·시야·사망 스케줄을 재사용한다. 엘리트·심야몹과 보스 스폰은 교체하지 않는다.
- 활·화살은 기존 0x72 SpriteFrameSet을 Resources 참조로 재사용한다. 새 Canvas·Singleton·씬·프리팹 변경은 없다.
- 궁수의 실제 조준선 가독성·화살 위치·70%/50% 체감은 사용자 Play 검증이 필요하다.

## 2026-11-26 — 리뷰 대상: M11 A~F 구현

- 시간 상태는 `DungeonClock`, 심야 수치와 주머니 수치는 CSV, 월식 영구 상태는 `M11EclipseState`로 분리했다.
- 기존 격자·가방·세이브 진입점을 재사용하고 새 Singleton·Canvas·씬 변경 없이 확장했다.
- 7층 폐쇄는 행동 시작과 완료 양쪽에서 검사해 2220Tick 완료 생환을 차단한다.
- 보호 주머니는 사망·MIA 정산과 분리하고 v8에 좌표·해금 단계를 저장한다.
- 월식 파편·제단지기 비주얼은 승인 에셋 전 임시 절차적 스프라이트이므로 교체가 필요하다.

## 2026-11-23 — 리뷰 대상: eed2c81 탈출 구역 E·F9 QA 개선

- `EscapeScrollZone.Update()` 중복 선언으로 인한 컴파일 실패를 확인하고 하나의 Update 흐름으로 합쳤다.
- 출격 가방 직속만 검색하던 스크롤 자동 사용을 하위 가방까지 재귀 검색·소모하도록 수정했다.
- 문·상자·바닥 더미·일반 계단의 E 우선순위와 일시정지·인벤토리·루팅 모달 입력 차단은 기존 게이트로 유지됨을 확인했다.
- F9 던전 경과 UI는 활성 원정에서만 표시되고, 스크롤 상점 상태는 영지·던전 모두 현재 해금·재고·충전 값을 표시한다.

> **역사 기록:** 당시 구현 로그이며 현재 Tick 명세가 아니다. 0.2Tick 이동 항목은 현재 검증 기준으로 사용하지 않는다.

> `DEV_WORKFLOW_RULES.md` 규칙 2-2에 따라 작성. 코드 작업 → `DEV_LOG.md` 기록 이후, 사용자와의 코드 리뷰 세션마다 새 항목을 맨 위에 추가한다(최신이 위).
> 각 항목에는 리뷰 대상(어떤 커밋/기능), 피드백 내용, 발견된 기술부채, 후속 조치 여부를 남긴다.

---

## 2026-11-17 — 리뷰 대상: M9 단계 4~7 임시 보관함·세이브 v6·판매 바구니

**리뷰 방식**:
- Stash로 들어오는 생환 정리·구매·보험·보상·장착 해제·마이그레이션 경로가 공통 초과 보관 함수를 사용하는지 대조했다.
- v6 캡처와 복원에서 Stash 좌표·회전, 재귀 가방, 임시 보관함, 판매 미확정 아이템이 손실 없이 한 번만 기록되는지 확인했다.
- 판매는 바구니 이동과 확정을 분리하고, 확정 전 Gold 불변·내용물 가방 차단·보험 재확인·취소 복구를 검토했다.

**피드백**:
- 새 Singleton·Canvas 없이 `LootRuntimeState` partial과 기존 HUD를 확장했다.
- 임시 보관함이 비어 있지 않으면 출격 버튼과 실행 진입점 모두 차단한다.
- v5 원본 백업 실패 시 v6 변환을 중단하며, 깊이 초과·중복 ID·배치 실패는 경고 후 안전 처리한다.
- 판매 바구니 상태도 자동 저장 시 원래 Stash/임시 보관함 위치로 직렬화되어 강제 종료 시 판매되지 않는다.
- 납품·운반 판정과 납품 소비가 하위 가방 내부까지 재귀적으로 처리된다.

**발견된 기술부채**:
- TD-015: `BaseCampGridPanel` 역할별 분리 필요.
- TD-016: `M5SaveService` 직렬화·마이그레이션 분리 필요.

**남은 확인**:
- [ ] `Dungeon Tools/QA/M9 Stash Validation` PASS
- [ ] `QA/M9_통합검증_체크리스트.md` Play 수행
- [ ] v5 실제 표본으로 `save_v5.bak`과 v6 재실행 확인

**결론**: 런타임·에디터 정적 컴파일 오류 0. Play·메뉴 자동 검증 실행 대기.

## 2026-11-17 — 리뷰 대상: M9 단계 3 가방 장착·판매·던전 잠금

**리뷰 방식**:
- 가방 내용물 소유자를 `LootItemInstance.BagGrid`로 고정하고 장착 가방의 `runBagGrid`가 같은 격자를 참조하는지 확인했다.
- 장착·교체·해제·판매·사망·MIA·보험 반환 진입점을 대조했다.

**피드백**:
- 내용물 있는 가방 장착·해제 시 내부 아이템을 Stash에 풀지 않고 가방 격자째 이동한다.
- 던전 가방 교체는 기존 가방 전체가 새 가방에 들어갈 때만 성공하며 실패 상태는 원복한다.
- 내용물 있는 가방은 판매를 거부하고 사용자에게 이유를 표시한다.
- 던전 하위 가방 더블클릭은 로직을 실행하지 않아 0Tick이며 잠금 사유만 표시한다.
- 사망·MIA는 장착 가방 참조를 제거해 하위 내용물까지 함께 손실되고, 보험 반환은 새 인스턴스를 만들어 빈 가방으로 돌아온다.

**남은 확인**:
- [ ] TC-M9-10~14 Unity Play 검증
- [ ] 장착 가방 교체 실패 시 기존 배치·Tick 불변 회귀

**결론**: 정적 컴파일 오류 0. 새 Canvas·Singleton·수치·세이브 변경 없음. Play 검증 대기.

## 2026-11-17 — 리뷰 대상: M9 단계 5.5 영지 UI 3열 정렬

**리뷰 방식**:
- `BaseCampManagementPanel`의 OnGUI 영역과 `BaseCampGridPanel`·`ExpeditionResultPanel`의 uGUI 영역을 단일 레이아웃 계산 결과로 대조했다.

**피드백**:
- 새 Canvas 없이 기존 HUD 루트를 재사용한다.
- 상인·Stash·출격 준비 열과 오른쪽 보험·원정 결과 하위 영역이 서로 다른 Rect를 사용한다.
- Stash 48px 격자는 전용 `ScrollRect`·`RectMask2D` 안에서만 스크롤한다.
- 가운데 텍스트 Stash 패널 호출을 제거하고 보험을 오른쪽 전용 영역으로 이동했다.

**남은 확인**:
- [ ] 1920×1080, 1600×900, 1280×720 Play 스크린샷 확인
- [ ] 10×12 Stash 마지막 행과 버튼 비중첩 확인
- [ ] 판매 목록 제거는 단계 7 판매 바구니 격자 구현과 함께 완료
- [ ] 임시 보관함 표시는 단계 4 구현 후 연결

**결론**: 정적 컴파일 오류 0. Play 검증 대기.

## 항목 작성 템플릿 (참고용, 실제 리뷰 시 복사해서 사용)

```
## YYYY-MM-DD — 리뷰 대상: (예: TickManager 초안)

**피드백**:
-

**발견된 기술부채**:
-

**후속 조치**:
- [ ] (조치 항목)
```

---

## 2026-11-15 — 리뷰 대상: M8 우호도·퀘스트 (`feature/m8-reputation-quest`, Codex 87a7b4c~5279776) + 디버그 코드

**리뷰 방식**: Codex 구현 후 Play 검증 전에 Claude가 판정·세이브·QA 게이트를 코드로 검수하고, 사용자 결정이 필요한 설계 포인트를 분리해 결정받은 뒤 Claude가 직접 수정.

**피드백 (문제없음 확인)**:
- QA 버튼 4개·디버그 단축키 전부 `UNITY_EDITOR || DEVELOPMENT_BUILD` 안. 새 Canvas 없음(BUG-044 패턴 없음)
- 퀘스트 CSV 9줄이 확정 표와 일치. 인레이드는 상자·몬스터 드롭만 true, 구매·보험 반환·퀘스트 보상·기본 장비 false
- 납품 시 해당 아이템 보험 정리, 레벨업 Gold 부족 시 상태 불변, 보상 아이템 인레이드 없음
- 세이브 v5: `save_v4.bak` 실패 시 변환 중단, v4 아이템 인레이드 false, 레벨 1~3 클램프, MIA 처리 순서(복원 → q06a 초기화) 정상
- 가격 공식 확인: 판매 `×(1+0.1×(Lv-1))`, 구매 `×4×(1-0.1×(Lv-1))`. `Mathf.RoundToInt`는 .5에서 짝수 반올림(15G → Lv2 16)

**설계 포인트 → 사용자 결정**:
- 운반 퀘스트가 Stash 장비·상점 Rare 가방으로 쉽게 완료됨 → **운반도 인레이드만** (결정 15). 장비 범위는 전 부위·Rare 유지 (결정 16)
- q06a 보스 미처치 생환 처리 → **누적** (결정 17, 사용자가 Codex에 지시한 대로)

**발견된 기술부채 → 이번에 처리**:
- (해결) 세이브의 진행 중 퀘스트 ID가 CSV에서 사라지면 새 퀘스트를 못 받는 소프트락 → 경고 후 해제 (86cd4e1, TC-M8-17A)
- (해결) TD-014 HUD Canvas 첫 Canvas 재사용 → 클릭 가능한 루트 Overlay Canvas만 재사용 (0612e1f)
- (부분 해결) TD-013 obsolete API → `FindObjectOfType`·`FindObjectsOfType` 교체. `GetInstanceID` 2곳(M2BagPanel·StashPanel)은 반환형 차이로 보류
- (해결) 디버그 코드 448줄 단일 파일 → partial 4개, 단축키 표 단일화, F6·F9 패널 열린 동안 월드 입력 차단(사용자 요청) (b2a0a8b)

**남은 기술부채**:
- TC-M8-07B(보험 아이템 납품 경고)는 현재 납품 대상이 전부 잡템이라 재현 불가 — 장비 납품 퀘스트 추가 시 회귀
- 퀘스트 상태 변경마다 세이브 쓰기(납품 선택 토글 포함) — 지금 규모에선 문제없음, 체감 지연 시 재검토

**후속 조치**:
- [ ] Unity 컴파일 확인 (Claude 수정분 5794bca·86cd4e1·0612e1f·b2a0a8b는 에디터 컴파일 미확인)
- [ ] `QA/M8_통합검증_체크리스트.md` 1~6판 Play
- [ ] 디버그 패널 입력 차단 확인: F9 열고 WASD 무반응, 닫으면 이동 (TC-M8-22)
- [ ] HUD Canvas 변경 회귀: 영지 버튼·던전 인벤토리 클릭 (TC-M8-23)

**결론**: M8 코드 리뷰 완료. 버그 없음, 설계 결정 3건 반영, 기술부채 3건 처리. Play 검증 후 push·PR.

---

## 2026-08-28 — 리뷰 대상: Tick 폴더 재구성 + 플레이어 이동(`PlayerTurnActor`/`TilePathfinder`/`CameraFollow`/`DungeonSceneBootstrapper`)

**리뷰 방식**: 사용자가 코드를 먼저 읽고 자기 이해를 말하면, 그걸 기준으로 (1) 맞는 부분 확인 (2) 틀리거나 오해한 부분 교정 (3) 요청받은 네이밍/주석 보완을 적용하는 순서로 진행(사용자 지정 방식, 이후 리뷰도 이 형식 유지 예정).

**정적 리뷰 & 네이밍/주석 개선**:
- `TickCost.cs`: 구조 변경 불필요 확인(사용자 판단 동의)
- `ITurnActor.cs`: `CompleteTurn(this, tickCost)` 참조하는 주석으로 갱신(TickManager 리네이밍과 일관성 맞춤), 인터페이스 자체는 변경 없음
- `DungeonClock.cs`: `TicksPerMIA` → `MIAThresholdTicks`(의미가 더 명확), `LockDisplayToHour(int hour)` → `LockDisplayToMidnight()`(파라미터 제거 — `ALTAR_AND_TIME_SYSTEM_DESIGN.md`의 실제 설계가 "항상 자정 고정"이라 파라미터화가 과설계였음), `OnEnable` 이벤트 구독에 방어적 `-=` 선추가, `[Summary]` 헤더 및 필드별 설명 주석 추가. 리네이밍 전 `/tmp` 클린 클론으로 다른 참조 없는지 확인 후 진행
- `TickManager.cs`: `currentTurnElapsedSeconds` → `watchdogElapsedSeconds`, `warnedAboutCurrentTurn` → `stuckTurnAlreadyReported`, `CompleteTurn(actor, cost)` → `CompleteTurn(actor, tickCost)`(모든 호출부가 위치 인자라 안전 확인 후 진행). tick-시간(`NextActionTime`, 게임 논리 턴 순서)과 실시간(`watchdogElapsedSeconds`, 워치독 전용)이 서로 다른 개념이라는 걸 명시하는 `[주의]` 블록 추가
- **오해 교정**: `NextActionTime`이 10초 워치독과 관련 있다는 사용자 추측 — 틀림, 둘은 완전히 다른 시간 도메인(하나는 턴 순서용 추상 단위, 하나는 `Time.deltaTime` 누적 실초)이라는 걸 짚어줌
- **오해 교정**: `PlayerTurnActor.OnEnable`이 불필요하다는 추측 — 틀림. 플레이어는 씬에 항상 존재해서 스스로 등록/해제하는 self-registering 패턴이 맞는 설계(테스트 더미처럼 외부 부트스트래퍼가 등록해주는 방식과 의도적으로 다름)
- **오해 교정**: `Update()`에서 수동 입력이 자동 경로보다 우선이라 "경로 변경이 불가능해진다"는 추측 — 틀림. 오히려 수동 입력이 들어오면 기존 예약 경로를 버리고(`ClearQueuedAutoPath`) 새 입력을 따르는 구조라 언제든 자동 경로를 취소/변경 가능
- **오해 교정**: `StepAlongAutoPath()` 안에 반복문이 있다는 추측 — 틀림. 매 `Update()` 프레임마다 큐에서 한 칸씩만 꺼내는 구조(반복문 없음), 그래야 한 칸마다 애니메이션/몹 감지를 확인할 수 있음
- `PlayerTurnActor.cs`: 방향 벡터를 `Vector3Int`(2D인데 3 아닌가?)로 쓴 이유 설명 — `Tilemap`/`Vector3Int` API 자체가 셀 좌표를 3성분으로 다뤄서(z는 항상 0) 굳이 `Vector2Int`로 바꿔서 변환 비용을 만들 필요가 없음
- `HopTo()` 코루틴이 애니메이션 종료 즉시 `CompleteTurn`을 호출하는 구조라는 사용자 이해 확인 — 정확함. 단, 그 직전에 있던 `isMyTurn=false` 순서 버그(위 `DEV_LOG.md` 참고)까지 포함해서 최종 구조 확정
- `TilePathfinder.cs`: `cameFrom`/`visited`/`queue`/`found` → `previousCellOnPath`/`visitedCells`/`frontierQueue`/`foundGoal`로 개명, BFS 동작 원리(물결 확장 비유) + 메인 while 루프 + goal→start 역추적/`Reverse()` 부분에 단계별 주석 추가, `[Summary]` 클래스 헤더에 "BFS를 쓰는 이유(A* 대비 이득 없음)"와 "Pathfinding 폴더에 독립 배치한 이유(Enemy 재사용 목적)" 명시
- `CameraFollow.cs`: 구조 변경 불필요 확인(사용자 판단 동의), 이동 재구성 과정에서 GUID 재할당 버그가 있었으나 코드 자체 문제는 아니었음(`.meta` 복원으로 해결, 위 DEV_LOG 참고)
- `DungeonSceneBootstrapper.cs`: 흐름(TickManager/DungeonClock 준비 → ResetForNewRun → BeginSchedule) 이해 확인, `if (tickManager == null)` 폴백은 실질적으로 데드 코드(Unity의 Awake/OnEnable 순서상 `PlayerTurnActor.OnEnable`이 항상 먼저 TickManager를 만들어둠)라는 점 짚어줌 — 지금은 안전망으로 유지, 수정 불필요

**동적 리뷰(Test Scene 실행 결과)**:
- 방향키 4방향 이동, 마우스 클릭 자동 이동(경로 탐색 → 한 칸씩 순차 이동) 모두 정상 동작 확인
- 이동 1회당 0.2 tick 소비, 5칸 이동 시 DungeonClock 실시계 5분 갱신 확인
- 홉 애니메이션(사인 곡선 점프) 정상 재생 확인, 좌우 이동 시 스프라이트 반전 정상 확인
- 카메라가 플레이어 위치로 지연 없이 즉시 스냅 확인

**발견된 기술부채**:
- `IsMonsterVisibleNow()`가 항상 false를 반환하는 스텁 상태 — Enemy/시야 시스템 붙기 전까지는 정상, 다음 단계에서 실제 구현 필요
- 씬 참조 스크립트를 폴더 이동할 때 Unity가 GUID를 재할당해버리는 버그 패턴 확인됨 — 앞으로 스크립트 이동 시 반드시 이동 후 `.meta` GUID를 재확인하는 습관 필요(현재는 코드/툴로 자동화되어 있지 않음, 수동 체크에 의존)

**후속 조치**:
- [x] `DungeonClock`/`TickManager`/`ITurnActor`/`TilePathfinder` 네이밍·주석 보완
- [x] Y좌표 `.5` collider 문제 수정(`GetCellFootWorldPosition`)
- [x] 좌우 이동 스프라이트 반전 추가
- [x] "한 번 움직이면 멈춘다" 버그 두 원인 모두 수정
- [ ] `IsMonsterVisibleNow()` 실제 구현 — Enemy 시스템 붙을 때 진행
- [ ] Enemy `ITurnActor` 구현체로 Tick 파이프라인 end-to-end 실전 검증 (다음 세션 작업)

**결론**: 플레이어 이동 + Tick 파이프라인 연결 1차 리뷰 통과. 코드 구조/네이밍/주석 모두 보완 완료. 다음 단계는 경량 Enemy 구현으로 파이프라인이 Player 외의 실제 액터에서도 정상 동작하는지 검증.

---

## 2026-08-27 — 리뷰 대상: Tick 시스템 코어 (`TickCost`/`ITurnActor`/`TickManager`/`DungeonClock`) + 검증 하네스(`TickQueueTestActor`/`TickQueueTestBootstrapper`)

**정적 리뷰(코드 구조)**:
- `TickCost.cs`: 승인 — 상수만 들고 로직 없음, 이동배율 확장 여지도 주석으로 명시됨
- `ITurnActor.cs`: 초안 이름(`ITickActor`)을 `ITurnActor`로 변경 — "턴을 갖는 액터"라는 의미가 더 직관적
- `TickManager.cs`: 워치독을 `Time.realtimeSinceStartup` 기준 5초 경고에서 `Time.deltaTime` 누적 기준 10초 `LogError`(버그 리포트)로 변경 — 일시정지 중 오작동 방지, 심각도 격상
- **[발견/수정] `CompleteTurn → 다음 액터 호출`이 재귀 호출로 구현되어 있었음** — AI처럼 `OnTurnStart` 안에서 즉시 `CompleteTurn`을 부르는 액터가 연쇄로 이어지면 재귀 깊이가 액터 수만큼 쌓여 극단적인 경우 `StackOverflowException` 위험. `isAdvancingSchedule` 가드 + `AdvanceSchedule()` 반복문으로 리팩터링해서 해결 — 실행 스택 깊이가 항상 일정하게 유지됨

**동적 리뷰(Test Scene 실행 결과)**:
- `TickQueueTestBootstrapper`로 Fast(0.2)/Medium(1)/Slow(2) tick 비용 액터 3개 등록 후 실행
- Fast 액터가 Medium/Slow보다 훨씬 자주 차례를 받음 확인 — 큐 스케줄링 정상
- `DungeonClock`이 tick 누적에 맞춰 실시계(06:01 → 06:49) 정확히 갱신 확인 — Manager→Clock 이벤트 흐름 정상
- 20턴째 의도적으로 `CompleteTurn` 생략 → 10초 뒤 정확히 `LogError` 버그 리포트 발생 확인 — 워치독 정상
- 재귀→반복문 수정 후 재실행 대기 중(결과는 이전과 동일해야 함 — 스택 사용 방식만 변경, 로직 동일)

**발견된 기술부채**:
- (해결됨) 재귀 호출로 인한 잠재적 StackOverflow — 위 수정으로 해소
- `FindEarliestActor()`가 매번 전체 리스트를 선형 탐색(O(n)) — 지금 규모(수십 개 액터)에서는 문제없지만, 나중에 액터 수가 크게 늘면 우선순위 큐(힙)로 교체 고려 가능. 지금은 조치 안 함(과설계 방지)

**후속 조치**:
- [x] 재귀 → 반복문 리팩터링 (`TickManager.AdvanceSchedule`)
- [x] 재귀 수정 후 재실행 결과 확인 — 스택 트레이스가 `AdvanceSchedule → BeginSchedule → Start` 한 겹으로 평탄화됨, 순서/시계값/워치독 발동 결과는 수정 전과 동일함을 사용자가 확인
- [ ] Enemy 여러 마리 실제로 붙을 때 `FindEarliestActor()` 성능 재검토

**결론**: Tick 시스템 코어(4파일) + 검증 하네스(2파일) 1차 리뷰 통과. 다음 단계는 플레이어 이동을 Test Scene의 임시 맵 제네레이터에 연결하는 작업.
## 2026-11-20 — M10 던전 확장 정적 검토

- 숫자 설정을 CSV/공통 Tick 상수로 분리하고 5·10층 보스 잠금 조건을 공통화했다.
- 기존 씬·프리팹 및 Canvas는 변경하지 않았다.
- Play 검증은 `QA/TESTCASES_M10.md`로 이관했다.

# 2026-11-23 — M10 레벨·포션 밸런스

- 원정 상태는 `M10RunProgression`, CSV 로드는 `M10ProgressionDatabase`로 분리하고 영구 세이브 구조는 변경하지 않았다.
- 행동 비용 차감 전에 포션 효과 등록/아이템 소비가 성공해야만 턴을 완료하도록 기존 원자적 행동 경로를 재사용했다.
- 지속 회복은 액터별 비용 합계가 아니라 TickManager의 절대 시간축 최댓값을 기준으로 진행한다.
- 몬스터 카탈로그 비주얼이 존재할 때 공용 Animator가 스프라이트를 덮지 않도록 수정했다.
- 런타임 Roslyn 컴파일 오류 0. Play 체감·Unity Editor 자동 검증은 대기.

# 2026-11-23 — M10 몬스터 애니메이션 프레임

- 부분 일치 프레임 검색을 파일명 전체 정규식 매칭으로 교체하고 `f` 숫자로 정렬했다.
- 카탈로그의 runFrames가 런타임에서 사용되지 않던 연결 누락을 수정했다.
- 액션 없는 프레임은 idle/run 양쪽에 재사용하고, chest_mimic은 idle f0·run open f0~f2로 제한했다.
- Validate Data에 모든 sprite_key의 idle/run 존재와 타 몬스터 프레임 혼입 검사를 추가했다.

# 2026-11-23 — M10 보스 사망 스케줄 정지

- Editor.log에서 같은 전역 시각 `[870]`에 Boss_F5가 단일·예고·광역을 반복하고 `actorTime`만 139만 이상 증가한 근거를 확인했다.
- `RequestDeathResolution()`의 다음 프레임 코루틴보다 `TickManager.AdvanceSchedule()` 동기 반복이 먼저 메인 스레드를 점유한 것이 직접 원인이다.
- 각 액터 행동 전후에 사망·원정 종료를 확인하고, `OnTurnStart` 호출 스택을 빠져나온 뒤 `CompleteDeath()`를 호출하도록 수정했다.
- 재발 시 Editor 전체가 멈추지 않도록 한 번의 스케줄 진행에 동기 행동 10,000회 상한을 추가했다.

# 2026-11-24 — M10 통합검증 피드백

- 일반·엘리트 스폰 ID를 층 구간별 goblin 파생 행으로 교체하고 기존 스탯·수량은 유지했다. 사용하지 않는 기존 몹과 M11 심야몹 데이터는 보존했다.
- `FloorTilemapPainter`는 원래 단일 `PlaceholderFloor`·`PlaceholderWall`만 사용하고 있었으며, 혼용처럼 보인 원인은 장식 오버레이였다. 모든 장식 밀도를 0으로 바꾸고 자동 검증에 고정했다.
- F9 직접 층 이동은 `DebugSetCurrentFloor` 경로라 `TryAdvanceFloor`의 첫 도착 XP를 호출하지 않는다. 현행 QA 동작으로 문서화하고 임의 수정하지 않았다.
- 10층 보스도 `RecordBossDefeated`와 `DropBossLoot`를 동일하게 호출한다. 누락처럼 보인 것은 Console Collapse/필터 가능성이 있으며, 고정된 5층 문구는 실제 현재 층으로 수정했다.

# 2026-11-24 — M10 엘리트 단색 외곽선

- 곱하기 색조(100/40/40)가 초록 goblin을 어둡게 만드는 문제를 제거하고 본체 색을 100/100/100으로 복원했다.
- 본체 SpriteRenderer의 알파만 쓰는 Resources 셰이더와 상·하·좌·우 4개 복제 렌더러로 FF3030 1px 실루엣 외곽선을 만든다.
- `LateUpdate`에서 sprite·flipX/flipY·sorting layer/order·mask·enabled를 본체와 동기화한다. 자식 오브젝트라 엘리트 크기와 사망 Destroy도 함께 따른다.
- 셰이더가 Resources에서 직접 참조되므로 Always Included Shaders와 씬·프리팹은 변경하지 않았다.

# 2026-11-24 — M10 중간 탈출구 3·5·7층

- 중간 탈출구 층·색·투명도를 `m10_dungeon.csv`로 옮기고 Validate Data가 범위·첫 보스층 예외·정확한 임시값을 검사한다.
- `TilePathfinder.FindReachableDistances`의 단일 BFS 결과를 재사용해 계단과 탈출구의 최장 경로를 고른다. 후보마다 경로 탐색을 반복하지 않는다.
- 3·7층 탈출구는 시작점→계단 벡터와 내적이 음수인 반대쪽 절반에서 고른다. 후보가 없을 때만 계단 기준 최장 경로로 대체하고 Seed·좌표·Room ID·누적 횟수를 로그로 남긴다.
- 5층은 기존 보스 아레나 배치와 잠금 규칙을 유지한다. 씬·프리팹·Canvas·세이브 구조는 변경하지 않았다.

# 2026-11-24 — M10 레벨·포션·보스 이펙트·미믹 공격 애니

- 레벨업 회복은 `gainedLevels * 30`을 제거하고 이전/현재 레벨 CSV의 HP 보너스 차이를 사용한다. 다중 레벨업도 같은 데이터 원본을 따른다.
- 포션 데이터에 `instant_pct`를 추가하고 총 회복량을 정수로 확정한 뒤 즉시분과 지속분으로 나눠 합계 손실을 막았다. 새 포션은 기존 지속 상태 전체를 교체한다.
- 광역 섬광은 수명 0.4초의 임시 SpriteRenderer가 스스로 제거한다. 카메라 흔들림은 기존 `CameraFollow`에 요청하며 전역 Random 상태를 건드리지 않는 사인 오프셋을 사용한다.
- 몬스터 비주얼 카탈로그에 선택적 공격 프레임을 추가했다. 미믹만 공격 프레임 3장을 1회 재생하며 대기·이동 프레임은 닫힌 f0 하나다.
- 새 Canvas·Singleton·씬·프리팹·세이브 구조 변경은 없다.

# 2026-11-24 — M10 상자·출구 중심 겹침 방지

- 상자는 계단보다 먼저 생성되므로, 출구 선정 단계가 `DungeonChest`·`DungeonDoor`·`GroundLootPile`의 기존 위치 조회를 사용해 점유 셀을 제외하도록 수정했다.
- 계단과 탈출구가 동일한 BFS 최장 경로 기준을 유지하면서 실제 상자 셀을 피하므로, 예전 맨해튼 예약 칸과 새 BFS 칸이 달라지는 원인을 제거한다.
- 탈출구 중심 셀만 배치 금지 대상으로 삼았다. 3×3 체류 구역 안에 상자를 허용할지는 사용자 결정 전까지 현행을 유지한다.

# 2026-11-24 — M10 보스 광역 예고 20Tick

- `EnemyTurnActor.RunBossTurn`의 `globalTime + 5f`와 로그 5Tick 하드코딩을 제거하고 `m10_dungeon.csv`의 `boss_aoe_telegraph_ticks=20`을 단일 원본으로 사용한다.
- 예고 오브젝트 표시 문구·로그·스케줄 최소 행동 시각이 같은 CSV 값을 읽는다. 피해·범위·발동 VFX는 변경하지 않았다.
- `M10DataValidator`가 예고값이 `TickCost.Attack` 이상인지 검사한다.
- 결정 14의 Tick 2배 대상 전수 조사에서 다음 잔여 항목을 확인했으며 이번 범위에서는 수정하지 않았다.
  - `PlayerTurnActor`: 휴식 회복이 여전히 연속 대기 10Tick마다 +10(5층 보스 처치 후 +20). 사용자 재설계 대기.
  - `M7EconomyConfig`: 탈출 스크롤 사용/체류/수명 fallback이 1/20/50, 보험 대기/수령 fallback이 1500/3000으로 이전 값이다. 실제 CSV는 2/40/100, 3000/6000이라 정상이나 CSV 키 누락 시 이전 시간축으로 돌아간다.
  - `ExpeditionDebugCommands.insuranceAdvanceTicks`: QA 기본값 1500으로 실제 보험 대기 3000의 절반만 진행한다.
  - `DungeonStairs`: 5층 보스 처치 후 생환 체류 10Tick은 기존 5Tick의 2배, 일반 탈출 20Tick도 기존 10Tick의 2배라 정상이다.
  - `TickCost`, MIA 2880, 탈출 스크롤·보험 CSV는 결정 14의 2배 환산 상태다. 포션 2/10Tick과 빠른 도착 200Tick은 M10에서 새로 정한 값이라 누락 대상이 아니다.

# 2026-11-25 — M10 전투·성장 재정비

- Player와 Enemy에 중복돼 있던 `공격-방어` 계산을 `CombatDamage.Calculate` 한 곳으로 합치고 CSV `damage_formula_k=100`을 사용한다.
- 보스 광역은 `TakeFixedDamage`로 공식과 명시적으로 분리해 방어와 무관한 최종 피해 35를 유지한다.
- `items.csv`에 `hp_bonus`를 추가하고 `PlayerEquipment.TotalHPBonus`를 최대 HP에 합산한다. 장비 변경 이벤트에서 현재 HP를 새 최대치로 클램프한다.
- 자동 검증이 18개 기본·등급 장비 수치, 레벨 곡선, 몬스터 8종, 일반몹 포션 10%, 휴식 %, 주요 매치업 타수를 검사한다.
- 뺄셈 가정 검색 결과 런타임 피해 계산 잔여는 없다. `EquipmentItemDefinition`·`PlayerEquipment`의 과거 설명도 공용 전투 계산 표현으로 갱신했다. `MILESTONES.md`와 과거 CHANGELOG의 뺄셈 공식은 당시 이력으로 보존한다.

# 2026-11-25 — F9 패널 높이·Tick fallback 동기화

- F9의 620px 상한을 제거하고 화면 높이에서 32px 여백만 뺀 영역을 사용한다. 전체 QA 컨트롤은 외부 스크롤, 아이템 목록은 최소 200px의 내부 스크롤로 분리하며 닫기 버튼은 스크롤 밖에 둔다.
- 보험 QA 진행 기본값을 1,500에서 3,000Tick으로 맞췄다. 씬·프리팹에 해당 필드의 직렬화 오버라이드는 없었다.
- `M7EconomyConfig` fallback을 실제 CSV의 스크롤 2/40/100·보험 3000/6000과 동기화했다. 만료 로그도 하드코딩 50 대신 설정값을 표시한다.
- 새 Canvas·Singleton·씬·프리팹 변경은 없다. 1920×1080·1280×720 실제 스크린샷은 Play 검증에서 남긴다.

## 2026-11-25 — M10 전투 피드백

- `CombatFeedback`은 상태를 저장하는 새 MonoBehaviour/Singleton이 아니라 정적 로그 버퍼와 수명 제한 월드 팝업만 제공한다. 화면 로그는 기존 `M10ProgressionHUD.OnGUI`가 읽는다.
- 피해는 Player/Enemy HP를 실제로 감소시킨 뒤의 값, 회복은 최대 HP 클램프 후 실제 증가량만 표시한다.
- 보스 고정 광역 피해는 전용 플래그를 전달해 일반 피격과 색·로그를 구분한다.
- 런타임·Editor 전체 컴파일 오류 0. 기존 obsolete API 경고만 존재한다.
- 씬·프리팹·`ProjectSettings/PackageManagerSettings.asset` 변경 없음. 상황별 Play 스크린샷과 동시 팝업 성능은 대기.

## 2026-12-01 — M11 황혼·심야 연출 / 탈출 경계 / 보호 주머니 UI

- 시간 상태 소유자는 `DungeonClock`, 연출 수치는 `m11_time.csv`, 표시만 `M11NightPresentation`이 담당한다.
- 새 Canvas·Singleton 없이 기존 부트스트랩과 HUD를 재사용했다.
- 탈출 완료 판정을 플레이어 입력보다 먼저 실행해 Update 순서 의존성을 제거했다.
- 영지와 던전의 보호 주머니는 동일한 `LootRuntimeState.ProtectedPocket`을 바인딩한다.
## 2026-12-01 — 보호 주머니 UI 전면 수정

- 고정 앵커를 제거하고 실제 격자 높이 기반 스크롤 흐름으로 통합했다.
- 장착 검색을 최상위 목록에서 재귀 컨테이너 검색으로 확장하고 실패 시 원상 복구하도록 했다.
- `ProceduralHealthBar`는 컴포넌트가 아니라 생성한 표시 루트의 가시성을 제어한다.
## 2026-12-01 — M11 동시 퀘스트
- 상태 소유자는 `QuestRuntimeState` 하나로 유지하고 새 Singleton·Canvas를 추가하지 않았다.
- 상인별 상한은 `m11_time.csv`의 `max_active_per_merchant`에서 읽는다.
- 납품 선택은 퀘스트별 목록으로 분리했고, 원정 결과는 활성 퀘스트 전체에 독립 적용한다.
- v9 단일 필드는 읽기 호환용으로 유지하며 목록이 없을 때만 변환한다.

## 2026-12-01 — M11 지도
- 기존 미니맵 카메라·RenderTexture를 제거해 몬스터와 비공개 맵 정보가 새지 않게 했다.
- 탐험 상태 변경은 `DiscoverRoom`과 `RoomDiscovered` 이벤트 한 곳으로 모았다.
- 전체 지도 모달은 `PauseMenuController.BlocksWorldInput`에 연결하며 새 Canvas·Singleton·세이브 필드를 추가하지 않았다.
- 미탐험 방과 연결선은 모두 숨기는 방식을 사용한다.

## 2026-12-02 — 월식 출격 경고·보험 UI
- 기존 영지 HUD Canvas와 출격 패널 안에서 팝업을 구성했으며 새 Canvas·Singleton을 추가하지 않았다.
- `다시 보지 않기`는 진행 세이브가 아닌 PlayerPrefs UI 설정으로 영구 보존한다.
- 보험 목록은 고정 영역 내부 스크롤로 제한해 출격 패널과의 겹침을 막았다.

## 2026-12-02 — 영지·퀘스트·지도 UI 정리
- 보험 데이터는 기존 `LootRuntimeState`를 그대로 사용하고 표시 위치만 방어구상 탭으로 옮겼다.
- Q 퀘스트 창과 M 지도는 기존 OnGUI 컴포넌트를 재사용하며 새 Canvas·Singleton을 추가하지 않았다.
- 두 모달 모두 `PauseMenuController.BlocksWorldInput`에 연결하고 Tick을 소비하지 않는다.

## 2026-12-14 — 오크 십자 공격 발동 이펙트

- 보스 공격의 예고 형태를 발동 VFX까지 전달해 십자/광역 표시와 실제 피해 판정이 일치하도록 했다.
- 십자와 광역은 동일한 페이드 시간·색·카메라 흔들림 설정을 재사용하며 새 Canvas·Singleton·씬·프리팹 변경은 없다.

## 2026-12-14 — 궁수 화살 방향·월식 QA 초기화

- 궁수 화살은 원본 스프라이트의 +Y 기준축과 `Atan2`의 +X 기준축 차이만 보정하며 발사 판정·피해·Tick은 바꾸지 않았다.
- 월식 초기화는 기존 `M11EclipseState` 소유 상태와 PlayerPrefs 경고 설정을 되돌리고, 현재 씬의 월식 상호작용 오브젝트만 제거한다. 새 상태 소유자·Canvas·씬·프리팹 변경은 없다.

## 2026-12-14 — 월식의 파편 생성·가시성

- 파편 배치는 기존 경로 거리 계산을 유지하되 문·상자·계단·탈출구·전리품·액터 칸을 제외한다.
- 정적 생성 플래그와 실제 씬 오브젝트 생존 여부를 함께 확인해 층 전환 후 유실을 복구한다. 세이브 스키마·씬·프리팹 변경은 없다.

## 2026-12-14 — 궁수 수량·활 크기·조준 판정

- 층별 궁수 수는 `m10_floor_spawns.csv`의 `archer_count`가 소유하며 과거 7열 CSV는 궁수 ID 유무로 0/1 호환한다.
- 조준 시작은 기존 직선·사거리·시야 조건을 유지하고, 완료 판정만 사거리 중심으로 분리했다. 회피도 공격 Tick을 소비해 같은 턴 추가 이동을 막는다.
- 활 크기 0.6, 좌우 오프셋 0.15, 높이 0.06은 한 상수 그룹으로 관리한다. 새 Canvas·Singleton·세이브·씬·프리팹 변경은 없다.

## 2026-12-14 — 다중 Tick 행동 중 Enemy 이동 연출

- `TickManager`의 순서·비용을 바꾸지 않고 Enemy 논리 이동 완료 후 공개 조회 API로 다음 행동 시각만 비교한다.
- 비가시 홉은 항상 생략하고, 같은 Enemy가 Player보다 먼저 다시 행동할 때만 보이는 홉을 3배속으로 재생한다. Player 직전 마지막 홉과 공격·피격·궁수 조준·보스 연출은 유지한다.
- 새 상태 소유자·Canvas·Singleton·CSV·세이브·씬·프리팹 변경은 없다.

## 2026-12-14 — 궁수 조준선·피격 플래시 복구

- 궁수 조준선은 표시만 LateUpdate에서 현재 셀로 갱신하며 사거리·피해·Tick 판정은 바꾸지 않는다. 발사 순간 시야 차단은 최신 사용자 결정대로 회피 처리한다.
- 피격 색 복구는 SpriteRenderer에 붙는 경량 실행기 하나가 소유한다. 연속 호출은 최초 원색을 유지한 채 코루틴만 재시작하므로 중첩 코루틴 간 색상 경합이 없다.
- 새 Canvas·Singleton·CSV·세이브·씬·프리팹 변경은 없다.

## 2026-12-15 — M12 궁수·제단지기 식별성 다듬기

- 궁수의 조준선 색과 발사 결과는 `CanArcherShotHit` 한 곳에서 사거리·시야를 계산한다. 표시와 판정이 서로 다른 조건으로 갈라지는 회귀를 막았다.
- 활 위치는 기존 좌우 반전 구조를 유지한 채 오프셋만 X `0.15→0.22`, Y `0.06→0.02`로 조정했다. 실제 몸체 겹침과 좌우 대칭은 Play 검증 대기다.
- 제단지기는 기존 `M10EnemyVisualCatalog`의 `wizzard_m` 4프레임을 재사용한다. 별도 상태 소유자·Canvas·Singleton을 만들지 않고 월드 `TextMesh` 이름표와 기존 전투 로그를 사용한다.
- 월식의 파편 표시·상호작용은 변경하지 않았다. 새 씬·프리팹·세이브 변경도 없다.

## 2026-12-15 — M12 경제 A

- 층별 XP·포션 재고·드롭 배율·다회용 포션 수치는 `m12_economy.csv`가 소유한다.
- 다회용 포션은 기존 소비 아이템 사용 경로와 보호 주머니 경로를 재사용하되, 아이템 삭제 대신 인스턴스 잔여 횟수만 감소시킨다.
- 세이브를 v10으로 올리고 v9 원본을 `save_v9.bak`으로 보존한다. 이전 세이브에는 다회용 포션이 없으므로 기존 아이템 변환은 없다.
- 새 Canvas·Singleton은 없다. 포션 구매 UI는 기존 잡화상 구매 목록을 재사용한다.
# 2026-12-16 — M12 HUD·지도 아이콘 1차

- 별도 Canvas·Singleton·이미지 복제 없이 `HudIconDrawing`에서 공용 모양과 색을 소유한다.
- HUD의 긴 상태 문구는 아이콘으로 줄이고 상세 정보는 마우스 오버 툴팁으로 유지한다.
- 미니맵·M 지도·범례가 같은 상자·계단·탈출구·전리품·제단 아이콘을 사용한다.
- Play 검증: 작은 해상도 가독성, 한글 폰트와 무관한 도형 판독성, XP 패널 비겹침.

# 2026-12-16 — M12 아이템 행동 바 버티컬 슬라이스

- `UiActionButtonStyle`이 던전 인벤토리·루팅 창·영지 Stash의 아이콘, 활성 색, 비활성 색, 사유 툴팁을 한 곳에서 관리한다.
- 버튼은 선택 상태에 따라 사라지지 않고 비활성화된다. 장착·사용·보호·꺼내기·버리기·Stash 이동·열린 가방 이동·판매에 적용했다.
- 더블클릭·Ctrl+클릭·드래그·R 회전과 기존 Tick 차감 API는 수정하지 않았다.
- Play 검증: 모든 출처별 활성 조건, 비활성 사유, 루팅 2/4Tick, 원자적 장비 교체, 판매 재확인 회귀.

# 2026-12-16 — M12 장비 슬롯 버티컬 슬라이스

- `UiEquipmentSlotStyle`이 무기·방패·갑옷·가방·반지·목걸이 실루엣과 빈 슬롯·등급·보험·장착 가능 색을 소유한다.
- 영지 출격 준비에도 반지 Ⅰ·Ⅱ·목걸이를 추가하고 기존 세로 스크롤 흐름에 포함했다.
- 장착·교체·해제 데이터와 Tick 경로는 변경하지 않고 표시와 영지 장신구 해제 진입점만 연결했다.
- Play 검증: 7슬롯 가독성, 선택 장비 호환 강조, 장신구 Stash 해제, 5×6 가방·3×3 보호 주머니 회귀.

# 2026-12-16 — M12 퀘스트 아이콘 버티컬 슬라이스

- `QuestIconPresenter`는 상태를 소유하지 않고 `QuestDefinition`과 `QuestRuntimeState.ActiveQuestState`만 읽어 Q 모달과 영지 상인 화면에 같은 표시를 제공한다.
- 목표 종류·층·심야·인레이드·시간 제한과 우호도·Gold·아이템 보상을 공용 `HudIconDrawing` 도형으로 표시한다.
- 기존 설명 문구와 퀘스트 수락·진행·납품·보상 API는 유지해 아이콘만으로 의미가 사라지거나 판정이 달라지지 않게 했다.
- 새 Canvas·Singleton·세이브·CSV·씬·프리팹 변경은 없다.
- Play 검증: 42개 퀘스트의 아이콘 조합·툴팁·좁은 화면 잘림, 진행도 갱신, 동시 진행·납품·보상 회귀.
