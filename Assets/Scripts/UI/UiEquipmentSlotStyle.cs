using UnityEngine;
using UnityEngine.UI;

// 던전·영지 장비 슬롯이 같은 실루엣, 등급색, 보험/장착 가능 테두리를 사용하게 한다.
public static class UiEquipmentSlotStyle
{
    public static void Apply(Image icon, EquipmentSlotType slot, LootItemInstance loot, bool occupied,
        Color fallbackColor, bool insured, bool compatible)
    {
        if (icon == null) return;
        bool hasItemArt = occupied && icon.sprite != null && icon.sprite != ProceduralSprite.GetWhiteSpriteCenterPivot();
        icon.color = occupied
            ? (loot?.Definition != null ? Color.Lerp(LootGridView.RarityColor(loot.Definition.Rarity), Color.white, .18f) : fallbackColor)
            : new Color(.18f, .20f, .24f, .72f);

        Transform glyph = icon.transform.Find("SlotGlyph");
        if (glyph == null) glyph = BuildRoot(icon.transform);
        glyph.gameObject.SetActive(!hasItemArt);
        if (!hasItemArt) DrawGlyph(glyph, slot, occupied ? Color.white : new Color(.55f, .58f, .64f, .72f));

        Outline outline = icon.GetComponent<Outline>() ?? icon.gameObject.AddComponent<Outline>();
        outline.effectDistance = insured ? new Vector2(3f, -3f) : new Vector2(2f, -2f);
        outline.effectColor = insured ? LootGridView.InsuredColor
            : compatible ? new Color(1f, .78f, .18f, 1f) : new Color(.38f, .42f, .48f, .7f);
        outline.enabled = insured || compatible || !occupied;
    }

    public static bool IsCompatible(EquipmentSlotType slot, LootItemInstance selected)
    {
        if (selected?.Definition == null) return false;
        return selected.Definition.Type switch
        {
            LootItemType.Weapon => slot == EquipmentSlotType.MainWeapon1 || slot == EquipmentSlotType.MainWeapon2,
            LootItemType.Shield => slot == EquipmentSlotType.OffHandShield,
            LootItemType.Armor => slot == EquipmentSlotType.Armor,
            LootItemType.Bag => slot == EquipmentSlotType.Bag,
            LootItemType.Accessory => selected.Definition.Id == "accessory_warm_necklace"
                ? slot == EquipmentSlotType.Necklace
                : slot == EquipmentSlotType.Ring1 || slot == EquipmentSlotType.Ring2,
            _ => false
        };
    }

    private static Transform BuildRoot(Transform parent)
    {
        GameObject go = new GameObject("SlotGlyph", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(.18f, .18f);
        rect.anchorMax = new Vector2(.82f, .82f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return go.transform;
    }

    private static void DrawGlyph(Transform root, EquipmentSlotType slot, Color color)
    {
        for (int i = root.childCount - 1; i >= 0; i--) Object.Destroy(root.GetChild(i).gameObject);
        switch (slot)
        {
            case EquipmentSlotType.MainWeapon1:
            case EquipmentSlotType.MainWeapon2:
                Part(root, "Blade", new Vector2(.54f, .58f), new Vector2(.16f, .78f), color, 42f);
                Part(root, "Guard", new Vector2(.42f, .35f), new Vector2(.55f, .12f), color, 42f); break;
            case EquipmentSlotType.OffHandShield:
                Part(root, "Shield", new Vector2(.5f, .52f), new Vector2(.72f, .78f), color);
                Part(root, "Mark", new Vector2(.5f, .54f), new Vector2(.12f, .48f), new Color(.16f, .18f, .22f)); break;
            case EquipmentSlotType.Armor:
                Part(root, "Body", new Vector2(.5f, .43f), new Vector2(.55f, .66f), color);
                Part(root, "ShoulderL", new Vector2(.19f, .68f), new Vector2(.28f, .22f), color);
                Part(root, "ShoulderR", new Vector2(.81f, .68f), new Vector2(.28f, .22f), color); break;
            case EquipmentSlotType.Bag:
                Part(root, "Bag", new Vector2(.5f, .43f), new Vector2(.72f, .60f), color);
                Part(root, "Handle", new Vector2(.5f, .79f), new Vector2(.42f, .15f), color); break;
            case EquipmentSlotType.Ring1:
            case EquipmentSlotType.Ring2:
                Part(root, "Ring", new Vector2(.5f, .47f), new Vector2(.68f, .68f), color, 0f, true);
                Part(root, "Hole", new Vector2(.5f, .47f), new Vector2(.38f, .38f), new Color(.18f, .20f, .24f), 0f, true);
                Part(root, "Gem", new Vector2(.5f, .83f), new Vector2(.24f, .20f), color); break;
            case EquipmentSlotType.Necklace:
                Part(root, "ChainL", new Vector2(.32f, .58f), new Vector2(.10f, .62f), color, -22f);
                Part(root, "ChainR", new Vector2(.68f, .58f), new Vector2(.10f, .62f), color, 22f);
                Part(root, "Pendant", new Vector2(.5f, .24f), new Vector2(.30f, .28f), color, 0f, true); break;
        }
    }

    private static void Part(Transform parent, string name, Vector2 center, Vector2 size, Color color,
        float rotation = 0f, bool circle = false)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = center;
        rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = new Vector2(size.x * 32f, size.y * 32f);
        rect.localEulerAngles = new Vector3(0f, 0f, rotation);
        Image image = go.GetComponent<Image>();
        image.raycastTarget = false;
        image.sprite = circle ? ProceduralSprite.GetCircleSprite() : ProceduralSprite.GetWhiteSpriteCenterPivot();
        image.color = color;
    }
}
