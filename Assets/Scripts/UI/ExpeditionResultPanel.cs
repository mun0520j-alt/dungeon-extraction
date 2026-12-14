using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// M1용 임시 영지/결과 화면. 영지에서는 TickManager를 만들지 않아 시간이 흐르지 않는다.
public sealed class ExpeditionResultPanel : MonoBehaviour
{
    private RectTransform panelRect;
    private Button startButton;
    private Text startLabel;
    private GameObject eclipseWarningRoot;
    private Text eclipseSuppressLabel;
    private bool suppressEclipseWarning;

    private void Start()
    {
        Build();
        LootRuntimeState.Changed += RefreshStartButton;
        if (GetComponent<BaseCampManagementPanel>() == null) gameObject.AddComponent<BaseCampManagementPanel>();
        if (GetComponent<BaseCampGridPanel>() == null) gameObject.AddComponent<BaseCampGridPanel>();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (GetComponent<ExpeditionDebugCommands>() == null) gameObject.AddComponent<ExpeditionDebugCommands>();
#endif
    }

    private void OnDestroy() => LootRuntimeState.Changed -= RefreshStartButton;

    private void Build()
    {
        Transform root = ScreenSpaceCanvasProvider.GetOrCreateHudRoot();

        var panel = CreateUiObject("M1ResultPanel", root);
        var panelImage = panel.AddComponent<Image>();
        panelImage.color = new Color(0.04f, 0.05f, 0.08f, 0.96f);
        panelRect = panel.GetComponent<RectTransform>();
        ApplyLayout();

        string body;
        var result = ExpeditionSession.LastResult;
        if (result == null)
        {
            body = "원정 준비\n\n1층부터 3층까지 내려가 탈출하세요.";
        }
        else
        {
            string resultName = result.Result == ExpeditionResult.Escaped ? "생환"
                : result.Result == ExpeditionResult.Dead ? "사망" : "MIA";
            body = $"원정 결과: {resultName}\n\n경과 Tick: {result.ElapsedTicks:0}\n도달 층: {result.ReachedFloor}층";
        }

        string recoveryNotice = M5SaveService.ConsumeRecoveryNotice();
        if (!string.IsNullOrEmpty(recoveryNotice)) body = recoveryNotice + "\n\n" + body;

        var textGo = CreateUiObject("ResultText", panel.transform);
        var text = textGo.AddComponent<Text>();
        text.font = HudFont.GetDefault();
        text.fontSize = 25;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.text = body;
        var textRect = textGo.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0.08f, 0.25f);
        textRect.anchorMax = new Vector2(0.92f, 0.92f);
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;

        var buttonGo = CreateUiObject("StartExpeditionButton", panel.transform);
        var buttonImage = buttonGo.AddComponent<Image>();
        buttonImage.color = new Color(0.18f, 0.48f, 0.28f, 1f);
        startButton = buttonGo.AddComponent<Button>();
        startButton.targetGraphic = buttonImage;
        startButton.onClick.AddListener(StartExpedition);
        var buttonRect = buttonGo.GetComponent<RectTransform>();
        buttonRect.anchorMin = new Vector2(0.3f, 0.08f);
        buttonRect.anchorMax = new Vector2(0.7f, 0.22f);
        buttonRect.offsetMin = buttonRect.offsetMax = Vector2.zero;

