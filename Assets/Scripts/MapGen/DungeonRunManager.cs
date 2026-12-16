using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

// 실제 InDungeon 씬이 GUID로 직접 참조하는 런타임 진입점이다.
// Dungeon Tools 7) DungeonScene(InDungeon)이 로드되면 Awake에서 자동으로 10개 층을 전부
// 생성해서 배치하고, 1층 시작 방에 플레이어를 세운 뒤 카메라를 붙인다. BaseCampScene에서
// SceneManager.LoadScene("InDungeon")만 호출하면 되고, 별도 신호/이벤트 연결은 필요 없다.
//
// 층마다 독립된 Grid/Tilemap 루트를 만들고, 그 루트의 월드 위치만 옆으로(X축) 옮겨서 서로
// 안 겹치게 배치한다 — "10개 층을 같은 씬에 동시 생성, 카메라만 이동" 설계 그대로.
// FloorLayoutGenerator/FloorTilemapPainter는 손 안 대고 그대로 재사용한다.
public class DungeonRunManager : MonoBehaviour
{
    [Header("Floor Generation")]
    [SerializeField] private int floorCount = 10;
    [SerializeField] private int gridWidth = 16;
    [SerializeField] private int gridHeight = 16;
    [SerializeField] private int minRooms = 9;
    [SerializeField] private int maxRooms = 12;
    [SerializeField] private int chunkSize = 16;
    [SerializeField, Min(20)] private int bossArenaSize = 28;
    [SerializeField] private float floorSpacingMargin = 32f;
    [SerializeField] private int runSeed = 20261106;

    [Header("M1 Temporary Balance")]
    [SerializeField, Min(1)] private int escapeProcedureTickCost = 20;

    [Header("Test Scene Visual Settings")]
    [SerializeField] private float playerCellOffsetX = 0.5f;
    [SerializeField] private float playerCellOffsetY = 0f;
    [SerializeField, Min(0.01f)] private float playerMoveDuration = 0.1f;
    [SerializeField, Min(0.1f)] private float cameraOrthographicSize = 11.25f;
    [SerializeField] private float cameraZ = -10f;

    [Header("Placeholder Tiles (RuleTile 붙이기 전까지 임시 — Assets/Generated/PlaceholderTiles/ 참고)")]
    [SerializeField] private TileBase floorTile;
    [SerializeField] private TileBase wallTile;

    [Header("Player")]
    [SerializeField] private GameObject playerPrefab;

    [Header("Enemy (M1 Runtime)")]
    [SerializeField] private Sprite enemySprite;
    [SerializeField] private RuntimeAnimatorController enemyAnimatorController;
    [SerializeField, Min(1)] private int enemiesPerFloor = 3;
    [SerializeField, Min(0.01f)] private float enemyMoveDuration = 0.1f;
    [SerializeField, Min(0f)] private float enemyHopHeight = 0.4f;
    [SerializeField, Min(1)] private int enemyMaxHP = 200;
    [SerializeField, Min(1)] private int enemyAttackPower = 50;
    [SerializeField, Min(0)] private int enemyDefensePower = 10;
    [SerializeField, Min(1)] private int bossMaxHP = 320;
    [SerializeField, Min(1)] private int bossAttackPower = 43;
    [SerializeField, Min(0)] private int bossDefensePower = 10;

    [Header("M7 Escape Scroll Zone Visual")]
    [UnityEngine.Serialization.FormerlySerializedAs("escapeScrollSprite")]
    [SerializeField] private Sprite escapeScrollSprite;

    [Header("Camera")]
    [SerializeField] private Camera targetCamera;

    private readonly List<FloorLayout> floors = new List<FloorLayout>();
    private readonly List<Tilemap> floorTileTilemaps = new List<Tilemap>();
    private readonly List<Tilemap> floorWallTilemaps = new List<Tilemap>();
    private readonly List<int> floorSeeds = new List<int>();
    private GameObject player;
    private DungeonClock dungeonClock;
    private bool nightEnemiesSpawned;

    public int EscapeProcedureTickCost => escapeProcedureTickCost;
    public int RunSeed => runSeed;

    public void BindClock(DungeonClock clock)
    {
        if (dungeonClock != null) dungeonClock.OnNightStarted -= HandleNightStarted;
        dungeonClock = clock;
        if (dungeonClock == null) return;
        dungeonClock.OnNightStarted -= HandleNightStarted;
        dungeonClock.OnNightStarted += HandleNightStarted;
        if (dungeonClock.IsNight) HandleNightStarted();
    }

