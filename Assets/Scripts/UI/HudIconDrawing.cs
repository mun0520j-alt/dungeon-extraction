using UnityEngine;

// HUD와 지도에서 같은 의미를 같은 모양으로 보여 주는 OnGUI 아이콘 규격.
// 별도 이미지 에셋이나 Canvas를 만들지 않고 기존 표시 전용 OnGUI에서 공유한다.
public enum HudIconKind
{
    Chest,
    Stairs,
    Exit,
    Loot,
    Altar,
    Player,
    Twilight,
    Night,
    Spring,
    Summer,
    Autumn,
    Winter,
    Rain,
    Burn,
    Frost,
    Kill,
    Elite,
    Boss,
    Delivery,
    Timer,
    FoundInRaid,
    Reputation,
    Gold,
    Check
}

public static class HudIconDrawing
{
    public static void Draw(Rect rect, HudIconKind kind, Color color)
    {
        Color old = GUI.color;
        GUI.color = color;
        switch (kind)
        {
            case HudIconKind.Chest: DrawChest(rect); break;
            case HudIconKind.Stairs: DrawStairs(rect); break;
            case HudIconKind.Exit: DrawExit(rect); break;
            case HudIconKind.Loot: DrawDiamond(rect); break;
            case HudIconKind.Altar: DrawAltar(rect); break;
            case HudIconKind.Player: DrawPlayer(rect); break;
            case HudIconKind.Twilight: DrawHalfMoon(rect); break;
            case HudIconKind.Night: DrawMoon(rect); break;
            case HudIconKind.Spring: DrawSprout(rect); break;
            case HudIconKind.Summer: DrawSun(rect); break;
            case HudIconKind.Autumn: DrawLeaf(rect); break;
            case HudIconKind.Winter:
            case HudIconKind.Frost: DrawSnow(rect); break;
            case HudIconKind.Rain: DrawRain(rect); break;
            case HudIconKind.Burn: DrawFlame(rect); break;
            case HudIconKind.Kill: DrawCrossedBlades(rect); break;
            case HudIconKind.Elite: DrawCrown(rect); break;
            case HudIconKind.Boss: DrawBoss(rect); break;
            case HudIconKind.Delivery: DrawPackage(rect); break;
            case HudIconKind.Timer: DrawTimer(rect); break;
            case HudIconKind.FoundInRaid: DrawStar(rect); break;
            case HudIconKind.Reputation: DrawMedal(rect); break;
            case HudIconKind.Gold: DrawCoin(rect); break;
            case HudIconKind.Check: DrawCheck(rect); break;
        }
        GUI.color = old;
    }

    public static void DrawTooltip(Rect rect, string text)
    {
        if (!rect.Contains(Event.current.mousePosition) || string.IsNullOrEmpty(text)) return;
        GUIContent content = new GUIContent(text);
        Vector2 size = GUI.skin.box.CalcSize(content);
        Rect tip = new Rect(Mathf.Clamp(rect.x, 8f, Screen.width - size.x - 24f), rect.yMax + 5f, size.x + 16f, 26f);
        GUI.Box(tip, content);
    }

    private static void Fill(Rect r) => GUI.DrawTexture(r, Texture2D.whiteTexture);
    private static void H(Rect r, float y, float h = 2f) => Fill(new Rect(r.x, r.y + r.height * y, r.width, Mathf.Max(1f, h)));
    private static void V(Rect r, float x, float w = 2f) => Fill(new Rect(r.x + r.width * x, r.y, Mathf.Max(1f, w), r.height));

    private static void DrawChest(Rect r)
    {
        Fill(new Rect(r.x + r.width * .12f, r.y + r.height * .38f, r.width * .76f, r.height * .50f));
        Fill(new Rect(r.x + r.width * .18f, r.y + r.height * .18f, r.width * .64f, r.height * .17f));
        Color old = GUI.color; GUI.color = new Color(.12f, .10f, .06f, 1f);
        Fill(new Rect(r.center.x - r.width * .07f, r.y + r.height * .48f, r.width * .14f, r.height * .22f)); GUI.color = old;
    }

    private static void DrawStairs(Rect r)
    {
        Fill(new Rect(r.x + r.width * .10f, r.y + r.height * .70f, r.width * .80f, r.height * .16f));
        Fill(new Rect(r.x + r.width * .34f, r.y + r.height * .46f, r.width * .56f, r.height * .16f));
        Fill(new Rect(r.x + r.width * .58f, r.y + r.height * .22f, r.width * .32f, r.height * .16f));
    }

