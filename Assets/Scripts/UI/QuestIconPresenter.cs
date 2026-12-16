using UnityEngine;

// Q 모달과 영지 상인 화면에서 같은 퀘스트 목표·조건·보상 아이콘을 사용한다.
// 퀘스트 상태나 판정은 소유하지 않고 QuestDefinition/QuestRuntimeState를 표시만 한다.
public static class QuestIconPresenter
{
    private const float Height = 31f;
    private const float IconSize = 22f;
    private const float Gap = 7f;

    public static void DrawObjective(QuestDefinition quest, QuestRuntimeState.ActiveQuestState state = null)
    {
        if (quest == null) return;
        Rect row = GUILayoutUtility.GetRect(10f, Height, GUILayout.ExpandWidth(true));
        float x = row.x + 4f;
        HudIconKind main = state != null && state.ObjectiveReady ? HudIconKind.Check : ObjectiveIcon(quest.Type);
        string progress = ObjectiveLabel(quest, state);
        DrawChip(ref x, row.y + 4f, main, state != null && state.ObjectiveReady ? new Color(.35f, 1f, .5f) : new Color(.85f, .9f, 1f), progress, quest.Description);
        if (quest.MinFloor > 0 || quest.MaxFloor > 0 || quest.TargetFloor > 0)
        {
            string floors = quest.TargetFloor > 0 ? $"{quest.TargetFloor}층" : $"{quest.MinFloor}~{quest.MaxFloor}층";
            DrawChip(ref x, row.y + 4f, HudIconKind.Stairs, Color.cyan, floors, $"대상 층: {floors}");
        }
        if (quest.RequiresNight) DrawChip(ref x, row.y + 4f, HudIconKind.Night, new Color(.55f, .75f, 1f), "심야", "심야 조건");
        if (quest.RequiresFoundInRaid) DrawChip(ref x, row.y + 4f, HudIconKind.FoundInRaid, new Color(.35f, 1f, .75f), "인레이드", "인레이드 아이템만 인정");
        if (quest.TickLimit > 0) DrawChip(ref x, row.y + 4f, HudIconKind.Timer, new Color(1f, .72f, .2f), $"{quest.TickLimit}T", $"{quest.TickLimit} Tick 이내");
        if (quest.RequiresBossKill && quest.Type != QuestObjectiveType.BossKill)
            DrawChip(ref x, row.y + 4f, HudIconKind.Boss, new Color(1f, .35f, .3f), "보스", "보스 처치 필요");
    }

    public static void DrawRewards(QuestDefinition quest)
    {
        if (quest == null) return;
        Rect row = GUILayoutUtility.GetRect(10f, Height, GUILayout.ExpandWidth(true));
        float x = row.x + 4f;
        if (quest.RewardReputation > 0)
            DrawChip(ref x, row.y + 4f, HudIconKind.Reputation, new Color(.5f, .8f, 1f), $"+{quest.RewardReputation}", $"우호도 +{quest.RewardReputation}");
        if (quest.RewardGold > 0)
            DrawChip(ref x, row.y + 4f, HudIconKind.Gold, new Color(1f, .78f, .2f), $"{quest.RewardGold}G", $"Gold +{quest.RewardGold}");
        if (!string.IsNullOrEmpty(quest.RewardItemId) && quest.RewardItemCount > 0)
            DrawChip(ref x, row.y + 4f, HudIconKind.Loot, new Color(.8f, .5f, 1f), $"{quest.RewardItemCount}개", $"아이템 보상: {quest.RewardItemId} ×{quest.RewardItemCount}");
    }

    private static HudIconKind ObjectiveIcon(QuestObjectiveType type)
    {
        switch (type)
        {
            case QuestObjectiveType.Delivery: return HudIconKind.Delivery;
            case QuestObjectiveType.Kill: return HudIconKind.Kill;
            case QuestObjectiveType.EliteKill: return HudIconKind.Elite;
            case QuestObjectiveType.BossKill: return HudIconKind.Boss;
            case QuestObjectiveType.NightEscape: return HudIconKind.Night;
            case QuestObjectiveType.TimedEscape: return HudIconKind.Timer;
            case QuestObjectiveType.RarityObtain:
            case QuestObjectiveType.Carry:
            case QuestObjectiveType.CarryCount: return HudIconKind.Loot;
            default: return HudIconKind.Exit;
        }
    }

    private static string ObjectiveLabel(QuestDefinition quest, QuestRuntimeState.ActiveQuestState state)
    {
        if (state != null && state.ObjectiveReady) return "완료";
        int target = Mathf.Max(1, quest.TargetCount);
        if (state != null && (quest.Cumulative || target > 1)) return $"{state.Progress}/{target}";
        switch (quest.Type)
        {
            case QuestObjectiveType.Delivery: return $"납품 ×{target}";
            case QuestObjectiveType.Kill: return $"처치 ×{target}";
            case QuestObjectiveType.EliteKill: return $"엘리트 ×{target}";
            case QuestObjectiveType.BossKill: return $"보스 ×{target}";
            case QuestObjectiveType.CarryCount: return $"소지 ×{target}";
            default: return "목표";
        }
    }

    private static void DrawChip(ref float x, float y, HudIconKind icon, Color color, string label, string tooltip)
    {
        GUIContent content = new GUIContent(label);
        float textWidth = Mathf.Min(100f, GUI.skin.label.CalcSize(content).x + 7f);
        Rect iconRect = new Rect(x, y, IconSize, IconSize);
        HudIconDrawing.Draw(iconRect, icon, color);
        Rect textRect = new Rect(iconRect.xMax + 3f, y, textWidth, IconSize);
        GUI.Label(textRect, content);
        Rect hit = new Rect(iconRect.x, y, IconSize + 3f + textWidth, IconSize);
        HudIconDrawing.DrawTooltip(hit, tooltip);
        x = hit.xMax + Gap;
    }
}