    private void OnDestroy()
    {
        if (dungeonClock != null) dungeonClock.OnNightStarted -= HandleNightStarted;
    }

    private void HandleNightStarted()
    {
        int floorIndex = ExpeditionSession.CurrentFloor - 1;
        if (!nightEnemiesSpawned && !M10DungeonConfig.IsBossFloor(ExpeditionSession.CurrentFloor))
        {
            nightEnemiesSpawned = true;
            SpawnNightEnemiesAtFloor(floorIndex);
        }
        if (floorIndex >= 0 && floorIndex < floorTileTilemaps.Count && player != null)
            M11EclipseState.TrySpawnFragment(floorTileTilemaps[floorIndex], floorWallTilemaps[floorIndex],
                player.GetComponent<PlayerTurnActor>().CurrentCell);
    }

    private void Awake()
    {
        runSeed = M3MeasurementAutomation.ResolveRunSeed();
        if (floorTile == null || wallTile == null)
        {
            Debug.LogError("[DungeonRunManager] floorTile/wallTile이 인스펙터에 안 물려있어서 생성을 중단합니다.");
            return;
        }

        if (!ExpeditionSession.IsActive) ExpeditionSession.BeginNewRun();
        M3MeasurementAutomation.BeginOrResume(runSeed);
        GenerateAllFloors();
        int activeFloorIndex = ExpeditionSession.CurrentFloor - 1;
        SpawnPlayerAtFloor(activeFloorIndex);
        SpawnEscapeScrollZoneAtFloor(activeFloorIndex);
        SpawnEnemiesAtFloor(activeFloorIndex);
        SpawnChestsAtFloor(activeFloorIndex);
        CreateFogForFloor(activeFloorIndex);
        if (GetComponent<DungeonSceneBootstrapper>() == null) gameObject.AddComponent<DungeonSceneBootstrapper>();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        ValidateGeneratedRun();
#endif
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public bool DebugSpawnEnemy(string enemyId)
    {
        M10EnemyDefinition definition = M10EnemyDatabase.Find(enemyId);
        PlayerTurnActor actor = PlayerTurnActor.Instance;
        int floorIndex = ExpeditionSession.CurrentFloor - 1;
        if (definition == null || actor == null || floorIndex < 0 || floorIndex >= floorTileTilemaps.Count) return false;
        Tilemap floor = floorTileTilemaps[floorIndex];
        Tilemap walls = floorWallTilemaps[floorIndex];
        Vector3Int best = default;
        int bestDistance = int.MaxValue;
        foreach (Vector3Int cell in floor.cellBounds.allPositionsWithin)
        {
            int distance = Mathf.Abs(cell.x - actor.CurrentCell.x) + Mathf.Abs(cell.y - actor.CurrentCell.y);
            if (distance < 2 || distance >= bestDistance || !floor.HasTile(cell) || walls.HasTile(cell)) continue;
            if (TickManager.Instance != null && TickManager.Instance.IsCellOccupied(cell)) continue;
            best = cell;
            bestDistance = distance;
        }
        if (bestDistance == int.MaxValue) return false;
        CreateRuntimeEnemy(floorIndex, 9000, best, floor, walls, definition);
        Debug.Log($"[QA] {enemyId} 생성 — {ExpeditionSession.CurrentFloor}층 {best}");
        return true;
    }

    [ContextMenu("QA/Validate Generated Run")]
    public bool ValidateGeneratedRun()
    {
        var errors = new List<string>();
        for (int i = 0; i < floors.Count; i++)
        {
            FloorLayout actual = floors[i];
            FloorLayout replay = M10DungeonConfig.IsBossFloor(i + 1)
                ? CreateBossArenaLayout()
                : FloorLayoutGenerator.Generate(gridWidth, gridHeight, minRooms, maxRooms, floorSeeds[i]);
            string actualSignature = BuildLayoutSignature(actual);
            string replaySignature = BuildLayoutSignature(replay);
            if (actualSignature != replaySignature) errors.Add($"F{i + 1}: 동일 Seed 재생성 결과 불일치");

            var reached = new HashSet<Vector2Int>();
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(actual.StartCell);
            reached.Add(actual.StartCell);
            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();
                if (!actual.Connections.TryGetValue(current, out var neighbors)) continue;
                foreach (var next in neighbors)
                {
                    if (reached.Add(next)) queue.Enqueue(next);
                }
            }
            if (reached.Count != actual.RoomCells.Count)
                errors.Add($"F{i + 1}: 연결된 방 {reached.Count}/{actual.RoomCells.Count}");
        }

        var playerActor = PlayerTurnActor.Instance;
        if (playerActor != null)
        {
            Tilemap activeFloor = playerActor.FloorTilemap;
            Tilemap activeWalls = playerActor.WallsTilemap;
            var occupied = new HashSet<Vector3Int> { playerActor.CurrentCell };
            var enemyRooms = new HashSet<int>();
            int playerRoom = DungeonRoomRegistry.GetRoomId(activeFloor, playerActor.CurrentCell);
            foreach (var enemy in FindObjectsOfType<EnemyTurnActor>())
            {
                if (enemy.FloorTilemap != activeFloor) continue;
                if (!occupied.Add(enemy.CurrentCell)) errors.Add($"현재 층 Actor 겹침: {enemy.CurrentCell}");
                if (!activeFloor.HasTile(enemy.CurrentCell) || activeWalls.HasTile(enemy.CurrentCell))
                    errors.Add($"Enemy 비정상 시작 칸: {enemy.CurrentCell}");
                int enemyRoom = DungeonRoomRegistry.GetRoomId(activeFloor, enemy.CurrentCell);
                if (enemyRoom == playerRoom) errors.Add($"시작 방 Enemy 배치: Room {enemyRoom}");
                if (enemyRoom >= 0 && !enemyRooms.Add(enemyRoom)) errors.Add($"같은 방 Enemy 중복 배치: Room {enemyRoom}");
            }
            foreach (var chest in FindObjectsOfType<DungeonChest>())
            {
                if (chest.FloorTilemap != activeFloor) continue;
                if (DungeonDoor.IsDoorCell(activeFloor, chest.Cell)) errors.Add($"문 칸 상자: {chest.Cell}");
                if (!occupied.Add(chest.Cell)) errors.Add($"상자·Actor 겹침: {chest.Cell}");
            }
            foreach (var stairs in FindObjectsOfType<DungeonStairs>())
            {
                if (stairs.FloorTilemap != activeFloor) continue;
                if (!occupied.Add(stairs.Cell)) errors.Add($"계단·출구 겹침: {stairs.Cell}");
                var path = TilePathfinder.FindPath(playerActor.CurrentCell, stairs.Cell, activeWalls, activeFloor);
                if (playerActor.CurrentCell != stairs.Cell && path.Count == 0)
                    errors.Add($"계단·출구 도달 불가: {stairs.Cell}");
            }
        }

        if (errors.Count == 0)
        {
            Debug.Log($"[M3Validate] PASS — Seed {runSeed}, {floors.Count}개 층 동일 생성·전체 방 연결 확인");
            return true;
        }
        foreach (string error in errors) Debug.LogError("[M3Validate] " + error);
        return false;
    }

