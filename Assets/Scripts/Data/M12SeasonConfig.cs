using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

public enum M12Season { Spring, Summer, Autumn, Winter }

public sealed class M12SeasonDefinition
{
    public M12Season Season;
    public string DisplayName;
    public string Icon;
    public float DurationTicks;
    public float EnemyAttackMultiplier;
    public float EnemyHPMultiplier;
    public float PlayerDamageMultiplier;
    public float DropMultiplier;
    public Color Tint;
    public float EventChance;
    public float SlipChance;
    public int MudMax;
    public int ClimateTileMin;
    public int ClimateTileMax;
    public float FrostInterval;
}

public static class M12SeasonConfig
{
    private const string ResourcePath = "Data/m12_seasons";
    private static readonly Dictionary<M12Season, M12SeasonDefinition> definitions = new Dictionary<M12Season, M12SeasonDefinition>();
    public static IReadOnlyDictionary<M12Season, M12SeasonDefinition> All { get { EnsureLoaded(); return definitions; } }
    public static M12SeasonDefinition Get(M12Season season) { EnsureLoaded(); return definitions[season]; }

    private static void EnsureLoaded()
    {
        if (definitions.Count > 0) return;
        TextAsset csv = Resources.Load<TextAsset>(ResourcePath);
        if (csv == null) { Debug.LogError($"[M12 Season] Resources/{ResourcePath}.csv 없음"); AddFallbacks(); return; }
        string[] lines = csv.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 1; i < lines.Length; i++)
        {
            string[] f = lines[i].Split(',');
            if (f.Length < 19 || !Enum.TryParse(f[0], true, out M12Season season)) continue;
            definitions[season] = new M12SeasonDefinition
            {
                Season = season, DisplayName = f[1].Trim(), Icon = f[2].Trim(), DurationTicks = F(f[3]),
                EnemyAttackMultiplier = F(f[4]), EnemyHPMultiplier = F(f[5]), PlayerDamageMultiplier = F(f[6]),
                DropMultiplier = F(f[7]), Tint = new Color(F(f[8]), F(f[9]), F(f[10]), 1f),
                EventChance = F(f[11]), SlipChance = F(f[12]), MudMax = I(f[13]),
                ClimateTileMin = I(f[14]), ClimateTileMax = I(f[15]), FrostInterval = F(f[16])
            };
        }
        if (definitions.Count != 4) { definitions.Clear(); AddFallbacks(); Debug.LogError("[M12 Season] 계절 4행 검증 실패 — 폴백 사용"); }
    }

    private static void AddFallbacks()
    {
        foreach (M12Season season in Enum.GetValues(typeof(M12Season))) definitions[season] = new M12SeasonDefinition
        { Season = season, DisplayName = season.ToString(), Icon = string.Empty, DurationTicks = 30000f,
          EnemyAttackMultiplier = season == M12Season.Summer ? 1.1f : 1f, EnemyHPMultiplier = season == M12Season.Winter ? 1.1f : 1f,
          PlayerDamageMultiplier = season == M12Season.Summer ? 0.9f : 1f, DropMultiplier = season == M12Season.Autumn ? 1.1f : 1f,
          Tint = Color.white, EventChance = season == M12Season.Spring ? 0.3f : 0f, SlipChance = 0.05f,
          MudMax = 6, ClimateTileMin = 2, ClimateTileMax = 3, FrostInterval = 150f };
    }
    private static float F(string v) => float.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float x) ? x : 0f;
    private static int I(string v) => int.TryParse(v.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int x) ? x : 0;
}
