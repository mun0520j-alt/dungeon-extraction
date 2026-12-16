using System.Collections;
using UnityEngine;
using UnityEngine.Tilemaps;

// Dungeon Tools 10) 가장 단순한 형태의 Enemy ITurnActor 구현체. Tick 파이프라인이 Player 외의
// 실제 액터에서도 end-to-end로 정상 동작하는지 검증하기 위한 약식(1차) 구현이다(2026-08-28).
//
// PlayerTurnActor와 이동/애니메이션 로직(벽 판정, 셀<->월드 좌표 변환, 홉 애니메이션)이 상당 부분
// 중복된다. 지금은 "파이프라인이 실제로 동작하는지 확인"이 최우선 목표라 의도적으로 중복을
// 허용한 것 — 이 로직이 정상 동작 확인되면, 그때 Player/Enemy 공통 이동 로직을 별도
// 컴포넌트/유틸리티로 뽑아내는 리팩터링을 진행할 예정(2026-08-28 사용자 결정).
//
// 등록/해제는 Player와 동일하게 self-register 방식을 쓴다(2026-08-28, 최초엔 "스폰 시스템이
// 생기면 그때 외부 등록 방식으로" 미뤄뒀다가 바로 수정 — Enemy도 씬에 배치만 해두면 자동으로
// 등록되는 게 검증에 필요했고, 생각해보니 나중에 스포너가 Instantiate()로 생성해도 OnEnable은
// 똑같이 자동 호출되니까 self-register가 Player 전용일 이유가 없었음). 스포너가 생기더라도
// 스포너 쪽에서 등록 코드를 따로 짤 필요 없이 Instantiate만 하면 이 OnEnable이 알아서 처리한다.
public partial class EnemyTurnActor : MonoBehaviour, ITurnActor
{
    [Header("행동 타입")]
    [Tooltip("이 몹이 자기 턴에 무엇을 할지 결정한다. 종류가 늘어나면 EnemyBehaviorType enum에 추가한다.")]
    [SerializeField] private EnemyBehaviorType behaviorType = EnemyBehaviorType.Idle;

    [Header("타일맵 참조 (Inspector에서 MapGenPreview/Floor, /Walls 드래그해서 연결)")]
    [Tooltip("벽 충돌 판정용. 이 칸에 타일이 있으면 이동 불가.")]
    [SerializeField] private Tilemap wallsTilemap;
    [Tooltip("바닥 판정용 + 셀<->월드 좌표 변환 기준. 이 칸에 타일이 없으면(맵 바깥) 이동 불가.")]
    [SerializeField] private Tilemap floorTilemap;

    [Header("이동 연출 (PlayerTurnActor와 동일한 홉 애니메이션, 실시간 기준 — tick과 무관)")]
    [SerializeField] private float hopDuration = 0.12f;
    [SerializeField] private float hopHeight = 0.15f;
    // 자동 휴식 중 플레이어에게 보이는 몹의 이동 연출 재생 배속 (연출 전용 값, BUG-066).
    private const float FastForwardHopSpeedMultiplier = 3f;

    [Header("시야/추적 (2026-08-28 추가)")]
    [Tooltip("이 몹이 Player를 감지할 수 있는 최대 거리(칸, 원형 반경) — 이 범위 밖이면 시야가 안 막혀도 못 본다.")]
    [SerializeField] private int sightRangeInTiles = 5;

    // [2026-09-03 신규] 전투 스탯 — PlayerTurnActor와 동일한 placeholder 목적(3단계 아이템/스탯
    // 시스템이 들어오기 전까지 임시). 몹마다 스탯만 다르게(2~3종) 두는 버티컬 슬라이스 방침이라
    // Inspector에서 몹 프리팹별로 값을 다르게 세팅하면 그대로 난이도 차등이 됨.
    [Header("전투 (2026-09-03 신규, placeholder — 인스펙터에서 확인용)")]
    [SerializeField] private int maxHP = 200;
    [SerializeField] private int currentHP = 200;
    // M4 전투 단위 재조정 기준: 기본 장비 Player 실효 방어 37에 타격당 13 피해,
    // Player HP 100을 8회 공격하면 사망한다.
    [SerializeField] private int attackPower = 50;
    [SerializeField] private int defensePower = 10;

    // 피격 플래시와 애니메이션 제어에 사용한다.
    private SpriteRenderer spriteRenderer;
    private Animator spriteAnimator;
    private M10SpriteAnimation catalogAnimation;
    private M10EnemyDefinition m10Definition;

    // AI는 차례가 오면 즉시 판단해서 바로 CompleteTurn을 불러야 하는 게 정상 동작이라(Player와
    // 반대), 이 호출을 깜빡하는 버그가 생기면 TickManager 워치독이 곧바로 잡아내야 한다.
    public bool SuppressStuckTurnWarning => false;

    // ITurnActor.CurrentCell 구현 — TickManager.IsCellOccupied()가 Player/Enemy 겹침 방지를 위해
    // 조회한다(2026-08-28 추가, ITurnActor.cs 주석 참고).
    public Vector3Int CurrentCell => currentCell;
    public Tilemap FloorTilemap => floorTilemap;