    private static string BuildLayoutSignature(FloorLayout layout)
    {
        var cells = new List<Vector2Int>(layout.RoomCells);
        cells.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
        var builder = new System.Text.StringBuilder();
        foreach (var cell in cells)
        {
            builder.Append(cell.x).Append(':').Append(cell.y).Append(':').Append(layout.GetRoomId(cell)).Append('|');
            if (!layout.Connections.TryGetValue(cell, out var neighbors)) continue;
            var sorted = new List<Vector2Int>(neighbors);
            sorted.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            foreach (var neighbor in sorted) builder.Append(neighbor.x).Append(':').Append(neighbor.y).Append(',');
            builder.Append(';');
        }
        return builder.ToString();
    }
#endif

    private void GenerateAllFloors()
    {
        float spacing = gridWidth * chunkSize + floorSpacingMargin;
        var rng = new System.Random(runSeed);

        int m1FloorCount = Mathf.Min(floorCount, ExpeditionSession.FinalFloor);
        for (int i = 0; i < m1FloorCount; i++)
        {
            int seed = rng.Next();
            floorSeeds.Add(seed);
            bool bossFloor = M10DungeonConfig.IsBossFloor(i + 1);
            int paintChunkSize = bossFloor ? bossArenaSize : chunkSize;
            int floorMinRooms = i + 1 >= 6 ? M10DungeonConfig.DeepMinRooms : minRooms;
            int floorMaxRooms = i + 1 >= 6 ? M10DungeonConfig.DeepMaxRooms : maxRooms;
            var layout = bossFloor ? CreateBossArenaLayout() : FloorLayoutGenerator.Generate(gridWidth, gridHeight, floorMinRooms, floorMaxRooms, seed);
            Debug.Log($"[DungeonRunManager] F{i + 1} 방 {layout.RoomCount}개 — Floor Seed {seed}");

            var floorRoot = new GameObject($"Floor_{i + 1}", typeof(Grid));
            floorRoot.transform.SetParent(transform, false);
            floorRoot.transform.position = new Vector3(i * spacing, 0f, 0f);

            var floorTilemap = CreateTilemapChild(floorRoot.transform, "Floor", 0);
            var wallTilemap = CreateTilemapChild(floorRoot.transform, "Walls", 1);

            var painter = new FloorTilemapPainter(floorTilemap, wallTilemap, floorTile, wallTile) { ChunkSize = paintChunkSize };
            painter.Paint(layout);
            M10FloorThemeDatabase.Apply(i + 1, floorTilemap, wallTilemap);
            int decorationCount = M10FloorDecorationPlacer.Place(i + 1, seed, floorTilemap, wallTilemap, floorRoot.transform);
            if (decorationCount > 0) Debug.Log($"[M10] F{i + 1} 장식 {decorationCount}개 배치 — Seed {seed}");
            DungeonRoomRegistry.Register(floorTilemap, layout, paintChunkSize);
            M12RoomSurveyState.Plan(floorTilemap, wallTilemap, seed, i + 1);
            if (!bossFloor) SpawnDoors(layout, floorTilemap, wallTilemap, floorRoot.transform);

            floors.Add(layout);
            floorTileTilemaps.Add(floorTilemap);
            floorWallTilemaps.Add(wallTilemap);
        }

        Debug.Log($"[DungeonRunManager] Seed {runSeed} ({M3MeasurementAutomation.CurrentSeedMode}), {m1FloorCount}개 층 생성 완료.");
    }

