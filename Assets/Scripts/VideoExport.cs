using System;
using System.Collections;
using System.IO;
using UnityEngine;

// Renders the camera track to an MP4 on the phone. Frames are drawn one at a time into a render
// target, read back, turned into YUV and handed to the Android encoder; a foreground service keeps
// the process alive and shows the progress, so leaving the app does not kill the render.
public static class VideoExport
{
    public static bool Running;

    public static string OutDir()
    {
        var d = Path.Combine(Application.persistentDataPath, "videos");
        Directory.CreateDirectory(d);
        return d;
    }

    public static string Start(int width = 1280, int height = 720)
    {
        if (Running) return "A render is already running";
        if (CamTrack.Count < 2) return "Put at least two camera keys on the timeline first";
        if (!Application.isPlaying) return "Rendering only runs in the app";
        var ui = UI.I;
        if (ui == null) return "No editor to render from";
        ui.StartCoroutine(Run(width, height));
        return "";
    }

    static IEnumerator Run(int w, int h)
    {
        Running = true;
        int fps = Mathf.Clamp(CamTrack.fps, 12, 60);
        float dur = CamTrack.dur;
        int frames = Mathf.Max(1, Mathf.RoundToInt(dur * fps));
        string path = Path.Combine(OutDir(), "scene_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".mp4");

        AndroidJavaObject act = null;
        AndroidJavaClass svc = null, enc = null;
        try
        {
            using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                act = up.GetStatic<AndroidJavaObject>("currentActivity");
            svc = new AndroidJavaClass("com.mostafa.scenestudio.VideoService");
            enc = new AndroidJavaClass("com.mostafa.scenestudio.VideoEncoder");
            svc.CallStatic("start", act, "Preparing " + frames + " frames");
        }
        catch (Exception e) { Running = false; Debug.Log("VIDEO service unavailable: " + e.Message); }

        int colorFormat = 19;
        int handle = -1;
        if (enc != null)
        {
            try { colorFormat = enc.CallStatic<int>("pickColorFormat"); } catch { }
            try
            {
                var r = enc.CallStatic<string>("open", path, w, h, fps, 8000000);
                if (r != null && r.StartsWith("ERR")) { Debug.Log("VIDEO open failed: " + r); enc = null; }
                else handle = int.Parse(r);
            }
            catch (Exception e) { Debug.Log("VIDEO open threw: " + e.Message); enc = null; }
        }

        var cam = App.I.cam;
        var prevPos = cam.transform.position;
        var prevRot = cam.transform.rotation;
        float prevFov = cam.fieldOfView;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        rt.Create();
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        cam.targetTexture = rt;
        var yuv = new byte[w * h * 3 / 2];
        var px = new Color32[0];

        for (int i = 0; i < frames; i++)
        {
            float t = dur <= 0f ? 0f : (i / (float)fps);
            Vector3 p; Quaternion r2; float f;
            if (CamTrack.Sample(t, out p, out r2, out f)) { cam.transform.position = p; cam.transform.rotation = r2; cam.fieldOfView = f; }
            cam.Render();

            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            px = tex.GetPixels32();
            ToYuv(px, yuv, w, h, colorFormat == 21);

            if (enc != null)
            {
                var res = enc.CallStatic<string>("frame", handle, yuv, (long)(i * 1000000L / fps));
                if (res != null && res.StartsWith("ERR")) { Debug.Log("VIDEO frame " + i + ": " + res); break; }
            }
            if (svc != null && (i % 5 == 0 || i == frames - 1))
                try { svc.CallStatic("progress", act, "Frame " + (i + 1) + " of " + frames, Mathf.RoundToInt(100f * (i + 1) / frames)); } catch { }
            yield return null;
        }

        cam.targetTexture = null;
        cam.transform.position = prevPos; cam.transform.rotation = prevRot; cam.fieldOfView = prevFov;
        rt.Release();
        UnityEngine.Object.Destroy(tex);

        if (enc != null)
        {
            try { enc.CallStatic<string>("close", handle); } catch (Exception e) { Debug.Log("VIDEO close: " + e.Message); }
            enc.Dispose();
        }
        if (svc != null)
        {
            try { svc.CallStatic("stop", act); } catch { }
            svc.Dispose();
        }
        if (act != null) act.Dispose();

        Running = false;
        bool ok = File.Exists(path) && new FileInfo(path).Length > 1024;
        string msg = ok ? "Video saved: " + path + " (" + (new FileInfo(path).Length / 1024) + " KB)" : "Video export failed, no file was written";
        Debug.Log("VIDEO " + msg);
        if (UI.I != null) UI.I.Toast(msg);
    }

    // RGBA32 bottom-up pixels to the encoder's YUV layout, flipping rows because video is top-down
    static void ToYuv(Color32[] px, byte[] yuv, int w, int h, bool semiPlanar)
    {
        int ySize = w * h, cSize = ySize / 4;
        int uOff = ySize, vOff = semiPlanar ? ySize : ySize + cSize;
        for (int y = 0; y < h; y++)
        {
            int srcRow = (h - 1 - y) * w;
            int dstRow = y * w;
            for (int x = 0; x < w; x++)
            {
                var c = px[srcRow + x];
                yuv[dstRow + x] = (byte)((66 * c.r + 129 * c.g + 25 * c.b + 128) >> 8);
            }
        }
        for (int y = 0; y < h; y += 2)
        {
            for (int x = 0; x < w; x += 2)
            {
                int i0 = (h - 1 - y) * w + x;
                var c = px[i0];
                byte u = (byte)((-38 * c.r - 74 * c.g + 112 * c.b + 128) >> 8);
                byte v = (byte)((112 * c.r - 94 * c.g - 18 * c.b + 128) >> 8);
                int ci = (y / 2) * (w / 2) + (x / 2);
                if (semiPlanar) { yuv[uOff + ci * 2] = u; yuv[uOff + ci * 2 + 1] = v; }
                else { yuv[uOff + ci] = u; yuv[vOff + ci] = v; }
            }
        }
    }
}
