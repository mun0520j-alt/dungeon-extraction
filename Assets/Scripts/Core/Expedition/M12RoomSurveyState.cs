using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class M12RoomSurveyState
{
    private sealed class SecretPlan
    {
        public Tilemap Floor, Walls;
        public Vector2Int Source, Secret;
        public int Seed, FloorNumber;
        public bool Revealed;
    }
    private static readonly Dictionary<Tilemap, SecretPlan> plans = new Dictionary<Tilemap, SecretPlan>();
    private static readonly Dictionary<Tilemap, HashSet<int>> surveyed = new Dictionary<Tilemap, HashSet<int>>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { plans.Clear(); surveyed.Clear(); }

    public static void Plan(Tilemap floor, Tilemap walls, int seed, int floorNumber)
    {
        if (floor == null || walls == null || M10DungeonConfig.IsBossFloor(floorNumber)) return;
        var rng = new System.Random(seed ^ 0x5A17BEEF);
        if (rng.NextDouble() >= M12RoomSurveyConfig.SecretChance) return;
        if (!DungeonRoomRegistry.TryGetLayout(floor, out FloorLayout layout, out _)) return;
        var candidates = new List<(Vector2Int Source, Vector2Int Secret)>();
        Vector2Int[] directions = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
        foreach (Vector2Int source in layout.RoomCells.OrderBy(v => v.x).ThenBy(v => v.y))
            foreach (Vector2Int dir in directions)
                if (!layout.RoomCells.Contains(source + dir)) candidates.Add((source, source + dir));
        if (candidates.Count == 0) return;
        var pick = candidates[rng.Next(candidates.Count)];
        plans[floor] = new SecretPlan { Floor = floor, Walls = walls, Source = pick.Source, Secret = pick.Secret, Seed = seed, FloorNumber = floorNumber };
    }

    public static bool IsSurveyed(Tilemap floor, int roomId) => surveyed.TryGetValue(floor, out HashSet<int> set) && set.Contains(roomId);

    public static bool Survey(Tilemap floor, int roomId)
    {
        if (floor == null || roomId < 0) return false;
        if (!surveyed.TryGetValue(floor, out HashSet<int> set)) surveyed[floor] = set = new HashSet<int>();
        if (!set.Add(roomId)) return false;
        if (plans.TryGetValue(floor, out SecretPlan plan) && !plan.Revealed
            && DungeonRoomRegistry.TryGetLayout(floor, out FloorLayout layout, out _)
            && layout.GetRoomId(plan.Source) == roomId) Reveal(plan);
        MinimapController.RevealSurveyedNeighbors(roomId);
        return true;
    }

    private static void Reveal(SecretPlan plan)
    {
        if (!DungeonRoomRegistry.TryGetLayout(plan.Floor, out _, out int size)) return;
        TileBase floorTile = SampleTile(plan.Floor); TileBase wallTile = SampleTile(plan.Walls);
        if (floorTile == null || wallTile == null) return;
        int bx = plan.Secret.x * size, by = plan.Secret.y * size;
        for (int x = 0; x < size; x++) for (int y = 0; y < size; y++)
        {
            Vector3Int cell = new Vector3Int(bx + x, by + y, 0);
            plan.Floor.SetTile(cell, floorTile);
            bool edge = x == 0 || y == 0 || x == size - 1 || y == size - 1;
            plan.Walls.SetTile(cell, edge ? wallTile : null);
        }
        OpenConnection(plan, size);
        int secretId = DungeonRoomRegistry.RegisterSecretRoom(plan.Floor, plan.Source, plan.Secret);
        plan.Revealed = true;
        var rng = new System.Random(plan.Seed ^ 0x13579BDF);
        int count = rng.Next(M12RoomSurveyConfig.ChestMin, M12RoomSurveyConfig.ChestMax + 1);
        for (int i = 0; i < count; i++)
        {
            Vector3Int cell = new Vector3Int(bx + size / 2 + i, by + size / 2, 0);
            new GameObject($"SecretRewardChest_{plan.FloorNumber}_{i}").AddComponent<DungeonChest>()
                .Initialize(plan.Floor, cell, plan.FloorNumber, rng.Next(), M12RoomSurveyConfig.LootFloorBonus);
        }
        MinimapController.RebuildCurrentFloor();
        MinimapController.RevealSurveyedRoom(secretId);
        Debug.Log($"[M12 Survey] 비밀 보상 방 발견 — F{plan.FloorNumber} R{secretId}, 상자 {count}개");
    }

    private static TileBase SampleTile(Tilemap map)
    {
        foreach (Vector3Int cell in map.cellBounds.allPositionsWithin) { TileBase tile = map.GetTile(cell); if (tile != null) return tile; }
        return null;
    }

    private static void OpenConnection(SecretPlan plan, int size)
    {
        Vector2Int d = plan.Secret - plan.Source; int mid = size / 2;
        for (int i = -1; i <= 1; i++)
        {
            if (d.x != 0)
            {
                int xA = d.x > 0 ? plan.Source.x * size + size - 1 : plan.Source.x * size;
                int xB = d.x > 0 ? plan.Secret.x * size : plan.Secret.x * size + size - 1;
                int y = plan.Source.y * size + mid + i;
                plan.Walls.SetTile(new Vector3Int(xA, y, 0), null); plan.Walls.SetTile(new Vector3Int(xB, y, 0), null);
            }
            else
            {
                int yA = d.y > 0 ? plan.Source.y * size + size - 1 : plan.Source.y * size;
                int yB = d.y > 0 ? plan.Secret.y * size : plan.Secret.y * size + size - 1;
                int x = plan.Source.x * size + mid + i;
                plan.Walls.SetTile(new Vector3Int(x, yA, 0), null); plan.Walls.SetTile(new Vector3Int(x, yB, 0), null);
            }
        }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static void DebugSurveyCurrentRoom()
    {
        PlayerTurnActor player = PlayerTurnActor.Instance;
        if (player == null) return;
        int room = DungeonRoomRegistry.GetRoomId(player.FloorTilemap, player.CurrentCell);
        Survey(player.FloorTilemap, room);
    }

    public static void DebugForceSecretForCurrentFloor()
    {
        PlayerTurnActor player = PlayerTurnActor.Instance;
        if (player == null) return;
        if (!DungeonRoomRegistry.TryGetLayout(player.FloorTilemap, out FloorLayout layout, out int size)) return;
        Vector2Int source = new Vector2Int(Mathf.FloorToInt((float)player.CurrentCell.x / size), Mathf.FloorToInt((float)player.CurrentCell.y / size));
        Vector2Int[] directions = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
        Vector2Int secret = source + Vector2Int.right;
        foreach (Vector2Int direction in directions) if (!layout.RoomCells.Contains(source + direction)) { secret = source + direction; break; }
        plans[player.FloorTilemap] = new SecretPlan { Floor = player.FloorTilemap, Walls = player.WallsTilemap,
            Source = source, Secret = secret, Seed = M3MeasurementAutomation.CurrentRunSeed ^ 12345, FloorNumber = ExpeditionSession.CurrentFloor };
        int room = layout.GetRoomId(source);
        Survey(player.FloorTilemap, room);
    }
#endif
}
