using System.Collections;
using UnityEngine;

// 보스 광역 발동 범위를 한 번 번쩍이고 기존 CameraFollow에 짧은 흔들림만 요청한다.
// 임시 GameObject가 자기 수명을 관리하므로 별도 Canvas나 전역 상태를 만들지 않는다.
public static class BossAoeImpactVfx
{
    public static void Spawn(Vector3 worldPosition, bool cross, int crossRadius)
    {
        var effect = new GameObject("BossAoeImpactVfx");
        effect.transform.position = worldPosition;
        if (cross)
        {
            int diameter = Mathf.Max(1, crossRadius * 2 + 1);
            CreateFlash(effect.transform, "Horizontal", new Vector3(diameter, 1f, 1f));
            CreateFlash(effect.transform, "Vertical", new Vector3(1f, diameter, 1f));
        }
        else
        {
            CreateFlash(effect.transform, "Area", new Vector3(5f, 5f, 1f));
        }
        effect.AddComponent<Runner>().Play(M10DungeonConfig.BossAoeVfxSeconds);

        Camera camera = Camera.main;
        CameraFollow follow = camera != null ? camera.GetComponent<CameraFollow>() : null;
        follow?.PlayShake(M10DungeonConfig.BossAoeShakeStrength, M10DungeonConfig.BossAoeShakeSeconds);
    }

    private static void CreateFlash(Transform parent, string suffix, Vector3 scale)
    {
        var flash = new GameObject($"Flash_{suffix}", typeof(SpriteRenderer));
        flash.transform.SetParent(parent, false);
        flash.transform.localScale = scale;
        var renderer = flash.GetComponent<SpriteRenderer>();
        renderer.sprite = ProceduralSprite.GetWhiteSpriteCenterPivot();
        renderer.color = M10DungeonConfig.BossAoeFlashColor;
        renderer.sortingOrder = 205;
    }

    private sealed class Runner : MonoBehaviour
    {
        public void Play(float duration) => StartCoroutine(Fade(duration));

        private IEnumerator Fade(float duration)
        {
            SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
            Color[] startColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++) startColors[i] = renderers[i].color;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(elapsed / duration);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Color color = startColors[i];
                    color.a = Mathf.Lerp(startColors[i].a, 0f, progress);
                    renderers[i].color = color;
                }
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