    private static void DrawExit(Rect r)
    {
        Fill(new Rect(r.x + r.width * .16f, r.y + r.height * .12f, r.width * .12f, r.height * .76f));
        Fill(new Rect(r.x + r.width * .72f, r.y + r.height * .12f, r.width * .12f, r.height * .76f));
        Fill(new Rect(r.x + r.width * .16f, r.y + r.height * .12f, r.width * .68f, r.height * .12f));
        Fill(new Rect(r.x + r.width * .46f, r.y + r.height * .47f, r.width * .36f, r.height * .10f));
        Fill(new Rect(r.x + r.width * .70f, r.y + r.height * .37f, r.width * .12f, r.height * .30f));
    }

    private static void DrawDiamond(Rect r)
    {
        for (int i = 0; i < 5; i++)
        {
            float t = i / 4f;
            float width = r.width * (.2f + (1f - Mathf.Abs(t * 2f - 1f)) * .65f);
            Fill(new Rect(r.center.x - width * .5f, r.y + r.height * (.1f + t * .18f), width, Mathf.Max(1f, r.height * .18f)));
        }
    }

    private static void DrawAltar(Rect r)
    {
        Fill(new Rect(r.x + r.width * .14f, r.y + r.height * .70f, r.width * .72f, r.height * .16f));
        Fill(new Rect(r.x + r.width * .28f, r.y + r.height * .54f, r.width * .44f, r.height * .12f));
        Fill(new Rect(r.center.x - r.width * .07f, r.y + r.height * .16f, r.width * .14f, r.height * .38f));
        Fill(new Rect(r.x + r.width * .31f, r.y + r.height * .29f, r.width * .38f, r.height * .12f));
    }

    private static void DrawPlayer(Rect r)
    {
        Fill(new Rect(r.center.x - r.width * .10f, r.y + r.height * .12f, r.width * .20f, r.height * .55f));
        Fill(new Rect(r.center.x - r.width * .28f, r.y + r.height * .48f, r.width * .56f, r.height * .20f));
        Fill(new Rect(r.center.x - r.width * .38f, r.y + r.height * .70f, r.width * .76f, r.height * .16f));
    }

    private static void DrawHalfMoon(Rect r)
    {
        Fill(new Rect(r.x + r.width * .12f, r.y + r.height * .12f, r.width * .38f, r.height * .76f));
        H(new Rect(r.x + r.width * .45f, r.y + r.height * .18f, r.width * .42f, r.height * .64f), .5f, r.height * .12f);
    }