    private static FloorLayout CreateBossArenaLayout()
    {
        var cell = Vector2Int.zero;
        var layout = new FloorLayout
        {
            GridWidth = 1,
            GridHeight = 1,
            Shape = FloorShape.Tree,
            StartCell = cell,
            BossCell = cell
        };
        layout.RoomCells.Add(cell);
        layout.Connections[cell] = new List<Vector2Int>();
        layout.RoomIdByCell[cell] = 1;
        return layout;
    }

    private void SpawnDoors(FloorLayout layout, Tilemap floorTilemap, Tilemap wallTilemap, Transform parent)
    {
        var opened = new HashSet<(Vector2Int, Vector2Int)>();
        int index = 0;
        foreach (var pair in layout.Connections)
        {
            foreach (var neighbor in pair.Value)
            {
                var a = pair.Key;
                var b = neighbor;
                if (a.x > b.x || (a.x == b.x && a.y > b.y)) (a, b) = (b, a);
                if (!opened.Add((a, b))) continue;
                if (layout.GetRoomId(a) == layout.GetRoomId(b)) continue;

                int mid = chunkSize / 2;
                var doorCells = new List<Vector3Int>();
                bool horizontal;
                if (b.x == a.x + 1)
                {
                    horizontal = false;
                    int bx = b.x * chunkSize;
                    int baseY = a.y * chunkSize;
                    for (int i = -1; i <= 1; i++)
                    {
                        doorCells.Add(new Vector3Int(bx, baseY + mid + i, 0));
                    }
                }
                else
                {
                    horizontal = true;
                    int by = b.y * chunkSize;
                    int baseX = a.x * chunkSize;
                    for (int i = -1; i <= 1; i++)
                    {
                        doorCells.Add(new Vector3Int(baseX + mid + i, by, 0));
                    }
                }
                var door = new GameObject($"Door_{++index}");
                door.transform.SetParent(parent, false);
                door.AddComponent<DungeonDoor>().Initialize(floorTilemap, wallTilemap, doorCells, horizontal);
            }
        }
    }

