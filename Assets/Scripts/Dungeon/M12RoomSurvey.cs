using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

[DefaultExecutionOrder(-900)]
public sealed class M12RoomSurvey : MonoBehaviour
{
    private readonly List<DungeonDoor> doors = new List<DungeonDoor>();
    private readonly List<DungeonChest> chests = new List<DungeonChest>();
    private readonly List<GroundLootPile> piles = new List<GroundLootPile>();
    private bool surveying;
    private string notice;

    private void Update()
    {
        if (surveying || PauseMenuController.BlocksWorldInput || InventoryPanel.IsOpen || LootingPanel.IsOpen || GroundLoot.IsSelectionOpen) return;
        if (!Input.GetKeyDown(KeyCode.E)) return;
        PlayerTurnActor player = PlayerTurnActor.Instance;
        if (player == null || !player.IsReadyForInput || HasPriorityInteraction(player)) return;
        int roomId = DungeonRoomRegistry.GetRoomId(player.FloorTilemap, player.CurrentCell);
        if (roomId < 0 || !IsInCenter(player.FloorTilemap, roomId, player.CurrentCell)) return;
        if (M12RoomSurveyState.IsSurveyed(player.FloorTilemap, roomId)) { notice = "이미 조사한 방입니다. (0 Tick)"; return; }
        if (!LootInteractionGate.TryClaim() || !player.TrySpendInteraction(M12RoomSurveyConfig.SurveyTicks, "RoomSurvey")) return;
        surveying = true; notice = "방 조사 중..."; StartCoroutine(CompleteWhenReady(player, player.FloorTilemap, roomId));
    }

    private IEnumerator CompleteWhenReady(PlayerTurnActor player, Tilemap floor, int roomId)
    {
        while (ExpeditionSession.IsActive && player != null && !player.IsDead && !player.IsReadyForInput) yield return null;
        surveying = false;
        if (!ExpeditionSession.IsActive || player == null || player.IsDead) yield break;
        bool completed = M12RoomSurveyState.Survey(floor, roomId);
        notice = completed ? "조사 완료 — 인접 방 정보가 지도에 표시됩니다." : "이미 조사한 방입니다. (0 Tick)";
    }

    private bool HasPriorityInteraction(PlayerTurnActor player)
    {
        doors.Clear(); chests.Clear(); piles.Clear();
        DungeonDoor.CollectAdjacent(player.FloorTilemap, player.CurrentCell, doors);
        DungeonChest.CollectAdjacent(player.CurrentCell, chests);
        GroundLootPile.CollectAdjacent(player.CurrentCell, piles);
        if (doors.Count + chests.Count + piles.Count > 0) return true;
        foreach (DungeonStairs stairs in FindObjectsByType<DungeonStairs>())
            if (stairs != null && stairs.FloorTilemap == player.FloorTilemap
                && Mathf.Abs(stairs.Cell.x - player.CurrentCell.x) + Mathf.Abs(stairs.Cell.y - player.CurrentCell.y) <= 1) return true;
        return false;
    }

    private static bool IsInCenter(Tilemap floor, int roomId, Vector3Int cell)
    {
        if (!DungeonRoomRegistry.TryGetRoomBounds(floor, roomId, out BoundsInt bounds)) return false;
        int cx = bounds.xMin + bounds.size.x / 2, cy = bounds.yMin + bounds.size.y / 2;
        return Mathf.Abs(cell.x - cx) <= 1 && Mathf.Abs(cell.y - cy) <= 1;
    }

    private void OnGUI()
    {
        if (string.IsNullOrEmpty(notice)) return;
        GUI.Box(new Rect(Screen.width * .5f - 190f, Screen.height - 135f, 380f, 34f), notice);
    }
}
