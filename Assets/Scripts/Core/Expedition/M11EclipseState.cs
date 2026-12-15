using UnityEngine;
using UnityEngine.Tilemaps;

// 월식 퀘스트의 원정 상태와 영지 제단 해금 상태를 한 곳에서 소유한다.
public static class M11EclipseState
{
    private const string DepartureWarningSuppressedKey = "M11.EclipseDepartureWarningSuppressed";
    public static bool AltarUnlocked { get; private set; }
    public static bool AltarEnabled { get; private set; }
    public static bool QuestAcceptedThisRun { get; private set; }
    public static bool FragmentAcquiredThisRun { get; private set; }
    public static bool FragmentSpawnedThisRun => fragmentSpawned;
    public static bool DepartureWarningSuppressed { get; private set; }
    public static bool ShouldWarnBeforeDeparture => AltarEnabled && !DepartureWarningSuppressed;
    private static bool fragmentSpawned;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSubsystem()
    {
        AltarUnlocked = false;
        AltarEnabled = false;
        DepartureWarningSuppressed = PlayerPrefs.GetInt(DepartureWarningSuppressedKey, 0) != 0;
        ResetRun();
    }

    public static void BeginRun() => ResetRun();

    private static void ResetRun()
    {
        QuestAcceptedThisRun = false;
        FragmentAcquiredThisRun = false;
        fragmentSpawned = false;
    }

    public static void OnMimicDefeated(Tilemap floor, Vector3Int cell)
    {
        if (ExpeditionSession.CurrentFloor != M10DungeonConfig.FirstBossFloor || AltarUnlocked) return;
        M11EclipseInteractable.Spawn(floor, cell, fragment: false);
        CombatFeedback.AddLine("제단지기가 나타났다 — 가까이 가서 E");
    }

    public static void AcceptQuest()
    {
        QuestAcceptedThisRun = true;
        CombatFeedback.AddLine("퀘스트 수락: 멈춰버린 밤");
    }

    public static void AcquireFragment()
    {
        FragmentAcquiredThisRun = true;
        CombatFeedback.AddLine("월식의 파편 획득 — 생환해야 보존된다");
    }

    public static void TrySpawnFragment(Tilemap floor, Tilemap walls, Vector3Int playerCell)
        => TrySpawnFragment(floor, walls, playerCell, false);

    private static void TrySpawnFragment(Tilemap floor, Tilemap walls, Vector3Int playerCell, bool ignoreProgressConditions)
    {
        int current = ExpeditionSession.CurrentFloor;
        if (FragmentAcquiredThisRun || floor == null) return;
        if (!ignoreProgressConditions
            && (!QuestAcceptedThisRun || !DungeonClock.IsNightNow || current < 6 || current > 9)) return;
        // 층 이동 시 이전 씬의 파편 오브젝트는 사라진다. 정적 생성 플래그만 보고 막으면
        // 다음 층에서 영원히 재생성되지 않으므로 실제 활성 파편이 있을 때만 중복을 막는다.
        if (fragmentSpawned && M11EclipseInteractable.HasActiveFragment) return;
        var distances = TilePathfinder.FindReachableDistances(playerCell, walls, floor);
        Vector3Int best = playerCell;
        int farthest = -1;
        foreach (var pair in distances)
        {
            if (pair.Value <= farthest || pair.Key == playerCell || IsBlockedFragmentCell(floor, pair.Key)) continue;
            best = pair.Key;
            farthest = pair.Value;
        }
        if (farthest < 0)
        {
            Debug.LogWarning($"[M11 Eclipse] F{current} 월식의 파편 배치 가능 칸 없음");
            return;
        }
        fragmentSpawned = true;
        M11EclipseInteractable.Spawn(floor, best, fragment: true);
        int roomId = DungeonRoomRegistry.GetRoomId(floor, best);
        Debug.Log($"[M11 Eclipse] 월식의 파편 생성 — F{current} {best}, Room {roomId}, 거리 {farthest}");
    }

    private static bool IsBlockedFragmentCell(Tilemap floor, Vector3Int cell)
    {
        if (DungeonDoor.IsDoorCell(floor, cell)
            || DungeonChest.IsCellBlocked(cell)
            || GroundLootPile.IsCellBlocked(floor, cell)
            || DungeonStairs.TryGetDebugLabel(cell, out _)) return true;

        EscapeScrollZone zone = EscapeScrollZone.Active;
        if (zone != null && zone.Floor == floor
            && Mathf.Abs(cell.x - zone.CenterCell.x) <= 1
            && Mathf.Abs(cell.y - zone.CenterCell.y) <= 1) return true;
        return TickManager.Instance != null && TickManager.Instance.IsCellOccupied(cell);
    }

    public static void ResolveRun(ExpeditionResult result)
    {
        if (result == ExpeditionResult.Escaped && FragmentAcquiredThisRun)
        {
            AltarUnlocked = true;
            CombatFeedback.AddLine("월식의 제단이 영지에 생성되었다");
        }
        ResetRun();
    }

    public static bool ToggleAltar()
    {
        if (!AltarUnlocked) return false;
        AltarEnabled = !AltarEnabled;
        return true;
    }

    public static void SuppressDepartureWarningPermanently()
    {
        DepartureWarningSuppressed = true;
        PlayerPrefs.SetInt(DepartureWarningSuppressedKey, 1);
        PlayerPrefs.Save();
    }

    public static void RestorePersistent(bool unlocked, bool enabled)
    {
        AltarUnlocked = unlocked;
        AltarEnabled = unlocked && enabled;
        DepartureWarningSuppressed = PlayerPrefs.GetInt(DepartureWarningSuppressedKey, 0) != 0;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static void DebugUnlockAltar(bool enabled)
    {
        AltarUnlocked = true;
        AltarEnabled = enabled;
        M3MeasurementAutomation.MarkDebugRun();
    }

    public static void DebugResetAll()
    {
        AltarUnlocked = false;
        AltarEnabled = false;
        DepartureWarningSuppressed = false;
        PlayerPrefs.DeleteKey(DepartureWarningSuppressedKey);
        PlayerPrefs.Save();
        ResetRun();

        // 같은 Play 세션에서 곧바로 처음부터 재검증할 수 있도록 이미 생성된
        // 제단지기와 월식의 파편도 함께 제거한다.
        foreach (M11EclipseInteractable interactable in
                 Object.FindObjectsByType<M11EclipseInteractable>(FindObjectsSortMode.None))
        {
            if (interactable != null) Object.Destroy(interactable.gameObject);
        }

        M3MeasurementAutomation.MarkDebugRun();
        Debug.Log("[QA] 월식 이벤트 전체 초기화 — 제단·원정 진행·경고 숨김 설정 제거");
    }

    public static bool DebugSpawnFragment(Tilemap floor, Tilemap walls, Vector3Int playerCell)
    {
        if (floor == null || walls == null) return false;
        if (M11EclipseInteractable.ActiveFragment != null)
            Object.Destroy(M11EclipseInteractable.ActiveFragment.gameObject);
        QuestAcceptedThisRun = true;
        FragmentAcquiredThisRun = false;
        fragmentSpawned = false;
        TrySpawnFragment(floor, walls, playerCell, true);
        M3MeasurementAutomation.MarkDebugRun();
        return M11EclipseInteractable.HasActiveFragment;
    }
#endif
}
