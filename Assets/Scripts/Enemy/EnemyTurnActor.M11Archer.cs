using System.Collections;
using UnityEngine;

public partial class EnemyTurnActor
{
    private const float ArcherBowScale = 0.6f;
    private const float ArcherBowOffsetX = 0.22f;
    private const float ArcherBowOffsetY = 0.02f;
    private const float ArcherBowDepth = -0.03f;
    private static readonly Color ArcherAimValidColor = new Color(1f, 0.15f, 0.15f, 0.85f);
    private static readonly Color ArcherAimInvalidColor = new Color(0.58f, 0.62f, 0.68f, 0.82f);
    // 사용자 결정 전환점: false면 조준 완료 후 벽 뒤로 숨더라도 사거리 안에서는 명중한다.
    private const bool ArcherShotRequiresLineOfSight = true;

    private GameObject archerBow;
    private SpriteRenderer archerBowRenderer;
    private GameObject archerAimLine;
    private bool archerAiming;

    private bool IsArcher => string.Equals(m10Definition?.AttackType, "ranged", System.StringComparison.OrdinalIgnoreCase);

    private void ConfigureArcherVisual()
    {
        if (!IsArcher || archerBow != null) return;
        Sprite sprite = FirstArcherSprite(Resources.Load<SpriteFrameSet>("Data/M11ArcherBow"));
        if (sprite == null) return;
        archerBow = new GameObject("ArcherBow", typeof(SpriteRenderer));
        archerBow.transform.SetParent(transform, false);
        archerBow.transform.localScale = Vector3.one * ArcherBowScale;
        archerBow.transform.localPosition = new Vector3(ArcherBowOffsetX, ArcherBowOffsetY, ArcherBowDepth);
        archerBowRenderer = archerBow.GetComponent<SpriteRenderer>();
        archerBowRenderer.sprite = sprite;
        archerBowRenderer.sortingOrder = (spriteRenderer?.sortingOrder ?? 0) + 1;
    }

    private void SetArcherVisible(bool visible)
    {
        if (archerBowRenderer != null)
        {
            archerBowRenderer.enabled = visible;
            archerBowRenderer.flipX = spriteRenderer != null && spriteRenderer.flipX;
            archerBow.transform.localPosition = new Vector3(
                archerBowRenderer.flipX ? -ArcherBowOffsetX : ArcherBowOffsetX,
                ArcherBowOffsetY,
                ArcherBowDepth);
        }
        // 몸체가 심야 은폐 상태여도 이미 조준을 시작한 선은 회피 가능성을 위해 유지한다.
        if (archerAimLine != null) archerAimLine.SetActive(archerAiming);
    }

    private bool RunArcherTurn()
    {
        if (!IsArcher) return false;
        PlayerTurnActor player = PlayerTurnActor.Instance;
        if (player == null || player.FloorTilemap != floorTilemap) { ClearArcherAim(); return false; }
        Vector3Int delta = player.CurrentCell - currentCell;
        int distance = Mathf.Abs(delta.x) + Mathf.Abs(delta.y);
        if (archerAiming)
        {
            bool hit = CanArcherShotHit(player, out bool inRange, out _);
            ClearArcherAim();
            if (hit) { FireArcherShot(player); return true; }

            string reason = !inRange ? "사거리 밖" : "시야 차단";
            CombatFeedback.AddLine($"궁수 화살 회피 ({reason})");
            Debug.Log($"[Archer] {name}: 화살 발사 취소 — {reason}");
            TickManager.Instance.CompleteTurn(this, TickCost.Attack, "ArcherShotMiss");
            return true;
        }

        if (distance == 1)
        {
            ClearArcherAim();
            catalogAnimation?.PlayAttackOnce();
            int damage = Mathf.Max(1, Mathf.RoundToInt(attackPower * m10Definition.MeleeDamagePercent / 100f));
            player.TakeDamage(damage, m10Definition.Id, "궁수 근접");
            TickManager.Instance.CompleteTurn(this, TickCost.Attack, "ArcherMelee");
            return true;
        }

        if (distance <= m10Definition.Range && IsStraight(delta)
            && LineOfSight.HasLineOfSight(currentCell, player.CurrentCell, wallsTilemap))
        {
            archerAiming = true;
            CreateArcherAimLine(player.CurrentCell);
            TickManager.Instance.CompleteTurn(this, TickCost.Attack, "ArcherAim");
            Debug.Log($"[Archer] {name}: {player.CurrentCell} 조준 — 다음 행동에 발사");
            return true;
        }
        return false;
    }

