using System.Linq;
using UnityEngine;

// Q로 여는 진행 퀘스트 모달. 상태는 QuestRuntimeState가 소유하며 이 컴포넌트는 표시만 담당한다.
public sealed class M11QuestHUD : MonoBehaviour
{
    private static bool openState;
    private Vector2 scroll;
    private GUIStyle titleStyle;
    private GUIStyle merchantStyle;
    private GUIStyle questStyle;

    public static bool IsOpen => openState;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState() => openState = false;

    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Q)) return;
        if (openState) { openState = false; return; }
        if (PauseMenuController.BlocksForPauseMenu || PauseMenuController.DebugPanelOpen
            || InventoryPanel.IsOpen || LootingPanel.IsOpen || GroundLoot.IsSelectionOpen
            || MinimapController.IsFullMapOpen) return;
        openState = true;
    }

    public static bool CloseForEscape()
    {
        if (!openState) return false;
        openState = false;
        return true;
    }

    private void OnGUI()
    {
        if (!openState) return;
        EnsureStyles();
        Color oldColor = GUI.color;
        GUI.color = new Color(.025f, .04f, .065f, 1f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = oldColor;
        Rect panel = new Rect(Screen.width * .18f, Screen.height * .1f, Screen.width * .64f, Screen.height * .8f);
        GUILayout.BeginArea(panel, GUI.skin.window);
        GUILayout.BeginHorizontal();
        GUILayout.Label("현재 퀘스트", titleStyle);
        GUILayout.FlexibleSpace();
        GUILayout.Label("Q / Esc 닫기 · Tick 0");
        GUILayout.EndHorizontal();
        GUILayout.Space(8);
        scroll = GUILayout.BeginScrollView(scroll);
        QuestRuntimeState.ActiveQuestState[] states = QuestRuntimeState.ActiveQuests.ToArray();
        if (states.Length == 0) GUILayout.Label("진행 중인 퀘스트가 없습니다.", questStyle);
        foreach (M11MerchantDefinition merchant in M11MerchantDatabase.All)
        {
            QuestRuntimeState.ActiveQuestState[] merchantStates = states.Where(state =>
                QuestDefinitionDatabase.Find(state.QuestId)?.MerchantId == merchant.Id).ToArray();
            if (merchantStates.Length == 0) continue;
            GUILayout.Label(merchant.Name, merchantStyle);
            foreach (QuestRuntimeState.ActiveQuestState state in merchantStates) DrawQuest(state);
            GUILayout.Space(10);
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private void DrawQuest(QuestRuntimeState.ActiveQuestState state)
    {
        QuestDefinition quest = QuestDefinitionDatabase.Find(state.QuestId);
        if (quest == null) return;
        GUILayout.BeginVertical(GUI.skin.box);
        string status = state.ObjectiveReady ? "완료 — 영지에서 보상 수령" : quest.Cumulative ? $"{state.Progress}/{quest.TargetCount}" : "진행 중";
        GUILayout.Label($"{quest.Title}    [{status}]", questStyle);
        QuestIconPresenter.DrawObjective(quest, state);
        GUILayout.Label(quest.Description);
        QuestIconPresenter.DrawRewards(quest);
        GUILayout.EndVertical();
    }

    private void EnsureStyles()
    {
        titleStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
        merchantStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, normal = { textColor = new Color(.45f, .8f, 1f) } };
        questStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true, normal = { textColor = new Color(.92f, .94f, 1f) } };
    }
}
