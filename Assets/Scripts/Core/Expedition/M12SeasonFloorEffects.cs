using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

// 현재 층의 계절 타일과 비 이벤트를 소유한다. 씬이 바뀌면 함께 폐기된다.
public sealed class M12SeasonFloorEffects : MonoBehaviour
{
    private readonly HashSet<Vector3Int> mud = new HashSet<Vector3Int>();
    private readonly HashSet<Vector3Int> climateReset = new HashSet<Vector3Int>();
    public bool IsRaining { get; private set; }
    public bool IsMud(Vector3Int cell) => mud.Contains(cell);
    public bool IsClimateReset(Vector3Int cell) => climateReset.Contains(cell);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public void DebugSetRain(bool value) { IsRaining = value; Debug.Log($"[QA] 봄 비 이벤트 {(value ? "ON" : "OFF")}"); }
#endif

    public void Build(Tilemap floor, Tilemap walls, Vector3Int start)
    {
        if (floor == null) return;
        M12SeasonDefinition config = M12SeasonState.Active;
        var rng = new System.Random(unchecked(M3MeasurementAutomation.CurrentRunSeed * 486187739 + ExpeditionSession.CurrentFloor * 16777619));
        List<Vector3Int> candidates = TilePathfinder.FindReachableDistances(start, walls, floor).Keys
            .Where(cell => IsSafe(cell, floor)).OrderBy(_ => rng.Next()).ToList();
        if (M12SeasonState.ActiveSeason == M12Season.Spring)
        {
            IsRaining = rng.NextDouble() < config.EventChance;
            int count = candidates.Count == 0 ? 0 : rng.Next(0, Mathf.Min(config.MudMax, candidates.Count) + 1);
            for (int i = 0; i < count; i++) { mud.Add(candidates[i]); Marker(floor, candidates[i], new Color(0.36f, 0.19f, 0.08f, 0.72f), "Mud"); }
        }
        else if (M12SeasonState.ActiveSeason == M12Season.Summer || M12SeasonState.ActiveSeason == M12Season.Winter)
        {
            int min = Mathf.Min(config.ClimateTileMin, candidates.Count);
            int max = Mathf.Min(config.ClimateTileMax, candidates.Count);
            int count = max < min ? 0 : rng.Next(min, max + 1);
            Color color = M12SeasonState.ActiveSeason == M12Season.Summer ? new Color(0.15f, 0.55f, 0.9f, 0.72f) : new Color(1f, 0.32f, 0.08f, 0.78f);
            for (int i = 0; i < count; i++) { climateReset.Add(candidates[i]); Marker(floor, candidates[i], color, M12SeasonState.ActiveSeason == M12Season.Summer ? "Water" : "Fire"); }
        }
        Debug.Log($"[M12 Season] F{ExpeditionSession.CurrentFloor} {config.DisplayName} rain={IsRaining}, mud={mud.Count}, reset={climateReset.Count}");
    }

    private static bool IsSafe(Vector3Int cell, Tilemap floor)
    {
        for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
        {
            Vector3Int near = cell + new Vector3Int(x, y, 0);
            if (DungeonChest.IsCellBlocked(near) || DungeonDoor.IsDoorCell(floor, near) || GroundLootPile.IsCellBlocked(floor, near)) return false;
        }
        return true;
    }

    private static void Marker(Tilemap floor, Vector3Int cell, Color color, string label)
    {
        var go = new GameObject($"M12{label}_{cell.x}_{cell.y}", typeof(SpriteRenderer));
        go.transform.SetParent(floor.transform.parent, false);
        go.transform.position = floor.GetCellCenterWorld(cell);
        SpriteRenderer renderer = go.GetComponent<SpriteRenderer>();
        renderer.sprite = ProceduralSprite.GetWhiteSpriteCenterPivot(); renderer.color = color; renderer.sortingOrder = -1;
        go.transform.localScale = new Vector3(floor.cellSize.x * 0.88f, floor.cellSize.y * 0.88f, 1f);
    }
}
