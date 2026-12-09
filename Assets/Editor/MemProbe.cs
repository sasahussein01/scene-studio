using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Profiling;

// Measures what a video frame actually costs in this process, because a Mono 32-bit build has
// roughly 3 GB of address space and the video export lives or dies on that number.
public static class MemProbe
{
    static string MB(long b) { return (b / 1048576.0).ToString("0.0"); }

    // what the OS says this process is actually using, which is the number the 32-bit ceiling is
    // measured in. Profiler counters do not include render target memory.
    static string Rss()
    {
        try
        {
            foreach (var line in System.IO.File.ReadAllLines("/proc/self/status"))
                if (line.StartsWith("VmRSS:")) return (long.Parse(line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)[1]) / 1024.0).ToString("0.0");
        }
        catch { }
        try { return (System.Diagnostics.Process.GetCurrentProcess().WorkingSet64 / 1048576.0).ToString("0.0"); } catch { }
        return "?";
    }

    public static void Run()
    {
        Debug.Log("MEMPROBE start");
        Debug.Log("MEMPROBE device=" + SystemInfo.graphicsDeviceType + " gfxMemory=" + SystemInfo.graphicsMemorySize
            + " MB systemMemory=" + SystemInfo.systemMemorySize + " MB maxTexture=" + SystemInfo.maxTextureSize
            + " is64=" + (IntPtr.Size == 8) + " pointerBytes=" + IntPtr.Size);

        long baseAlloc = Profiler.GetTotalAllocatedMemoryLong();
        long baseRes = Profiler.GetTotalReservedMemoryLong();
        Debug.Log("MEMPROBE rss=" + Rss() + " MB baseline allocated=" + MB(baseAlloc) + " MB reserved=" + MB(baseRes) + " MB gc=" + MB(GC.GetTotalMemory(false)) + " MB");

        // what one frame costs on paper, at each internal resolution
        foreach (var wh in new[] { new[] { 1920, 1080 }, new[] { 2560, 1440 }, new[] { 3840, 2160 } })
        {
            long px = (long)wh[0] * wh[1];
            Debug.Log("MEMPROBE paper " + wh[0] + "x" + wh[1] + " colour=" + MB(px * 4) + " MB depth24=" + MB(px * 4)
                + " msaa4=" + MB(px * 4 * 4) + " msaa4+depth=" + MB(px * 4 * 4 + px * 4) + " rgbaHalf=" + MB(px * 8) + " MB");
        }

        var rts = new List<RenderTexture>();
        try
        {
            // one 1080p frame, then the same at 2x internal, then 8 accumulated 2x frames
            var a = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            a.Create(); rts.Add(a);
            Debug.Log("MEMPROBE rss=" + Rss() + " MB 1080p created=" + a.IsCreated() + " after allocated=" + MB(Profiler.GetTotalAllocatedMemoryLong()) + " MB");

            var b = new RenderTexture(3840, 2160, 24, RenderTextureFormat.ARGB32);
            b.Create(); rts.Add(b);
            Debug.Log("MEMPROBE rss=" + Rss() + " MB 2x1080 created=" + b.IsCreated() + " after allocated=" + MB(Profiler.GetTotalAllocatedMemoryLong()) + " MB");

            // accumulation is where the memory goes, so find what actually fits rather than assuming
            var acc = new List<RenderTexture>();
            for (int i = 0; i < 8; i++)
            {
                var r = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGBFloat);
                r.Create(); acc.Add(r); rts.Add(r);
            }
            Debug.Log("MEMPROBE rss=" + Rss() + " MB 8x accumulation 1080p float ok");
            foreach (var r in acc) { r.Release(); UnityEngine.Object.DestroyImmediate(r); }
            acc.Clear();
            Debug.Log("MEMPROBE rss=" + Rss() + " MB after releasing 1080p accumulation");

            for (int i = 0; i < 2; i++)
            {
                var r = new RenderTexture(3840, 2160, 0, RenderTextureFormat.ARGBFloat);
                r.Create(); acc.Add(r); rts.Add(r);
            }
            Debug.Log("MEMPROBE rss=" + Rss() + " MB 2x accumulation 2x1080 float ok");
            foreach (var r in acc) { r.Release(); UnityEngine.Object.DestroyImmediate(r); }
            acc.Clear();
            Debug.Log("MEMPROBE rss=" + Rss() + " MB after releasing 2x accumulation");

            var strips = new List<RenderTexture>();
            for (int i = 0; i < 4; i++)
            {
                var r = new RenderTexture(3840, 540, 24, RenderTextureFormat.ARGB32);
                r.Create(); strips.Add(r); rts.Add(r);
            }
            Debug.Log("MEMPROBE rss=" + Rss() + " MB 4 strips 3840x540 ok");

            // does a real render work here at all, and what does it cost in time
            var cam = new GameObject("probeCam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            cam.targetTexture = strips[0];
            cam.Render();
            sw.Stop();
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(cam.gameObject);
            Debug.Log("MEMPROBE rss=" + Rss() + " MB rendered one 3840x540 strip in " + sw.ElapsedMilliseconds + " ms allocated=" + MB(Profiler.GetTotalAllocatedMemoryLong()) + " MB");
        }
        catch (Exception e) { Debug.Log("MEMPROBE THREW " + e.GetType().Name + ": " + e.Message); }

        foreach (var r in rts) { if (r != null) { r.Release(); UnityEngine.Object.DestroyImmediate(r); } }
        Debug.Log("MEMPROBE rss=" + Rss() + " MB end allocated=" + MB(Profiler.GetTotalAllocatedMemoryLong()) + " MB reserved=" + MB(Profiler.GetTotalReservedMemoryLong()) + " MB");
        Debug.Log("MEMPROBE done");
    }
}