    private static void DrawMoon(Rect r)
    {
        for (int i = 0; i < 7; i++)
        {
            float y = (i + .5f) / 7f;
            float width = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(y * 2f - 1f, 2f))) * r.width * .75f;
            Fill(new Rect(r.center.x - width * .5f, r.y + i * r.height / 7f, width, r.height / 7f + 1f));
        }
        Color old = GUI.color; GUI.color = new Color(.05f, .07f, .12f, 1f);
        Fill(new Rect(r.center.x, r.y + r.height * .12f, r.width * .38f, r.height * .62f)); GUI.color = old;
    }

    private static void DrawSprout(Rect r)
    {
        V(new Rect(r.x + r.width * .43f, r.y + r.height * .36f, r.width * .14f, r.height * .52f), .5f, r.width * .10f);
        Fill(new Rect(r.x + r.width * .12f, r.y + r.height * .28f, r.width * .36f, r.height * .20f));
        Fill(new Rect(r.x + r.width * .52f, r.y + r.height * .16f, r.width * .36f, r.height * .20f));
    }

    private static void DrawSun(Rect r)
    {
        Fill(new Rect(r.x + r.width * .28f, r.y + r.height * .28f, r.width * .44f, r.height * .44f));
        H(r, .08f); H(r, .86f); V(r, .08f); V(r, .86f);
    }

    private static void DrawLeaf(Rect r)
    {
        Fill(new Rect(r.x + r.width * .20f, r.y + r.height * .24f, r.width * .62f, r.height * .45f));
        V(new Rect(r.x + r.width * .42f, r.y + r.height * .50f, r.width * .14f, r.height * .40f), .5f, r.width * .08f);
    }

    private static void DrawSnow(Rect r)
    {
        H(r, .46f); V(r, .46f);
        Matrix4x4 old = GUI.matrix;
        GUIUtility.RotateAroundPivot(45f, r.center); H(r, .46f);
        GUIUtility.RotateAroundPivot(90f, r.center); H(r, .46f);
        GUI.matrix = old;
    }

    private static void DrawRain(Rect r)
    {
        for (int i = 0; i < 3; i++)
            Fill(new Rect(r.x + r.width * (.18f + i * .28f), r.y + r.height * (.14f + i % 2 * .18f), r.width * .10f, r.height * .50f));
    }

    private static void DrawFlame(Rect r)
    {
        Fill(new Rect(r.x + r.width * .25f, r.y + r.height * .48f, r.width * .50f, r.height * .40f));
        Fill(new Rect(r.x + r.width * .40f, r.y + r.height * .16f, r.width * .26f, r.height * .48f));
        Fill(new Rect(r.x + r.width * .22f, r.y + r.height * .35f, r.width * .22f, r.height * .32f));
    }

    private static void DrawCrossedBlades(Rect r)
    {
        Matrix4x4 old = GUI.matrix;
        GUIUtility.RotateAroundPivot(45f, r.center);
        Fill(new Rect(r.center.x - r.width * .07f, r.y + r.height * .10f, r.width * .14f, r.height * .72f));
        H(r, .72f, r.height * .12f);
        GUI.matrix = old;
        GUIUtility.RotateAroundPivot(-45f, r.center);
        Fill(new Rect(r.center.x - r.width * .07f, r.y + r.height * .10f, r.width * .14f, r.height * .72f));
        H(r, .72f, r.height * .12f);
        GUI.matrix = old;
    }

    private static void DrawCrown(Rect r)
    {
        Fill(new Rect(r.x + r.width * .12f, r.y + r.height * .56f, r.width * .76f, r.height * .25f));
        Fill(new Rect(r.x + r.width * .12f, r.y + r.height * .27f, r.width * .18f, r.height * .35f));
        Fill(new Rect(r.center.x - r.width * .09f, r.y + r.height * .12f, r.width * .18f, r.height * .50f));
        Fill(new Rect(r.x + r.width * .70f, r.y + r.height * .27f, r.width * .18f, r.height * .35f));
    }

    private static void DrawBoss(Rect r)
    {
        DrawCrown(new Rect(r.x, r.y, r.width, r.height * .62f));
        Fill(new Rect(r.x + r.width * .20f, r.y + r.height * .62f, r.width * .60f, r.height * .22f));
    }

    private static void DrawPackage(Rect r)
    {
        Fill(new Rect(r.x + r.width * .12f, r.y + r.height * .25f, r.width * .76f, r.height * .62f));
        Color old = GUI.color; GUI.color = new Color(.08f, .08f, .10f, 1f);
        V(new Rect(r.center.x - r.width * .05f, r.y + r.height * .25f, r.width * .10f, r.height * .62f), .5f, r.width * .08f);
        H(new Rect(r.x + r.width * .12f, r.y + r.height * .25f, r.width * .76f, r.height * .62f), .48f, r.height * .07f);
        GUI.color = old;
    }

    private static void DrawTimer(Rect r)
    {
        Fill(new Rect(r.center.x - r.width * .10f, r.y + r.height * .06f, r.width * .20f, r.height * .10f));
        Fill(new Rect(r.x + r.width * .16f, r.y + r.height * .18f, r.width * .68f, r.height * .68f));
        Color old = GUI.color; GUI.color = new Color(.08f, .08f, .10f, 1f);
        Fill(new Rect(r.center.x - r.width * .035f, r.y + r.height * .31f, r.width * .07f, r.height * .25f));
        Fill(new Rect(r.center.x, r.center.y, r.width * .23f, r.height * .07f)); GUI.color = old;
    }

    private static void DrawStar(Rect r)
    {
        Fill(new Rect(r.center.x - r.width * .10f, r.y + r.height * .10f, r.width * .20f, r.height * .78f));
        Fill(new Rect(r.x + r.width * .10f, r.center.y - r.height * .10f, r.width * .80f, r.height * .20f));
        Fill(new Rect(r.x + r.width * .24f, r.y + r.height * .24f, r.width * .52f, r.height * .52f));
    }

    private static void DrawMedal(Rect r)
    {
        Fill(new Rect(r.x + r.width * .20f, r.y + r.height * .12f, r.width * .22f, r.height * .40f));
        Fill(new Rect(r.x + r.width * .58f, r.y + r.height * .12f, r.width * .22f, r.height * .40f));
        Fill(new Rect(r.x + r.width * .25f, r.y + r.height * .42f, r.width * .50f, r.height * .45f));
    }

    private static void DrawCoin(Rect r)
    {
        Fill(new Rect(r.x + r.width * .14f, r.y + r.height * .14f, r.width * .72f, r.height * .72f));
        Color old = GUI.color; GUI.color = new Color(.12f, .09f, .02f, 1f);
        Fill(new Rect(r.center.x - r.width * .07f, r.y + r.height * .28f, r.width * .14f, r.height * .44f)); GUI.color = old;
    }

    private static void DrawCheck(Rect r)
    {
        Matrix4x4 old = GUI.matrix;
        GUIUtility.RotateAroundPivot(42f, new Vector2(r.x + r.width * .36f, r.y + r.height * .62f));
        Fill(new Rect(r.x + r.width * .18f, r.y + r.height * .55f, r.width * .34f, r.height * .13f));
        GUI.matrix = old;
        GUIUtility.RotateAroundPivot(-43f, new Vector2(r.x + r.width * .58f, r.y + r.height * .48f));
        Fill(new Rect(r.x + r.width * .32f, r.y + r.height * .42f, r.width * .58f, r.height * .13f));
        GUI.matrix = old;
    }
}
