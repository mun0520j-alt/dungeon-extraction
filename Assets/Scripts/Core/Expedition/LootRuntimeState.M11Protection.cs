using System;
using System.Collections.Generic;
using UnityEngine;

// M11 보호 주머니는 장착 가방과 별도인 영구 보관 영역이다.
public static partial class LootRuntimeState
{
    private static LootGridModel protectedPocket = new LootGridModel(2, 2);
    private static int protectedPocketTier = 1;
    private static bool startingPotionsGrantedThisRun;

    public static LootGridModel ProtectedPocket => protectedPocket;
    public static int ProtectedPocketTier => protectedPocketTier;

    private static void ResetM11Protection()
    {
        protectedPocketTier = 1;
        protectedPocket = new LootGridModel(M11PouchConfig.Width(1), M11PouchConfig.Height(1));
        startingPotionsGrantedThisRun = false;
    }

    public static bool IsProtectedPocketAllowed(LootItemInstance item)
    {
        LootItemData data = item?.Definition;
        if (data == null || data.Rarity >= LootRarity.Unique || data.Id == "escape_scroll") return false;
        if (data.Id == "pouch_potion" || data.Id == "case_junk") return true;
        return data.Type == LootItemType.Consumable || data.Type == LootItemType.Junk;
    }

    public static bool TryMoveRunItemToProtectedPocket(string instanceId)
    {
        LootItemInstance item = FindCarriedByInstanceId(instanceId);
        if (item == null) return Fail("출격 가방 또는 하위 가방의 아이템만 보호 주머니로 옮길 수 있습니다.");
        if (!IsProtectedPocketAllowed(item)) return Fail("보호 주머니에 넣을 수 없는 아이템입니다.");
        if (!protectedPocket.TryAutoPlace(item, out _)) return Fail("보호 주머니 공간이 부족합니다.");
        DetachFromRunTree(item, FindRunParentBag(item.InstanceId));
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool TryMoveRunItemToProtectedPocketAt(LootItemInstance item, int x, int y, bool rotated)
    {
        if (item == null || GetRunBagDepth(item.InstanceId) <= 0) return Fail("출격 가방 또는 하위 가방의 아이템만 보호 주머니로 옮길 수 있습니다.");
        if (!IsProtectedPocketAllowed(item)) return Fail("보호 주머니에 넣을 수 없는 아이템입니다.");
        if (!protectedPocket.CanPlace(item, x, y, rotated)) return Fail("보호 주머니의 해당 위치에 놓을 수 없습니다.");
        DetachFromRunTree(item, FindRunParentBag(item.InstanceId));
        protectedPocket.TryPlace(item, x, y, rotated);
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool TryMoveProtectedPocketItemToRunBag(LootItemInstance item)
    {
        if (item == null || protectedPocket.Find(item.InstanceId) == null) return Fail("보호 주머니 아이템을 찾을 수 없습니다.");
        // 결정 22: 보호 주머니는 무게 개수에서 빠지므로, 주머니 → 출격 가방 트리로 옮길 때만 14개 상한을 검사한다.
        if (ExpeditionSession.IsActive && RunNestedCountAfterTakingToRunBag(item) + 1 > M11PouchConfig.CarryLimit)
            return Fail(RunNestedLimitReason);
        if (!runBagGrid.TryAutoPlace(item, out _)) return Fail("출격 가방 공간이 부족합니다.");
        protectedPocket.Remove(item.InstanceId, out _);
        runBag.Add(item);
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool TryMoveProtectedPocketItemToRunBagAt(LootItemInstance item, int x, int y, bool rotated)
    {
        if (item == null || protectedPocket.Find(item.InstanceId) == null) return Fail("보호 주머니 아이템을 찾을 수 없습니다.");
        // 결정 22: 보호 주머니는 무게 개수에서 빠지므로, 주머니 → 출격 가방 트리로 옮길 때만 14개 상한을 검사한다.
        if (ExpeditionSession.IsActive && RunNestedCountAfterTakingToRunBag(item) + 1 > M11PouchConfig.CarryLimit)
            return Fail(RunNestedLimitReason);
        if (!runBagGrid.CanPlace(item, x, y, rotated)) return Fail("출격 가방의 해당 위치에 놓을 수 없습니다.");
        protectedPocket.Remove(item.InstanceId, out _);
        runBagGrid.TryPlace(item, x, y, rotated);
        runBag.Add(item);
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool TryMoveProtectedPocketItemIntoRunBagAt(LootItemInstance item, LootItemInstance bag, int x, int y, bool rotated)
    {
        if (item == null || protectedPocket.Find(item.InstanceId) == null) return Fail("보호 주머니 아이템을 찾을 수 없습니다.");
        // 결정 22: 보호 주머니는 무게 개수에서 빠지므로, 주머니 → 출격 가방 트리로 옮길 때만 14개 상한을 검사한다.
        if (ExpeditionSession.IsActive && RunNestedCountAfterTakingToRunBag(item) + 1 > M11PouchConfig.CarryLimit)
            return Fail(RunNestedLimitReason);
        if (!CanAddToRunNestedBag(bag, item, out string reason)) return Fail(reason);
        if (!bag.BagGrid.CanPlace(item, x, y, rotated)) return Fail("가방의 해당 위치에 놓을 수 없습니다.");
        protectedPocket.Remove(item.InstanceId, out _);
        bag.BagGrid.TryPlace(item, x, y, rotated);
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool TryMoveStoredItemToProtectedPocketAt(LootItemInstance item, int x, int y, bool rotated)
    {
        if (item == null || FindStoredItemRecursive(item.InstanceId) == null) return Fail("Stash 아이템을 찾을 수 없습니다.");
        if (!IsProtectedPocketAllowed(item)) return Fail("보호 주머니에 넣을 수 없는 아이템입니다.");
        if (!protectedPocket.CanPlace(item, x, y, rotated)) return Fail("보호 주머니의 해당 위치에 놓을 수 없습니다.");
        LootItemInstance parent = FindParentBag(item.InstanceId);
        if (parent != null) parent.BagGrid.Remove(item.InstanceId, out _);
        else
        {
            stashGrid.Remove(item.InstanceId, out _);
            stash.Remove(item);
        }
        protectedPocket.TryPlace(item, x, y, rotated);
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool TryMoveProtectedPocketItemToStashAt(LootItemInstance item, int x, int y, bool rotated)
    {
        EnsureStashGrid();
        if (item == null || protectedPocket.Find(item.InstanceId) == null) return Fail("보호 주머니 아이템을 찾을 수 없습니다.");
        if (!stashGrid.CanPlace(item, x, y, rotated)) return Fail("Stash의 해당 위치에 놓을 수 없습니다.");
        protectedPocket.Remove(item.InstanceId, out _);
        stashGrid.TryPlace(item, x, y, rotated);
        stash.Add(item);
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool TryMoveProtectedPocketItemToStoredBagAt(LootItemInstance item, LootItemInstance bag, int x, int y, bool rotated)
    {
        if (item == null || protectedPocket.Find(item.InstanceId) == null) return Fail("보호 주머니 아이템을 찾을 수 없습니다.");
        if (!CanInsertIntoBag(item, bag, out string reason)) return Fail(reason);
        if (!bag.BagGrid.CanPlace(item, x, y, rotated)) return Fail("가방의 해당 위치에 놓을 수 없습니다.");
        protectedPocket.Remove(item.InstanceId, out _);
        bag.BagGrid.TryPlace(item, x, y, rotated);
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    // BUG-067: 줍기·루팅 자동 획득에서 출격 가방이 가득 찼거나 14개 상한에 걸리면,
    // 허용 품목은 보호 주머니 빈칸에 자동으로 넣는다. 주머니는 개수 상한에서 빠진다(결정 22).
    public static bool TryAddToRunBagOrProtectedPocket(LootItemInstance item, out bool placedInPocket)
    {
        placedInPocket = false;
        if (item?.Definition?.Id == M12EconomyConfig.ReusablePotionId && HasOwnedReusablePotion())
            return Fail("다회용 포션은 한 번에 1개만 소지할 수 있습니다.");
        if (TryAddToRunBag(item)) return true;
        string bagFailure = LastFailureReason;
        if (!ExpeditionSession.IsActive || !IsProtectedPocketAllowed(item)) return false;
        if (!protectedPocket.TryAutoPlace(item, out _)) { LastFailureReason = bagFailure; return false; }
        droppedInsuredThisRun.Remove(item.InstanceId);
        placedInPocket = true;
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool RemoveFromProtectedPocket(string instanceId)
    {
        if (!protectedPocket.Remove(instanceId, out _)) return false;
        Changed?.Invoke();
        return true;
    }

    public static bool IsInProtectedPocket(LootItemInstance item)
        => item != null && protectedPocket.Find(item.InstanceId) != null;

    // BUG-068: 보호 주머니 안의 소비 아이템도 바로 사용할 수 있다.
    public static bool TryConsumeCarriedOrPocketItem(string instanceId, string expectedItemId)
    {
        if (string.IsNullOrEmpty(instanceId)) return TryConsumeRunBagItemByItemId(expectedItemId);
        LootGridPlacement placement = protectedPocket.Find(instanceId);
        if (placement?.Item == null) return TryConsumeRunBagItem(instanceId, expectedItemId);
        if (!string.Equals(placement.Item.Definition?.Id, expectedItemId, StringComparison.Ordinal))
            return Fail("사용할 아이템을 찾을 수 없습니다.");
        protectedPocket.Remove(instanceId, out _);
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    private static LootItemInstance FindCarriedByInstanceId(string instanceId)
    {
        foreach (LootItemInstance root in runBag)
            foreach (LootItemInstance item in EnumerateRecursive(root, new HashSet<string>(StringComparer.Ordinal)))
                if (item?.InstanceId == instanceId) return item;
        return null;
    }

    public static bool MoveProtectedPocketItem(string instanceId, int x, int y, bool rotated)
        => protectedPocket.Move(instanceId, x, y, rotated);

    public static IEnumerable<LootGridRestoreItem> PersistentProtectedPocketItems()
    {
        foreach (LootGridPlacement placement in protectedPocket.Placements)
            yield return new LootGridRestoreItem(placement.Item, placement.X, placement.Y, placement.Rotated, true);
    }

    public static void RestoreM11Protection(IEnumerable<LootGridRestoreItem> items, int tier)
    {
        protectedPocketTier = Math.Max(1, Math.Min(3, tier));
        protectedPocket = new LootGridModel(M11PouchConfig.Width(protectedPocketTier), M11PouchConfig.Height(protectedPocketTier));
        if (items == null) return;
        foreach (LootGridRestoreItem restored in items)
        {
            LootItemInstance item = restored?.Item;
            if (item == null || !IsProtectedPocketAllowed(item)) continue;
            if (!(restored.HasPlacement && protectedPocket.TryPlace(item, restored.X, restored.Y, restored.Rotated))
                && !protectedPocket.TryAutoPlace(item, out _)) StoreIncomingItem(item);
        }
    }

    public static void RefreshProtectedPocketUnlock()
    {
        int tier = QuestRuntimeState.HasCompleted("q_pouch_9") ? 3
            : QuestRuntimeState.HasCompleted("q_pouch_6") ? 2 : 1;
        if (tier <= protectedPocketTier) return;
        var expanded = new LootGridModel(M11PouchConfig.Width(tier), M11PouchConfig.Height(tier));
        foreach (LootGridPlacement placement in protectedPocket.Placements)
            expanded.TryPlace(placement.Item, placement.X, placement.Y, placement.Rotated);
        protectedPocketTier = tier;
        protectedPocket = expanded;
        Changed?.Invoke();
    }

    private static void GrantStartingPotions()
    {
        if (startingPotionsGrantedThisRun) return;
        startingPotionsGrantedThisRun = true;
        LootItemData potion = LootItemDatabase.FindById("potion_small");
        if (potion == null) return;
        for (int i = 0; i < M11PouchConfig.StartingSmallPotions; i++)
        {
            var item = new LootItemInstance(potion) { IsExpeditionBound = true };
            if (!TryAddToRunBag(item)) Debug.LogWarning("[M11] 출격 소형 포션을 넣을 공간이 없습니다.");
        }
    }

    private static void EndM11Run()
    {
        startingPotionsGrantedThisRun = false;
        PurgeExpeditionScrolls(protectedPocket);
    }
}
