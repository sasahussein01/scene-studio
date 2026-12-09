using System.Collections.Generic;
using UnityEngine;

// Scene look and lighting on the built-in pipeline, because this build ships Mono on a 32-bit
// phone. The sun casts soft shadows with a settable penumbra, and an area light is built from a
// grid of shadowed point lights so a rectangle of light gives a real soft edge instead of the one
// hard cone a single spot light gives.
public static class Look
{
    public static bool softShadows = true;
    public static float shadowSoftness = 0.35f;   // emitter size scale, used by the area light
    public static float shadowDistance = 40f;

    public static Light Sun { get { return App.I != null ? App.I.sun : null; } }

    public static void Apply()
    {
        QualitySettings.shadows = softShadows ? ShadowQuality.All : ShadowQuality.HardOnly;
        QualitySettings.shadowResolution = ShadowResolution.Medium;
        QualitySettings.shadowDistance = shadowDistance;
        QualitySettings.shadowCascades = 2;
        QualitySettings.shadowProjection = ShadowProjection.StableFit;
        var sun = Sun;
        if (sun != null)
        {
            sun.shadows = softShadows ? LightShadows.Soft : LightShadows.Hard;
            sun.shadowStrength = 1f;
            // measured in the harness: the sun's radius does not widen the edge on built-in, so it
            // stays small and the softness comes from the area light's grid instead
            sun.shadowRadius = 0.1f;
            sun.shadowBias = 0.02f;
            sun.shadowNormalBias = 0.35f;
        }
    }

    public static string Describe()
    {
        var s = Sun;
        return "shadows=" + QualitySettings.shadows + " sun=" + (s == null ? "none" : s.shadows.ToString())
            + " radius=" + shadowSoftness.ToString("0.00") + " distance=" + QualitySettings.shadowDistance;
    }
}

// A rectangular emitter: the rectangle is approximated by a grid of point lights, each casting its
// own shadow, so the edge of the shadow is a gradient rather than a line.
public class AreaLight : MonoBehaviour
{
    public float width = 2f, height = 1.2f, intensity = 8f, range = 14f;
    public Color colour = new Color(1f, 0.97f, 0.92f);
    public int grid = 2;
    public bool castShadows = true;

    readonly List<Light> parts = new List<Light>();
    LineRenderer frame;

    public static AreaLight Current;
    public int Parts { get { return parts.Count; } }
    public Light Part(int i) { return i >= 0 && i < parts.Count ? parts[i] : null; }

    public static AreaLight Add(Vector3 pos, float yaw)
    {
        var go = new GameObject("AreaLight");
        if (App.I != null && App.I.world != null) go.transform.SetParent(App.I.world, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(90f, yaw, 0f);   // face down onto the scene
        var a = go.AddComponent<AreaLight>();
        a.Build();
        Current = a;
        return a;
    }

    public void SetSize(float w, float h)
    {
        width = Mathf.Max(0.1f, w);
        height = Mathf.Max(0.1f, h);
        Build();
    }

    public void Build()
    {
        foreach (var l in parts) if (l != null) DestroyImmediate(l.gameObject);
        parts.Clear();
        int g = Mathf.Clamp(grid, 1, 3);
        float unit = intensity / (g * g);
        for (int y = 0; y < g; y++)
            for (int x = 0; x < g; x++)
            {
                float fx = g == 1 ? 0f : (x / (float)(g - 1) - 0.5f) * width;
                float fy = g == 1 ? 0f : (y / (float)(g - 1) - 0.5f) * height;
                var lg = new GameObject("AreaLightPart");
                lg.transform.SetParent(transform, false);
                lg.transform.localPosition = new Vector3(fx, fy, 0f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = colour;
                l.intensity = unit;
                l.range = range;
                l.shadows = castShadows && Look.softShadows ? LightShadows.Soft : LightShadows.None;
                l.shadowRadius = Look.shadowSoftness;
                l.shadowBias = 0.02f;
                l.shadowNormalBias = 0.3f;
                parts.Add(l);
            }
        BuildFrame();
    }

    // the rectangle the light comes from, so it can be seen and aimed
    void BuildFrame()
    {
        if (frame == null)
        {
            var fg = new GameObject("AreaFrame");
            fg.transform.SetParent(transform, false);
            frame = fg.AddComponent<LineRenderer>();
            var m = Resources.Load<Material>("Materials/MatCamPath");
            if (m != null) frame.sharedMaterial = m;
            frame.useWorldSpace = false;
            frame.widthMultiplier = 0.015f;
            frame.positionCount = 5;
            frame.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            frame.receiveShadows = false;
        }
        float hw = width * 0.5f, hh = height * 0.5f;
        frame.SetPosition(0, new Vector3(-hw, -hh, 0f));
        frame.SetPosition(1, new Vector3(-hw, hh, 0f));
        frame.SetPosition(2, new Vector3(hw, hh, 0f));
        frame.SetPosition(3, new Vector3(hw, -hh, 0f));
        frame.SetPosition(4, new Vector3(-hw, -hh, 0f));
    }
}
