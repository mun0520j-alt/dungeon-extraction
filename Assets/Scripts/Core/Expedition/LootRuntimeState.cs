using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static partial class LootRuntimeState
{
    public const int BaseBagGridWidth = 3;
    public const int BaseBagGridHeight = 2;
    public const int BaseBagCapacity = BaseBagGridWidth * BaseBagGridHeight;

    private static readonly List<LootItemInstance> runBag = new List<LootItemInstance>();
    private static readonly List<LootItemInstance> stash = new List<LootItemInstance>();
    private static readonly Dictionary<LootItemType, LootItemInstance> equippedLoot = new Dictionary<LootItemType, LootItemInstance>();
    private static readonly HashSet<LootItemType> unequippedBasicSlots = new HashSet<LootItemType>();
    private static LootGridModel runBagGrid = new LootGridModel(BaseBagGridWidth, BaseBagGridHeight);
    private static LootGridModel stashGrid;
    private static readonly HashSet<string> insuranceSelection = new HashSet<string>();
    private static readonly HashSet<string> insuredThisRun = new HashSet<string>();
    private static readonly Dictionary<string, string> insuredItemIds = new Dictionary<string, string>();
    private static readonly HashSet<string> droppedInsuredThisRun = new HashSet<string>();
    private static readonly List<InsuranceReturn> insuranceReturns = new List<InsuranceReturn>();

    public static IReadOnlyList<LootItemInstance> RunBag => runBag;
    public static IReadOnlyList<LootItemInstance> Stash => stash;
    public static IReadOnlyDictionary<LootItemType, LootItemInstance> EquippedLoot => equippedLoot;
    public static LootGridModel RunBagGrid => runBagGrid;
    public static LootGridModel StashGrid { get { EnsureStashGrid(); return stashGrid; } }
    public static int EquippedBagCapacityBonus { get; private set; }
    public static bool HasBasicLoadout { get; private set; }
    public static int Gold { get; private set; }
    public static int BagCapacity => runBagGrid.Width * runBagGrid.Height;
    public static string LastFailureReason { get; private set; }
    public static string TradingMerchantId { get; private set; } = M11MerchantDatabase.Armor;
    public static event Action Changed;
    public static IReadOnlyList<InsuranceReturn> InsuranceReturns => insuranceReturns;
    public static IEnumerable<string> InsuredThisRunIds => insuredThisRun;
    public static string GetInsuredItemId(string instanceId) => insuredItemIds.TryGetValue(instanceId, out string itemId) ? itemId : null;
    public static float EffectiveInsuranceReturnRate => Mathf.Clamp01(M7EconomyConfig.InsuranceReturnRate
        + (QuestRuntimeState.GetReputationLevel(M11MerchantDatabase.Armor) - 1) * M8EconomyConfig.InsuranceBonusPerLevel);
    public static int GetSellPrice(LootItemData item) => item == null ? 0 : Mathf.Max(0,
        Mathf.RoundToInt(item.SellPrice * M11MerchantDatabase.SellMultiplier(TradingMerchantId, item)
            * (1f + (QuestRuntimeState.GetReputationLevel(TradingMerchantId) - 1) * M8EconomyConfig.SellBonusPerLevel)));
    public static int GetPurchasePrice(LootItemData item) => item == null ? 0 : Mathf.Max(0,
        Mathf.RoundToInt(item.SellPrice * M7EconomyConfig.PurchasePriceMultiplier
            * (1f - (QuestRuntimeState.GetReputationLevel(TradingMerchantId) - 1) * M8EconomyConfig.BuyDiscountPerLevel)));

    public static void SetTradingMerchant(string merchantId)
    {
        if (M11MerchantDatabase.Find(merchantId) != null) TradingMerchantId = merchantId;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        runBag.Clear();
        runBagGrid = new LootGridModel(BaseBagGridWidth, BaseBagGridHeight);
        stash.Clear();
        stashGrid = null;
        equippedLoot.Clear();
        equippedAccessories.Clear();
        unequippedBasicSlots.Clear();
        EquippedBagCapacityBonus = 0;
        HasBasicLoadout = false;
        Gold = 0;
        TradingMerchantId = M11MerchantDatabase.Armor;
        LastFailureReason = null;
        Changed = null;
        insuranceSelection.Clear();
        insuredThisRun.Clear();
        insuredItemIds.Clear();
        droppedInsuredThisRun.Clear();
        insuranceReturns.Clear();
        ResetM9Storage();
        ResetM9Trade();
        ResetM10ScrollShop();
        ResetM11Protection();
    }

    public static void BeginNewRun()
    {
        GrantStartingPotions();
        if (HasBasicLoadout) return;
        HasBasicLoadout = true;
        Debug.Log("[Loadout] 장비가 없어 기본 검·방패·갑옷을 무료 지급했습니다.");
    }

    public static bool TryAddToRunBag(LootItemInstance item)
    {
        if (item == null) return Fail("공간 부족");
        if (item.Definition?.Id == M12EconomyConfig.ReusablePotionId && HasOwnedReusablePotion())
            return Fail("다회용 포션은 한 번에 1개만 소지할 수 있습니다.");
        if (ExpeditionSession.IsActive && RunNestedCountAfterTakingToRunBag(item) + 1 > M11PouchConfig.CarryLimit)
            return Fail(RunNestedLimitReason);
        if (!runBagGrid.TryAutoPlace(item, out _)) return Fail("공간 부족");
        runBag.Add(item);
        droppedInsuredThisRun.Remove(item.InstanceId);
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    // 드래그로 출격 가방의 지정 칸에 넣는다 (던전 루팅 창 → 출격 가방, 결정 43).
    public static bool TryAddToRunBagAt(LootItemInstance item, int x, int y, bool rotated)
    {
        if (item == null) return Fail("공간 부족");
        if (ExpeditionSession.IsActive && RunNestedCountAfterTakingToRunBag(item) + 1 > M11PouchConfig.CarryLimit)
            return Fail(RunNestedLimitReason);
        if (!runBagGrid.TryPlace(item, x, y, rotated)) return Fail("그 자리에 놓을 수 없습니다.");
        runBag.Add(item);
        droppedInsuredThisRun.Remove(item.InstanceId);
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool MoveBagItemToStash(string instanceId)
    {
        var item = runBag.Find(candidate => candidate.InstanceId == instanceId);
        if (item == null) return false;
        runBagGrid.Remove(instanceId, out _);
        runBag.Remove(item);
        StoreIncomingItem(item);
        Changed?.Invoke();
        return true;
    }

    public static LootItemInstance DropBagItem(string instanceId)
    {
        var item = runBag.Find(candidate => candidate.InstanceId == instanceId);
        if (item == null) return null;
        runBagGrid.Remove(instanceId, out _);
        runBag.Remove(item);
        if (insuredThisRun.Contains(instanceId)) droppedInsuredThisRun.Add(instanceId);
        Changed?.Invoke();
        return item;
    }

    public static bool TryEquipFromBag(string instanceId)
    {
        var item = FindCarriedByInstanceId(instanceId);
        if (item?.Definition == null) return Fail("장착할 아이템을 찾을 수 없습니다.");
        if (item.Definition.Type == LootItemType.Accessory) return TryEquipAccessoryFromRunBag(instanceId);
        if (item.Definition.Type == LootItemType.Junk || item.Definition.Type == LootItemType.Consumable) return Fail("이 아이템은 장착할 수 없습니다.");
        if (item.Definition.Type == LootItemType.Bag) return TryEquipBagFromRunBag(item);
        LootItemInstance sourceParent = FindRunParentBag(instanceId);
        LootGridModel sourceGrid = sourceParent?.BagGrid ?? runBagGrid;
        LootGridPlacement original = sourceGrid.Find(instanceId);
        if (original == null) return Fail("가방 배치 정보를 찾을 수 없습니다.");
        int originalX = original.X;
        int originalY = original.Y;
        bool originalRotated = original.Rotated;
        equippedLoot.TryGetValue(item.Definition.Type, out var previous);
        bool replacingBasic = previous == null && item.Definition.Type != LootItemType.Bag
            && !unequippedBasicSlots.Contains(item.Definition.Type);
        LootItemInstance previousForBag = previous;
        if (replacingBasic)
        {
            string basicId = $"basic_{item.Definition.Type.ToString().ToLowerInvariant()}";
            LootItemData basicDefinition = LootItemDatabase.FindById(basicId);
            if (basicDefinition != null) previousForBag = new LootItemInstance(basicDefinition);
        }
        sourceGrid.Remove(instanceId, out _);
        bool sourceWasRoot = sourceParent == null;
        if (sourceWasRoot) runBag.Remove(item);
        if (previousForBag != null && !sourceGrid.TryAutoPlace(previousForBag, out _))
        {
            if (sourceWasRoot) runBag.Add(item);
            sourceGrid.TryPlace(item, originalX, originalY, originalRotated);
            return Fail("공간 부족");
        }
        if (previousForBag != null && sourceWasRoot) runBag.Add(previousForBag);
        if (replacingBasic && previousForBag != null) unequippedBasicSlots.Add(item.Definition.Type);
        equippedLoot[item.Definition.Type] = item;
        RefreshBagCapacity();
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static LootItemInstance GetEquipped(LootItemType type)
    {
        return equippedLoot.TryGetValue(type, out var item) ? item : null;
    }

    public static bool IsBasicSlotUnequipped(LootItemType type)
    {
        return unequippedBasicSlots.Contains(type);
    }

    public static bool TryStoreUnequippedBasic(LootItemType type, LootItemInstance item)
    {
        if (item == null || !runBagGrid.TryAutoPlace(item, out _)) return Fail("공간 부족");
        unequippedBasicSlots.Add(type);
        runBag.Add(item);
        Changed?.Invoke();
        return true;
    }

    public static bool TryUnequipToBag(LootItemType type)
    {
        if (!equippedLoot.TryGetValue(type, out var item) || item == null) return Fail("해제할 장비가 없습니다.");
        if (type == LootItemType.Bag) return TryUnequipBagToRunBag(item);
        if (!runBagGrid.TryAutoPlace(item, out _)) return Fail("공간 부족");
        equippedLoot.Remove(type);
        runBag.Add(item);
        RefreshBagCapacity();
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    private static bool TryEquipBagFromRunBag(LootItemInstance newBag)
    {
        equippedLoot.TryGetValue(LootItemType.Bag, out LootItemInstance previousBag);
        LootGridPlacement original = runBagGrid.Find(newBag.InstanceId);
        if (original == null) return Fail("가방 배치 정보를 찾을 수 없습니다.");

        // 새 가방은 현재 가방 안에 있으므로 먼저 꺼낸 뒤, 기존 가방 전체를 새 가방 안에 넣는다.
        // 성공하기 전에는 장착 상태를 바꾸지 않아 실패 시 Tick과 상태가 모두 유지된다.
        runBagGrid.Remove(newBag.InstanceId, out _);
        runBag.Remove(newBag);
        LootGridModel candidateGrid = CloneGrid(newBag.BagGrid);
        bool fits = previousBag != null
            ? candidateGrid.TryAutoPlace(previousBag, out _)
            : TryPlaceAll(candidateGrid, runBag);
        if (!fits)
        {
            runBag.Add(newBag);
            runBagGrid.TryPlace(newBag, original.X, original.Y, original.Rotated);
            return Fail("새 가방에 기존 아이템과 가방을 모두 넣을 공간이 없습니다.");
        }

        if (previousBag != null) previousBag.SetBagGrid(runBagGrid);
        newBag.SetBagGrid(candidateGrid);
        equippedLoot[LootItemType.Bag] = newBag;
        LoadEquippedBagContents(newBag);
        RefreshBagCapacity();
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool TryEquipBagFromLootContainer(LootItemInstance newBag, LootGridModel sourceGrid)
    {
        if (newBag?.Definition?.Type != LootItemType.Bag || sourceGrid == null)
            return Fail("장착할 가방을 찾을 수 없습니다.");
        LootGridPlacement sourcePlacement = sourceGrid.Find(newBag.InstanceId);
        if (sourcePlacement == null) return Fail("루팅 보관함의 가방 배치 정보를 찾을 수 없습니다.");

        equippedLoot.TryGetValue(LootItemType.Bag, out LootItemInstance previousBag);
        LootGridModel candidateBagGrid = CloneGrid(newBag.BagGrid);
        if (!TryPlaceAll(candidateBagGrid, runBag))
            return Fail("새 가방에 현재 아이템을 모두 넣을 공간이 없습니다.");
        var candidateRoots = new List<LootItemInstance>();
        foreach (LootGridPlacement placed in candidateBagGrid.Placements) candidateRoots.Add(placed.Item);
        if (candidateRoots.Count + CountNestedItems(candidateRoots) > M11PouchConfig.CarryLimit)
            return Fail("새 가방의 하위 가방 내용물이 많아 장착할 수 없습니다. " + RunNestedLimitReason);

        LootGridModel candidateSource = CloneGridExcept(sourceGrid, newBag.InstanceId);
        LootGridPlacement previousPlacement = null;
        if (previousBag != null && !candidateSource.TryAutoPlace(previousBag, out previousPlacement))
            return Fail("루팅 보관함에 기존 가방을 놓을 공간이 없습니다.");

        // 모든 사전 검사가 끝난 뒤 두 격자를 함께 바꾼다.
        if (!sourceGrid.Remove(newBag.InstanceId, out _))
            return Fail("루팅 보관함에서 새 가방을 꺼내지 못했습니다.");
        if (previousBag != null && !sourceGrid.TryPlace(previousBag,
                previousPlacement.X, previousPlacement.Y, previousPlacement.Rotated))
        {
            sourceGrid.TryPlace(newBag, sourcePlacement.X, sourcePlacement.Y, sourcePlacement.Rotated);
            return Fail("루팅 보관함에 기존 가방을 놓지 못했습니다.");
        }

        if (previousBag != null)
        {
            previousBag.SetBagGrid(new LootGridModel(previousBag.Definition.BagGridWidth,
                previousBag.Definition.BagGridHeight));
            if (insuredThisRun.Contains(previousBag.InstanceId)) droppedInsuredThisRun.Add(previousBag.InstanceId);
        }
        newBag.SetBagGrid(candidateBagGrid);
        droppedInsuredThisRun.Remove(newBag.InstanceId); // 버렸던 보험 가방을 다시 장착하면 버림 판정에서 뺀다
        equippedLoot[LootItemType.Bag] = newBag;
        LoadEquippedBagContents(newBag);
        RefreshBagCapacity();
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    // 루팅 더블클릭 규칙(결정 39): 해당 부위에 장착한 아이템이 없으면(기본 장비만 있으면 빈 것으로 본다) 장착, 아니면 가방으로.
    public static bool IsEquipSlotFree(LootItemType type)
    {
        return !equippedLoot.TryGetValue(type, out LootItemInstance equipped) || equipped == null;
    }

    public static bool TryEquipFromLootContainer(LootItemInstance item, LootGridModel sourceGrid)
    {
        if (item?.Definition == null || sourceGrid == null)
            return Fail("장착할 아이템을 찾을 수 없습니다.");
        LootItemType type = item.Definition.Type;
        if (type == LootItemType.Accessory) return TryEquipAccessoryFromLoot(item, sourceGrid);
        if (type == LootItemType.Bag) return TryEquipBagFromLootContainer(item, sourceGrid);
        if (type == LootItemType.Junk || type == LootItemType.Consumable)
            return Fail("이 아이템은 장착할 수 없습니다.");

        LootGridPlacement sourcePlacement = sourceGrid.Find(item.InstanceId);
        if (sourcePlacement == null) return Fail("루팅 보관함의 아이템 배치 정보를 찾을 수 없습니다.");
        equippedLoot.TryGetValue(type, out LootItemInstance previous);
        bool replacingBasic = previous == null && !unequippedBasicSlots.Contains(type);
        LootItemInstance previousForContainer = previous;
        if (replacingBasic)
        {
            LootItemData basic = LootItemDatabase.FindById($"basic_{type.ToString().ToLowerInvariant()}");
            if (basic != null) previousForContainer = new LootItemInstance(basic);
        }

        LootGridModel candidateSource = CloneGridExcept(sourceGrid, item.InstanceId);
        LootGridPlacement previousPlacement = null;
        if (previousForContainer != null && !candidateSource.TryAutoPlace(previousForContainer, out previousPlacement))
            return Fail("루팅 보관함에 기존 장비를 놓을 공간이 없습니다.");

        if (!sourceGrid.Remove(item.InstanceId, out _))
            return Fail("루팅 보관함에서 장비를 꺼내지 못했습니다.");
        if (previousForContainer != null && !sourceGrid.TryPlace(previousForContainer,
                previousPlacement.X, previousPlacement.Y, previousPlacement.Rotated))
        {
            sourceGrid.TryPlace(item, sourcePlacement.X, sourcePlacement.Y, sourcePlacement.Rotated);
            return Fail("루팅 보관함에 기존 장비를 놓지 못했습니다.");
        }

        if (previous != null && insuredThisRun.Contains(previous.InstanceId))
            droppedInsuredThisRun.Add(previous.InstanceId);
        if (replacingBasic && previousForContainer != null) unequippedBasicSlots.Add(type);
        equippedLoot[type] = item;
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    private static bool TryUnequipBagToRunBag(LootItemInstance equippedBag)
    {
        var candidateGrid = new LootGridModel(BaseBagGridWidth, BaseBagGridHeight);
        if (!candidateGrid.TryAutoPlace(equippedBag, out _))
            return Fail("기본 가방에 장착 가방을 넣을 공간이 없습니다.");

        equippedBag.SetBagGrid(runBagGrid);
        runBag.Clear();
        runBag.Add(equippedBag);
        runBagGrid = candidateGrid;
        equippedLoot.Remove(LootItemType.Bag);
        RefreshBagCapacity();
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    // 던전 가방 해제 (결정 40): 기본 3×2에 장착 가방이 안 들어가면 내용물을 담은 채 발밑 바닥 더미로 내려놓는다.
    // dropToGround가 실패하면(더미 공간 없음) 아무것도 바꾸지 않는다. 다시 장착은 바닥 더미에서 더블클릭(빈 부위 → 장착).
    public static bool CanUnequipBagIntoBaseBag()
    {
        if (!equippedLoot.TryGetValue(LootItemType.Bag, out LootItemInstance bag) || bag == null) return false;
        return new LootGridModel(BaseBagGridWidth, BaseBagGridHeight).TryAutoPlace(bag, out _);
    }

    public static bool TryUnequipBagOntoGround(Func<LootItemInstance, bool> dropToGround)
    {
        if (!equippedLoot.TryGetValue(LootItemType.Bag, out LootItemInstance bag) || bag == null)
            return Fail("해제할 가방이 없습니다.");
        if (dropToGround == null) return Fail("가방을 내려놓을 곳이 없습니다.");
        LootGridModel previousGrid = bag.BagGrid;
        bag.SetBagGrid(runBagGrid);
        if (!dropToGround(bag))
        {
            bag.SetBagGrid(previousGrid);
            return Fail("발밑에 가방을 내려놓을 공간이 없습니다.");
        }
        runBag.Clear();
        runBagGrid = new LootGridModel(BaseBagGridWidth, BaseBagGridHeight);
        equippedLoot.Remove(LootItemType.Bag);
        if (insuredThisRun.Contains(bag.InstanceId)) droppedInsuredThisRun.Add(bag.InstanceId);
        RefreshBagCapacity();
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    private static int ItemArea(LootItemInstance item)
    {
        return item?.Definition == null ? 0 : item.Definition.GridWidth * item.Definition.GridHeight;
    }

    private static LootGridModel CloneGrid(LootGridModel source)
    {
        var clone = new LootGridModel(source.Width, source.Height);
        foreach (LootGridPlacement placement in source.Placements)
            clone.TryPlace(placement.Item, placement.X, placement.Y, placement.Rotated);
        return clone;
    }

    private static LootGridModel CloneGridExcept(LootGridModel source, string excludedInstanceId)
    {
        var clone = new LootGridModel(source.Width, source.Height);
        foreach (LootGridPlacement placement in source.Placements)
        {
            if (placement?.Item == null || placement.Item.InstanceId == excludedInstanceId) continue;
            clone.TryPlace(placement.Item, placement.X, placement.Y, placement.Rotated);
        }
        return clone;
    }

    private static bool TryPlaceAll(LootGridModel target, IEnumerable<LootItemInstance> items)
    {
        foreach (LootItemInstance item in items)
            if (item == null || !target.TryAutoPlace(item, out _)) return false;
        return true;
    }

    public static bool TryUnequipToStash(LootItemType type)
    {
        if (!equippedLoot.TryGetValue(type, out var item) || item == null) return Fail("해제할 장비가 없습니다.");
        if (type == LootItemType.Bag) item.SetBagGrid(runBagGrid);
        equippedLoot.Remove(type);
        StoreIncomingItem(item);
        RefreshBagCapacity();
        if (type == LootItemType.Bag)
        {
            runBag.Clear();
            runBagGrid = new LootGridModel(BaseBagGridWidth, BaseBagGridHeight);
        }
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool MoveStashItemToBag(string instanceId)
    {
        var item = stash.Find(candidate => candidate.InstanceId == instanceId);
        if (item == null || !runBagGrid.TryAutoPlace(item, out _)) return Fail("공간 부족");
        stash.Remove(item);
        runBag.Add(item);
        Changed?.Invoke();
        return true;
    }

    public static bool MoveStashItem(string instanceId, int x, int y, bool rotated)
    {
        EnsureStashGrid();
        if (!stashGrid.Move(instanceId, x, y, rotated)) return Fail("해당 위치에 놓을 수 없습니다");
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool SortStashByRarity() => RepackStash(stash
        .OrderByDescending(item => item?.Definition?.Rarity ?? LootRarity.Normal)
        .ThenByDescending(ItemArea).ThenBy(item => item?.Definition?.Name));

    public static bool SortStashByType() => RepackStash(stash
        .OrderBy(item => item?.Definition?.Type ?? LootItemType.Junk)
        .ThenByDescending(ItemArea).ThenBy(item => item?.Definition?.Name));

    public static bool TryEquipFromStash(string instanceId)
    {
        var item = FindStoredItemRecursive(instanceId);
        if (item?.Definition == null) return Fail("장착할 아이템을 찾을 수 없습니다.");
        if (item.Definition.Type == LootItemType.Accessory) return TryEquipAccessoryFromStash(instanceId);
        if (item.Definition.Type == LootItemType.Junk || item.Definition.Type == LootItemType.Consumable) return Fail("이 아이템은 장착할 수 없습니다.");
        if (item.Definition.Type == LootItemType.Bag)
        {
            if (equippedLoot.TryGetValue(LootItemType.Bag, out LootItemInstance currentBag) && currentBag != null)
                currentBag.SetBagGrid(runBagGrid);
            else MoveAllRunBagItemsToStash();
        }
        LootItemInstance sourceParent = FindParentBag(instanceId);
        LootGridModel sourceGrid = sourceParent?.BagGrid ?? stashGrid;
        LootGridPlacement original = sourceGrid?.Find(instanceId);
        if (original == null) return Fail("Stash 배치 정보를 찾을 수 없습니다.");
        if (equippedLoot.TryGetValue(item.Definition.Type, out var previous) && previous != null
            && !sourceGrid.CanPlace(previous, original.X, original.Y, original.Rotated)
            && !HasFreeSpace(sourceGrid, previous)) return Fail("기존 장비를 돌려놓을 공간이 부족합니다.");
        sourceGrid.Remove(item.InstanceId, out _);
        bool sourceWasRoot = sourceParent == null;
        if (sourceWasRoot) stash.Remove(item);
        if (previous != null)
        {
            if (!sourceGrid.TryPlace(previous, original.X, original.Y, original.Rotated)) sourceGrid.TryAutoPlace(previous, out _);
            if (sourceWasRoot) stash.Add(previous);
        }
        equippedLoot[item.Definition.Type] = item;
        unequippedBasicSlots.Remove(item.Definition.Type);
        RefreshBagCapacity();
        if (item.Definition.Type == LootItemType.Bag) LoadEquippedBagContents(item);
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool TryEquipFromBaseCampBag(string instanceId)
    {
        var item = FindCarriedByInstanceId(instanceId);
        if (item?.Definition == null) return Fail("장착할 아이템을 찾을 수 없습니다.");
        if (item.Definition.Type == LootItemType.Accessory) return TryEquipAccessoryFromRunBag(instanceId);
        if (item.Definition.Type == LootItemType.Junk || item.Definition.Type == LootItemType.Consumable) return Fail("이 아이템은 장착할 수 없습니다.");
        if (item.Definition.Type == LootItemType.Bag)
        {
            if (equippedLoot.TryGetValue(LootItemType.Bag, out LootItemInstance currentBag) && currentBag != null)
                currentBag.SetBagGrid(runBagGrid);
            runBagGrid.Remove(instanceId, out _);
            runBag.Remove(item);
        }
        else
        {
            LootItemInstance sourceParent = FindRunParentBag(instanceId);
            LootGridModel sourceGrid = sourceParent?.BagGrid ?? runBagGrid;
            LootGridPlacement original = sourceGrid.Find(instanceId);
            if (original == null) return Fail("가방 배치 정보를 찾을 수 없습니다.");
            if (equippedLoot.TryGetValue(item.Definition.Type, out var previous) && previous != null
                && !HasFreeSpace(sourceGrid, previous)) return Fail("기존 장비를 돌려놓을 공간이 부족합니다.");
            sourceGrid.Remove(instanceId, out _);
            bool sourceWasRoot = sourceParent == null;
            if (sourceWasRoot) runBag.Remove(item);
            if (previous != null)
            {
                sourceGrid.TryAutoPlace(previous, out _);
                if (sourceWasRoot) runBag.Add(previous);
            }
        }
        equippedLoot[item.Definition.Type] = item;
        unequippedBasicSlots.Remove(item.Definition.Type);
        RefreshBagCapacity();
        if (item.Definition.Type == LootItemType.Bag) LoadEquippedBagContents(item);
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool TrySell(string instanceId)
    {
        var item = stash.Find(candidate => candidate.InstanceId == instanceId)
            ?? runBag.Find(candidate => candidate.InstanceId == instanceId);
        if (item?.Definition == null || item.Definition.Id.StartsWith("basic_", StringComparison.Ordinal)) return false;
        if (item.Definition.Type == LootItemType.Bag && item.BagGrid.Placements.Count > 0)
            return Fail("가방을 비워주세요");
        if (!stash.Remove(item))
        {
            runBagGrid.Remove(item.InstanceId, out _);
            runBag.Remove(item);
        }
        Gold += GetSellPrice(item.Definition);
        insuredThisRun.Remove(item.InstanceId);
        insuredItemIds.Remove(item.InstanceId);
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool TryBuy(string itemId)
    {
        LootItemData definition = LootItemDatabase.FindById(itemId);
        if (definition == null) return Fail("구매할 아이템을 찾을 수 없습니다.");
        if (!IsMerchantPurchaseItem(definition)) return Fail("상인이 판매하지 않는 아이템입니다.");

        bool escapeScroll = string.Equals(definition.Id, "escape_scroll", StringComparison.Ordinal);
        if (itemId == M12EconomyConfig.ReusablePotionId && HasOwnedReusablePotion())
            return Fail("다회용 포션은 한 번에 1개만 소지할 수 있습니다.");
        int price = itemId == M12EconomyConfig.ReusablePotionId
            ? M12EconomyConfig.ReusablePotionPurchasePrice : GetPurchasePrice(definition);
        if (Gold < price) return Fail("Gold가 부족합니다.");
        if (escapeScroll && !TryConsumeEscapeScrollPurchaseStock()) return false;
        if (!TryConsumeM12PotionStock(itemId)) return false;

        Gold -= price;
        StoreIncomingItem(new LootItemInstance(definition));
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool TrySpendGold(int amount)
    {
        amount = Mathf.Max(0, amount);
        if (Gold < amount) return Fail("Gold가 부족합니다.");
        Gold -= amount;
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static void AddGold(int amount)
    {
        Gold += Mathf.Max(0, amount);
        Changed?.Invoke();
    }

    public static void AddRewardToStash(LootItemInstance item)
    {
        if (item == null) return;
        StoreIncomingItem(item);
        Changed?.Invoke();
    }

    public static bool TryConsumeQuestItems(IEnumerable<string> instanceIds)
    {
        var ids = new HashSet<string>(instanceIds ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
        var items = EnumerateStoredItemsRecursive().Where(item => item != null && ids.Contains(item.InstanceId)).ToList();
        if (items.Count != ids.Count) return Fail("납품 아이템 상태가 변경되었습니다.");
        foreach (LootItemInstance item in items)
        {
            if (!RemoveStoredItemRecursive(item.InstanceId)) return Fail("납품 아이템 상태가 변경되었습니다.");
            insuredThisRun.Remove(item.InstanceId);
            insuredItemIds.Remove(item.InstanceId);
            droppedInsuredThisRun.Remove(item.InstanceId);
        }
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool IsMerchantPurchaseItem(LootItemData definition)
    {
        if (definition == null || definition.Id.StartsWith("basic_", StringComparison.Ordinal)) return false;
        if (!M11MerchantDatabase.IsPurchaseItemFor(TradingMerchantId, definition)) return false;
        if (definition.Id == "escape_scroll") return IsEscapeScrollShopUnlocked;
        if (M10ProgressionDatabase.Potion(definition.Id) != null) return true;
        if (definition.Type == LootItemType.Bag)
            return definition.Rarity == LootRarity.Normal || definition.Rarity == LootRarity.Rare;
        return definition.Rarity == LootRarity.Normal
            && (definition.Type == LootItemType.Weapon || definition.Type == LootItemType.Shield || definition.Type == LootItemType.Armor);
    }

    public static bool TryConsumeRunBagItem(string instanceId, string expectedItemId)
    {
        LootItemInstance item = runBag.Find(candidate => candidate.InstanceId == instanceId);
        LootItemInstance parent = null;
        if (item == null)
        {
            parent = FindRunParentBag(instanceId);
            if (parent != null) item = parent.BagGrid.Find(instanceId)?.Item;
        }
        if (item?.Definition == null || !string.Equals(item.Definition.Id, expectedItemId, StringComparison.Ordinal))
            return Fail("사용할 아이템을 찾을 수 없습니다.");
        if (parent != null) parent.BagGrid.Remove(instanceId, out _);
        else
        {
            runBagGrid.Remove(instanceId, out _);
            runBag.Remove(item);
        }
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static void ResolveRun(ExpeditionResult result)
    {
        AdvanceInsuranceTicks(ExpeditionSession.ElapsedTicks);
        ResolveCurrentInsurance(result, ExpeditionSession.CurrentFloor);
        // 결정 11: 엘리트 드롭(원정 한정) 아이템만 사라진다. 퀘스트 보상 스크롤은 일반 아이템으로 남는다.
        PurgeExpeditionScrolls(runBagGrid);
        EndM11Run();
        runBag.RemoveAll(item => item != null && item.IsExpeditionBound);
        if (result == ExpeditionResult.Escaped) { RefillM12PotionStock(); return; }
        runBag.Clear();
        runBagGrid = new LootGridModel(BaseBagGridWidth, BaseBagGridHeight);
        equippedLoot.Clear();
        equippedAccessories.Clear();
        unequippedBasicSlots.Clear();
        EquippedBagCapacityBonus = 0;
        HasBasicLoadout = false;
        RefillM12PotionStock();
        Changed?.Invoke();
    }

    private static void PurgeExpeditionScrolls(LootGridModel grid)
    {
        if (grid == null) return;
        foreach (LootGridPlacement placement in grid.Placements.ToArray())
        {
            LootItemInstance item = placement.Item;
            if (item?.Definition?.Type == LootItemType.Bag) PurgeExpeditionScrolls(item.BagGrid);
            if (item != null && item.IsExpeditionBound) grid.Remove(item.InstanceId, out _);
        }
    }

    // 보험은 원정이 아니라 장비 인스턴스에 건다 (사용자 결정 2026-11-12).
    // insuredThisRun은 이름과 달리 "보험에 든 장비" 영구 목록이다. 세이브 호환을 위해 필드 이름은 유지한다.
    // 가입하면 그 장비를 잃을 때(사망·버림 생환·MIA)까지 유지되고, 보험료는 가입할 때 한 번만 낸다.
    public static bool IsInsuranceSelected(string instanceId) => insuranceSelection.Contains(instanceId);
    public static bool IsInsured(string instanceId) => !string.IsNullOrEmpty(instanceId) && insuredThisRun.Contains(instanceId);
    public static bool IsInsuredThisRun(string instanceId) => IsInsured(instanceId);
    public static bool HasConfirmedInsurance => insuredThisRun.Count > 0;

    public static bool IsInsurable(LootItemInstance item)
    {
        if (item?.Definition == null || item.Definition.Id.StartsWith("basic_", StringComparison.Ordinal)) return false;
        LootItemType type = item.Definition.Type;
        return type == LootItemType.Weapon || type == LootItemType.Shield || type == LootItemType.Armor || type == LootItemType.Bag || type == LootItemType.Accessory;
    }

    public static IEnumerable<LootItemInstance> InsurableCandidates =>
        equippedLoot.Values.Concat(equippedAccessories.Values).Concat(runBag).Where(item => IsInsurable(item) && !IsInsured(item.InstanceId));

    public static int SelectedInsurancePremium => InsurableCandidates
        .Where(item => insuranceSelection.Contains(item.InstanceId))
        .Sum(item => Mathf.CeilToInt(item.Definition.SellPrice * M7EconomyConfig.InsurancePremiumRate));

    public static void ToggleInsuranceSelection(string instanceId)
    {
        if (string.IsNullOrEmpty(instanceId) || IsInsured(instanceId)) return;
        if (!insuranceSelection.Add(instanceId)) insuranceSelection.Remove(instanceId);
        Changed?.Invoke();
    }

    public static bool TryConfirmInsurance()
    {
        var eligible = InsurableCandidates.Where(item => insuranceSelection.Contains(item.InstanceId)).ToArray();
        if (eligible.Length == 0) return Fail("보험에 가입할 장비를 선택하세요.");
        int premium = eligible.Sum(item => Mathf.CeilToInt(item.Definition.SellPrice * M7EconomyConfig.InsurancePremiumRate));
        if (Gold < premium) return Fail("보험료를 낼 Gold가 부족합니다.");
        Gold -= premium;
        foreach (var item in eligible)
        {
            insuredThisRun.Add(item.InstanceId);
            insuredItemIds[item.InstanceId] = item.Definition.Id;
        }
        insuranceSelection.Clear();
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool TryDismissInsuranceResult(string returnId)
    {
        InsuranceReturn entry = insuranceReturns.Find(value => value.ReturnId == returnId);
        if (entry == null || !entry.Revealed || entry.Returned) return Fail("확인할 보험 결과가 없습니다.");
        insuranceReturns.Remove(entry);
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static bool TryClaimInsurance(string returnId)
    {
        InsuranceReturn entry = insuranceReturns.Find(value => value.ReturnId == returnId);
        if (entry == null || !entry.Revealed || !entry.Returned || entry.ClaimTicksRemaining <= 0f)
            return Fail("수령할 수 없는 보험품입니다.");
        LootItemData definition = LootItemDatabase.FindById(entry.ItemId);
        if (definition == null) return Fail("보험품 데이터를 찾을 수 없습니다.");
        StoreIncomingItem(new LootItemInstance(definition, entry.InstanceId));
        insuranceReturns.Remove(entry);
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    public static void AdvanceInsuranceTicks(float ticks)
    {
        if (ticks <= 0f) return;
        for (int i = insuranceReturns.Count - 1; i >= 0; i--)
        {
            InsuranceReturn entry = insuranceReturns[i];
            if (!entry.Revealed)
            {
                entry.WaitTicksRemaining -= ticks;
                if (entry.WaitTicksRemaining <= 0f) entry.Revealed = true;
            }
            else if (entry.Returned)
            {
                entry.ClaimTicksRemaining -= ticks;
                if (entry.ClaimTicksRemaining <= 0f) insuranceReturns.RemoveAt(i);
            }
        }
        Changed?.Invoke();
    }

    // 원정 종료 시 보험 판정. 생환: 버린 보험 장비만 판정. 사망: 가지고 들어간 보험 장비(장착·가방)와 버린 것 판정.
    // MIA·8층 이상: 잃은 보험 장비는 반환 없이 보험만 종료. 판정을 받은 장비의 보험은 끝난다(반환품은 보험 없음).
    private static void ResolveCurrentInsurance(ExpeditionResult result, int reachedFloor)
    {
        var carried = new HashSet<string>(equippedLoot.Values.Concat(equippedAccessories.Values).Where(item => item != null).Select(item => item.InstanceId)
            .Concat(EnumerateCarriedIdsRecursive())); // 하위 가방 안 장비도 가지고 있던 것으로 본다 (결정 41)
        bool eligibleResult = result != ExpeditionResult.MIA && reachedFloor < 8;
        foreach (string instanceId in insuredThisRun.ToArray())
        {
            bool dropped = droppedInsuredThisRun.Contains(instanceId);
            bool lostWithPlayer = result != ExpeditionResult.Escaped && carried.Contains(instanceId);
            if (!dropped && !lostWithPlayer) continue;
            if (eligibleResult && insuredItemIds.TryGetValue(instanceId, out string itemId))
            {
                bool returned = new System.Random(Guid.NewGuid().GetHashCode()).NextDouble() < EffectiveInsuranceReturnRate;
                insuranceReturns.Add(new InsuranceReturn
                {
                    ReturnId = Guid.NewGuid().ToString("N"), ItemId = itemId, InstanceId = instanceId,
                    Returned = returned, Revealed = false,
                    WaitTicksRemaining = M7EconomyConfig.InsuranceWaitTicks,
                    ClaimTicksRemaining = M7EconomyConfig.InsuranceClaimTicks
                });
            }
            insuredThisRun.Remove(instanceId);
            insuredItemIds.Remove(instanceId);
        }
        droppedInsuredThisRun.Clear();
        insuranceSelection.Clear();
    }

    public static void RestoreInsurance(IEnumerable<InsuranceReturn> restored)
    {
        insuranceReturns.Clear();
        if (restored != null) insuranceReturns.AddRange(restored.Where(value => value != null));
    }

    public static void RestoreConfirmedInsurance(IEnumerable<InsurancePolicy> restored)
    {
        insuredThisRun.Clear();
        insuredItemIds.Clear();
        if (restored == null) return;
        foreach (InsurancePolicy policy in restored)
        {
            if (policy == null || string.IsNullOrEmpty(policy.InstanceId) || string.IsNullOrEmpty(policy.ItemId)) continue;
            insuredThisRun.Add(policy.InstanceId);
            insuredItemIds[policy.InstanceId] = policy.ItemId;
        }
    }

    // 다음 실행 MIA 처리 등으로 사라진 장비의 보험을 반환 없이 정리한다. 남아 있는 보험 장비는 유지한다.
    public static void ClearConfirmedInsuranceWithoutReturn()
    {
        var existing = new HashSet<string>(equippedLoot.Values.Concat(equippedAccessories.Values).Concat(runBag).Concat(stash)
            .Where(item => item != null).Select(item => item.InstanceId));
        foreach (string instanceId in insuredThisRun.ToArray())
        {
            if (existing.Contains(instanceId)) continue;
            insuredThisRun.Remove(instanceId);
            insuredItemIds.Remove(instanceId);
        }
        droppedInsuredThisRun.Clear();
        insuranceSelection.Clear();
        Changed?.Invoke();
    }

    [Serializable]
    public sealed class InsuranceReturn
    {
        public string ReturnId;
        public string ItemId;
        public string InstanceId;
        public bool Returned;
        public bool Revealed;
        public float WaitTicksRemaining;
        public float ClaimTicksRemaining;
    }

    [Serializable]
    public sealed class InsurancePolicy
    {
        public string InstanceId;
        public string ItemId;
    }

    public static void RestorePersistentState(
        IEnumerable<LootGridRestoreItem> restoredRunBag,
        IEnumerable<LootItemInstance> restoredStash,
        IEnumerable<LootItemInstance> restoredEquipment,
        IEnumerable<LootItemType> restoredUnequippedBasicSlots,
        bool hasBasicLoadout,
        int gold = 0)
    {
        runBag.Clear();
        stash.Clear();
        temporaryStorage.Clear();
        equippedLoot.Clear();
        unequippedBasicSlots.Clear();

        if (restoredStash != null)
        {
            foreach (LootItemInstance item in restoredStash) StoreIncomingItem(item);
        }
        if (restoredEquipment != null)
        {
            foreach (var item in restoredEquipment)
            {
                if (item?.Definition == null) continue;
                equippedLoot[item.Definition.Type] = item;
            }
        }
        if (restoredUnequippedBasicSlots != null)
        {
            foreach (var type in restoredUnequippedBasicSlots) unequippedBasicSlots.Add(type);
        }

        HasBasicLoadout = hasBasicLoadout;
        Gold = Mathf.Max(0, gold);
        RefreshBagCapacity();
        CreateRunBagGridForEquippedBag();
        if (restoredRunBag != null)
        {
            int moved = 0;
            foreach (var restored in restoredRunBag)
            {
                LootItemInstance item = restored?.Item;
                bool placed = item != null && ((restored.HasPlacement
                    && runBagGrid.TryPlace(item, restored.X, restored.Y, restored.Rotated))
                    || runBagGrid.TryAutoPlace(item, out _));
                if (placed) runBag.Add(item);
                else if (item != null)
                {
                    temporaryStorage.Add(item);
                    moved++;
                }
            }
            if (moved > 0) Debug.LogWarning($"[Save] 출격 가방에 재배치할 수 없는 기존 v6 아이템 {moved}개를 임시 보관함으로 이동했습니다.");
        }
        Changed?.Invoke();
    }

    public static bool MoveRunBagItem(string instanceId, int x, int y, bool rotated)
    {
        if (!runBagGrid.Move(instanceId, x, y, rotated)) return Fail("해당 위치에 놓을 수 없습니다");
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    private static void RefreshBagCapacity()
    {
        EquippedBagCapacityBonus = equippedLoot.TryGetValue(LootItemType.Bag, out var bag) && bag?.Definition != null
            ? Mathf.Max(0, bag.Definition.CapacityBonus) : 0;
    }

    private static void CreateRunBagGridForEquippedBag()
    {
        if (equippedLoot.TryGetValue(LootItemType.Bag, out var bag) && bag?.Definition != null
            && bag.Definition.BagGridWidth > 0 && bag.Definition.BagGridHeight > 0)
        {
            LoadEquippedBagContents(bag);
            return;
        }
        runBagGrid = new LootGridModel(BaseBagGridWidth, BaseBagGridHeight);
    }

    private static void LoadEquippedBagContents(LootItemInstance bag)
    {
        runBagGrid = bag.BagGrid;
        runBag.Clear();
        foreach (LootGridPlacement placement in runBagGrid.Placements)
            if (placement?.Item != null) runBag.Add(placement.Item);
    }

    private static void MoveAllRunBagItemsToStash()
    {
        foreach (LootItemInstance item in runBag.ToArray()) StoreIncomingItem(item);
        runBag.Clear();
        runBagGrid = new LootGridModel(BaseBagGridWidth, BaseBagGridHeight);
    }

    private static int CurrentStashHeight()
    {
        int height = M9StashConfig.BaseHeight;
        if (QuestRuntimeState.HasCompleted("q03")) height += M9StashConfig.RowsAfterQ03;
        if (QuestRuntimeState.HasCompleted("q06a") || QuestRuntimeState.HasCompleted("q06b")) height += M9StashConfig.RowsAfterQ06;
        return height;
    }

    private static void EnsureStashGrid()
    {
        int width = M9StashConfig.BaseWidth;
        int height = CurrentStashHeight();
        if (stashGrid != null && stashGrid.Width == width && stashGrid.Height == height
            && stashGrid.Placements.Count == stash.Count) return;
        var rebuilt = new LootGridModel(width, height);
        var pending = new List<LootItemInstance>();
        foreach (LootItemInstance item in stash)
        {
            LootGridPlacement previous = stashGrid?.Find(item?.InstanceId);
            if (item != null && previous != null && rebuilt.TryPlace(item, previous.X, previous.Y, previous.Rotated)) continue;
            if (item != null) pending.Add(item);
        }
        var overflow = new List<LootItemInstance>();
        foreach (LootItemInstance item in pending.OrderByDescending(ItemArea))
            if (!rebuilt.TryAutoPlace(item, out _)) overflow.Add(item);
        foreach (LootItemInstance item in overflow)
        {
            stash.Remove(item);
            temporaryStorage.Add(item);
            Debug.LogWarning($"[M9 Stash] 공간 부족으로 임시 보관함 이동: {item.Definition?.Name ?? item.InstanceId}");
        }
        stashGrid = rebuilt;
    }

    private static bool RepackStash(IEnumerable<LootItemInstance> ordered)
    {
        var candidate = new LootGridModel(M9StashConfig.BaseWidth, CurrentStashHeight());
        foreach (LootItemInstance item in ordered)
            if (item == null || !candidate.TryAutoPlace(item, out _)) return Fail("Stash 공간이 부족합니다.");
        stashGrid = candidate;
        LastFailureReason = null;
        Changed?.Invoke();
        return true;
    }

    private static bool Fail(string reason)
    {
        LastFailureReason = reason;
        return false;
    }

    public static bool TryConsumeRunBagItemByItemId(string itemId)
    {
        LootItemInstance item = FindCarriedItem(itemId, preferExpeditionBound: false);
        return item != null && TryConsumeRunBagItem(item.InstanceId, itemId);
    }
}

public sealed class LootGridRestoreItem
{
    public LootItemInstance Item { get; }
    public int X { get; }
    public int Y { get; }
    public bool Rotated { get; }
    public bool HasPlacement { get; }

    public LootGridRestoreItem(LootItemInstance item, int x, int y, bool rotated, bool hasPlacement)
    {
        Item = item;
        X = x;
        Y = y;
        Rotated = rotated;
        HasPlacement = hasPlacement;
    }
}
