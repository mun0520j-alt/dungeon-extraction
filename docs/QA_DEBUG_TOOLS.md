# QA·디버그 도구 목록

> 모든 런타임 QA 기능은 `#if UNITY_EDITOR || DEVELOPMENT_BUILD` 안에 있다. **공개 빌드(Development Build 해제)에는 포함되지 않는다.**
> QA 기능을 쓴 원정은 `M3MeasurementAutomation.MarkDebugRun()`으로 측정 CSV에서 제외된다.
> 새 QA 기능을 추가하면 이 문서에 한 줄 추가한다.

## 1. 던전 단축키 (`ExpeditionDebugCommands`)

단축키 표는 `ExpeditionDebugCommands.cs`의 `Hotkeys` 한 곳에서 관리한다. F3 격자 도움말 문구도 이 표에서 자동 생성된다.

| 키 | 기능 | 파일 |
|---|---|---|
| F3 | 타일 격자 오버레이 (Floor/Wall/Room ID/문·상자·계단·액터) | `.TileGrid.cs` |
| F4 | 빠른 검증 맵: 플레이어 주변 9×9, 왼쪽 상자 / 위 Enemy / 오른쪽 탈출구 | `.DebugMap.cs` |
| F5 | 출격 가방을 첫 드롭 아이템으로 가득 채우기 | `.cs` |
| F6 | 측정 패널: Seed 고정·복사·Random 전환, 현재 맵 검증, CSV 경로 | `.Panels.cs` |
| F7 | 현재 Tick·장비·HP 유지하고 5층으로 이동 | `.cs` |
| F8 | 플레이어 칸 바닥 더미 25칸 채우기 | `.cs` |
| F9 | 아이템 생성·보험 Tick + M10 층 이동(1~10)·보스 처치·엘리트/지정 몹 소환·엘리트 스크롤 드롭·스크롤 상점 해금/누적 Tick 설정 | `.Panels.cs` |
| F9 | M10 원정 레벨 1~12 설정·경험치 +100·최근 경험치 획득 3건·포션 3종 지급·진행 중 회복 상태 확인 | `.Panels.cs` |
| F9 | M11 상인별 우호도·레벨 설정, 현재 퀘스트 목표 완료·초기화, 월식 이벤트 전체 초기화, 지정 몬스터 ID로 궁수 소환 | `.Panels.cs` |

- **F6·F9 패널이 열려 있는 동안 월드 입력(이동·상호작용·인벤토리)은 막힌다** (`PauseMenuController.DebugPanelOpen`). 같은 키로 닫는다.
- 일시정지(Esc) 중에는 단축키도 동작하지 않는다.

## 2. 인스펙터 ContextMenu

| 컴포넌트 | 메뉴 | 기능 |
|---|---|---|
| ExpeditionDebugCommands | QA/Set Elapsed Tick | `targetElapsedTicks`로 누적 Tick 설정 (1,440 경계 확인) |
| ExpeditionDebugCommands | QA/Set Player HP | `targetPlayerHP`로 HP 설정 |
| ExpeditionDebugCommands | QA/Advance Insurance Ticks | 보험 대기 `insuranceAdvanceTicks`만큼 진행 후 저장 |
| ExpeditionDebugCommands | QA/Toggle Tile Grid · Build M1 Debug Map · Fill M2 Bag · Jump To Floor 5 · Fill Ground Loot Pile | 단축키와 동일 |
| DungeonRunManager | QA/Validate Generated Run | 현재 생성 맵 검증 |

## 3. 영지 QA 버튼 (상인 `퀘스트` 탭 하단, M8)

| 버튼 | 기능 |
|---|---|
| 납품품 지급 | 현재 납품 퀘스트 대상 아이템을 인레이드로 Stash에 지급 |
| 현재 목표 완료 | 진행 중 퀘스트 목표를 완료 상태로 |
| 우호도·Gold 지급 | 우호도 300 · Gold 2,000 |
| 퀘스트 초기화 | 퀘스트·분기·우호도·레벨 초기화 |

## 4. 에디터 메뉴 자동 검증 (`Dungeon Tools/QA/`)

