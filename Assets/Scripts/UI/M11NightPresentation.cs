using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// 황혼·심야의 표시만 담당한다. 시간 상태는 DungeonClock, 수치는 m11_time.csv가 소유한다.
public sealed class M11NightPresentation : MonoBehaviour
{
    private DungeonClock clock;
    private readonly Dictionary<Tilemap, Color> tilemapColors = new Dictionary<Tilemap, Color>();
    private float blackoutAlpha;
    private string centerMessage;
    private LineRenderer wave;
    private bool transitionRunning;

    private void Start()
    {
        clock = FindFirstObjectByType<DungeonClock>();
        if (clock == null) return;
        clock.OnClockChanged += HandleClockChanged;
        clock.OnNightStarted += HandleNightStarted;
        ApplyPersistentState();
        if (clock.IsNight && M11EclipseState.AltarEnabled && ExpeditionSession.CurrentFloor == 1)
            HandleNightStarted();
    }

    private void OnDestroy()
    {
        if (clock != null)
        {
            clock.OnClockChanged -= HandleClockChanged;
            clock.OnNightStarted -= HandleNightStarted;
        }
        foreach (var pair in tilemapColors) if (pair.Key != null) pair.Key.color = pair.Value;
        if (wave != null) Destroy(wave.gameObject);
    }

    private void HandleClockChanged(float _) { if (!transitionRunning) ApplyPersistentState(); }
    private void HandleNightStarted()
    {
        if (!transitionRunning) StartCoroutine(PlayNightEntry());
    }

    private void ApplyPersistentState()
    {
        if (clock == null) return;
        float strength = 0f;
        if (clock.IsNight) strength = M11TimeConfig.NightWorldTintStrength;
        else if (clock.ElapsedTicks >= M11TimeConfig.TwilightStartTicks)
        {
            float span = Mathf.Max(1f, M11TimeConfig.NightStartTicks - M11TimeConfig.TwilightStartTicks);
            strength = Mathf.Clamp01((clock.ElapsedTicks - M11TimeConfig.TwilightStartTicks) / span)
                * M11TimeConfig.TwilightMaxStrength;
        }

        Tilemap playerFloor = PlayerTurnActor.Instance != null ? PlayerTurnActor.Instance.FloorTilemap : null;
        Transform floorRoot = playerFloor != null ? playerFloor.transform.parent : null;
        if (floorRoot != null)
        {
            foreach (Tilemap tilemap in floorRoot.GetComponentsInChildren<Tilemap>(true))
            {
                if (tilemap == null || tilemap.name.IndexOf("Fog", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (!tilemapColors.ContainsKey(tilemap)) tilemapColors[tilemap] = tilemap.color;
                Color original = tilemapColors[tilemap];
                Color seasonal = original * M12SeasonState.Active.Tint;
                M12SeasonFloorEffects effects = FindFirstObjectByType<M12SeasonFloorEffects>();
                if (effects != null && effects.IsRaining) seasonal = Color.Lerp(seasonal, new Color(0.16f, 0.28f, 0.5f, seasonal.a), 0.18f);
                Color tinted = Color.Lerp(seasonal, M11TimeConfig.TwilightWorldTint, strength);
                tinted.a = original.a;
                tilemap.color = tinted;
            }
        }
        FogOfWarController.Instance?.SetNightDarkness(clock.IsNight);
    }

    private IEnumerator PlayNightEntry()
    {
        transitionRunning = true;
        float duration = Mathf.Max(0.01f, M11TimeConfig.NightBlackoutSeconds);
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            blackoutAlpha = Mathf.Sin(Mathf.Clamp01(t / duration) * Mathf.PI);
            yield return null;
        }
        blackoutAlpha = 0f;
        yield return PlayWave();
        centerMessage = M11TimeConfig.NightEntryMessage;
        yield return new WaitForSecondsRealtime(M11TimeConfig.NightMessageSeconds);
        centerMessage = null;
        transitionRunning = false;
        ApplyPersistentState();
    }

    private IEnumerator PlayWave()
    {
        GameObject go = new GameObject("M11NightEntryWave", typeof(LineRenderer));
        wave = go.GetComponent<LineRenderer>();
        wave.loop = true;
        wave.positionCount = 65;
        wave.useWorldSpace = true;
        wave.startWidth = wave.endWidth = 0.08f;
        wave.material = new Material(Shader.Find("Sprites/Default"));
        wave.startColor = wave.endColor = new Color(0.22f, 0.74f, 0.97f, 0.9f);
        wave.sortingOrder = 40;
        float duration = Mathf.Max(0.01f, M11TimeConfig.NightWaveSeconds);
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            Vector3 center = PlayerTurnActor.Instance != null ? PlayerTurnActor.Instance.transform.position : Vector3.zero;
            float p = Mathf.Clamp01(t / duration);
            float radius = M11TimeConfig.NightWaveRadius * p;
            Color color = wave.startColor; color.a = 1f - p; wave.startColor = wave.endColor = color;
            for (int i = 0; i < 65; i++)
            {
                float angle = i / 64f * Mathf.PI * 2f;
                wave.SetPosition(i, center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius);
            }
            yield return null;
        }
        Destroy(go);
        wave = null;
    }

    private void OnGUI()
    {
        M12SeasonFloorEffects rain = FindFirstObjectByType<M12SeasonFloorEffects>();
        if (rain != null && rain.IsRaining)
        {
            Color oldRain = GUI.color;
            GUI.color = new Color(0.52f, 0.72f, 1f, 0.20f);
            float offset = (Time.unscaledTime * 180f) % 42f;
            for (float x = -Screen.height; x < Screen.width; x += 42f)
                GUI.DrawTexture(new Rect(x + offset, 0f, 2f, Screen.height), Texture2D.whiteTexture);
            GUI.color = oldRain;
        }
        if (blackoutAlpha > 0f)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0.05f, blackoutAlpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
        if (!string.IsNullOrEmpty(centerMessage))
        {
            GUIStyle style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 30 };
            style.normal.textColor = new Color(0.55f, 0.82f, 1f, 1f);
            GUI.Label(new Rect(0f, Screen.height * 0.40f, Screen.width, 50f), centerMessage, style);
        }
    }
}