    private void SpawnPlayerAtFloor(int floorIndex)
    {
        if (floorIndex < 0 || floorIndex >= floors.Count) return;

        var layout = floors[floorIndex];
        var floorTilemap = floorTileTilemaps[floorIndex];
        var wallTilemap = floorWallTilemaps[floorIndex];

        int activeChunkSize = M10DungeonConfig.IsBossFloor(floorIndex + 1) ? bossArenaSize : chunkSize;
        var startTilePos = new Vector3Int(
            layout.StartCell.x * activeChunkSize + activeChunkSize / 2,
            layout.StartCell.y * activeChunkSize + (M10DungeonConfig.IsBossFloor(floorIndex + 1) ? 2 : activeChunkSize / 2),
            0);
        Vector3 worldPos = floorTilemap.CellToWorld(startTilePos) +
                           new Vector3(playerCellOffsetX, playerCellOffsetY, 0f);

        if (playerPrefab == null)
        {
            Debug.LogError("[DungeonRunManager] playerPrefab이 인스펙터에 안 물려있어서 플레이어를 못 만듭니다.");
            return;
        }

        player = Instantiate(playerPrefab, worldPos, Quaternion.identity);
        player.name = "Player";
        player.tag = "Player";

        var playerRenderer = player.GetComponentInChildren<SpriteRenderer>();
        if (playerRenderer != null) playerRenderer.sortingOrder = 2;

        var collider = player.GetComponent<BoxCollider2D>();
        if (collider == null) collider = player.AddComponent<BoxCollider2D>();
        // AddComponent 기본값은 Sprite 전체 bounds(현재 knight_m은 1 x 1.3125)를 따라가서
        // 한 타일보다 큰 Collider가 위/아래 셀을 침범한다. 현재 플레이어 transform 기준 발밑은
        // 아래쪽이므로 Collider 중심을 반 칸 내리고, 한 셀 내부에 여유 있게 들어오도록 고정한다.
        Vector3 cellSize = floorTilemap.cellSize;
        collider.size = new Vector2(cellSize.x * 0.8f, cellSize.y * 0.8f);
        collider.offset = new Vector2(0f, cellSize.y * -0.5f);

        var actor = player.GetComponent<PlayerTurnActor>();
        if (actor == null) actor = player.AddComponent<PlayerTurnActor>();
        actor.ConfigureRuntime(wallTilemap, floorTilemap, playerMoveDuration, 0.4f);

        if (targetCamera == null)
        {
            Debug.LogWarning("[DungeonRunManager] targetCamera가 인스펙터에 안 물려있어서 카메라 추적은 건너뜁니다.");
            return;
        }

        var follow = targetCamera.GetComponent<CameraFollow>();
        if (follow == null) follow = targetCamera.gameObject.AddComponent<CameraFollow>();
        follow.SetCameraZ(cameraZ);
        follow.SetTarget(player.transform);

        var pixelPerfect = targetCamera.GetComponent<PixelPerfectCamera>();
        if (pixelPerfect != null) pixelPerfect.enabled = false;
        targetCamera.orthographicSize = cameraOrthographicSize;
        targetCamera.transform.position = new Vector3(worldPos.x, worldPos.y, cameraZ);
    }

    private void CreateFogForFloor(int floorIndex)
    {
        var floorTilemap = floorTileTilemaps[floorIndex];
        var fogObject = new GameObject("Fog", typeof(Tilemap), typeof(TilemapRenderer));
        fogObject.transform.SetParent(floorTilemap.transform.parent, false);
        var fogTilemap = fogObject.GetComponent<Tilemap>();
        fogObject.GetComponent<TilemapRenderer>().sortingOrder = 10;

        var fog = fogObject.AddComponent<FogOfWarController>();
        fog.ConfigureRuntime(floorTilemap, floorWallTilemaps[floorIndex], fogTilemap);
    }

