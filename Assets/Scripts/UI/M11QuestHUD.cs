using System.Linq;
using UnityEngine;

// 진행 중 퀘스트의 던전 표시만 담당한다. 상태는 QuestRuntimeState가 소유한다.
public sealed class M11QuestHUD : MonoBehaviour
{
    private GUIStyle titleStyle;
    private GUIStyle lineStyle;

    private void OnGUI()
    {
        if (PauseMenuController.BlocksForPauseMenu || InventoryPanel.IsOpen || LootingPanel.IsOpen) return;
        QuestRuntimeState.ActiveQuestState[] states = QuestRuntimeState.ActiveQuests.Take(2).ToArray();
        if (states.Length == 0) return;
        EnsureStyles();
        Rect area = new Rect(18f, 150f, 330f, 112f);
        GUI.Box(area, GUIContent.none);
        GUILayout.BeginArea(new Rect(area.x + 10f, area.y + 7f, area.width - 20f, area.height - 14f));
        GUILayout.Label("진행 중 퀘스트", titleStyle);
        foreach (QuestRuntimeState.ActiveQuestState state in states)
        {
            QuestDefinition quest = QuestDefinitionDatabase.Find(state.QuestId);
            if (quest == null) continue;
            string progress = quest.Cumulative ? $" {state.Progress}/{quest.TargetCount}" : state.ObjectiveReady ? " [완료]" : string.Empty;
            GUILayout.Label($"• {quest.Title}{progress}", lineStyle);
        }
        int hidden = QuestRuntimeState.ActiveQuests.Count - states.Length;
        if (hidden > 0) GUILayout.Label($"외 {hidden}개", lineStyle);
        GUILayout.EndArea();
    }

    private void EnsureStyles()
    {
        titleStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
        lineStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 12, normal = { textColor = new Color(0.88f, 0.92f, 1f) } };
    }
}
