using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Walks every toolbar control twice: once with nothing selected, once with an object selected.
// For each press it records whether the handler ran, whether it threw, and the exact toast text
// the user would have read. That is the failure this app kept shipping: controls that refuse
// silently, so a working button looks dead.
public static class QaHarness
{
    static object Priv(object o, string m, params object[] args)
    {
        var mi = o.GetType().GetMethod(m, BindingFlags.NonPublic | BindingFlags.Instance);
        if (mi == null) throw new Exception("no method " + m);
        return mi.Invoke(o, args);
    }

    static Text ToastText()
    {
        var f = typeof(UI).GetField("toastText", BindingFlags.NonPublic | BindingFlags.Instance);
        return f == null ? null : f.GetValue(UI.I) as Text;
    }

    static string ToastNow()
    {
        var t = ToastText();
        return t == null ? "<NO TOAST ROW>" : t.text;
    }

    static string Press(string tool)
    {
        var before = ToastNow();
        var t = ToastText();
        if (t != null) t.text = "";
        string res;
        try
        {
            var mi = typeof(UI).GetMethod("Tool", BindingFlags.NonPublic | BindingFlags.Instance);
            if (mi == null) return "NO HANDLER";
            mi.Invoke(UI.I, new object[] { tool });
            var after = ToastNow();
            res = after.Length == 0 ? "ran, silent (no message)" : "ran, toast=\"" + after + "\"";
        }
        catch (TargetInvocationException e)
        {
            res = "THREW " + (e.InnerException != null ? e.InnerException.GetType().Name + ": " + e.InnerException.Message : e.Message);
        }
        catch (Exception e) { res = "THREW " + e.Message; }
        if (t != null) t.text = before;
        return res;
    }

