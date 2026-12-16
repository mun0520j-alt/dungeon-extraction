using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class DungeonRoomRegistry
{
    private static readonly Dictionary<Tilemap, FloorLayout> layouts = new Dictionary<Tilemap, FloorLayout>();
    private static readonly Dictionary<Tilemap, int> chunkSizes = new Dictionary<Tilemap, int>();

    public static void Register(Tilemap floor, FloorLayout layout, int chunkSize)
    {
        layouts[floor] = layout;
        chunkSizes[floor] = chunkSize;
    }

    public static int GetRoomId(Tilemap floor, Vector3Int tileCell)
    {
        if (floor == null || !layouts.TryGetValue(floor, out var layout)) return -1;
        int size = chunkSizes[floor];
        var chunk = new Vector2Int(Mathf.FloorToInt((float)tileCell.x / size), Mathf.FloorToInt((float)tileCell.y / size));
        return layout.GetRoomId(chunk);
    }

    public static bool TryGetLayout(Tilemap floor, out FloorLayout layout, out int chunkSize)
    {
        layout = null;
        chunkSize = 0;
        if (floor == null || !layouts.TryGetValue(floor, out FloorLayout found) || !chunkSizes.TryGetValue(floor, out chunkSize)) return false;
        layout = found;
        return true;
    }

    public static IEnumerable<int> GetRoomIds(Tilemap floor)
    {
        if (!TryGetLayout(floor, out FloorLayout layout, out _)) yield break;
        var seen = new HashSet<int>();
        foreach (int id in layout.RoomIdByCell.Values) if (id >= 0 && seen.Add(id)) yield return id;
    }

    public static IEnumerable<int> GetConnectedRoomIds(Tilemap floor, int roomId)
    {
        if (!TryGetLayout(floor, out FloorLayout layout, out _)) yield break;
        var result = new HashSet<int>();
        foreach (var pair in layout.Connections)
        {
            if (layout.GetRoomId(pair.Key) != roomId) continue;
            foreach (Vector2Int neighbor in pair.Value)
            {
                int id = layout.GetRoomId(neighbor);
                if (id >= 0 && id != roomId && result.Add(id)) yield return id;
            }
        }
    }

    public static bool TryGetRoomBounds(Tilemap floor, int roomId, out BoundsInt bounds)
    {
        bounds = default;
        if (!TryGetLayout(floor, out FloorLayout layout, out int size)) return false;
        bool found = false; int minX = 0, minY = 0, maxX = 0, maxY = 0;
        foreach (var pair in layout.RoomIdByCell)
        {
            if (pair.Value != roomId) continue;
            int x0 = pair.Key.x * size, y0 = pair.Key.y * size;
            if (!found) { minX = x0; minY = y0; maxX = x0 + size - 1; maxY = y0 + size - 1; found = true; }
            else { minX = Mathf.Min(minX, x0); minY = Mathf.Min(minY, y0); maxX = Mathf.Max(maxX, x0 + size - 1); maxY = Mathf.Max(maxY, y0 + size - 1); }
        }
        if (!found) return false;
        bounds = new BoundsInt(minX, minY, 0, maxX - minX + 1, maxY - minY + 1, 1);
        return true;
    }

    public static int RegisterSecretRoom(Tilemap floor, Vector2Int sourceChunk, Vector2Int secretChunk)
    {
        if (!TryGetLayout(floor, out FloorLayout layout, out _)) return -1;
        int id = 0;
        foreach (int existing in layout.RoomIdByCell.Values) id = Mathf.Max(id, existing + 1);
        layout.RoomCells.Add(secretChunk); layout.RoomIdByCell[secretChunk] = id;
        if (!layout.Connections.TryGetValue(sourceChunk, out List<Vector2Int> a)) layout.Connections[sourceChunk] = a = new List<Vector2Int>();
        if (!layout.Connections.TryGetValue(secretChunk, out List<Vector2Int> b)) layout.Connections[secretChunk] = b = new List<Vector2Int>();
        if (!a.Contains(secretChunk)) a.Add(secretChunk); if (!b.Contains(sourceChunk)) b.Add(sourceChunk);
        return id;
    }
}