    // 4방향만(대각선 없음) — PlayerTurnActor와 동일한 이동 규칙(2026-08-27 확정).
    private static readonly Vector3Int[] FourDirections =
    {
        new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0),
        new Vector3Int(-1, 0, 0), new Vector3Int(1, 0, 0),
    };

    private Vector3Int currentCell;
    private bool isAnimating;
    private bool isInitialized;
    private bool turnPendingDuringAnimation;
    private bool isBoss;
    private int bossPatternStep;
    private bool bossAoePending;
    private bool bossCrossPending;
    private Vector3Int bossAoeCell;
    private int bossLootSeed;
    private bool isElite;
    private bool isNightEnemy;
    // 원정 도중 생성되는 Enemy는 이미 진행된 전역 시간에서 시작해야 한다. 초기 층 생성은 0,
    // 심야·QA 런타임 생성은 DungeonClock의 현재 Tick을 ConfigureInitialScheduleTime으로 받는다.
    private float initialScheduleTime;
    private float eliteScrollDropChance;
    [SerializeField, Min(1)] private int bossAoeFinalDamage = 35;
    private GameObject bossTelegraph;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public void DebugTeleportTo(Vector3Int cell)
    {
        if (!TryInitialize()) return;
        StopAllCoroutines();
        isAnimating = false;
        currentCell = cell;
        transform.position = GetCellCenterWorldPosition(cell);
    }
