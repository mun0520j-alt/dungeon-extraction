using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

public static class M12RoomSurveyConfig
{
    private static Dictionary<string, float> values;
    public static float SurveyTicks => V("survey_ticks", 20f);
    public static float SecretChance => V("secret_room_chance", 0.25f);
    public static int ChestMin => Mathf.RoundToInt(V("secret_chest_min", 1f));
    public static int ChestMax => Mathf.RoundToInt(V("secret_chest_max", 2f));
    public static int LootFloorBonus => Mathf.RoundToInt(V("secret_loot_floor_bonus", 2f));
    private static float V(string key, float fallback) { Ensure(); return values.TryGetValue(key, out float value) ? value : fallback; }
    private static void Ensure()
    {
        if (values != null) return;
        values = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        TextAsset csv = Resources.Load<TextAsset>("Data/m12_room_survey");
        if (csv == null) return;
        string[] lines = csv.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 1; i < lines.Length; i++)
        {
            string[] f = lines[i].Split(',');
            if (f.Length >= 2 && float.TryParse(f[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float value)) values[f[0].Trim()] = value;
        }
    }
}
