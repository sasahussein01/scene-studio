using System.Collections.Generic;
using UnityEngine;

public static class IconGen
{
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    public static Sprite Get(string kind)
    {
        Sprite s;
        if (cache.TryGetValue(kind, out s)) return s;
        s = Build(kind);
        cache[kind] = s;
        return s;
    }

    const int N = 96;

    static Sprite Build(string kind)
    {
        var px = new Color[N * N];
        for (int i = 0; i < px.Length; i++) px[i] = new Color(1f, 1f, 1f, 0f);
        var c = Color.white;
        switch (kind)
        {
            case "cube":
                Iso(px, 30, 46, 18, 12, c);
                break;
            case "sphere":
                Ellipse(px, 48, 48, 30, 30, c);
                Ellipse(px, 48, 48, 30, 11, c);
                break;
            case "cylinder":
                Ellipse(px, 48, 68, 26, 10, c);
                Ellipse(px, 48, 28, 26, 10, c);
                Line(px, 22, 28, 22, 68, c);
                Line(px, 74, 28, 74, 68, c);
                break;
            case "plane":
                Line(px, 18, 40, 48, 24, c);
                Line(px, 48, 24, 78, 40, c);
                Line(px, 78, 40, 48, 58, c);
                Line(px, 48, 58, 18, 40, c);
                Line(px, 33, 32, 63, 48, c);
                Line(px, 33, 49, 63, 33, c);
                break;
            case "pyramid":
                Line(px, 48, 18, 16, 62, c);
                Line(px, 48, 18, 80, 62, c);
                Line(px, 48, 18, 48, 74, c);
                Line(px, 16, 62, 48, 74, c);
                Line(px, 80, 62, 48, 74, c);
                break;
            case "torus":
                Ellipse(px, 48, 48, 32, 20, c);
                Ellipse(px, 48, 48, 14, 8, c);
                break;
        }
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
    }

    static void Iso(Color[] px, int cx, int cy, int hw, int hh, Color c)
    {
        // isometric cube: top diamond + left/right faces
        Line(px, cx, cy - hh, cx + hw, cy, c);
        Line(px, cx + hw, cy, cx, cy + hh, c);
        Line(px, cx, cy + hh, cx - hw, cy, c);
        Line(px, cx - hw, cy, cx, cy - hh, c);
        Line(px, cx - hw, cy, cx - hw, cy + 26, c);
        Line(px, cx + hw, cy, cx + hw, cy + 26, c);
        Line(px, cx, cy + hh, cx, cy + hh + 26, c);
        Line(px, cx - hw, cy + 26, cx, cy + hh + 26, c);
        Line(px, cx + hw, cy + 26, cx, cy + hh + 26, c);
    }

    static void Ellipse(Color[] px, int cx, int cy, int rx, int ry, Color c)
    {
        int prev = -1;
        for (int i = 0; i <= 64; i++)
        {
            float a = i / 64f * Mathf.PI * 2f;
            int x = cx + Mathf.RoundToInt(Mathf.Cos(a) * rx);
            int y = cy + Mathf.RoundToInt(Mathf.Sin(a) * ry);
            if (prev >= 0) Line(px, lastX, lastY, x, y, c);
            lastX = x; lastY = y; prev = i;
        }
    }

    static int lastX, lastY;

    static void Line(Color[] px, int x0, int y0, int x1, int y1, Color c)
    {
        int dx = Mathf.Abs(x1 - x0), dy = Mathf.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1;
        int err = dx - dy;
        while (true)
        {
            Put(px, x0, y0, c);
            if (x0 == x1 && y0 == y1) break;
            int e2 = err * 2;
            if (e2 > -dy) { err -= dy; x0 += sx; }
            if (e2 < dx) { err += dx; y0 += sy; }
        }
    }

    static void Put(Color[] px, int x, int y, Color c)
    {
        for (int ox = -1; ox <= 1; ox++)
            for (int oy = -1; oy <= 1; oy++)
            {
                int xx = x + ox, yy = y + oy;
                if (xx < 0 || yy < 0 || xx >= N || yy >= N) continue;
                px[yy * N + xx] = c;
            }
    }
}
