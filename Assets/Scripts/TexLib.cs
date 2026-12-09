using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Textures the editor can give you without a network or a file picker: eight patterns drawn in
// code, saved as real PNGs the first time they are used so a project keeps its texture on reload.
public static class TexLib
{
    public static readonly string[] Names = { "Checker", "Grid", "Bricks", "Wood", "Noise", "Gradient", "Dots", "Camo" };
    static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
    static readonly Dictionary<string, Sprite> thumbs = new Dictionary<string, Sprite>();

    const int N = 256;

    public static Texture2D Get(string name)
    {
        Texture2D t;
        if (cache.TryGetValue(name, out t) && t != null) return t;
        t = Build(name);
        cache[name] = t;
        return t;
    }

    public static Sprite Thumb(string name)
    {
        Sprite s;
        if (thumbs.TryGetValue(name, out s) && s != null) return s;
        var t = Get(name);
        s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
        thumbs[name] = s;
        return s;
    }

    public static string SaveToDisk(string name)
    {
        Io.Ensure();
        var dir = Path.Combine(Io.Root, "textures");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name.ToLowerInvariant() + ".png");
        if (!File.Exists(path))
        {
            var t = Get(name);
            File.WriteAllBytes(path, t.EncodeToPNG());
        }
        return path;
    }

    static Color32 C(float r, float g, float b) { return new Color32((byte)(r * 255), (byte)(g * 255), (byte)(b * 255), 255); }

    static Texture2D Build(string name)
    {
        var px = new Color32[N * N];
        var rnd = new System.Random(name.GetHashCode());
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                Color32 c = C(0.8f, 0.8f, 0.8f);
                switch (name)
                {
                    case "Checker":
                        c = ((x / 32 + y / 32) % 2 == 0) ? C(0.90f, 0.90f, 0.92f) : C(0.22f, 0.24f, 0.28f);
                        break;
                    case "Grid":
                    {
                        bool line = (x % 32 < 2) || (y % 32 < 2);
                        c = line ? C(0.18f, 0.55f, 0.85f) : C(0.93f, 0.94f, 0.96f);
                        break;
                    }
                    case "Bricks":
                    {
                        int row = y / 32;
                        int off = (row % 2) * 32;
                        bool mortar = (y % 32 < 3) || ((x + off) % 64 < 3);
                        float v = 0.55f + 0.10f * ((row * 7 + (x + off) / 64) % 3);
                        c = mortar ? C(0.88f, 0.87f, 0.84f) : C(v, v * 0.55f, v * 0.42f);
                        break;
                    }
                    case "Wood":
                    {
                        float grain = Mathf.Sin((x * 0.08f) + Mathf.Sin(y * 0.05f) * 2.2f) * 0.5f + 0.5f;
                        float v = 0.35f + grain * 0.28f;
                        c = C(v, v * 0.68f, v * 0.42f);
                        break;
                    }
                    case "Noise":
                    {
                        float v = 0.35f + 0.55f * (float)rnd.NextDouble();
                        c = C(v, v, v);
                        break;
                    }
                    case "Gradient":
                    {
                        float v = y / (float)N;
                        c = C(0.15f + v * 0.8f, 0.35f + v * 0.5f, 0.75f - v * 0.35f);
                        break;
                    }
                    case "Dots":
                    {
                        float dx = (x % 32) - 16f, dy = (y % 32) - 16f;
                        bool dot = dx * dx + dy * dy < 70f;
                        c = dot ? C(0.95f, 0.55f, 0.25f) : C(0.16f, 0.17f, 0.20f);
                        break;
                    }
                    case "Camo":
                    {
                        float n1 = Mathf.PerlinNoise(x * 0.03f, y * 0.03f);
                        float n2 = Mathf.PerlinNoise(x * 0.11f + 5f, y * 0.11f + 3f);
                        if (n1 > 0.58f) c = C(0.22f, 0.30f, 0.18f);
                        else if (n1 > 0.42f) c = C(0.35f, 0.40f, 0.24f);
                        else if (n2 > 0.55f) c = C(0.45f, 0.42f, 0.30f);
                        else c = C(0.28f, 0.34f, 0.22f);
                        break;
                    }
                }
                px[y * N + x] = c;
            }
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;
        return tex;
    }
}
