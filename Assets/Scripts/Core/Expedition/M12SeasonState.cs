using System;
using UnityEngine;

// 영구 계절 카운터와 원정 중 고정된 계절만 소유한다. 화면·맵·전투는 이 상태를 조회한다.
public static class M12SeasonState
{
    public static M12Season CurrentSeason { get; private set; } = M12Season.Spring;
    public static M12Season RunSeason { get; private set; } = M12Season.Spring;
    public static float AccumulatedTicks { get; private set; }
    public static bool IsRunSeasonFrozen { get; private set; }
    public static string PendingNotice { get; private set; }
    public static event Action Changed;
    public static int ConsecutiveMoves { get; private set; }
    public static float FrostResetTick { get; private set; }
    private static int movementSerial;

    public static M12Season ActiveSeason => ExpeditionSession.IsActive && IsRunSeasonFrozen ? RunSeason : CurrentSeason;
    public static M12SeasonDefinition Active => M12SeasonConfig.Get(ActiveSeason);
    public static float RemainingTicks => Mathf.Max(0f, M12SeasonConfig.Get(CurrentSeason).DurationTicks - AccumulatedTicks);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntime()
    {
        CurrentSeason = RunSeason = M12Season.Spring; AccumulatedTicks = 0f; IsRunSeasonFrozen = false; PendingNotice = null; Changed = null;
        ConsecutiveMoves = 0; FrostResetTick = 0f; movementSerial = 0;
    }

    public static void BeginRun() { RunSeason = CurrentSeason; IsRunSeasonFrozen = true; ConsecutiveMoves = 0; FrostResetTick = 0f; movementSerial = 0; Changed?.Invoke(); }

    public static void ResolveRun(float elapsedTicks)
    {
        M12Season before = CurrentSeason;
        AccumulatedTicks += Mathf.Max(0f, elapsedTicks);
        while (AccumulatedTicks >= M12SeasonConfig.Get(CurrentSeason).DurationTicks)
        {
            AccumulatedTicks -= M12SeasonConfig.Get(CurrentSeason).DurationTicks;
            CurrentSeason = (M12Season)(((int)CurrentSeason + 1) % 4);
        }
        IsRunSeasonFrozen = false;
        if (before != CurrentSeason) PendingNotice = $"계절이 바뀌었다: {M12SeasonConfig.Get(CurrentSeason).DisplayName}";
        Changed?.Invoke();
    }

    public static string ConsumeNotice() { string value = PendingNotice; PendingNotice = null; return value; }
    public static int FrostStage
    {
        get
        {
            if (ActiveSeason != M12Season.Winter || HasWarmAccessory) return 0;
            float elapsed = Mathf.Max(0f, ExpeditionSession.ElapsedTicks - FrostResetTick);
            return Mathf.Clamp(Mathf.FloorToInt(elapsed / Mathf.Max(1f, Active.FrostInterval)), 0, 3);
        }
    }
    public static bool HasWarmAccessory => LootRuntimeState.IsAccessoryEquipped("accessory_warm_necklace");
    public static bool HasWaterproofAccessory => LootRuntimeState.IsAccessoryEquipped("accessory_waterproof_ring");
    public static float OutgoingDamageMultiplier
    {
        get
        {
            float value = Active.PlayerDamageMultiplier;
            if (ActiveSeason == M12Season.Winter) value *= FrostStage == 1 ? 0.97f : FrostStage == 2 ? 0.94f : FrostStage >= 3 ? 0.9f : 1f;
            return value;
        }
    }
    public static float RecordMove(Vector3Int target, M12SeasonFloorEffects effects, PlayerTurnActor player)
    {
        movementSerial++;
        ConsecutiveMoves++;
        float cost = effects != null && effects.IsMud(target) ? 2f : TickCost.PerTileMove;
        int frost = FrostStage;
        if (frost == 1) cost *= 1.15f; else if (frost == 2) cost *= 1.3f; else if (frost >= 3) cost *= 1.5f;
        cost = Mathf.Ceil(cost * 100f) / 100f;
        if (effects != null && effects.IsClimateReset(target))
        {
            ConsecutiveMoves = 0;
            if (ActiveSeason == M12Season.Winter) FrostResetTick = ExpeditionSession.ElapsedTicks;
        }
        if (ActiveSeason == M12Season.Summer && ConsecutiveMoves > 30 && player != null)
            player.TakeFixedDamage(Mathf.Max(1, Mathf.CeilToInt(player.CurrentMaxHP * 0.01f)));
        if (ActiveSeason == M12Season.Spring && effects != null && effects.IsRaining && !HasWaterproofAccessory)
        {
            var rng = new System.Random(unchecked(M3MeasurementAutomation.CurrentRunSeed * 397 ^ ExpeditionSession.CurrentFloor * 31 ^ movementSerial));
            if (rng.NextDouble() < Active.SlipChance) { cost += 1f; Debug.Log("미끄러졌다 (+1Tick)"); }
        }
        return cost;
    }
    public static void RecordWait() { ConsecutiveMoves = 0; }
    public static void ResetFrost() { FrostResetTick = ExpeditionSession.ElapsedTicks; }
    public static void Restore(int season, float ticks)
    {
        CurrentSeason = Enum.IsDefined(typeof(M12Season), season) ? (M12Season)season : M12Season.Spring;
        AccumulatedTicks = Mathf.Clamp(ticks, 0f, Mathf.Max(0f, M12SeasonConfig.Get(CurrentSeason).DurationTicks - 0.001f));
        RunSeason = CurrentSeason; IsRunSeasonFrozen = false; Changed?.Invoke();
    }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static void DebugSet(M12Season season, float ticks) { CurrentSeason = RunSeason = season; AccumulatedTicks = Mathf.Max(0f, ticks); Changed?.Invoke(); }
    public static void DebugSetFrostStage(int stage)
    {
        int clamped = Mathf.Clamp(stage, 0, 3);
        FrostResetTick = ExpeditionSession.ElapsedTicks - clamped * Mathf.Max(1f, Active.FrostInterval);
    }
#endif
}