    private void SpawnEnemiesAtFloor(int floorIndex)
    {
        if (floorIndex < 0 || floorIndex >= floors.Count || player == null) return;

        if (M10DungeonConfig.IsBossFloor(floorIndex + 1))
        {
            SpawnBoss(floorIndex);
            return;
        }

        var floorTilemap = floorTileTilemaps[floorIndex];
        var wallTilemap = floorWallTilemaps[floorIndex];
        var playerActor = player.GetComponent<PlayerTurnActor>();
        Vector3Int playerCell = playerActor != null
            ? playerActor.CurrentCell
            : floorTilemap.WorldToCell(player.transform.position);

        int playerRoomId = DungeonRoomRegistry.GetRoomId(floorTilemap, playerCell);
        var candidatesByRoom = new Dictionary<int, List<Vector3Int>>();
        foreach (var cell in floorTilemap.cellBounds.allPositionsWithin)
        {
            if (!floorTilemap.HasTile(cell) || wallTilemap.HasTile(cell) || cell == playerCell) continue;
            if (Mathf.Abs(cell.x - playerCell.x) + Mathf.Abs(cell.y - playerCell.y) < 6) continue;
            int roomId = DungeonRoomRegistry.GetRoomId(floorTilemap, cell);
            if (roomId < 0 || roomId == playerRoomId) continue;
            if (!candidatesByRoom.TryGetValue(roomId, out var cells))
            {
                cells = new List<Vector3Int>();
                candidatesByRoom.Add(roomId, cells);
            }
            cells.Add(cell);
        }

        // Enemy 수를 늘려도 특정 먼 방이나 계단 방에 몰리지 않도록 방마다 최대 1마리만 뽑는다.
        // 층 Seed에서 파생한 RNG를 써서 같은 Run Seed의 배치는 항상 동일하다.
        var rng = new System.Random(floorSeeds[floorIndex] ^ 0x4D335F45);
        var roomIds = new List<int>(candidatesByRoom.Keys);
        Shuffle(roomIds, rng);

        M10FloorSpawnDefinition spawnDefinition = M10EnemyDatabase.Floor(floorIndex + 1);
        int normalTarget = spawnDefinition != null ? spawnDefinition.NormalCount : enemiesPerFloor;
        int archerTarget = spawnDefinition != null ? Mathf.Clamp(spawnDefinition.ArcherCount, 0, normalTarget) : 0;
        int firstArcherSlot = normalTarget - archerTarget;
        int eliteTarget = spawnDefinition != null ? rng.Next(spawnDefinition.EliteMin, spawnDefinition.EliteMax + 1) : 0;
        int targetCount = normalTarget + eliteTarget;
        var occupied = new List<Vector3Int> { playerCell };
        int spawned = 0;
        foreach (int roomId in roomIds)
        {
            var roomCells = candidatesByRoom[roomId];
            Shuffle(roomCells, rng);
            bool placed = false;
            foreach (var cell in roomCells)
            {
                bool tooClose = occupied.Exists(other => Mathf.Abs(other.x - cell.x) + Mathf.Abs(other.y - cell.y) < 3);
                if (tooClose) continue;

                bool elite = spawned >= normalTarget;
                string[] ids = elite ? spawnDefinition?.EliteIds : spawnDefinition?.NormalIds;
                string id = !elite && spawned >= firstArcherSlot && !string.IsNullOrEmpty(spawnDefinition?.ArcherId)
                    ? spawnDefinition.ArcherId
                    : ids != null && ids.Length > 0 ? ids[rng.Next(ids.Length)] : null;
                CreateRuntimeEnemy(floorIndex, spawned, cell, floorTilemap, wallTilemap, M10EnemyDatabase.Find(id));
                occupied.Add(cell);
                spawned++;
                placed = true;
                break;
            }
            if (!placed) continue;
            if (spawned >= targetCount) break;
        }

        Debug.Log($"[DungeonRunManager] {floorIndex + 1}층 Enemy {spawned}개 배치 및 TickManager 등록 완료.");
    }

    private void SpawnBoss(int floorIndex)
    {
        var floorTilemap = floorTileTilemaps[floorIndex];
        var wallTilemap = floorWallTilemaps[floorIndex];
        var bossCell = new Vector3Int(bossArenaSize / 2, bossArenaSize - 4, 0);
        int floor = floorIndex + 1;
        M10EnemyDefinition bossDefinition = M10EnemyDatabase.Boss(floor);
        GameObject boss = CreateRuntimeEnemy(floorIndex, 0, bossCell, floorTilemap, wallTilemap, bossDefinition);
        boss.name = $"Boss_F{floor}";
        var bossActor = boss.GetComponent<EnemyTurnActor>();
        if (bossDefinition == null) bossActor.ConfigureCombatStats(bossMaxHP, bossAttackPower, bossDefensePower);
        bossActor.ConfigureBoss(floorSeeds[floorIndex] ^ 0x4D345F42);
        Debug.Log($"[DungeonRunManager] {floor}층 단일 보스 아레나 생성 — 일반 Enemy 0, 일반 상자 0.");
    }