    public static void Run()
    {
        var appGo = new GameObject("App");
        var app = appGo.AddComponent<App>();
        Priv(app, "Awake");
        var uiGo = new GameObject("UI");
        var ui = uiGo.AddComponent<UI>();
        Priv(ui, "Awake");
        Debug.Log("QA toast row present: " + (ToastText() != null));

        // every icon name the UI asks for must draw something. A name IconGen does not know comes
        // back as a fully transparent sprite, which is an invisible button on screen.
        string[] iconNames = { "move","rotate","scale","material","segments","copy","hide","delete","group","pivot","rigging","export",
            "mode_object","mode_face","mode_edge","mode_vertex","pencil","search","import","clock","sparkle","shape_cube","shape_pyramid",
            "shape_sphere","shape_cylinder","shape_plane","shape_torus","camera","chevron","home","menu","undo","redo","refresh","gear","plus" };
        int blank = 0;
        foreach (var nm in iconNames)
        {
            var sp = IconGen.Get(nm);
            int cov = 0;
            if (sp != null && sp.texture != null)
                foreach (var px in sp.texture.GetPixels()) if (px.a > 0.02f) cov++;
            if (cov == 0) { blank++; Debug.Log("QA icon BLANK: " + nm); }
        }
        Debug.Log("QA icons checked=" + iconNames.Length + " blank=" + blank);

        string[] tools = { "Move", "Rotate", "Scale", "Material", "Smoothing", "Copy", "Hide", "Delete", "Group", "Segments", "Pivot", "Rigging", "Animate", "Add", "Export" };
        // Export goes last: in this harness it has killed the run before, so everything else must
        // have reported before it can take the process down
        tools = new[] { "Move", "Rotate", "Scale", "Material", "Smoothing", "Copy", "Hide", "Delete", "Group", "Segments", "Pivot", "Rigging", "Animate", "Add", "Export" };

        App.I.Add("cube", Vector3.zero);
        Debug.Log("QA selection after Add: " + (App.I.selected != null ? App.I.selected.kind : "none"));
        Debug.Log("QA ---- cube selected ----");
        foreach (var t in tools) Debug.Log("QA " + t + " | " + Press(t));

        Debug.Log("QA ---- nothing selected ----");
        App.I.Select(null);
        foreach (var t in tools) Debug.Log("QA " + t + " | " + Press(t));

        // textures: the library must build a real texture, save it, and land on the material
        try
        {
            App.I.Add("cube", Vector3.zero);   // the toolbar walk hid the first one, so start clean
            UI.I.OpenTexSheet();
            var path = TexLib.SaveToDisk("Bricks");
            var mi = typeof(UI).GetMethod("ApplyTexPath", BindingFlags.NonPublic | BindingFlags.Instance);
            mi.Invoke(UI.I, new object[] { path, "Bricks" });
            var n = App.I.selected;
            Debug.Log("QA texture | toast=\"" + ToastNow() + "\" file=" + System.IO.File.Exists(path) +
                " node.tex=" + (n != null && !string.IsNullOrEmpty(n.tex)) +
                " materialTexture=" + (n != null && n.mat != null && n.mat.mainTexture != null) +
                " texSize=" + (n != null && n.mat != null && n.mat.mainTexture != null ? n.mat.mainTexture.width + "x" + n.mat.mainTexture.height : "none"));
            Debug.Log("QA texture library built: " + TexLib.Names.Length + " patterns");
        }
        catch (System.Exception e) { Debug.Log("QA texture THREW " + e.Message); }

        // object animation: two keys, sample the middle, then a project round-trip
        try
        {
            var n = App.I.nodes[App.I.nodes.Count - 1];
            ObjAnim.dur = 4f;
            n.transform.position = new Vector3(-2f, 0f, 0f);
            ObjAnim.SetKey(n, 0f);
            n.transform.position = new Vector3(2f, 1f, 0f);
            ObjAnim.SetKey(n, 4f);
            Vector3 p2; Quaternion r2; Vector3 s2;
            ObjAnim.Sample(n, 2f, out p2, out r2, out s2);
            var snap2 = App.I.Snapshot();
            var json2 = JsonUtility.ToJson(snap2);
            var back2 = JsonUtility.FromJson<ProjectData>(json2);
            var copy = new GameObject("copy").AddComponent<Node>();
            ObjAnim.LoadKeys(copy, back2.nodes[back2.nodes.Count - 1].anim);
            Vector3 p3; Quaternion r3; Vector3 s3;
            ObjAnim.Sample(copy, 2f, out p3, out r3, out s3);
            // and it has to leave the app: write a scene GLB and let a parser check it
            try
            {
                var tp = TexLib.SaveToDisk("Bricks");
                if (App.I.nodes.Count > 2) App.I.nodes[2].SetTexture(tp);
                Debug.Log("QA scene tex applied | " + tp + " | " + (App.I.nodes.Count > 2 ? App.I.nodes[2].tex : "no node"));
            }
            catch (System.Exception e3) { Debug.Log("QA scene tex THREW " + e3.Message); }
            try
            {
                var msg = GlbWriter.ExportScene(App.I.nodes, ObjAnim.dur, ObjAnim.fps, "/downloads/scene_anim.glb");
                Debug.Log("QA scene export | " + msg.Replace("\n", " | "));
            }
            catch (System.Exception e2) { Debug.Log("QA scene export THREW " + e2.Message); }
            // camera keys have to sit on the same clock as the object keys
            try
            {
                CamTrack.time = 2f;
                CamTrack.Insert(2f, new Vector3(0f, 3f, -6f), new Vector3(20f, 0f, 0f), 55f, 1);
                CamTrack.time = 2f;
                Debug.Log("QA cam | keys=" + CamTrack.Count + " sharedTime=" + Mathf.Approximately(CamTrack.time, ObjAnim.time)
                    + " dur=" + CamTrack.dur + " fps=" + CamTrack.fps);
                var uiObj = UnityEngine.Object.FindObjectOfType<UI>();
                var mi = typeof(UI).GetMethod("ToggleCamSheet");
                if (uiObj != null && mi != null) mi.Invoke(uiObj, null);
                Debug.Log("QA cam sheet toggled: " + (uiObj != null && mi != null));
            }
            catch (System.Exception e4) { Debug.Log("QA cam THREW " + e4.Message); }
            // the look pass has to change pixels, so run the shader itself over a known image:
            // 18% grey in, and a value of 4.0 which must roll off instead of clipping to white
            try
            {
                var fx = App.I.cam.GetComponent<RenderFX>();
                Debug.Log("QA fx present=" + (fx != null) + " ready=" + (fx != null && fx.Ready) + " gpu=" + (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null));
                var mat = fx != null ? fx.Pass : null;
                if (mat == null) Debug.Log("QA fx no material");
                else
                {
                    var src = new Texture2D(8, 8, TextureFormat.RGBAFloat, false, true);
                    var mid = new Color(0.18f, 0.18f, 0.18f, 1f);
                    var hot = new Color(4f, 4f, 4f, 1f);
                    var rt = new RenderTexture(8, 8, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                    var back = new Texture2D(8, 8, TextureFormat.RGBAFloat, false, true);

                    float Through(Color c, bool useMat = true)
                    {
                        var fill = new Color[64];
                        for (int i = 0; i < fill.Length; i++) fill[i] = c;
                        src.SetPixels(fill); src.Apply();
                        if (useMat) Graphics.Blit(src, rt, mat); else Graphics.Blit(src, rt);
                        RenderTexture.active = rt;
                        back.ReadPixels(new Rect(0, 0, 8, 8), 0, 0);
                        back.Apply();
                        RenderTexture.active = null;
                        var px = back.GetPixels();
                        return px[0].grayscale;
                    }

                    float plain = Disp(Through(mid, false));
                    // report in display values, which is what the eye sees on the screen
                    float Disp(float lin) { return lin <= 0.0031308f ? lin * 12.92f : 1.055f * Mathf.Pow(lin, 1f / 2.4f) - 0.055f; }
                    float m = Disp(Through(mid)), h = Disp(Through(hot));
                    Debug.Log("QA fx plainCopy=" + plain.ToString("0.000"));
                    Debug.Log("QA fx grey0.18=" + m.ToString("0.000") + " hot4.0=" + h.ToString("0.000") + " rolledOff=" + (h < 0.999f) + " midChanged=" + (Mathf.Abs(m - 0.18f) > 0.01f));
                    UnityEngine.Object.DestroyImmediate(src);
                    UnityEngine.Object.DestroyImmediate(back);
                    rt.Release();
                }
            }
            catch (System.Exception e6) { Debug.Log("QA fx THREW " + e6.Message); }

            // the Radiance decoder has to read a real Poly Haven sky, not just compile
            try
            {
                var hb = System.IO.File.ReadAllBytes("/downloads/test_sky.hdr");
                string he;
                var ht = HdrFile.Load(hb, out he);
                if (ht == null) Debug.Log("QA hdr FAILED " + he);
                else
                {
                    var mid = ht.GetPixel(ht.width / 2, ht.height / 2);
                    var top = ht.GetPixel(ht.width / 2, ht.height - 2);
                    Debug.Log("QA hdr ok " + ht.width + "x" + ht.height + " fmt=" + ht.format
                        + " mid=(" + mid.r.ToString("0.000") + "," + mid.g.ToString("0.000") + "," + mid.b.ToString("0.000") + ")"
                        + " top=(" + top.r.ToString("0.000") + "," + top.g.ToString("0.000") + "," + top.b.ToString("0.000") + ")");
                }
            }
            catch (System.Exception e5) { Debug.Log("QA hdr THREW " + e5.Message); }
            Debug.Log("QA anim | keys=" + ObjAnim.KeyCount(n) + " mid=" + p2.ToString("F2") + " reloadKeys=" + ObjAnim.KeyCount(copy) + " reloadMid=" + p3.ToString("F2") + " match=" + (Vector3.Distance(p2, p3) < 1e-3f));
        }
        catch (System.Exception e) { Debug.Log("QA anim THREW " + e.Message); }

        // undo / redo, which are separate icon buttons
        try { Priv(ui, "Undo"); Debug.Log("QA Undo | toast=\"" + ToastNow() + "\""); }
        catch (Exception e) { Debug.Log("QA Undo | THREW " + e.Message); }
        try { Priv(ui, "Redo"); Debug.Log("QA Redo | toast=\"" + ToastNow() + "\""); }
        catch (Exception e) { Debug.Log("QA Redo | THREW " + e.Message); }

        Debug.Log("QA objects after the walk: " + App.I.nodes.Count);
        Debug.Log("QA done");
    }
}
