# Codex 작업지시 — BUG-067 다중 Tick 행동 후 입력 지연 (M11 포함, 2026-12-14)

브랜치: `feature/m11-time-night-season` (작업 전 `git status`·브랜치 확인)

## 문제
공격·포션·상자 개봉(10Tick) 등 여러 Tick짜리 행동 뒤 다음 입력까지 약 1초 이상 걸린다.
층 어딘가에 돌아다니는 몹이 1마리만 있어도 생기며, 안 보이는 몹도 동일.

## 원인
- 10Tick 동안 몹이 최대 10번 행동한다 (명세, M10 결정 14 — **Tick 비용은 변경 금지**).
- `EnemyTurnActor.HopTo`는 논리 이동·`CompleteMyTurn`을 먼저 하지만, 같은 몹의 다음 턴은
  `turnPendingDuringAnimation`으로 홉 연출(`enemyMoveDuration` 0.1초)이 끝나야 진행된다.
  → 10번 연속 홉 = 실제 약 1초+ 대기.
- BUG-066 수정(`IsAutoResting`일 때 생략·3배속)은 자동 휴식에만 적용된다.

## 결정 (사용자: M11에 포함)
BUG-066 조건을 "자동 휴식 중"에서 **"Tick이 몰아서 흐르는 중"**으로 넓힌다.

### 규칙 (`HopTo` 연출 루프)
1. **안 보이는 몹 (`!IsVisibleToPlayer()`):** 휴식 여부와 무관하게 **항상 연출 생략**(즉시 도착). 어차피 안 그려진다.
2. **보이는 몹의 중간 홉:** 이 몹이 Player 차례 전에 **또 행동할 예정**이면 3배속(`RestVisibleHopSpeedMultiplier` 재사용, 이름은 `FastForwardHopSpeedMultiplier` 등으로 정리 가능).
   - 판정: `CompleteMyTurn()` 직후 이 몹의 `NextActionTime` < Player의 `NextActionTime` (`TickManager.GetActorNextActionTime`)이면 중간 홉.
3. **보이는 몹의 마지막 홉** (Player 차례 직전): 기존 속도 그대로 → 플레이어가 최종 위치 이동은 정상 연출로 본다.
4. 자동 휴식 중에는 기존 BUG-066 동작 유지 (위 규칙이 이를 포함하면 `IsAutoResting` 분기 정리 가능).
- 보스 패턴·궁수 조준선·피격 이펙트·공격 애니메이션은 건드리지 말 것 (이동 홉만 대상).
- 몹 동시 행동 순서·스케줄러(`TickManager`) 로직 변경 금지.

## 문서
- `QA/BUGS.md` BUG-067 → Fixed — Play 검증 대기, 원인·수정 기입.
- `QA/TESTCASES_M11.md` TC 추가:
  - 돌아다니는 몹이 있는 층(보임/안 보임 각각)에서 인접 공격 → 다음 입력 지연 체감 없음
  - 포션 사용·상자 개봉(10Tick)도 동일
  - 보이는 몹은 마지막 한 칸은 정상 속도로 보임, 최종 위치 정확
  - 1Tick 이동·대기 시 몹 연출은 기존과 동일 (회귀)
  - 자동 휴식 BUG-066 회귀 (TC-M11-84)
- `CHANGELOG` 기록.

## 제약
- 새 Canvas·Singleton 금지, `ProjectSettings/PackageManagerSettings.asset` 커밋 금지.
- push 하지 말 것. 커밋 후 해시와 함께 보고.