    private static bool IsStraight(Vector3Int delta) => (delta.x == 0) != (delta.y == 0);

    private void FireArcherShot(PlayerTurnActor player)
    {
        catalogAnimation?.PlayAttackOnce();
        int damage = Mathf.Max(1, Mathf.RoundToInt(attackPower * m10Definition.RangedDamagePercent / 100f));
        StartCoroutine(AnimateArcherArrow(floorTilemap.GetCellCenterWorld(player.CurrentCell)));
        player.TakeDamage(damage, m10Definition.Id, "궁수 화살 명중");
        TickManager.Instance.CompleteTurn(this, TickCost.Attack, "ArcherShot");
    }

    private IEnumerator AnimateArcherArrow(Vector3 target)
    {
        Sprite sprite = FirstArcherSprite(Resources.Load<SpriteFrameSet>("Data/M11ArcherArrow"));
        if (sprite == null) yield break;
        var arrow = new GameObject("ArcherArrow", typeof(SpriteRenderer));
        SpriteRenderer renderer = arrow.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = (spriteRenderer?.sortingOrder ?? 0) + 2;
        Vector3 start = transform.position;
        Vector3 direction = target - start;
        // weapon_arrow 원본은 위쪽(+Y)을 바라본다. Atan2의 기준축(+X)과 90도 차이를 보정해
        // 상하좌우 어느 방향으로 발사해도 화살촉이 실제 진행 방향을 향하게 한다.
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        arrow.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        const float duration = 0.2f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            arrow.transform.position = Vector3.Lerp(start, target, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        Destroy(arrow);
    }

    private void CreateArcherAimLine(Vector3Int targetCell)
    {
        ClearAimVisual();
        archerAimLine = new GameObject("ArcherAimLine", typeof(LineRenderer));
        LineRenderer line = archerAimLine.GetComponent<LineRenderer>();
        line.positionCount = 2;
        line.useWorldSpace = true;
        line.startWidth = line.endWidth = 0.05f;
        line.material = new Material(Shader.Find("Sprites/Default"));
        line.startColor = line.endColor = ArcherAimValidColor;
        line.sortingOrder = 20;
        line.SetPosition(0, floorTilemap.GetCellCenterWorld(currentCell));
        line.SetPosition(1, floorTilemap.GetCellCenterWorld(targetCell));
    }

    private void UpdateArcherAimLine()
    {
        if (!archerAiming || archerAimLine == null || floorTilemap == null) return;
        PlayerTurnActor player = PlayerTurnActor.Instance;
        if (player == null || player.FloorTilemap != floorTilemap) return;
        LineRenderer line = archerAimLine.GetComponent<LineRenderer>();
        if (line == null) return;
        line.SetPosition(0, floorTilemap.GetCellCenterWorld(currentCell));
        line.SetPosition(1, floorTilemap.GetCellCenterWorld(player.CurrentCell));
        Color color = CanArcherShotHit(player, out _, out _)
            ? ArcherAimValidColor
            : ArcherAimInvalidColor;
        line.startColor = line.endColor = color;
    }

    private bool CanArcherShotHit(PlayerTurnActor player, out bool inRange, out bool hasLineOfSight)
    {
        Vector3Int delta = player.CurrentCell - currentCell;
        int distance = Mathf.Abs(delta.x) + Mathf.Abs(delta.y);
        inRange = distance <= m10Definition.Range;
        hasLineOfSight = !ArcherShotRequiresLineOfSight
            || LineOfSight.HasLineOfSight(currentCell, player.CurrentCell, wallsTilemap);
        return inRange && hasLineOfSight;
    }

    private void ClearArcherAim()
    {
        archerAiming = false;
        ClearAimVisual();
    }

    private void ClearAimVisual()
    {
        if (archerAimLine != null) Destroy(archerAimLine);
        archerAimLine = null;
    }

    private static Sprite FirstArcherSprite(SpriteFrameSet set)
    {
        if (set?.states == null) return null;
        foreach (SpriteFrameSet.StateFrames state in set.states)
            if (state?.frames != null && state.frames.Count > 0) return state.frames[0];
        return null;
    }
}
