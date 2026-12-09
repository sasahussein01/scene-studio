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
                if (p + 4 > data.Length) { err = "The file ended in the middle of the image"; return null; }
                if (data[p] == 2 && data[p + 1] == 2 && (((data[p + 2] << 8) | data[p + 3]) == w))
                {
                    p += 4;
                    int x = 0;
                    while (x < w && p < data.Length)
                    {
                        int count = data[p++];
                        if (count > 128)
                        {
                            count -= 128;
                            if (p + 4 > data.Length) break;
                            byte r = data[p++], g = data[p++], b = data[p++], e = data[p++];
                            for (int i = 0; i < count && x < w; i++) { int o = x * 4; scan[o] = r; scan[o + 1] = g; scan[o + 2] = b; scan[o + 3] = e; x++; }
                        }
                        else
                        {
                            for (int i = 0; i < count && x < w; i++)
                            {
                                if (p + 4 > data.Length) break;
                                int o = x * 4;
                                scan[o] = data[p++]; scan[o + 1] = data[p++]; scan[o + 2] = data[p++]; scan[o + 3] = data[p++];
                                x++;
                            }
                        }
                    }
                }
                else
                {
                    if (p + w * 4 > data.Length) { err = "The file ended in the middle of a row"; return null; }
                    Buffer.BlockCopy(data, p, scan, 0, w * 4);
                    p += w * 4;
                }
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
