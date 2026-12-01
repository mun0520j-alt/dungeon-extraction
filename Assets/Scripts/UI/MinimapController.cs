using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

// 방문 방 기반 구조도와 M 전체 지도를 그린다. 별도 카메라·RenderTexture는 사용하지 않는다.
public sealed class MinimapController : MonoBehaviour
{
    private sealed class RoomInfo
    {
        public int Id, MinX = int.MaxValue, MinY = int.MaxValue, MaxX = int.MinValue, MaxY = int.MinValue;
        public Vector2 Center => new Vector2((MinX + MaxX) * .5f, (MinY + MaxY) * .5f);
    }

    private readonly Dictionary<int, RoomInfo> rooms = new Dictionary<int, RoomInfo>();
    private readonly HashSet<int> visited = new HashSet<int>();
    private readonly HashSet<(int, int)> links = new HashSet<(int, int)>();
    private Tilemap floor, walls;
    private int currentRoom = -1;
    private bool fullMapOpen;
    private Texture2D pixel;

    public static MinimapController Instance { get; private set; }
    public static bool IsFullMapOpen => Instance != null && Instance.fullMapOpen;
    public static event Action<int> RoomDiscovered;

    private void Awake()
    {
        Instance = this;
        DisableLegacyObjects();
        pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        pixel.SetPixel(0, 0, Color.white); pixel.Apply();
    }

    private void Start() => RebuildFloor();
    private void OnDestroy() { if (Instance == this) Instance = null; if (pixel != null) Destroy(pixel); }

    private void Update()
    {
        PlayerTurnActor player = PlayerTurnActor.Instance;
        if (player == null) return;
        if (floor != player.FloorTilemap) RebuildFloor();
        int room = DungeonRoomRegistry.GetRoomId(floor, player.CurrentCell);
        if (room >= 0) DiscoverRoom(room);
        if (Input.GetKeyDown(KeyCode.M) && !PauseMenuController.BlocksForPauseMenu && !PauseMenuController.DebugPanelOpen)
        {
            if (fullMapOpen) fullMapOpen = false;
            else if (!InventoryPanel.IsOpen && !LootingPanel.IsOpen && !GroundLoot.IsSelectionOpen) fullMapOpen = true;
        }
    }