        var labelGo = CreateUiObject("Label", buttonGo.transform);
        startLabel = labelGo.AddComponent<Text>();
        startLabel.font = HudFont.GetDefault();
        startLabel.fontSize = 28;
        startLabel.alignment = TextAnchor.MiddleCenter;
        startLabel.color = Color.white;
        startLabel.text = result == null ? "출격" : "다시 출격";
        var labelRect = labelGo.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
        BuildEclipseWarning(root);
        RefreshStartButton();
    }

    private void Update() => ApplyLayout();

    private void ApplyLayout()
    {
        if (panelRect != null) BaseCampLayout.ApplyTo(panelRect, BaseCampLayout.Calculate().Expedition);
    }

    private static GameObject CreateUiObject(string objectName, Transform parent)
    {
        var go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private void StartExpedition()
    {
        if (!LootRuntimeState.CanStartExpedition) return;
        if (M11EclipseState.ShouldWarnBeforeDeparture)
        {
            suppressEclipseWarning = false;
            RefreshSuppressLabel();
            eclipseWarningRoot.SetActive(true);
            eclipseWarningRoot.transform.SetAsLastSibling();
            return;
        }
        BeginExpedition();
    }

    private static void BeginExpedition()
    {
        LootRuntimeState.CancelSaleBasket();
        ExpeditionSession.BeginNewRun();
        // BeginNewRun의 기본 장비·원정 한정 포션 지급이 Changed 자동 저장을 발생시킨다.
        // 따라서 모든 출격 초기화가 끝난 뒤 마지막에 진행 중 플래그를 기록해야 강제 종료 시 MIA로 복구된다.
        M5SaveService.PrepareForExpedition();
        SceneManager.LoadScene("InDungeon");
    }

    private void BuildEclipseWarning(Transform root)
    {
        eclipseWarningRoot = CreateUiObject("EclipseDepartureWarning", root);
        RectTransform overlayRect = eclipseWarningRoot.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = overlayRect.offsetMax = Vector2.zero;
        Image dim = eclipseWarningRoot.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.78f);

        GameObject dialog = CreateUiObject("Dialog", eclipseWarningRoot.transform);
        RectTransform dialogRect = dialog.GetComponent<RectTransform>();
        dialogRect.anchorMin = new Vector2(0.5f, 0.5f);
        dialogRect.anchorMax = new Vector2(0.5f, 0.5f);
        dialogRect.pivot = new Vector2(0.5f, 0.5f);
        dialogRect.sizeDelta = new Vector2(520f, 310f);
        Image dialogImage = dialog.AddComponent<Image>();
        dialogImage.color = new Color(0.08f, 0.09f, 0.16f, 0.98f);

        GameObject messageObject = CreateUiObject("Message", dialog.transform);
        RectTransform messageRect = messageObject.GetComponent<RectTransform>();
        messageRect.anchorMin = new Vector2(0.08f, 0.35f);
        messageRect.anchorMax = new Vector2(0.92f, 0.9f);
        messageRect.offsetMin = messageRect.offsetMax = Vector2.zero;
        Text message = messageObject.AddComponent<Text>();
        message.font = HudFont.GetDefault();
        message.fontSize = 22;
        message.alignment = TextAnchor.MiddleCenter;
        message.color = new Color(0.82f, 0.9f, 1f);
        message.text = "월식이 활성화되어 있습니다\n\n원정 시작부터 심야가 유지되며\n심야 몬스터와 심야 드롭 규칙이 적용됩니다.";

        Button suppressButton = CreateDialogButton(dialog.transform, "Suppress", new Vector2(0.12f, 0.21f), new Vector2(0.88f, 0.34f), out eclipseSuppressLabel);
        suppressButton.onClick.AddListener(() => { suppressEclipseWarning = !suppressEclipseWarning; RefreshSuppressLabel(); });

        Button cancelButton = CreateDialogButton(dialog.transform, "Cancel", new Vector2(0.1f, 0.05f), new Vector2(0.46f, 0.18f), out Text cancelLabel);
        cancelLabel.text = "취소";
        cancelButton.onClick.AddListener(() => eclipseWarningRoot.SetActive(false));

        Button departButton = CreateDialogButton(dialog.transform, "Depart", new Vector2(0.54f, 0.05f), new Vector2(0.9f, 0.18f), out Text departLabel);
        departLabel.text = "월식 원정 출격";
        departButton.onClick.AddListener(() =>
        {
            if (suppressEclipseWarning) M11EclipseState.SuppressDepartureWarningPermanently();
            eclipseWarningRoot.SetActive(false);
            BeginExpedition();
        });
        eclipseWarningRoot.SetActive(false);
    }

    private static Button CreateDialogButton(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, out Text label)
    {
        GameObject buttonObject = CreateUiObject(name, parent);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin; rect.anchorMax = anchorMax; rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image image = buttonObject.AddComponent<Image>();
        image.color = new Color(0.18f, 0.34f, 0.48f, 1f);
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        GameObject labelObject = CreateUiObject("Label", buttonObject.transform);
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero; labelRect.anchorMax = Vector2.one; labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
        label = labelObject.AddComponent<Text>();
        label.font = HudFont.GetDefault(); label.fontSize = 18; label.alignment = TextAnchor.MiddleCenter; label.color = Color.white;
        return button;
    }

    private void RefreshSuppressLabel()
    {
        if (eclipseSuppressLabel != null)
            eclipseSuppressLabel.text = suppressEclipseWarning ? "[✓] 이 경고 다시 보지 않기" : "[ ] 이 경고 다시 보지 않기";
    }

    private void RefreshStartButton()
    {
        if (startButton == null || startLabel == null) return;
        startButton.interactable = LootRuntimeState.CanStartExpedition;
        startLabel.text = LootRuntimeState.CanStartExpedition
            ? (ExpeditionSession.LastResult == null ? "출격" : "다시 출격")
            : "임시 보관함을 정리하세요";
        startLabel.fontSize = LootRuntimeState.CanStartExpedition ? 28 : 15;
    }
}
