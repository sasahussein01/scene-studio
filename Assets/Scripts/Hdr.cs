using System;
using System.IO;
using UnityEngine;

// Radiance .hdr (RGBE) reader. Poly Haven ships HDRIs as exr or hdr only, and neither loads through
// Texture2D.LoadImage, so the sky needs its own decoder. Written for the flat and RLE scanline forms.
public static class HdrFile
{
    public static Texture2D Load(byte[] data, out string err)
    {
        err = null;
        try
        {
            int p = 0;
            bool radiance = false;
            while (true)
            {
                string line = ReadLine(data, ref p);
                if (line == null) { err = "The file ended before its header did"; return null; }
                if (line.StartsWith("#?")) radiance = line.Contains("RADIANCE") || line.Contains("RGBE");
                if (line.Length == 0) break;
            }
            if (!radiance) { err = "That file is not a Radiance HDR"; return null; }

            string res = ReadLine(data, ref p);
            var parts = (res ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 4) { err = "Unreadable resolution line: " + res; return null; }
            int h, w;
            if (!int.TryParse(parts[1], out h) || !int.TryParse(parts[3], out w)) { err = "Unreadable size: " + res; return null; }
            if (w <= 0 || h <= 0 || w > 16384 || h > 16384) { err = "Unreasonable size " + w + "x" + h; return null; }

            var tex = new Texture2D(w, h, TextureFormat.RGBAFloat, false, true);
            var px = new Color[w * h];
            var scan = new byte[w * 4];
            for (int y = 0; y < h; y++)
            {
                int used = DecodeRow(data, p, scan, w);
                if (used <= 0) { err = "Row " + y + " of " + h + " could not be read (" + used + ")"; return null; }
                p += used;
                int row = (h - 1 - y) * w;   // Radiance stores rows top-down, Unity wants bottom-up
                for (int x = 0; x < w; x++)
                {
                    int o = x * 4;
                    if (scan[o + 3] == 0) { px[row + x] = new Color(0f, 0f, 0f, 1f); continue; }
                    float f = Mathf.Pow(2f, scan[o + 3] - 136f);
                    px[row + x] = new Color(scan[o] * f, scan[o + 1] * f, scan[o + 2] * f, 1f);
                }
            }
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply(false, false);
            return tex;
        }
        catch (Exception e) { err = e.Message; return null; }
    }

    // One scanline of a Radiance file can be written three ways: the newer per-component RLE,
    // the original (1,1,1,count) run form, or plain RGBE. Files mix them row by row.
    static int DecodeRow(byte[] d, int p0, byte[] scan, int w)
    {
        int p = p0;
        if (p + 4 <= d.Length && d[p] == 2 && d[p + 1] == 2 && (((d[p + 2] << 8) | d[p + 3]) == w))
        {
            p += 4;
            for (int c = 0; c < 4; c++)
            {
                int x = 0;
                while (x < w)
                {
                    if (p >= d.Length) return -1;
                    int count = d[p++];
                    if (count > 128)
                    {
                        count -= 128;
                        if (p >= d.Length || count == 0 || x + count > w) return -1;
                        byte v = d[p++];
                        for (int i = 0; i < count; i++) scan[(x++) * 4 + c] = v;
                    }
                    else
                    {
                        if (count == 0 || x + count > w) return -1;
                        for (int i = 0; i < count; i++)
                        {
                            if (p >= d.Length) return -1;
                            scan[(x++) * 4 + c] = d[p++];
                        }
                    }
                }
            }
            return p - p0;
        }
        // old form: read pixels until the row is full, expanding (1,1,1,n) repeats
        int x2 = 0, last = -1, shift = 0;
        while (x2 < w)
        {
            if (p + 4 > d.Length) return -1;
            byte r = d[p], g = d[p + 1], b = d[p + 2], e = d[p + 3];
            p += 4;
            if (r == 1 && g == 1 && b == 1)
            {
                if (last < 0) return -1;
                int count = e << shift;
                shift += 8;
                if (count <= 0 || x2 + count > w) return -1;
                int src = last * 4;
                for (int i = 0; i < count; i++)
                {
                    int dst = (x2++) * 4;
                    scan[dst] = scan[src]; scan[dst + 1] = scan[src + 1]; scan[dst + 2] = scan[src + 2]; scan[dst + 3] = scan[src + 3];
                }
                continue;
            }
            int o2 = x2 * 4;
            scan[o2] = r; scan[o2 + 1] = g; scan[o2 + 2] = b; scan[o2 + 3] = e;
            last = x2;
            x2++;
            shift = 0;
        }
        return p - p0;
    }

    static string ReadLine(byte[] d, ref int p)
    {
        if (p >= d.Length) return null;
        int s = p;
        while (p < d.Length && d[p] != 10) p++;
        int len = p - s;
        if (p < d.Length) p++;
        if (len > 0 && d[s + len - 1] == 13) len--;
        return System.Text.Encoding.ASCII.GetString(d, s, len);
    }
}