    private void SpawnNightEnemiesAtFloor(int floorIndex)
    {
        if (floorIndex < 0 || floorIndex >= floors.Count || player == null) return;
        Tilemap floor = floorTileTilemaps[floorIndex];
        Tilemap walls = floorWallTilemaps[floorIndex];
        PlayerTurnActor playerActor = player.GetComponent<PlayerTurnActor>();
        if (playerActor == null) return;
        Vector3Int playerCell = playerActor.CurrentCell;
        int playerRoom = DungeonRoomRegistry.GetRoomId(floor, playerCell);
        var candidates = new List<Vector3Int>();
        foreach (Vector3Int cell in floor.cellBounds.allPositionsWithin)
        {
            if (!floor.HasTile(cell) || walls.HasTile(cell) || DungeonChest.IsCellBlocked(cell)) continue;
            if (TickManager.Instance != null && TickManager.Instance.IsCellOccupied(cell)) continue;
            int room = DungeonRoomRegistry.GetRoomId(floor, cell);
            if (room < 0 || room == playerRoom) continue;
            int distance = Mathf.Abs(cell.x - playerCell.x) + Mathf.Abs(cell.y - playerCell.y);
            if (distance < 6) continue;
            candidates.Add(cell);
        }
        var rng = new System.Random(floorSeeds[floorIndex] ^ 0x4D31314E);
        Shuffle(candidates, rng);
        M10EnemyDefinition goblin = M10EnemyDatabase.Find(floorIndex + 1 >= 8 ? "goblin_f8" : floorIndex + 1 >= 6 ? "goblin_f6" : floorIndex + 1 >= 3 ? "goblin_f3" : "goblin");
        int count = Mathf.Min(M11TimeConfig.NightSpawnCount, candidates.Count);
        for (int i = 0; i < count; i++)
        {
            GameObject enemy = CreateRuntimeEnemy(floorIndex, 7000 + i, candidates[i], floor, walls, goblin);
            enemy.GetComponent<EnemyTurnActor>()?.ConfigureNightEnemy();
        }
        Debug.Log($"[M11 Night] F{floorIndex + 1} 심야몹 {count}마리 추가 스폰");
    }

    private static void Shuffle<T>(IList<T> values, System.Random rng)
    {
        for (int i = values.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            T value = values[i];
            values[i] = values[j];
            values[j] = value;
        }
    }

    private GameObject CreateRuntimeEnemy(int floorIndex, int enemyIndex, Vector3Int cell, Tilemap floorTilemap, Tilemap wallTilemap, M10EnemyDefinition definition = null)
    {
        var enemy = new GameObject($"Enemy_F{floorIndex + 1}_{enemyIndex + 1}");
        enemy.SetActive(false);
        enemy.transform.SetParent(floorTilemap.transform.parent, false);

        var visual = new GameObject("Visual");
        visual.transform.SetParent(enemy.transform, false);
        var renderer = visual.AddComponent<SpriteRenderer>();
        var catalog = Resources.Load<M10EnemyVisualCatalog>("Data/M10EnemyVisualCatalog");
        M10EnemyVisualCatalog.Entry visualEntry = catalog != null ? catalog.Find(definition?.SpriteKey) : null;
        renderer.sprite = visualEntry?.idleFrames != null && visualEntry.idleFrames.Length > 0
            ? visualEntry.idleFrames[0] : (enemySprite != null ? enemySprite : ProceduralSprite.GetWhiteSpriteCenterPivot());
        renderer.color = enemySprite != null ? Color.white : new Color(0.35f, 0.85f, 0.3f, 1f);
        renderer.sortingOrder = 2;
        if (renderer.sprite != null)
        {
            Vector2 spriteSize = renderer.sprite.bounds.size;
            float scaleX = spriteSize.x > 0f ? floorTilemap.cellSize.x * 0.9f / spriteSize.x : 1f;
            float scaleY = spriteSize.y > 0f ? floorTilemap.cellSize.y * 0.9f / spriteSize.y : 1f;
            float visualScale = Mathf.Min(scaleX, scaleY);
            visualScale *= definition?.VisualScale ?? 1f;
            visual.transform.localScale = new Vector3(visualScale, visualScale, 1f);
        }
        if (visualEntry?.idleFrames != null && visualEntry.idleFrames.Length > 0)
            visual.AddComponent<M10SpriteAnimation>().Configure(renderer, visualEntry.idleFrames, visualEntry.runFrames, visualEntry.attackFrames);
        // 카탈로그 비주얼은 자체 프레임 애니메이션/스프라이트가 소유한다. 공용 Animator를
        // 함께 붙이면 첫 프레임에 기존 클립의 스프라이트로 덮여 모든 몬스터가 같아진다.
        if (visualEntry == null && enemyAnimatorController != null)
        {
            var animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = enemyAnimatorController;
        }

        var collider = enemy.AddComponent<BoxCollider2D>();
        collider.size = new Vector2(floorTilemap.cellSize.x * 0.8f, floorTilemap.cellSize.y * 0.8f);

        enemy.transform.position = floorTilemap.GetCellCenterWorld(cell);

        var actor = enemy.AddComponent<EnemyTurnActor>();
        actor.ConfigureCombatStats(definition?.HP ?? enemyMaxHP, definition?.Attack ?? enemyAttackPower, definition?.Defense ?? enemyDefensePower);
        actor.ConfigureRuntime(wallTilemap, floorTilemap, definition?.Behavior ?? EnemyBehaviorType.Wander, enemyMoveDuration, enemyHopHeight);
        actor.ConfigureM10Identity(definition);
        // 초기 층 생성은 아직 Clock이 바인딩되지 않아 0부터 시작한다. 심야·F9처럼 원정 도중
        // 생성되는 Enemy는 현재 전역 Tick에서 등록해 과거 0→현재까지 행동을 따라잡지 않게 한다.
        actor.ConfigureInitialScheduleTime(dungeonClock != null ? dungeonClock.ElapsedTicks : 0f);
        enemy.SetActive(true);
        return enemy;
    }