    public static bool CloseFullMapForEscape()
    {
        if (!IsFullMapOpen) return false;
        Instance.fullMapOpen = false;
        return true;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static void DebugRevealCurrentFloor()
    {
        if (Instance == null) return;
        foreach (int id in Instance.rooms.Keys.ToArray()) Instance.DiscoverRoom(id);
        M3MeasurementAutomation.MarkDebugRun();
        Debug.Log($"[QA] 현재 층 방 {Instance.visited.Count}개 전체 공개.");
    }
#endif

    private void DiscoverRoom(int roomId)
    {
        currentRoom = roomId;
        if (visited.Add(roomId)) RoomDiscovered?.Invoke(roomId);
    }

    private void RebuildFloor()
    {
        PlayerTurnActor player = PlayerTurnActor.Instance;
        floor = player != null ? player.FloorTilemap : null; walls = player != null ? player.WallsTilemap : null;
        rooms.Clear(); links.Clear(); visited.Clear(); currentRoom = -1; fullMapOpen = false;
        if (floor == null) return;
        foreach (Vector3Int cell in floor.cellBounds.allPositionsWithin)
        {
            if (!floor.HasTile(cell)) continue;
            int id = DungeonRoomRegistry.GetRoomId(floor, cell);
            if (id < 0) continue;
            if (!rooms.TryGetValue(id, out RoomInfo room)) rooms[id] = room = new RoomInfo { Id = id };
            room.MinX = Mathf.Min(room.MinX, cell.x); room.MaxX = Mathf.Max(room.MaxX, cell.x);
            room.MinY = Mathf.Min(room.MinY, cell.y); room.MaxY = Mathf.Max(room.MaxY, cell.y);
            AddLink(id, DungeonRoomRegistry.GetRoomId(floor, cell + Vector3Int.right));
            AddLink(id, DungeonRoomRegistry.GetRoomId(floor, cell + Vector3Int.up));
        }
    }

    private void AddLink(int a, int b)
    {
        if (a < 0 || b < 0 || a == b) return;
        links.Add(a < b ? (a, b) : (b, a));
    }

    private void OnGUI()
    {
        if (floor == null || pixel == null) return;
        if (fullMapOpen) DrawFullMap();
        else if (!InventoryPanel.IsOpen && !LootingPanel.IsOpen) DrawMiniMap();
    }

    private void DrawMiniMap()
    {
        Rect frame = new Rect(Screen.width - 244f, 24f, 220f, 220f);
        GUI.Box(frame, "지도 (M)");
        DrawRoomDiagram(new Rect(frame.x + 10f, frame.y + 25f, frame.width - 20f, frame.height - 35f));
    }

    private void DrawRoomDiagram(Rect rect)
    {
        if (rooms.Count == 0) return;
        GetMapBounds(out int minX, out int minY, out int maxX, out int maxY);
        Func<Vector2, Vector2> map = p => new Vector2(rect.x + (p.x - minX) / Mathf.Max(1, maxX - minX + 1) * rect.width,
            rect.yMax - (p.y - minY) / Mathf.Max(1, maxY - minY + 1) * rect.height);
        foreach ((int a, int b) in links)
            if (visited.Contains(a) && visited.Contains(b)) DrawLine(map(rooms[a].Center), map(rooms[b].Center), new Color(.45f, .5f, .58f), 2f);
        foreach (RoomInfo room in rooms.Values.Where(r => visited.Contains(r.Id)))
        {
            Vector2 center = map(room.Center);
            Fill(new Rect(center.x - 13f, center.y - 9f, 26f, 18f), room.Id == currentRoom ? new Color(.2f, .85f, .65f) : new Color(.35f, .4f, .48f));
        }
        DrawPlayerAndIcons(rect, minX, minY, maxX, maxY, false);
    }

    private void DrawFullMap()
    {
        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, .82f));
        Rect panel = new Rect(Screen.width * .08f, Screen.height * .06f, Screen.width * .84f, Screen.height * .88f);
        GUI.Box(panel, "현재 층 지도  ·  M / Esc 닫기");
        Rect content = new Rect(panel.x + 24f, panel.y + 34f, panel.width - 48f, panel.height - 58f);
        GetMapBounds(out int minX, out int minY, out int maxX, out int maxY);
        float scale = Mathf.Min(content.width / Mathf.Max(1, maxX - minX + 1), content.height / Mathf.Max(1, maxY - minY + 1));
        foreach (Vector3Int cell in floor.cellBounds.allPositionsWithin)
        {
            int roomId = DungeonRoomRegistry.GetRoomId(floor, cell);
            if (!visited.Contains(roomId) || !floor.HasTile(cell)) continue;
            Rect tile = new Rect(content.x + (cell.x - minX) * scale, content.y + (maxY - cell.y) * scale, Mathf.Max(1f, scale), Mathf.Max(1f, scale));
            Fill(tile, roomId == currentRoom ? new Color(.3f, .46f, .43f) : new Color(.28f, .29f, .32f));
            if (walls != null && walls.HasTile(cell)) Fill(tile, new Color(.1f, .1f, .12f));
        }
        DrawPlayerAndIcons(content, minX, minY, maxX, maxY, true);
    }

    private void DrawPlayerAndIcons(Rect rect, int minX, int minY, int maxX, int maxY, bool full)
    {
        PlayerTurnActor player = PlayerTurnActor.Instance;
        if (player != null) DrawCellMarker(rect, player.CurrentCell, minX, minY, maxX, maxY, Color.white, full ? 8f : 6f);
        foreach (Transform target in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (target == null || target.GetComponent<EnemyTurnActor>() != null) continue;
            string n = target.name.ToLowerInvariant();
            Color color;
            if (n.Contains("chest")) color = new Color(1f, .75f, .15f);
            else if (n.Contains("stair")) color = Color.cyan;
            else if (n.Contains("escapeexit")) color = new Color(.1f, 1f, .55f);
            else if (n.Contains("loot") || n.Contains("pile")) color = new Color(1f, .45f, .1f);
            else if (n.Contains("altar") || n.Contains("fragment")) color = new Color(.65f, .3f, 1f);
            else continue;
            Vector3Int cell = floor.WorldToCell(target.position);
            if (visited.Contains(DungeonRoomRegistry.GetRoomId(floor, cell))) DrawCellMarker(rect, cell, minX, minY, maxX, maxY, color, full ? 7f : 5f);
        }
    }

    private void DrawCellMarker(Rect rect, Vector3Int cell, int minX, int minY, int maxX, int maxY, Color color, float size)
    {
        float x = rect.x + (cell.x - minX + .5f) / Mathf.Max(1, maxX - minX + 1) * rect.width;
        float y = rect.yMax - (cell.y - minY + .5f) / Mathf.Max(1, maxY - minY + 1) * rect.height;
        Fill(new Rect(x - size * .5f, y - size * .5f, size, size), color);
    }

    private void GetMapBounds(out int minX, out int minY, out int maxX, out int maxY)
    {
        minX = rooms.Count == 0 ? 0 : rooms.Values.Min(r => r.MinX); minY = rooms.Count == 0 ? 0 : rooms.Values.Min(r => r.MinY);
        maxX = rooms.Count == 0 ? 1 : rooms.Values.Max(r => r.MaxX); maxY = rooms.Count == 0 ? 1 : rooms.Values.Max(r => r.MaxY);
    }

    private void Fill(Rect rect, Color color) { Color old = GUI.color; GUI.color = color; GUI.DrawTexture(rect, pixel); GUI.color = old; }
    private void DrawLine(Vector2 a, Vector2 b, Color color, float width)
    {
        Matrix4x4 old = GUI.matrix; GUIUtility.RotateAroundPivot(Vector2.SignedAngle(Vector2.right, b - a), a);
        Fill(new Rect(a.x, a.y - width * .5f, Vector2.Distance(a, b), width), color); GUI.matrix = old;
    }

    private void DisableLegacyObjects()
    {
        Transform legacyCamera = transform.Find("MinimapCamera"); if (legacyCamera != null) Destroy(legacyCamera.gameObject);
        Transform frame = ScreenSpaceCanvasProvider.GetOrCreateHudRoot().Find("MinimapFrame"); if (frame != null) Destroy(frame.gameObject);
    }

    public void RebuildForEditor() { }
}
