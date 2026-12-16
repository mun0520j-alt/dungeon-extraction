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
    private readonly HashSet<int> surveyedPreview = new HashSet<int>();
    private readonly HashSet<(int, int)> links = new HashSet<(int, int)>();
    private Tilemap floor, walls;
    private int currentRoom = -1;
    private bool fullMapOpen;
    private Texture2D pixel;

    // 지도 아이콘 종류. 순서가 곧 미니맵 방 노드 안 표시 순서다.
    private enum MapIconKind { Chest, Stairs, Exit, Loot, Altar }
    private static readonly Color[] IconColors =
    {
        new Color(1f, .75f, .15f), Color.cyan, new Color(.1f, 1f, .55f), new Color(1f, .45f, .1f), new Color(.65f, .3f, 1f)
    };
    private static readonly HudIconKind[] IconShapes =
    {
        HudIconKind.Chest, HudIconKind.Stairs, HudIconKind.Exit, HudIconKind.Loot, HudIconKind.Altar
    };
    private readonly List<(Vector3Int Cell, int Room, MapIconKind Kind)> iconCache = new List<(Vector3Int, int, MapIconKind)>();
    private int iconCacheFrame = -1;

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
            else if (!InventoryPanel.IsOpen && !LootingPanel.IsOpen && !GroundLoot.IsSelectionOpen && !M11QuestHUD.IsOpen) fullMapOpen = true;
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

    public static void RevealSurveyedNeighbors(int roomId)
    {
        if (Instance == null || Instance.floor == null) return;
        foreach (int adjacent in DungeonRoomRegistry.GetConnectedRoomIds(Instance.floor, roomId)) Instance.surveyedPreview.Add(adjacent);
        Instance.iconCacheFrame = -1;
    }

    public static void RevealSurveyedRoom(int roomId)
    {
        if (Instance == null || roomId < 0) return;
        Instance.surveyedPreview.Add(roomId); Instance.iconCacheFrame = -1;
    }

    public static void RebuildCurrentFloor()
    {
        if (Instance == null) return;
        var oldVisited = new HashSet<int>(Instance.visited);
        var oldPreview = new HashSet<int>(Instance.surveyedPreview);
        int oldCurrent = Instance.currentRoom;
        Instance.RebuildFloor();
        Instance.visited.UnionWith(oldVisited); Instance.surveyedPreview.UnionWith(oldPreview); Instance.currentRoom = oldCurrent;
    }

    private void DiscoverRoom(int roomId)
    {
        currentRoom = roomId;
        if (visited.Add(roomId)) RoomDiscovered?.Invoke(roomId);
    }

    private void RebuildFloor()
    {
        PlayerTurnActor player = PlayerTurnActor.Instance;
        floor = player != null ? player.FloorTilemap : null; walls = player != null ? player.WallsTilemap : null;
        rooms.Clear(); links.Clear(); visited.Clear(); surveyedPreview.Clear(); currentRoom = -1; fullMapOpen = false;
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
            if (IsVisible(a) && IsVisible(b)) DrawLine(map(rooms[a].Center), map(rooms[b].Center), new Color(.45f, .5f, .58f), 2f);
        // 미니맵은 방 단위 구조도다. 실제 좌표 아이콘·플레이어 점을 얹으면 M 지도와 축척이 달라
        // 아이콘이 방 사이에 떠 보이므로, 아이콘은 해당 방 노드 안에 종류별로 나란히 그린다.
        RefreshIconCache();
        foreach (RoomInfo room in rooms.Values.Where(r => IsVisible(r.Id)))
        {
            List<MapIconKind> kinds = iconCache.Where(i => i.Room == room.Id).Select(i => i.Kind).Distinct().OrderBy(k => k).ToList();
            const float iconSize = 12f, iconGap = 3f;
            float nodeWidth = Mathf.Max(26f, kinds.Count * (iconSize + iconGap) + 6f);
            Vector2 center = map(room.Center);
            Rect node = new Rect(center.x - nodeWidth * .5f, center.y - 9f, nodeWidth, 18f);
            bool current = room.Id == currentRoom;
            Fill(node, current ? new Color(.2f, .85f, .65f) : visited.Contains(room.Id) ? new Color(.35f, .4f, .48f) : new Color(.22f, .26f, .31f));
            if (current) Stroke(node, Color.white, 2f);
            float startX = node.center.x - (kinds.Count * (iconSize + iconGap) - iconGap) * .5f;
            for (int i = 0; i < kinds.Count; i++)
            {
                Rect icon = new Rect(startX + i * (iconSize + iconGap), node.center.y - iconSize * .5f, iconSize, iconSize);
                Fill(new Rect(icon.x - 2f, icon.y - 2f, icon.width + 4f, icon.height + 4f), new Color(.05f, .06f, .09f));
                HudIconDrawing.Draw(icon, IconShapes[(int)kinds[i]], IconColors[(int)kinds[i]]);
            }
        }
    }

    private void DrawFullMap()
    {
        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.025f, .04f, .065f, 1f));
        Rect panel = new Rect(Screen.width * .06f, Screen.height * .055f, Screen.width * .88f, Screen.height * .89f);
        Fill(panel, new Color(.055f, .075f, .11f, 1f));
        Stroke(panel, new Color(.42f, .55f, .7f), 2f);
        GUI.Label(new Rect(panel.x + 24f, panel.y + 14f, panel.width - 48f, 30f),
            $"{ExpeditionSession.CurrentFloor}층 지도    방문한 방 {visited.Count}/{rooms.Count}    ·    M / Esc 닫기");
        Rect content = new Rect(panel.x + 28f, panel.y + 58f, panel.width - 270f, panel.height - 88f);
        GetMapBounds(out int minX, out int minY, out int maxX, out int maxY);
        float scale = Mathf.Min(content.width / Mathf.Max(1, maxX - minX + 1), content.height / Mathf.Max(1, maxY - minY + 1));
        float mapWidth = (maxX - minX + 1) * scale;
        float mapHeight = (maxY - minY + 1) * scale;
        Rect mapRect = new Rect(content.center.x - mapWidth * .5f, content.center.y - mapHeight * .5f, mapWidth, mapHeight);
        Fill(mapRect, new Color(.025f, .03f, .045f));
        Stroke(mapRect, new Color(.18f, .24f, .32f), 2f);
        foreach (Vector3Int cell in floor.cellBounds.allPositionsWithin)
        {
            int roomId = DungeonRoomRegistry.GetRoomId(floor, cell);
            if (!IsVisible(roomId) || !floor.HasTile(cell)) continue;
            Rect tile = new Rect(mapRect.x + (cell.x - minX) * scale, mapRect.y + (maxY - cell.y) * scale, Mathf.Max(1f, scale), Mathf.Max(1f, scale));
            Fill(tile, roomId == currentRoom ? new Color(.22f, .52f, .43f) : visited.Contains(roomId) ? new Color(.28f, .34f, .43f) : new Color(.16f, .19f, .24f));
            Stroke(tile, new Color(.12f, .16f, .22f), 1f);
            if (walls != null && walls.HasTile(cell)) Fill(tile, new Color(.09f, .11f, .15f));
        }
        DrawPlayerAndIcons(mapRect, minX, minY, maxX, maxY, true);
        DrawLegend(new Rect(panel.xMax - 215f, panel.y + 72f, 180f, 285f));
    }

    // M 전체 지도 전용: 실제 타일 좌표에 아이콘과 현재 위치를 찍는다 (미니맵은 방 노드 안에 그림).
    private void DrawPlayerAndIcons(Rect rect, int minX, int minY, int maxX, int maxY, bool full)
    {
        RefreshIconCache();
        foreach (var (cell, _, kind) in iconCache)
            DrawCellMarker(rect, cell, minX, minY, maxX, maxY, IconShapes[(int)kind], IconColors[(int)kind], full ? 14f : 10f);
        PlayerTurnActor player = PlayerTurnActor.Instance;
        if (player != null) DrawCellMarker(rect, player.CurrentCell, minX, minY, maxX, maxY, HudIconKind.Player, Color.white, full ? 15f : 11f);
    }

    // OnGUI는 한 프레임에 여러 번 불리므로 씬 전체 탐색은 프레임당 1회로 제한한다.
    private void RefreshIconCache()
    {
        if (iconCacheFrame == Time.frameCount) return;
        iconCacheFrame = Time.frameCount;
        iconCache.Clear();
        if (floor == null) return;
        foreach (Transform target in FindObjectsByType<Transform>())
        {
            if (target == null || target.GetComponent<EnemyTurnActor>() != null) continue;
            string n = target.name.ToLowerInvariant();
            MapIconKind kind;
            if (n.Contains("chest")) kind = MapIconKind.Chest;
            else if (n.Contains("stair")) kind = MapIconKind.Stairs;
            else if (n.Contains("escapeexit")) kind = MapIconKind.Exit;
            else if (n.Contains("loot") || n.Contains("pile")) kind = MapIconKind.Loot;
            else if (n.Contains("altar") || n.Contains("fragment")) kind = MapIconKind.Altar;
            else continue;
            Vector3Int cell = floor.WorldToCell(target.position);
            int room = DungeonRoomRegistry.GetRoomId(floor, cell);
            if (room >= 0 && IsVisible(room)) iconCache.Add((cell, room, kind));
        }
    }

    private bool IsVisible(int roomId) => visited.Contains(roomId) || surveyedPreview.Contains(roomId);

    private void DrawCellMarker(Rect rect, Vector3Int cell, int minX, int minY, int maxX, int maxY, HudIconKind kind, Color color, float size)
    {
        float x = rect.x + (cell.x - minX + .5f) / Mathf.Max(1, maxX - minX + 1) * rect.width;
        float y = rect.yMax - (cell.y - minY + .5f) / Mathf.Max(1, maxY - minY + 1) * rect.height;
        Rect icon = new Rect(x - size * .5f, y - size * .5f, size, size);
        Fill(new Rect(icon.x - 2f, icon.y - 2f, icon.width + 4f, icon.height + 4f), new Color(.025f, .03f, .045f, .9f));
        HudIconDrawing.Draw(icon, kind, color);
    }

    private void GetMapBounds(out int minX, out int minY, out int maxX, out int maxY)
    {
        minX = rooms.Count == 0 ? 0 : rooms.Values.Min(r => r.MinX); minY = rooms.Count == 0 ? 0 : rooms.Values.Min(r => r.MinY);
        maxX = rooms.Count == 0 ? 1 : rooms.Values.Max(r => r.MaxX); maxY = rooms.Count == 0 ? 1 : rooms.Values.Max(r => r.MaxY);
    }

    private void Fill(Rect rect, Color color) { Color old = GUI.color; GUI.color = color; GUI.DrawTexture(rect, pixel); GUI.color = old; }
    private void Stroke(Rect rect, Color color, float width)
    {
        Fill(new Rect(rect.x, rect.y, rect.width, width), color);
        Fill(new Rect(rect.x, rect.yMax - width, rect.width, width), color);
        Fill(new Rect(rect.x, rect.y, width, rect.height), color);
        Fill(new Rect(rect.xMax - width, rect.y, width, rect.height), color);
    }

    private void DrawLegend(Rect rect)
    {
        Fill(rect, new Color(.035f, .05f, .075f, 1f));
        Stroke(rect, new Color(.2f, .3f, .42f), 1f);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 12f, 150f, 24f), "지도 범례");
        DrawLegendRow(rect, 48f, HudIconKind.Player, Color.white, "현재 위치");
        DrawLegendRow(rect, 80f, HudIconKind.Player, new Color(.22f, .85f, .65f), "현재 방");
        DrawLegendRow(rect, 112f, HudIconKind.Chest, new Color(1f, .75f, .15f), "상자");
        DrawLegendRow(rect, 144f, HudIconKind.Stairs, Color.cyan, "계단");
        DrawLegendRow(rect, 176f, HudIconKind.Exit, new Color(.1f, 1f, .55f), "탈출구");
        DrawLegendRow(rect, 208f, HudIconKind.Loot, new Color(1f, .45f, .1f), "바닥 전리품");
        DrawLegendRow(rect, 240f, HudIconKind.Altar, new Color(.65f, .3f, 1f), "제단·월식 파편");
    }

    private void DrawLegendRow(Rect rect, float y, HudIconKind kind, Color color, string label)
    {
        HudIconDrawing.Draw(new Rect(rect.x + 14f, rect.y + y, 16f, 16f), kind, color);
        GUI.Label(new Rect(rect.x + 38f, rect.y + y - 3f, 128f, 22f), label);
    }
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