    private void SpawnEscapeScrollZoneAtFloor(int floorIndex)
    {
        if (floorIndex < 0 || floorIndex >= floors.Count || player == null) return;
        Tilemap floor = floorTileTilemaps[floorIndex];
        var actor = player.GetComponent<PlayerTurnActor>();
        if (actor == null) return;

        var zone = new GameObject($"EscapeScrollZone_F{floorIndex + 1}");
        zone.transform.SetParent(floor.transform.parent, false);
        zone.AddComponent<EscapeScrollZone>().Initialize(floor, actor.CurrentCell, escapeScrollSprite);
    }

    private void SpawnChestsAtFloor(int floorIndex)
    {
        if (floorIndex < 0 || floorIndex >= floors.Count || player == null) return;
        if (M10DungeonConfig.IsBossFloor(floorIndex + 1))
        {
            Debug.Log($"[DungeonRunManager] {floorIndex + 1}층은 보스 전용 층 — 일반 상자 0개.");
            return;
        }

        var layout = floors[floorIndex];
        var floorTilemap = floorTileTilemaps[floorIndex];
        var wallTilemap = floorWallTilemaps[floorIndex];
        var playerActor = player.GetComponent<PlayerTurnActor>();
        Vector3Int playerCell = playerActor.CurrentCell;

        Vector3Int reservedExitCell = playerCell;
        int farthest = -1;
        var candidates = new List<Vector3Int>();
        foreach (var cell in floorTilemap.cellBounds.allPositionsWithin)
        {
            if (!floorTilemap.HasTile(cell) || wallTilemap.HasTile(cell) || cell == playerCell) continue;
            if (DungeonDoor.IsDoorCell(floorTilemap, cell)) continue;
            if (TickManager.Instance != null && TickManager.Instance.IsCellOccupied(cell)) continue;
            int distance = Mathf.Abs(cell.x - playerCell.x) + Mathf.Abs(cell.y - playerCell.y);
            if (distance > farthest)
            {
                farthest = distance;
                reservedExitCell = cell;
            }
            if (distance >= 4) candidates.Add(cell);
        }

        var rng = new System.Random(floorSeeds[floorIndex] ^ 0x4D325F43);
        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int swap = rng.Next(i + 1);
            (candidates[i], candidates[swap]) = (candidates[swap], candidates[i]);
        }

        int targetCount = Mathf.Clamp(Mathf.CeilToInt(layout.RoomCount * 0.5f), 6, 8);
        var placed = new List<Vector3Int>();
        foreach (var cell in candidates)
        {
            if (cell == reservedExitCell) continue;
            if (placed.Exists(other => Mathf.Abs(other.x - cell.x) + Mathf.Abs(other.y - cell.y) < 6)) continue;

            int chestIndex = placed.Count;
            var chest = new GameObject($"Chest_F{floorIndex + 1}_{chestIndex + 1}");
            chest.transform.SetParent(floorTilemap.transform.parent, false);
            chest.AddComponent<DungeonChest>().Initialize(floorTilemap, cell, floorIndex + 1,
                floorSeeds[floorIndex] ^ ((chestIndex + 1) * 7919));
            placed.Add(cell);
            if (placed.Count >= targetCount) break;
        }

        Debug.Log($"[DungeonRunManager] {floorIndex + 1}층 상자 {placed.Count}/{targetCount}개 배치 완료.");
    }

    private Tilemap CreateTilemapChild(Transform parent, string name, int sortingOrder)
    {
        var go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
        go.transform.SetParent(parent, false);
        go.GetComponent<TilemapRenderer>().sortingOrder = sortingOrder;
        return go.GetComponent<Tilemap>();
    }
}
