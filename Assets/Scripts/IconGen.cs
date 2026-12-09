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
            case "plus":
                Line(px, 28, 48, 68, 48, c);
                Line(px, 48, 28, 48, 68, c);
                break;
            case "gear":
                Ellipse(px, 48, 48, 15, 15, c);
                for (int i = 0; i < 8; i++)
                {
                    float a = i / 8f * Mathf.PI * 2f;
                    Line(px, 48 + Mathf.RoundToInt(Mathf.Cos(a) * 22), 48 + Mathf.RoundToInt(Mathf.Sin(a) * 22),
                        48 + Mathf.RoundToInt(Mathf.Cos(a) * 32), 48 + Mathf.RoundToInt(Mathf.Sin(a) * 32), c);
                }
                break;
            case "chevron":
                Line(px, 38, 32, 58, 48, c);
                Line(px, 58, 48, 38, 64, c);
                break;
            case "chevron_back":
                Line(px, 58, 32, 38, 48, c);
                Line(px, 38, 48, 58, 64, c);
                break;
            case "square":
                Box(px, 48, 48, 19, 19, c);
                break;
            case "menu":
                Line(px, 24, 34, 72, 34, c);
                Line(px, 24, 48, 72, 48, c);
                Line(px, 24, 62, 72, 62, c);
                break;
            case "home":
                Line(px, 22, 48, 48, 26, c);
                Line(px, 48, 26, 74, 48, c);
                Box(px, 48, 58, 15, 12, c);
                break;
            case "refresh":
                Ellipse(px, 48, 48, 25, 25, c);
                Line(px, 66, 30, 74, 44, c);
                Line(px, 74, 44, 58, 44, c);
                break;
            case "export":
                Box(px, 48, 40, 20, 13, c);
                Line(px, 48, 20, 48, 62, c);
                Line(px, 38, 32, 48, 20, c);
                Line(px, 58, 32, 48, 20, c);
                break;
            case "grid":
                Box(px, 37, 37, 10, 10, c);
                Box(px, 59, 37, 10, 10, c);
                Box(px, 37, 59, 10, 10, c);
                Box(px, 59, 59, 10, 10, c);
                break;
            case "undo":
                Line(px, 70, 34, 44, 34, c);
                Line(px, 44, 34, 44, 60, c);
                Line(px, 36, 42, 44, 34, c);
                Line(px, 52, 42, 44, 34, c);
                break;
            case "redo":
                Line(px, 26, 34, 52, 34, c);
                Line(px, 52, 34, 52, 60, c);
                Line(px, 60, 42, 52, 34, c);
                Line(px, 44, 42, 52, 34, c);
                break;
            case "move":
                Line(px, 48, 20, 48, 76, c);
                Line(px, 20, 48, 76, 48, c);
                Line(px, 40, 28, 48, 20, c); Line(px, 56, 28, 48, 20, c);
                Line(px, 40, 68, 48, 76, c); Line(px, 56, 68, 48, 76, c);
                Line(px, 28, 40, 20, 48, c); Line(px, 28, 56, 20, 48, c);
                Line(px, 68, 40, 76, 48, c); Line(px, 68, 56, 76, 48, c);
                break;
            case "rotate":
                Ellipse(px, 48, 48, 25, 25, c);
                Line(px, 62, 26, 74, 40, c);
                Line(px, 74, 40, 58, 42, c);
                break;
            case "scale":
                Box(px, 38, 38, 16, 16, c);
                Line(px, 52, 52, 74, 74, c);
                Line(px, 62, 74, 74, 74, c);
                Line(px, 74, 62, 74, 74, c);
                break;
            case "material":
                Ellipse(px, 48, 48, 27, 27, c);
                Ellipse(px, 40, 40, 5, 5, c);
                Ellipse(px, 58, 44, 5, 5, c);
                Ellipse(px, 46, 60, 5, 5, c);
                break;
            case "copy":
                Box(px, 38, 60, 16, 16, c);
                Box(px, 58, 38, 16, 16, c);
                break;
            case "hide":
                Ellipse(px, 48, 48, 29, 17, c);
                Ellipse(px, 48, 48, 9, 9, c);
                break;
            case "delete":
                Line(px, 28, 36, 68, 36, c);
                Box(px, 48, 56, 14, 16, c);
                Line(px, 40, 30, 56, 30, c);
                break;
            case "group":
                Box(px, 36, 48, 13, 13, c);
                Box(px, 60, 48, 13, 13, c);
                break;
            case "pivot":
                Ellipse(px, 48, 48, 9, 9, c);
                Line(px, 48, 22, 48, 38, c);
                Line(px, 48, 58, 48, 74, c);
                Line(px, 22, 48, 38, 48, c);
                Line(px, 58, 48, 74, 48, c);
                break;
            // these thirteen names were requested by the UI but had no drawing, so their sprites
            // came out fully transparent: an invisible left rail, invisible Add/Segments/Rigging
            // icons and invisible shape cards. Every one below is drawn here now.
            case "mode_object":
                Iso(px, 48, 48, 27, 16, c);
                break;
            case "mode_face":
                Iso(px, 48, 44, 27, 16, c);
                Dot(px, 48, 56, 5, c);
                break;
            case "mode_edge":
                Line(px, 30, 30, 66, 66, c);
                Dot(px, 30, 30, 6, c);
                Dot(px, 66, 66, 6, c);
                break;
            case "mode_vertex":
                Dot(px, 48, 48, 7, c);
                Line(px, 48, 24, 48, 34, c);
                Line(px, 48, 62, 48, 72, c);
                Line(px, 24, 48, 34, 48, c);
                Line(px, 62, 48, 72, 48, c);
                break;
            case "segments":
                Line(px, 26, 30, 70, 30, c);
                Line(px, 26, 48, 70, 48, c);
                Line(px, 26, 66, 70, 66, c);
                Line(px, 34, 22, 34, 74, c);
                Line(px, 52, 22, 52, 74, c);
                Line(px, 66, 22, 66, 74, c);
                break;
            case "rigging":
                Dot(px, 32, 32, 7, c);
                Dot(px, 64, 64, 7, c);
                Line(px, 36, 36, 60, 60, c);
                break;
            case "pencil":
                Line(px, 30, 66, 58, 38, c);
                Line(px, 58, 38, 66, 30, c);
                Line(px, 30, 66, 38, 58, c);
                Line(px, 34, 62, 42, 70, c);
                break;
            case "search":
                Ellipse(px, 44, 52, 18, 18, c);
                Line(px, 57, 39, 70, 26, c);
                break;
            case "import":
                Line(px, 48, 26, 48, 54, c);
                Line(px, 38, 44, 48, 56, c);
                Line(px, 58, 44, 48, 56, c);
                Line(px, 28, 58, 28, 70, c);
                Line(px, 68, 58, 68, 70, c);
                Line(px, 28, 70, 68, 70, c);
                break;
            case "clock":
                Ellipse(px, 48, 48, 24, 24, c);
                Line(px, 48, 48, 48, 32, c);
                Line(px, 48, 48, 60, 54, c);
                break;
            case "camera":
                Line(px, 20, 38, 76, 38, c);
                Line(px, 20, 38, 20, 74, c);
                Line(px, 20, 74, 76, 74, c);
                Line(px, 76, 74, 76, 38, c);
                Line(px, 38, 38, 38, 27, c);
                Line(px, 38, 27, 58, 27, c);
                Line(px, 58, 27, 58, 38, c);
                Ellipse(px, 48, 56, 13, 13, c);
                break;
            case "sparkle":
                Line(px, 48, 22, 48, 74, c);
                Line(px, 22, 48, 74, 48, c);
                Line(px, 34, 34, 62, 62, c);
                Line(px, 62, 34, 34, 62, c);
                break;
            case "shape_sphere":
                Ellipse(px, 48, 48, 30, 30, c);
                Ellipse(px, 40, 42, 22, 22, c);
                break;
            case "shape_cylinder":
                Ellipse(px, 48, 66, 24, 9, c);
                Ellipse(px, 48, 32, 24, 9, c);
                Line(px, 24, 32, 24, 66, c);
                Line(px, 72, 32, 72, 66, c);
                break;
            case "shape_plane":
                Line(px, 26, 38, 60, 26, c);
                Line(px, 60, 26, 70, 52, c);
                Line(px, 70, 52, 36, 64, c);
                Line(px, 36, 64, 26, 38, c);
                break;
            case "shape_torus":
                Ellipse(px, 48, 48, 30, 20, c);
                Ellipse(px, 48, 48, 13, 8, c);
                break;
            case "shape_cube":
                Iso(px, 48, 48, 30, 18, c);
                break;
            case "shape_pyramid":
                Line(px, 48, 26, 26, 62, c);
                Line(px, 48, 26, 70, 62, c);
                Line(px, 26, 62, 70, 62, c);
                Line(px, 48, 26, 48, 62, c);
                break;
        }
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
    }

    static void Box(Color[] px, int cx, int cy, int hw, int hh, Color c)
    {
        Line(px, cx - hw, cy - hh, cx + hw, cy - hh, c);
        Line(px, cx + hw, cy - hh, cx + hw, cy + hh, c);
        Line(px, cx + hw, cy + hh, cx - hw, cy + hh, c);
        Line(px, cx - hw, cy + hh, cx - hw, cy - hh, c);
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

    static void Dot(Color[] px, int cx, int cy, int r, Color c)
    {
        for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
            {
                if (x * x + y * y > r * r) continue;
                int px2 = cx + x, py2 = cy + y;
                if (px2 < 0 || py2 < 0 || px2 >= N || py2 >= N) continue;
                px[py2 * N + px2] = c;
            }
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