#endif

    public void ConfigureM10Identity(M10EnemyDefinition definition)
    {
        m10Definition = definition;
        isElite = definition?.IsElite ?? false;
        eliteScrollDropChance = Mathf.Clamp01(definition?.ScrollDropChance ?? 0f);
        bossAoeFinalDamage = M10DungeonConfig.BossAoeFinalDamage;
        M12SeasonDefinition season = M12SeasonState.Active;
        maxHP = Mathf.Max(1, Mathf.RoundToInt(maxHP * season.EnemyHPMultiplier));
        currentHP = maxHP;
        attackPower = Mathf.Max(1, Mathf.RoundToInt(attackPower * season.EnemyAttackMultiplier));
        SpriteRenderer seasonalBody = spriteRenderer != null ? spriteRenderer : GetComponentInChildren<SpriteRenderer>();
        if (seasonalBody != null) seasonalBody.color *= season.Tint;
        if (isElite)
        {
            SpriteRenderer body = seasonalBody;
            if (body != null)
            {
                EliteSpriteOutline.Attach(body, M10DungeonConfig.EliteOutlineColor, M10DungeonConfig.EliteOutlinePixels);
            }
        }
        healthBar?.SetFill(1f);
        ConfigureArcherVisual();
    }

    // behaviorType(Idle/Wander)은 "Player를 못 봤을 때의 평소 기본 행동"이고, 추적은 그 위에
    // 얹히는 임시 상태다(2026-08-28 결정, "감지 -> 추적 -> 놓치면 마지막 위치 -> 배회 복귀"
    // 요청 반영) — 그래서 EnemyBehaviorType에 별도 Trace 항목을 안 만들고 이 두 필드로
    // 상태를 따로 추적한다. isTracing=true면 매 턴 Player의 "현재" 셀로 다시 경로를 계산해서
    // 쫓아가고, 시야에서 놓치면 lastKnownPlayerCell(마지막으로 본 위치)까지만 마저 쫓아간 뒤
    // 거기 도착하면 isTracing=false로 전환하고 주변 Search 3회 후 기본 행동을 재개한다.
    private bool isTracing;
    private Vector3Int? lastKnownPlayerCell;
    private int searchActionsRemaining;
    private bool pendingRoomAlert;

    public bool IsHuntingPlayer => isTracing || searchActionsRemaining > 0 || pendingRoomAlert;
    public static bool AnyEnemyHuntingPlayer()
    {
        foreach (var enemy in FindObjectsByType<EnemyTurnActor>())
            if (enemy != null && enemy.IsHuntingPlayer) return true;
        return false;
    }

    // [2026-09-04 신규] "방금 새로 감지됨"을 표시하는 머리 위 "!" — 별도 스프라이트 에셋 없이
    // TextMesh(유니티 기본 3D 텍스트 컴포넌트)로 즉석에서 만든다(2026-09-04, 사용자 요청:
    // "인식된 그 1tick 동안 위에 ! 나오는 것도 추가"). OnTurnStart 맨 위에서 항상 껐다가
    // 이번 턴에 신규 감지됐을 때만 다시 켜므로, 결과적으로 "감지된 바로 그 1틱 동안만" 보인다.
    private GameObject alertIndicatorObject;

    // [2026-09-04 신규] 머리 위 HP바 — Player와 통일된 막대 형식(ProceduralHealthBar.cs 참고,
    // 사용자 요청: "enemy하고 player 통일해야하잖아"). AlertIndicator와 같은 완전 자체 생성
    // 컴포넌트라 Inspector 세팅 없이 Awake에서 AddComponent만 하면 된다.
    private ProceduralHealthBar healthBar;

    private void Awake()
    {
        TryInitialize();
    }

    private void Start()
    {
        if (TryInitialize()) return;
        Debug.LogError("[EnemyTurnActor] wallsTilemap/floorTilemap이 연결되지 않아 Enemy를 비활성화합니다.");
        enabled = false;
    }

    public void ConfigureRuntime(Tilemap walls, Tilemap floor, EnemyBehaviorType behavior, float moveDuration, float moveHeight)
    {
        wallsTilemap = walls;
        floorTilemap = floor;
        behaviorType = behavior;
        hopDuration = moveDuration;
        hopHeight = moveHeight;
        TryInitialize();
    }

    public void ConfigureCombatStats(int hp, int attack, int defense)
    {
        maxHP = Mathf.Max(1, hp);
        currentHP = maxHP;
        attackPower = Mathf.Max(1, attack);
        defensePower = Mathf.Max(0, defense);
        healthBar?.SetFill(1f);
    }

    public void ConfigureInitialScheduleTime(float absoluteTime)
    {
        initialScheduleTime = Mathf.Max(0f, absoluteTime);
    }

    public void ConfigureBoss(int lootSeed)
    {
        isBoss = true;
        bossLootSeed = lootSeed;
        sightRangeInTiles = 100;
    }

    public void ConfigureNightEnemy()
    {
        isNightEnemy = true;
        int pct = M11TimeConfig.NightStatPercent;
        maxHP = Mathf.Max(1, Mathf.RoundToInt(maxHP * pct / 100f));
        currentHP = maxHP;
        attackPower = Mathf.Max(1, Mathf.RoundToInt(attackPower * pct / 100f));
        if (spriteRenderer != null)
        {
            spriteRenderer.color = M11TimeConfig.NightTint * M12SeasonState.Active.Tint;
            EliteSpriteOutline.AttachPulsing(spriteRenderer, M11TimeConfig.NightOutlineColor,
                M11TimeConfig.NightOutlinePixels, M11TimeConfig.NightOutlinePulseSeconds);
        }
        healthBar?.SetFill(1f);
    }

    private void LateUpdate()
    {
        if (spriteRenderer == null) return;
        bool visible = true;
        if (DungeonClock.IsNightNow)
        {
            PlayerTurnActor player = PlayerTurnActor.Instance;
            if (player != null && player.FloorTilemap == floorTilemap)
            {
                int playerRoom = DungeonRoomRegistry.GetRoomId(floorTilemap, player.CurrentCell);
                int enemyRoom = DungeonRoomRegistry.GetRoomId(floorTilemap, currentCell);
                int distance = Mathf.Abs(player.CurrentCell.x - currentCell.x) + Mathf.Abs(player.CurrentCell.y - currentCell.y);
                visible = playerRoom >= 0 && playerRoom == enemyRoom || distance <= M11TimeConfig.NightRevealRange;
            }
        }
        spriteRenderer.enabled = visible;
        SetArcherVisible(visible);
        UpdateArcherAimLine();
        spriteRenderer.GetComponent<EliteSpriteOutline>()?.SetVisible(visible);
        healthBar?.SetVisible(visible);
        if (alertIndicatorObject != null && !visible) alertIndicatorObject.SetActive(false);
    }

    private bool TryInitialize()
    {
        if (isInitialized) return true;
        if (wallsTilemap == null || floorTilemap == null) return false;

        // 배치된 월드 좌표를 논리 좌표(셀)로 역산 — PlayerTurnActor.Awake()와 동일한 방식.
        currentCell = floorTilemap.WorldToCell(transform.position);

        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        spriteAnimator = GetComponentInChildren<Animator>();
        catalogAnimation = GetComponentInChildren<M10SpriteAnimation>();
        if (spriteRenderer == null)
        {
            Debug.LogWarning("[EnemyTurnActor] SpriteRenderer를 못 찾아서 발 위치 보정(Y) 없이 셀 바닥에 그대로 배치됩니다.");
        }

        CreateAlertIndicator();

        // [2026-09-04 신규] HP바 생성 + 초기값 반영.
        healthBar = gameObject.AddComponent<ProceduralHealthBar>();
        healthBar.SetFill((float)currentHP / maxHP);
        isInitialized = true;
        return true;
    }

    // 자식 오브젝트로 TextMesh "!" 하나를 만들어서 머리 위에 배치한다 — 프로젝트에 이미 있는
    // 스프라이트/폰트 에셋에 의존하지 않도록 유니티 기본 3D 텍스트 컴포넌트만 쓴다(임시 UI 목적이라
    // TextMeshPro 패키지 설치 여부와 무관하게 항상 동작하는 쪽을 택함). 평소엔 꺼둔다.
    private void CreateAlertIndicator()
    {
        alertIndicatorObject = new GameObject("AlertIndicator(!)");
        alertIndicatorObject.transform.SetParent(transform);
        // [2026-09-04 수정] HP바(ProceduralHealthBar, localOffset 기본값 0.9)와 같은 높이에
        // 겹치지 않도록 그보다 더 위(1.15)에 배치한다 — 순서상 "!" 표시가 HP바 위에 뜨는 게
        // 자연스럽다(감지 알림이 체력보다 더 눈에 띄어야 함).
        alertIndicatorObject.transform.localPosition = new Vector3(0f, 1.15f, 0f); // 머리 위, HP바보다 더 위

        var textMesh = alertIndicatorObject.AddComponent<TextMesh>();
        textMesh.text = "!";
        textMesh.characterSize = 0.15f;
        textMesh.fontSize = 80;
        textMesh.anchor = TextAnchor.LowerCenter;
        textMesh.alignment = TextAlignment.Center;
        textMesh.color = Color.yellow;

        var meshRenderer = alertIndicatorObject.GetComponent<MeshRenderer>();
        if (meshRenderer != null)
        {
            // 몹 스프라이트보다 항상 위에 그려지도록 정렬 순서를 넉넉히 높게 준다.
            meshRenderer.sortingOrder = 100;
        }

        alertIndicatorObject.SetActive(false);
    }

    // PlayerTurnActor.OnEnable()/OnDisable()과 동일한 self-register 패턴(2026-08-28로 확정,
    // 위 클래스 주석 참고). TickManager가 아직 씬에 없으면 Player 쪽처럼 여기서도 만들어서
    // 등록해준다 — 씬 초기화 순서(Awake/OnEnable 실행 순서)에 무관하게 항상 안전하게 등록되게 함.
    private void OnEnable()
    {
        var tickManager = TickManager.Instance;
        if (tickManager == null)
        {
            var host = new GameObject("TickManager(AutoCreated)");
            tickManager = host.AddComponent<TickManager>();
        }
        tickManager.RegisterActor(this, initialScheduleTime);
    }

    private void OnDisable()
    {
        ClearArcherAim();
        if (TickManager.Instance != null)
        {
            TickManager.Instance.UnregisterActor(this);
        }
    }

    // 매 턴 순서(2026-08-28 확정): 1) 지금 Player가 보이는지 확인 → 보이면 그쪽으로 추적.
    // 2) 안 보이지만 방금까지 추적 중이었다면 → 마지막 목격 위치까지 마저 이동(도착했으면 포기).
    // 3) 둘 다 아니면 → 평소 기본 행동(Idle/Wander).
    public void OnTurnStart()
    {
        if (isAnimating)
        {
            turnPendingDuringAnimation = true;
            return;
        }

        // [2026-09-04] 새 턴이 시작되면 일단 "!" 표시를 꺼둔다 — 아래에서 "이번 턴에 새로
        // 감지됐음"이 확인되면 그때만 다시 켠다. 이렇게 하면 표시가 "감지된 그 1틱 동안만" 떠있게
        // 된다(다음 턴 맨 위에서 항상 리셋되니까).
        if (alertIndicatorObject != null) alertIndicatorObject.SetActive(false);

        if (isBoss)
        {
            RunBossTurn();
            return;
        }

        if (RunArcherTurn()) return;

        if (pendingRoomAlert)
        {
            pendingRoomAlert = false;
            if (alertIndicatorObject != null) alertIndicatorObject.SetActive(true);
            CompleteMyTurn();
            return;
        }

        if (TryDetectPlayer(out var playerCell))
        {
            // isTracing이 이번 턴 이전엔 false였다가 지금 true가 되는 경우 = "방금 새로 감지됨".
            // 계속 추적 중이던 경우(매 턴 다시 감지되는 게 정상)에는 뜨지 않게 구분한다.
            bool isNewlyDetected = !isTracing;

            if (isNewlyDetected && alertIndicatorObject != null)
            {
                alertIndicatorObject.SetActive(true);
            }

            isTracing = true;
            searchActionsRemaining = 0;
            lastKnownPlayerCell = playerCell;
            if (isNewlyDetected)
            {
                M3MeasurementAutomation.RecordEnemyEncounter(this);
                AlertSameRoom(playerCell);
                // 발견 경고가 실제 대응 기회가 되도록 첫 행동은 이동·공격 대신 경계로 소비한다.
                CompleteMyTurn();
                return;
            }
            TryTraceTowards(playerCell);
            return;
        }

        if (isTracing && lastKnownPlayerCell.HasValue)
        {
            if (currentCell == lastKnownPlayerCell.Value)
            {
                isTracing = false;
                searchActionsRemaining = 3;
                Debug.Log($"[EnemySearch] {name}: 마지막 목격 위치 {lastKnownPlayerCell.Value} 도착, 주변 수색 시작");
            }
            else
            {
                TryTraceTowards(lastKnownPlayerCell.Value);
                return;
            }
        }

        if (searchActionsRemaining > 0)
        {
            searchActionsRemaining--;
            if (searchActionsRemaining == 0)
            {
                lastKnownPlayerCell = null;
                Debug.Log($"[EnemySearch] {name}: 수색 종료");
            }
            TryWanderStep();
            return;
        }

        RunDefaultBehavior();
    }

    private void RunBossTurn()
    {
        var player = PlayerTurnActor.Instance;
        if (player == null) { CompleteMyTurn(); return; }

        if (bossAoePending)
        {
            bossAoePending = false;
            bool cross = bossCrossPending;
            bossCrossPending = false;
            if (bossTelegraph != null) Destroy(bossTelegraph);
            catalogAnimation?.PlayAttackOnce();
            // 예고·피해 판정과 같은 형태를 발동 이펙트에도 전달한다.
            BossAoeImpactVfx.Spawn(
                floorTilemap.GetCellCenterWorld(bossAoeCell),
                cross,
                M11TimeConfig.OrcCrossRadius);
            var delta = player.CurrentCell - bossAoeCell;
            bool hit = cross
                ? (delta.x == 0 && Mathf.Abs(delta.y) <= M11TimeConfig.OrcCrossRadius)
                    || (delta.y == 0 && Mathf.Abs(delta.x) <= M11TimeConfig.OrcCrossRadius)
                : Mathf.Abs(delta.x) <= 2 && Mathf.Abs(delta.y) <= 2;
            if (hit) player.TakeFixedDamage(cross ? M11TimeConfig.OrcCrossDamage : bossAoeFinalDamage, true);
            Debug.Log($"[Boss] {(cross ? "십자" : "광역")} 발동 — 중심 {bossAoeCell}");
            if (cross || !IsOrcBoss) bossPatternStep = 0;
            TickManager.Instance.CompleteTurn(this, TickCost.Attack, cross ? "BossCross" : "BossAoE");
            return;
        }

        int distance = Mathf.Abs(player.CurrentCell.x - currentCell.x) + Mathf.Abs(player.CurrentCell.y - currentCell.y);
        if (distance > 1)
        {
            TryTraceTowards(player.CurrentCell);
            return;
        }

        catalogAnimation?.PlayAttackOnce();
        player.TakeDamage(attackPower, m10Definition?.Id ?? name);
        bossPatternStep++;
        bool scheduleRadial = bossPatternStep == 2;
        bool scheduleCross = IsOrcBoss && bossPatternStep >= 4;
        if (scheduleRadial || scheduleCross)
        {
            bossAoePending = true;
            bossCrossPending = scheduleCross;
            bossAoeCell = scheduleCross ? currentCell : player.CurrentCell;
            CreateBossTelegraph(scheduleCross);
            Debug.Log($"[Boss] {(scheduleCross ? "십자" : "광역")} 예고 — 중심 {bossAoeCell}, {M10DungeonConfig.BossAoeTelegraphTicks} Tick 뒤 발동");
        }
        float? minimumNextActionTime = null;
        if (bossAoePending)
        {
            // 추격 중 보스의 개인 시간축이 전역 시계보다 뒤처졌더라도 예고 직후 밀린 턴을
            // 따라잡으며 즉시 발동하지 않게 한다. 다음 행동 시각을 현재 전역 Tick+CSV 예고값 이상으로 맞춘다.
            float actorTime = TickManager.Instance.GetActorNextActionTime(this);
            float globalTime = ExpeditionManager.Instance?.ElapsedTicks ?? actorTime;
            minimumNextActionTime = globalTime + M10DungeonConfig.BossAoeTelegraphTicks;
        }
        TickManager.Instance.CompleteTurn(this, TickCost.Attack,
            bossAoePending ? "BossSingle+Telegraph" : "BossSingle", minimumNextActionTime);
    }

    private bool IsOrcBoss => isBoss && ExpeditionSession.CurrentFloor >= M10DungeonConfig.FinalBossFloor;

    private void CreateBossTelegraph(bool cross)
    {
        if (bossTelegraph != null) Destroy(bossTelegraph);
        bossTelegraph = new GameObject("BossAoETelegraph");
        bossTelegraph.transform.position = floorTilemap.GetCellCenterWorld(bossAoeCell);
        if (cross)
        {
            CreateTelegraphBar("Horizontal", new Vector3(M11TimeConfig.OrcCrossRadius * 2 + 1, 1f, 1f));
            CreateTelegraphBar("Vertical", new Vector3(1f, M11TimeConfig.OrcCrossRadius * 2 + 1, 1f));
        }
        else CreateTelegraphBar("Area", new Vector3(5f, 5f, 1f));

        var labelObject = new GameObject("TelegraphTickLabel");
        labelObject.transform.SetParent(bossTelegraph.transform, false);
        labelObject.transform.localPosition = new Vector3(0f, 0f, -0.02f);
        labelObject.transform.localScale = new Vector3(0.2f, 0.2f, 1f);
        var label = labelObject.AddComponent<TextMesh>();
        label.text = $"{M10DungeonConfig.BossAoeTelegraphTicks} Tick";
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.characterSize = 0.16f;
        label.fontSize = 48;
        label.color = Color.white;
        labelObject.GetComponent<MeshRenderer>().sortingOrder = 5;
    }

    private void CreateTelegraphBar(string nameSuffix, Vector3 scale)
    {
        var bar = new GameObject($"Telegraph_{nameSuffix}", typeof(SpriteRenderer));
        bar.transform.SetParent(bossTelegraph.transform, false);
        bar.transform.localScale = scale;
        SpriteRenderer renderer = bar.GetComponent<SpriteRenderer>();
        renderer.sprite = ProceduralSprite.GetWhiteSpriteCenterPivot();
        renderer.color = bossCrossPending ? new Color(1f, 0.48f, 0.05f, 0.34f) : new Color(1f, 0.1f, 0.05f, 0.28f);
        renderer.sortingOrder = 4;
    }

    private void AlertSameRoom(Vector3Int playerCell)
    {
        int roomId = DungeonRoomRegistry.GetRoomId(floorTilemap, currentCell);
        if (roomId < 0) return;
        foreach (var enemy in FindObjectsByType<EnemyTurnActor>())
        {
            if (enemy == null || enemy == this || enemy.floorTilemap != floorTilemap || enemy.IsHuntingPlayer) continue;
            if (DungeonRoomRegistry.GetRoomId(floorTilemap, enemy.currentCell) != roomId) continue;
            enemy.pendingRoomAlert = true;
            enemy.isTracing = true;
            enemy.lastKnownPlayerCell = playerCell;
            M3MeasurementAutomation.RecordEnemyEncounter(enemy);
            Debug.Log($"[RoomAlert] {name} → {enemy.name}: Room {roomId}, 마지막 목격 위치 {playerCell}");
        }
    }

    // 평소(Player를 못 봤을 때) 기본 행동 — 원래 OnTurnStart에 있던 로직을 그대로 옮긴 것뿐,
    // 동작은 안 바뀜(2026-08-28 리팩터링).
    private void RunDefaultBehavior()
    {
        switch (behaviorType)
        {
            case EnemyBehaviorType.Wander:
                TryWanderStep();
                break;

            case EnemyBehaviorType.Idle:
            default:
                // 가만히 있어도 "이번 턴엔 안 움직이기로 확정"한 행동이라 tick은 그대로 소비한다.
                CompleteMyTurn();
                break;
        }
    }

    // 지금 Player가 시야 반경 안에 있고 + 벽에 안 막혀서 실제로 보이는지 확인한다
    // (LineOfSight.cs 참고). Player가 씬에 없으면(테스트 중 등) 당연히 false.
    private bool TryDetectPlayer(out Vector3Int playerCell)
    {
        playerCell = default;

        var player = PlayerTurnActor.Instance;
        if (player == null) return false;

        playerCell = player.CurrentCell;
        var delta = playerCell - currentCell;
        if (delta.x * delta.x + delta.y * delta.y > sightRangeInTiles * sightRangeInTiles) return false; // 원형 반경 밖

        return LineOfSight.HasLineOfSight(currentCell, playerCell, wallsTilemap);
    }

    public bool IsVisibleToPlayer()
    {
        var player = PlayerTurnActor.Instance;
        if (player == null || wallsTilemap == null) return false;
        var delta = currentCell - player.CurrentCell;
        int range = player.SightRangeInTiles;
        return delta.x * delta.x + delta.y * delta.y <= range * range
            && LineOfSight.HasLineOfSight(player.CurrentCell, currentCell, wallsTilemap);
    }

    // targetCell(추적 중인 Player의 현재 위치, 또는 마지막 목격 위치)까지 TilePathfinder로
    // 매 턴 새로 경로를 계산해서 첫 칸만 이동한다 — 캐싱 안 하는 이유: Player가 매 턴 움직여서
    // 목표 자체가 계속 바뀌니까, 옛 경로를 그대로 쓰면 엉뚱한 길로 갈 수 있다.
    private void TryTraceTowards(Vector3Int targetCell)
    {
        // [2026-09-03 버그 수정] Player.HandleMouseClick과 동일한 이유로 점유 칸을 우회해서
        // 경로를 짠다(TilePathfinder.cs 주석 참고) — 몹이 여러 마리로 늘어났을 때 서로를
        // 뚫고 지나가는 경로를 짜지 않도록 한다.
        var path = TilePathfinder.FindPath(currentCell, targetCell, wallsTilemap, floorTilemap,
            cell => TickManager.Instance.IsCellOccupied(cell, this) || DungeonChest.IsCellBlocked(cell));

        if (path.Count == 0)
        {
            // 다른 Enemy나 닫힌 통로로 순간적으로 막혀도 추적 기억을 즉시 버리지 않는다.
            // 동적 점유로 잠시 막혀도 추적 기억을 유지하고 다음 행동에 같은 목표로 다시 계산한다.
            CompleteMyTurn();
            return;
        }

        var nextCell = path[0];
        if (DungeonDoor.TryOpenForEnemy(floorTilemap, nextCell, this)) return;
        var blocker = TickManager.Instance.GetActorAt(nextCell, this);
        if (blocker is PlayerTurnActor player)
        {
            // [2026-09-03 신규] 다음 칸이 곧 Player가 서있는 칸이라는 뜻 — 이미 인접했으니
            // 이동 대신 공격으로 전환한다. 이동 없이 그 자리에서 데미지 판정만 하고 턴 소비.
            // 비용은 CompleteMyTurn()(이동/대기용 PerTileMove)이 아니라 TickCost.Attack — 공격은
            // Player.AttackEnemy()와 동일하게 항상 고정 비용(TickCost.cs 주석 참고, 속도 배율 영향 없음).
            UpdateFacingDirection(nextCell - currentCell);
            catalogAnimation?.PlayAttackOnce();
            player.TakeDamage(attackPower, m10Definition?.Id ?? name);
            TickManager.Instance.CompleteTurn(this, TickCost.Attack);
            return;
        }
        if (blocker != null)
        {
            // Player가 아닌 다른 액터(예: 다른 Enemy)가 막고 있음 — 몹끼리 상호작용은 아직
            // 범위 밖이라, 예전처럼 제자리에서 턴만 소비하고 넘어간다.
            CompleteMyTurn();
            return;
        }

        UpdateFacingDirection(nextCell - currentCell);
        StartCoroutine(HopTo(nextCell));
    }

    // [2026-09-04 신규] PlayerTurnActor.UpdateFacingDirection과 동일한 로직 — 좌우로 움직일
    // 때만 스프라이트를 반전해서 바라보는 방향을 표현한다(위/아래 이동은 직전 좌우 방향 유지).
    // 지금까지 Enemy는 이 반전이 아예 없어서(사용자 지적, 2026-09-04) 실제로 추적 중이어도
    // 방향 전환이 안 보여서 "움직이는지 안 움직이는지" 헷갈리는 원인 중 하나였다.
    private void UpdateFacingDirection(Vector3Int step)
    {
        if (spriteRenderer == null || step.x == 0) return;
        spriteRenderer.flipX = step.x < 0;
    }

    // 4방향 중 무작위 순서로 하나씩 시도해서 처음 갈 수 있는 칸으로 이동한다. 최대
    // FourDirections.Length번만 시도하므로(무한루프 없음), 사방이 다 막혀있으면 이동 없이
    // 제자리에서 턴만 소비한다.
    private void TryWanderStep()
    {
        var shuffledDirections = (Vector3Int[])FourDirections.Clone();
        Shuffle(shuffledDirections);

        foreach (var dir in shuffledDirections)
        {
            var targetCell = currentCell + dir;
            if (wallsTilemap.HasTile(targetCell)) continue;
            if (!floorTilemap.HasTile(targetCell)) continue; // 맵 바깥으로는 못 나감
            if (DungeonChest.IsCellBlocked(targetCell)) continue;
            if (DungeonDoor.IsClosedAt(floorTilemap, targetCell)) continue;
            // 벽/바닥과 같은 자격으로 "이미 다른 액터(Player 포함)가 서 있는 칸"도 막는다 —
            // PlayerTurnActor.TryStep()의 동일 체크와 같은 이유(콜라이더로는 안 막힘, 2026-08-28).
            if (TickManager.Instance.IsCellOccupied(targetCell, this)) continue;

            UpdateFacingDirection(dir);
            StartCoroutine(HopTo(targetCell));
            return; // 이동 성공 — 턴 소비/CompleteTurn 호출은 애니메이션이 끝난 뒤 HopTo 안에서 처리
        }

        // 사방이 다 막혀있으면(방이 1칸짜리 등) 이동 없이 턴만 소비.
        CompleteMyTurn();
    }

    // Fisher-Yates 셔플 — 4방향 중 무작위 하나를 고르는 대신 "무작위 순서로 4개를 다 시도"하는
    // 방식을 쓴 이유: 첫 시도가 막힌 벽이어도 바로 포기하지 않고 다른 방향도 마저 시도해서,
    // 갈 수 있는 칸이 하나라도 있으면 최대한 그쪽으로 움직이게 하기 위함(완전히 갇힌 경우만 정지).
    private void Shuffle(Vector3Int[] array)
    {
        for (int i = array.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (array[i], array[j]) = (array[j], array[i]);
        }
    }

    // X는 PlayerTurnActor와 동일하게 셀 중앙(+0.5) — pivot이 가로 방향은 항상 센터라 폭이
    // 몹마다 달라도 이렇게만 하면 자동으로 셀 중앙에 맞는다.
    //
    // Y는 PlayerTurnActor와 다르게 계산한다(2026-08-28 발견/수정) — 원래는 Player처럼 "셀 원점
    // 그대로(보정 없음)"이었는데, goblin을 실제로 배치해보니 스프라이트가 타일 아래로 파묻혀
    // 보이는 문제가 있었다. 원인: 이 프로젝트의 몹 스프라이트는 전부 pivot이 Center(0.5, 0.5)로
    // 통일되어 있는데(PixelArtImportFixer.cs 임포트 규칙), 몹마다 스프라이트를 크롭한 실제 픽셀
    // Player와 동일하게 논리 셀의 정중앙(x.5/y.5)을 화면 좌표로 사용한다.
    private Vector3 GetCellCenterWorldPosition(Vector3Int cell)
    {
        return floorTilemap.GetCellCenterWorld(cell);
    }

    // PlayerTurnActor.HopTo()와 동일한 사인 곡선 홉 애니메이션(네크로댄서 참고) — 기울임/찌그러짐
    // 없음, 수평은 선형 보간 + 수직만 사인 곡선을 얹는다(2026-08-27 확정 스타일).
    private IEnumerator HopTo(Vector3Int targetCell)
    {
        isAnimating = true;
        if (spriteAnimator != null) spriteAnimator.Play("run", 0, 0f);
        catalogAnimation?.PlayRun();

        Vector3 startPos = transform.position;
        Vector3 endPos = GetCellCenterWorldPosition(targetCell);

        // 논리 이동과 턴 완료를 연출보다 먼저 확정해 플레이어 및 다른 Enemy의 홉을 동시에 시작한다.
        currentCell = targetCell;
        CompleteMyTurn();

        // BUG-066·067: 논리 이동은 이미 확정됐지만 같은 몹의 다음 턴은 이 연출 종료를 기다린다.
        // 보이지 않는 이동은 항상 생략하고, Player 차례 전에 이 몹이 또 행동할 중간 홉만
        // 빠르게 재생한다. 마지막 보이는 홉은 정상 속도로 남겨 최종 위치 이동을 읽을 수 있게 한다.
        bool visible = IsVisibleToPlayer();
        bool intermediateHop = WillActAgainBeforePlayer();
        float t = 0f;
        while (t < hopDuration)
        {
            bool resting = PlayerTurnActor.Instance != null && PlayerTurnActor.Instance.IsAutoResting;
            if (!visible) break;
            bool fastForward = resting || intermediateHop;
            t += Time.deltaTime * (fastForward ? FastForwardHopSpeedMultiplier : 1f);
            float p = Mathf.Clamp01(t / hopDuration);
            Vector3 flatPos = Vector3.Lerp(startPos, endPos, p);
            float hopOffset = Mathf.Sin(p * Mathf.PI) * hopHeight;
            transform.position = flatPos + new Vector3(0f, hopOffset, 0f);
            yield return null;
        }

        transform.position = endPos; // 부동소수점 오차 정리 — 정확히 목표 위치에 스냅.
        if (spriteAnimator != null) spriteAnimator.Play("idle", 0, 0f);
        catalogAnimation?.PlayIdle();
        isAnimating = false;
        if (turnPendingDuringAnimation)
        {
            turnPendingDuringAnimation = false;
            OnTurnStart();
        }
    }

    private bool WillActAgainBeforePlayer()
    {
        TickManager manager = TickManager.Instance;
        PlayerTurnActor player = PlayerTurnActor.Instance;
        if (manager == null || player == null) return false;
        return manager.GetActorNextActionTime(this) < manager.GetActorNextActionTime(player);
    }

    // Idle이든 Wander(이동 성공/실패 불문)든, 지금은 전부 같은 비용(TickCost.PerTileMove)을
    // 쓰기로 확정했다(2026-08-28 결정) — 새 상수를 만들지 않고 "한 번의 확정된 행동" 비용으로
    // 기존 이동 비용을 그대로 재사용한다. 나중에 몹 종류가 늘어나 행동별 비용을 세분화해야
    // 하면 TickCost.cs에 항목을 추가하고 여기서 갈아끼우면 된다.
    private void CompleteMyTurn()
    {
        TickManager.Instance.CompleteTurn(this, TickCost.PerTileMove);
    }

    // [2026-09-03 신규] Player.AttackEnemy()가 호출한다. 데미지 공식은 PlayerTurnActor와 동일하게
    // CombatDamage 공용 비율 감소 공식을 적용한다. HP가 0 이하가 되면 즉시 제거한다 — Player 쪽처럼
    // 한 프레임 미룰 필요가 없는 이유: 이 호출은 Player.Update()(수동 입력 처리) 안에서 오는
    // 거라 TickManager.AdvanceSchedule 반복문 도중이 아니고, 여기서 죽어도 이어서 실행되는 건
    // "내 턴을 넘긴다"가 아니라 Player 쪽 로직뿐이라 안전하다.
    //
    // UnregisterActor를 Destroy가 트리거하는 OnDisable 타이밍에 맡기지 않고 여기서 바로 부르는
    // 이유: Destroy()는 실제 파괴를 프레임 끝으로 미루는데, 그 사이 이 액터가 다시 차례를 받으려
    // 하면(등록이 아직 안 풀렸으니) 죽은 채로 OnTurnStart가 불릴 위험이 있다 — 즉시 해제해서 막는다.
    public void TakeDamage(int incomingAttackPower)
    {
        int damage = CombatDamage.Calculate(incomingAttackPower, defensePower);
        int before = currentHP;
        currentHP = Mathf.Max(0, currentHP - damage);
        int appliedDamage = before - currentHP;
        M3MeasurementAutomation.RecordEnemyDamage(appliedDamage);
        healthBar?.SetFill((float)currentHP / maxHP);
        CombatFeedback.ShowDamage(transform.position, appliedDamage, false);
        if (appliedDamage > 0) CombatFeedback.AddLine($"{(m10Definition?.Id ?? name)}에게 {appliedDamage} 피해");

        // [2026-09-04 신규] 맞는 순간 시각 피드백 — HitImpactVfx.cs 참고. 죽어서 바로
        // Destroy되더라도 충격 이펙트 자체는 독립 오브젝트라 문제없이 재생된다(스프라이트 색
        // 복구 코루틴만 host(this)가 파괴되기 전에 시작해두면 됨 — 어차피 이 프레임엔 아직 살아있음).
        HitImpactVfx.Spawn(transform.position, Color.white);
        if (spriteRenderer != null)
        {
            HitImpactVfx.FlashSprite(this, spriteRenderer, Color.red);
        }

        if (currentHP <= 0)
        {
            ClearArcherAim();
            M10RunProgression.RecordEnemyDefeated(m10Definition,
                isNightEnemy ? M11TimeConfig.NightXpPercent / 100f : 1f);
            ExpeditionRunRecord.RecordEnemyDefeated(isElite);
            if (isBoss)
            {
                if (bossTelegraph != null) Destroy(bossTelegraph);
                ExpeditionRunRecord.RecordBossDefeated();
                DropBossLoot();
                if (ExpeditionSession.CurrentFloor == M10DungeonConfig.FirstBossFloor)
                    M11EclipseState.OnMimicDefeated(floorTilemap, currentCell);
            }
            else if (isElite) DropEliteScroll();
            if (isNightEnemy) DropNightLoot();
            DropPotion();
            M3MeasurementAutomation.RecordEnemyKill();
            if (TickManager.Instance != null)
            {
                TickManager.Instance.UnregisterActor(this);
            }
            Destroy(gameObject);
        }
    }

    private void DropPotion()
    {
        if (m10Definition == null || m10Definition.PotionDropChance <= 0f) return;
        int seed = currentCell.x * 92837111 ^ currentCell.y * 689287499 ^ ExpeditionSession.CurrentFloor * 19349663;
        var rng = new System.Random(seed);
        float chance = m10Definition.PotionDropChance * M12EconomyConfig.PotionDropMultiplier
            * (isNightEnemy ? M11TimeConfig.NightPotionDropPercent / 100f : 1f);
        if (rng.NextDouble() >= chance) return;
        string itemId = m10Definition.IsElite || string.Equals(m10Definition.Tier, "boss", System.StringComparison.OrdinalIgnoreCase)
            ? (ExpeditionSession.CurrentFloor >= 8 ? "potion_large" : "potion_medium") : "potion_small";
        LootItemData definition = LootItemDatabase.FindById(itemId);
        if (definition == null) return;
        GroundLootPile.TryAddOrCreate(floorTilemap, currentCell,
            new LootItemInstance(definition, foundInRaid: true), out _, "포션 전리품");
    }

    private void DropNightLoot()
    {
        int seed = currentCell.x * 19349663 ^ currentCell.y * 83492791 ^ ExpeditionSession.CurrentFloor * 297121507;
        var rng = new System.Random(seed);
        int count = M11TimeConfig.RollNightDropCount(rng);
        var drops = new System.Collections.Generic.List<LootItemInstance>();
        for (int i = 0; i < count; i++)
        {
            LootItemData definition = LootItemDatabase.Roll(ExpeditionSession.CurrentFloor, rng);
            if (definition != null) drops.Add(new LootItemInstance(definition, foundInRaid: true));
        }
        if (drops.Count > 0) GroundLootPile.Create(floorTilemap, currentCell, drops, "심야 전리품");
    }

    private void DropEliteScroll()
    {
        int seed = currentCell.x * 73856093 ^ currentCell.y * 19349663 ^ ExpeditionSession.CurrentFloor * 83492791;
        var rng = new System.Random(seed);
        if (rng.NextDouble() >= eliteScrollDropChance) return;
        LootItemData definition = LootItemDatabase.FindById("escape_scroll");
        if (definition == null) return;
        var scroll = new LootItemInstance(definition, foundInRaid: true) { IsExpeditionBound = true };
        GroundLootPile.Create(floorTilemap, currentCell,
            new System.Collections.Generic.List<LootItemInstance> { scroll }, "엘리트 전리품");
        Debug.Log("[M10] Elite가 원정 한정 탈출 스크롤을 드롭했습니다.");
    }

    private void DropBossLoot()
    {
        var rng = new System.Random(bossLootSeed);
        int count = LootItemDatabase.RollBossDropCount(rng, ExpeditionSession.CurrentFloor);
        var drops = new System.Collections.Generic.List<LootItemInstance>();
        for (int i = 0; i < count; i++)
        {
            LootRarity rarity = LootItemDatabase.RollBossDropRarity(rng, ExpeditionSession.CurrentFloor);
            LootItemData definition = LootItemDatabase.Roll(rarity, rng);
            if (definition == null) continue;
            // 보스 전리품은 바닥에 놓이기 전 생성 순간부터 인레이드 상태를 소유한다.
            drops.Add(new LootItemInstance(definition, foundInRaid: true));
        }
        if (drops.Count > 0) GroundLootPile.Create(floorTilemap, currentCell, drops, "보스 전리품");
        M3MeasurementAutomation.RecordBossItemsGenerated(drops.Count);
        Debug.Log($"[BossLoot] {count}개 드롭 — 수량 10/70/20, 등급 50/40/10");
    }
}
