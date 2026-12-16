using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum UiActionIconKind { Equip, Use, Protect, Unprotect, Move, Open, Sell, Delete }

// 여러 아이템 화면의 행동 버튼을 같은 모양·비활성 사유 규칙으로 맞춘다.
public static class UiActionButtonStyle
{
    public static void Apply(Button button, UiActionIconKind icon, string label, bool enabled, string disabledReason = null)
    {
        if (button == null) return;
        button.gameObject.SetActive(true);
        button.interactable = enabled;
        Image background = button.GetComponent<Image>();
        if (background != null) background.color = enabled
            ? new Color(.14f, .38f, .52f, .96f)
            : new Color(.12f, .15f, .18f, .82f);

        Text text = button.transform.Find("Label")?.GetComponent<Text>();
        if (text != null)
        {
            text.text = label;
            text.color = enabled ? Color.white : new Color(.52f, .56f, .62f, 1f);
            RectTransform rect = text.rectTransform;
            rect.offsetMin = new Vector2(24f, 0f);
            rect.offsetMax = new Vector2(-3f, 0f);
        }

        Transform iconRoot = button.transform.Find("ActionIcon");
        if (iconRoot == null) iconRoot = BuildIconRoot(button.transform);
        DrawIcon(iconRoot, icon, enabled ? Color.white : new Color(.42f, .46f, .52f, 1f));

        UiActionButtonTooltip tooltip = button.GetComponent<UiActionButtonTooltip>()
            ?? button.gameObject.AddComponent<UiActionButtonTooltip>();
        tooltip.Text = enabled ? label : (string.IsNullOrEmpty(disabledReason) ? "현재 사용할 수 없습니다." : disabledReason);
    }

    private static Transform BuildIconRoot(Transform parent)
    {
        GameObject go = new GameObject("ActionIcon", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0f, .5f);
        rect.pivot = new Vector2(0f, .5f);
        rect.anchoredPosition = new Vector2(6f, 0f);
        rect.sizeDelta = new Vector2(16f, 16f);
        return go.transform;
    }

    private static void DrawIcon(Transform root, UiActionIconKind kind, Color color)
    {
        for (int i = root.childCount - 1; i >= 0; i--) Object.Destroy(root.GetChild(i).gameObject);
        switch (kind)
        {
            case UiActionIconKind.Equip:
                Part(root, "Head", new Vector2(.5f, .77f), new Vector2(.34f, .30f), color, true);
                Part(root, "Body", new Vector2(.5f, .32f), new Vector2(.68f, .48f), color); break;
            case UiActionIconKind.Use:
                Part(root, "Bottle", new Vector2(.5f, .38f), new Vector2(.55f, .58f), color);
                Part(root, "Neck", new Vector2(.5f, .76f), new Vector2(.25f, .20f), color); break;
            case UiActionIconKind.Protect:
            case UiActionIconKind.Unprotect:
                Part(root, "Shield", new Vector2(.5f, .48f), new Vector2(.72f, .78f), color);
                if (kind == UiActionIconKind.Unprotect) Part(root, "Minus", new Vector2(.5f, .5f), new Vector2(.45f, .10f), new Color(.12f, .15f, .18f));
                break;
            case UiActionIconKind.Move:
                Part(root, "Shaft", new Vector2(.43f, .5f), new Vector2(.62f, .12f), color);
                Part(root, "Arrow", new Vector2(.76f, .5f), new Vector2(.22f, .40f), color); break;
            case UiActionIconKind.Open:
                Part(root, "Bag", new Vector2(.5f, .38f), new Vector2(.76f, .58f), color);
                Part(root, "Handle", new Vector2(.5f, .78f), new Vector2(.42f, .14f), color); break;
            case UiActionIconKind.Sell:
                Part(root, "Coin", new Vector2(.5f, .5f), new Vector2(.78f, .78f), color, true); break;
            case UiActionIconKind.Delete:
                Part(root, "Can", new Vector2(.5f, .38f), new Vector2(.56f, .58f), color);
                Part(root, "Lid", new Vector2(.5f, .76f), new Vector2(.78f, .12f), color); break;
        }
    }

    private static void Part(Transform parent, string name, Vector2 center, Vector2 size, Color color, bool circle = false)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = center;
        rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = new Vector2(size.x * 16f, size.y * 16f);
        Image image = go.GetComponent<Image>();
        image.raycastTarget = false;
        image.sprite = circle ? ProceduralSprite.GetCircleSprite() : ProceduralSprite.GetWhiteSpriteCenterPivot();
        image.color = color;
    }
}

public sealed class UiActionButtonTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private static UiActionButtonTooltip hovered;
    private static Vector2 position;
    public string Text { get; set; }

    public void OnPointerEnter(PointerEventData eventData) { hovered = this; position = eventData.position; }
    public void OnPointerExit(PointerEventData eventData) { if (hovered == this) hovered = null; }

    private void OnDisable() { if (hovered == this) hovered = null; }
    private void OnGUI()
    {
        if (hovered != this || string.IsNullOrEmpty(Text)) return;
        GUIContent content = new GUIContent(Text);
        Vector2 size = GUI.skin.box.CalcSize(content);
        float x = Mathf.Clamp(position.x + 12f, 8f, Screen.width - size.x - 24f);
        float y = Mathf.Clamp(Screen.height - position.y + 16f, 8f, Screen.height - 34f);
        GUI.Box(new Rect(x, y, size.x + 16f, 26f), content);
    }
}