| 메뉴 | 대상 |
|---|---|
| M3 Automation | 측정·Seed·분포 |
| M6 Grid Model Validation | 격자 인벤토리 모델 |
| M7 Meta Economy Validation | 잡템·구매·보험 분포 |
| M8 Quest Data Validation | 퀘스트 9개·선행·우호도 300·인레이드 납품/운반·누적 생환 |
| M9 Stash Validation | Stash CSV 크기·격자 배치·중첩 4단계·임시 보관함·세이브 v6 계약 |
| M11 Validate Data | 심야·7층 폐쇄·보호 주머니·무게·오크 십자·상인 4명·퀘스트 42개·궁수 CSV 계약 |

## 5. 측정 CSV (`M3MeasurementAutomation`)

- 경로: `%USERPROFILE%\AppData\LocalLow\Watshoi_Maker\Dungeon Extraction\M3Measurements\expedition_runs_v4.csv`
- 디버그 기능을 쓴 원정은 기록하지 않는다.

## F9 — M10 시간·스크롤 상점 (2026-11-23 개선)

- **던전 경과**: 현재 `경과 / 2880 Tick`과 MIA까지 남은 분을 표시. `MIA 직전(2879)` · `+10` · `+100` · 직접 입력 후 `이 값으로`. (Inspector의 `QA/Set Elapsed Tick` 기본값도 2879로 변경)
- **스크롤 상점**: 해금 여부·재고(n/3)·충전 진행(n/10000, 원정 끝날 때 반영) 표시. `해금` · `충전 직전(9999/재고 0)` · `재고 가득(3)` · `재고 0` · 직접 입력(`충전 진행 Tick`, `재고`) 후 `적용`.
- **경험치 추적**: 레벨 줄 아래에 최근 획득 3건을 `획득량 · 사유 · 현재 레벨/XP`로 표시한다. 처치·첫 도착·빠른 도착은 Console의 `[M10XP]` 로그와 동일하게 기록된다.
- **패널 레이아웃**: F9는 화면 위아래 16px을 제외한 전체 높이를 사용한다. QA 컨트롤 전체를 스크롤할 수 있고 아이템 목록은 최소 200px(버튼 약 6줄)를 확보한다. `닫기 (F9)`는 스크롤 밖 하단에 고정된다.
- **보험 진행**: 기본 진행량은 실제 보험 반환 확인 대기와 같은 3,000Tick이다.

## F9 — M11 시간·주머니·월식

- `심야 직전 1799`, `심야 시작 1800`, `7층 폐쇄 직전 2219`로 경계값을 설정한다.
- 완료 퀘스트 수를 10·30으로 만들어 보호 주머니 2×3·3×3 해금을 확인한다.
- 월식 제단 해금/ON 버튼은 공개 빌드에서 제외되며 사용 원정은 측정 CSV에서 제외한다.
- `월식 이벤트 전체 초기화`는 제단 해금·ON, 현재 원정의 제단지기/파편 진행과 생성 오브젝트, 출격 경고 숨김 설정을 모두 초기화하고 즉시 저장한다. 영지와 던전 모두에서 사용할 수 있다.
- `현재 층 최원거리 파편 강제 생성`은 퀘스트·시간 조건을 우회해 현재 층의 겹치지 않는 최원거리 칸에 파편을 만들고, F9 상태 줄과 Console에 좌표를 표시한다. 측정 원정에서는 제외된다.
- 상인별 우호도·레벨과 현재 퀘스트 완료/초기화를 직접 설정한다. 선택한 상인만 변경된다.
- 지정 몬스터 소환에 `goblin_archer_f3`·`goblin_archer_f6`·`goblin_archer_f8`을 입력해 조준·화살·근접 행동을 확인한다.
| F9 → 현재 층 지도 공개 | 현재 층 모든 방을 방문 상태로 만들어 지도 UI를 검증한다. 측정 원정 제외 | Editor / Development Build |

## F9 — M12 계절

- 봄·여름·가을·겨울 강제 설정, 비 이벤트 ON/OFF, 동상 0~3단계를 설정한다.
- 현재 계절 누적 Tick·연속 이동 수·동상 단계를 표시하며 사용 원정은 측정에서 제외한다.
- `현재 방 즉시 조사`는 인접 방 정보를 공개하고, `현재 방 비밀 방 강제`는 현재 방 옆 빈 청크에 보상 방을 개방한다.
