using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

public static class M12EconomyConfig
{
    public const string ReusablePotionId = "potion_reusable";
    private static Dictionary<string, float> values;

    public static float FloorXPMultiplier(int floor) => Get($"xp_floor_{Mathf.Clamp(floor, 1, 10)}", 1f);
    public static float PotionDropMultiplier => Mathf.Max(0f, Get("potion_drop_multiplier", 1.2f));
    public static int ReusablePotionMaxCharges => Mathf.Max(1, Mathf.RoundToInt(Get("reusable_potion_max_charges", 5f)));
    public static int ReusablePotionPurchasePrice => Mathf.Max(1, Mathf.RoundToInt(Get("reusable_potion_purchase_price", 750f)));
    public static int ReusablePotionRechargePrice => Mathf.Max(1, Mathf.RoundToInt(ReusablePotionPurchasePrice
        * Get("reusable_potion_recharge_numerator", 3f) / Mathf.Max(1f, Get("reusable_potion_recharge_denominator", 5f))));

    public static int PotionStock(string itemId)
    {
        if (itemId == "potion_small") return Mathf.Max(0, Mathf.RoundToInt(Get("potion_small_stock", 5f)));
        if (itemId == "potion_medium") return Mathf.Max(0, Mathf.RoundToInt(Get("potion_medium_stock", 3f)));
        if (itemId == "potion_large") return Mathf.Max(0, Mathf.RoundToInt(Get("potion_large_stock", 1f)));
        return itemId == ReusablePotionId ? 1 : int.MaxValue;
    }

    private static float Get(string key, float fallback)
    {
        EnsureLoaded();
        return values.TryGetValue(key, out float value) ? value : fallback;
    }

    private static void EnsureLoaded()
    {
        if (values != null) return;
        values = new Dictionary<string, float>(StringComparer.Ordinal);
        TextAsset csv = Resources.Load<TextAsset>("Data/m12_economy");
        if (csv == null) { Debug.LogError("[M12 Economy] m12_economy.csv 누락"); return; }
        string[] lines = csv.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 1; i < lines.Length; i++)
        {
            string[] fields = lines[i].Split(',');
            if (fields.Length < 2 || !float.TryParse(fields[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float value)) continue;
            values[fields[0].Trim()] = value;
        }
    }
}
