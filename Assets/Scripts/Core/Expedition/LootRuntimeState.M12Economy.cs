using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static partial class LootRuntimeState
{
    private static readonly Dictionary<string, int> m12PotionStock = new Dictionary<string, int>(StringComparer.Ordinal);

    public static int M12PotionStock(string itemId)
    {
        EnsureM12PotionStock();
        return m12PotionStock.TryGetValue(itemId, out int value) ? value : int.MaxValue;
    }

    private static void EnsureM12PotionStock()
    {
        if (m12PotionStock.Count > 0) return;
        RefillM12PotionStock();
    }

    public static void RefillM12PotionStock()
    {
        m12PotionStock["potion_small"] = M12EconomyConfig.PotionStock("potion_small");
        m12PotionStock["potion_medium"] = M12EconomyConfig.PotionStock("potion_medium");
        m12PotionStock["potion_large"] = M12EconomyConfig.PotionStock("potion_large");
        m12PotionStock[M12EconomyConfig.ReusablePotionId] = HasOwnedReusablePotion() ? 0 : 1;
    }

    public static bool HasOwnedReusablePotion()
    {
        if (EnumerateStoredItemsRecursive().Any(IsReusablePotion)) return true;
        if (equippedLoot.Values.Any(IsReusablePotion)) return true;
        if (protectedPocket.Placements.Any(value => IsReusablePotion(value.Item))) return true;
        return false;
    }

    private static bool IsReusablePotion(LootItemInstance item)
        => item?.Definition?.Id == M12EconomyConfig.ReusablePotionId;

    private static LootItemInstance FindOwnedReusablePotion()
    {
        LootItemInstance item = EnumerateStoredItemsRecursive().FirstOrDefault(IsReusablePotion);
        if (item != null) return item;
        return protectedPocket.Placements.Select(value => value.Item).FirstOrDefault(IsReusablePotion);
    }

    public static bool TrySpendReusablePotionCharge(string instanceId)
    {
        LootItemInstance item = !string.IsNullOrEmpty(instanceId)
            ? EnumerateStoredItemsRecursive().FirstOrDefault(value => value?.InstanceId == instanceId)
                ?? protectedPocket.Find(instanceId)?.Item
            : FindOwnedReusablePotion();
        if (!IsReusablePotion(item)) return Fail("다회용 포션을 찾을 수 없습니다.");
        if (item.RemainingCharges <= 0) return Fail("다회용 포션이 비었습니다. 영지에서 충전하세요.");
        item.RemainingCharges--;
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool TryRechargeReusablePotion()
    {
        if (ExpeditionSession.IsActive) return Fail("다회용 포션은 영지에서만 충전할 수 있습니다.");
        LootItemInstance item = FindOwnedReusablePotion();
        if (item == null) return Fail("충전할 다회용 포션이 없습니다.");
        int max = M12EconomyConfig.ReusablePotionMaxCharges;
        if (item.RemainingCharges >= max) return Fail("이미 완전히 충전되어 있습니다.");
        if (!TrySpendGold(M12EconomyConfig.ReusablePotionRechargePrice)) return false;
        item.RemainingCharges = max;
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    private static bool TryConsumeM12PotionStock(string itemId)
    {
        if (M10ProgressionDatabase.Potion(itemId) == null) return true;
        EnsureM12PotionStock();
        if (!m12PotionStock.TryGetValue(itemId, out int stock)) return true;
        if (stock <= 0) return Fail("포션 재고가 없습니다. 원정 복귀 후 보충됩니다.");
        m12PotionStock[itemId] = stock - 1;
        return true;
    }
}
