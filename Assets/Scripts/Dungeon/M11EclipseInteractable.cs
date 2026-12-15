using UnityEngine;
using UnityEngine.Tilemaps;

public sealed class M11EclipseInteractable : MonoBehaviour
{
    public static M11EclipseInteractable ActiveFragment { get; private set; }
    public static bool HasActiveFragment => ActiveFragment != null;
    public static Vector3Int ActiveFragmentCell => ActiveFragment != null ? ActiveFragment.cell : default;

    private Tilemap floor;
    private Vector3Int cell;
    private bool fragment;
    private Vector3 baseScale;
    private SpriteRenderer coreRenderer;

    public static void Spawn(Tilemap targetFloor, Vector3Int targetCell, bool fragment)
    {
        var go = new GameObject(fragment ? "EclipseFragment" : "AltarKeeperNPC");
        go.AddComponent<M11EclipseInteractable>().Initialize(targetFloor, targetCell, fragment);
    }

    private void Initialize(Tilemap targetFloor, Vector3Int targetCell, bool isFragment)
    {
        floor = targetFloor;
        cell = targetCell;
        fragment = isFragment;
        if (fragment) ActiveFragment = this;
        transform.SetParent(floor.transform.parent, false);
        transform.position = floor.GetCellCenterWorld(cell);
        coreRenderer = gameObject.AddComponent<SpriteRenderer>();
        coreRenderer.sprite = ProceduralSprite.GetWhiteSpriteCenterPivot();
        coreRenderer.color = fragment ? new Color(0.78f, 0.42f, 1f, 1f) : Color.white;
        coreRenderer.sortingOrder = fragment ? 12 : 7;
        baseScale = fragment ? new Vector3(0.8f, 0.8f, 1f) : Vector3.one;
        transform.localScale = baseScale;

        if (fragment)
        {
            var glow = new GameObject("FragmentGlow", typeof(SpriteRenderer));
            glow.transform.SetParent(transform, false);
            glow.transform.localScale = new Vector3(1.55f, 1.55f, 1f);
            SpriteRenderer glowRenderer = glow.GetComponent<SpriteRenderer>();
            glowRenderer.sprite = ProceduralSprite.GetWhiteSpriteCenterPivot();
            glowRenderer.color = new Color(0.68f, 0.22f, 1f, 0.28f);
            glowRenderer.sortingOrder = 11;
        }
        else
        {
            ConfigureKeeperVisual();
            CreateKeeperNameplate();
        }

        Debug.Log($"[M11 Eclipse] {(fragment ? "월식의 파편" : "제단지기")} 표시 생성 — F{ExpeditionSession.CurrentFloor} {cell}");
    }

    private void ConfigureKeeperVisual()
    {
        M10EnemyVisualCatalog catalog = Resources.Load<M10EnemyVisualCatalog>("Data/M10EnemyVisualCatalog");
        M10EnemyVisualCatalog.Entry entry = catalog?.Find("wizzard_m");
        if (entry?.idleFrames == null || entry.idleFrames.Length == 0)
        {
            Debug.LogWarning("[M11 Eclipse] 제단지기 wizzard_m 스프라이트를 찾지 못해 임시 표시를 유지합니다.");
            coreRenderer.color = new Color(0.8f, 0.72f, 0.55f, 1f);
            baseScale = new Vector3(0.75f, 0.9f, 1f);
            transform.localScale = baseScale;
            return;
        }

        coreRenderer.sprite = entry.idleFrames[0];
        var animation = gameObject.AddComponent<M10SpriteAnimation>();
        animation.Configure(coreRenderer, entry.idleFrames, entry.idleFrames, null);
    }

    private void CreateKeeperNameplate()
    {
        var labelObject = new GameObject("AltarKeeperNameplate");
        labelObject.transform.SetParent(transform, false);
        labelObject.transform.localPosition = new Vector3(0f, 0.72f, -0.02f);
        var label = labelObject.AddComponent<TextMesh>();
        label.text = "제단지기";
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.fontSize = 48;
        label.characterSize = 0.035f;
        label.color = new Color(1f, 0.88f, 0.55f, 1f);
        labelObject.GetComponent<MeshRenderer>().sortingOrder = 20;
    }

    private void OnDestroy()
    {
        if (ActiveFragment == this) ActiveFragment = null;
    }

    private void Update()
    {
        if (fragment)
        {
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 4f) * 0.12f;
            transform.localScale = baseScale * pulse;
        }
        if (PauseMenuController.BlocksWorldInput || InventoryPanel.IsOpen || GroundLoot.IsSelectionOpen) return;
        PlayerTurnActor player = PlayerTurnActor.Instance;
        if (player == null || player.FloorTilemap != floor || !Input.GetKeyDown(KeyCode.E)) return;
        int distance = Mathf.Abs(player.CurrentCell.x - cell.x) + Mathf.Abs(player.CurrentCell.y - cell.y);
        if (distance > 1) return;
        if (fragment)
        {
            if (!player.TryPerformTimedAction(2f, "TakeEclipseFragment", () =>
            {
                M11EclipseState.AcquireFragment();
                Destroy(gameObject);
                return true;
            })) return;
        }
        else
        {
            M11EclipseState.AcceptQuest();
            Destroy(gameObject);
        }
    }

    private void OnGUI()
    {
        PlayerTurnActor player = PlayerTurnActor.Instance;
        if (player == null || player.FloorTilemap != floor) return;
        int distance = Mathf.Abs(player.CurrentCell.x - cell.x) + Mathf.Abs(player.CurrentCell.y - cell.y);
        if (distance > 1) return;
        GUI.Box(new Rect(Screen.width * 0.5f - 170f, Screen.height - 140f, 340f, 34f),
            fragment ? "E: 월식의 파편 획득 (2 Tick)" : "E: 제단지기 — 멈춰버린 밤 수락");
    }
}
