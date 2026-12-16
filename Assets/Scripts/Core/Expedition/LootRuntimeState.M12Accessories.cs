using System.Collections.Generic;

public static partial class LootRuntimeState
{
    private static readonly Dictionary<EquipmentSlotType, LootItemInstance> equippedAccessories = new Dictionary<EquipmentSlotType, LootItemInstance>();
    public static IReadOnlyDictionary<EquipmentSlotType, LootItemInstance> EquippedAccessories => equippedAccessories;

    private static EquipmentSlotType AccessorySlotFor(LootItemInstance item)
    {
        if (item?.Definition?.Id == "accessory_warm_necklace") return EquipmentSlotType.Necklace;
        if (!equippedAccessories.ContainsKey(EquipmentSlotType.Ring1)) return EquipmentSlotType.Ring1;
        if (!equippedAccessories.ContainsKey(EquipmentSlotType.Ring2)) return EquipmentSlotType.Ring2;
        return EquipmentSlotType.Ring1;
    }

    public static bool IsAccessoryEquipped(string itemId)
    {
        foreach (LootItemInstance item in equippedAccessories.Values) if (item?.Definition?.Id == itemId) return true;
        return false;
    }

    public static LootItemInstance GetEquippedAccessory(EquipmentSlotType slot) => equippedAccessories.TryGetValue(slot, out LootItemInstance item) ? item : null;

    private static bool TryEquipAccessoryFromGrid(LootItemInstance item, LootGridModel source, bool sourceRoot, List<LootItemInstance> rootList)
    {
        if (item?.Definition?.Type != LootItemType.Accessory || source == null) return Fail("장신구를 찾을 수 없습니다.");
        LootGridPlacement placement = source.Find(item.InstanceId);
        if (placement == null) return Fail("장신구 배치 정보를 찾을 수 없습니다.");
        EquipmentSlotType slot = AccessorySlotFor(item);
        equippedAccessories.TryGetValue(slot, out LootItemInstance previous);
        LootGridModel candidate = CloneGridExcept(source, item.InstanceId);
        if (previous != null && !candidate.TryAutoPlace(previous, out _)) return Fail("기존 장신구를 돌려놓을 공간이 부족합니다.");
        source.Remove(item.InstanceId, out _);
        if (sourceRoot) rootList?.Remove(item);
        if (previous != null)
        {
            source.TryAutoPlace(previous, out _);
            if (sourceRoot) rootList?.Add(previous);
        }
        equippedAccessories[slot] = item;
        LastFailureReason = null; Changed?.Invoke(); return true;
    }

    public static bool TryEquipAccessoryFromStash(string instanceId)
    {
        EnsureStashGrid();
        LootItemInstance item = FindStoredItemRecursive(instanceId);
        LootItemInstance parent = FindParentBag(instanceId);
        return TryEquipAccessoryFromGrid(item, parent?.BagGrid ?? stashGrid, parent == null, stash);
    }

    public static bool TryEquipAccessoryFromRunBag(string instanceId)
    {
        LootItemInstance item = FindCarriedByInstanceId(instanceId);
        LootItemInstance parent = FindRunParentBag(instanceId);
        return TryEquipAccessoryFromGrid(item, parent?.BagGrid ?? runBagGrid, parent == null, runBag);
    }

    public static bool TryEquipAccessoryFromLoot(LootItemInstance item, LootGridModel source) => TryEquipAccessoryFromGrid(item, source, false, null);

    public static bool TryUnequipAccessory(EquipmentSlotType slot, bool toStash)
    {
        if (!equippedAccessories.TryGetValue(slot, out LootItemInstance item)) return Fail("해제할 장신구가 없습니다.");
        if (toStash) StoreIncomingItem(item);
        else
        {
            if (!runBagGrid.TryAutoPlace(item, out _)) return Fail("공간 부족");
            runBag.Add(item);
        }
        equippedAccessories.Remove(slot); LastFailureReason = null; Changed?.Invoke(); return true;
    }

    public static void RestoreAccessories(IEnumerable<LootItemInstance> items)
    {
        equippedAccessories.Clear();
        if (items != null) foreach (LootItemInstance item in items)
        {
            if (item?.Definition?.Type != LootItemType.Accessory) continue;
            EquipmentSlotType slot = AccessorySlotFor(item);
            if (equippedAccessories.ContainsKey(slot) && slot == EquipmentSlotType.Ring1) slot = EquipmentSlotType.Ring2;
            equippedAccessories[slot] = item;
        }
    }
}
