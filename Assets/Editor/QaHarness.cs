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
    // Penumbra width at the shadow edge. Finds the darkest pixel of the shadow on a difference
    // image (frame with the light on minus the same frame with it off) and walks out from it on
    // that row until the shadow is gone: a point light gives a short walk, a spread emitter a long one.
    static float[] Frame(Camera cam)
    {
        int w = 320, h = 180;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = null;
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        RenderTexture.active = rt;
        t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        t.Apply();
        RenderTexture.active = null;
        var px = t.GetPixels();
        var g = new float[w * h];
        for (int i = 0; i < g.Length; i++) g[i] = px[i].grayscale;
        UnityEngine.Object.DestroyImmediate(t);
        rt.Release();
        return g;
    }

    // Penumbra, measured on the gain image: frame with the emitter on minus the same frame with it
    // off. Pixels whose gain lands between 20% and 80% of the peak are the partly lit ones, which is
    // what a soft edge is made of. A single point light leaves a thin line of them; a spread emitter
    // leaves a wide band.
    static float Penumbra(float[] lit, float[] off, out float depth)
    {
        depth = 0f;
        var g = new float[lit.Length];
        float peak = 0f;
        for (int i = 0; i < g.Length; i++) { g[i] = lit[i] - off[i]; if (g[i] > peak) peak = g[i]; }
        if (peak < 0.02f) return 0f;
        depth = peak;
        int n = 0;
        for (int i = 0; i < g.Length; i++)
        {
            float f = g[i] / peak;
            if (f > 0.2f && f < 0.8f) n++;
        }
        return n;
    }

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

                    float plain = Through(mid, false);
                    // report in display values, which is what the eye sees on the screen
                    float m = Through(mid), h = Through(hot);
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

        // soft shadows and the area light: the penumbra is measured on a real render
        try
        {
            Look.Apply();
            Debug.Log("QA look | " + Look.Describe());
            var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "QA_Plane";
            plane.transform.position = new Vector3(0f, 0.001f, 0f);
            plane.transform.localScale = new Vector3(2f, 1f, 2f);
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "QA_Box";
            box.transform.position = new Vector3(0f, 1.4f, 0f);
            var cam = App.I.cam;
            var sp = cam.transform.position; var sr = cam.transform.rotation; var sf = cam.fieldOfView;
            cam.transform.position = new Vector3(0f, 7f, -6f);
            cam.transform.LookAt(new Vector3(0f, 0f, 0.4f));
            var sun = Look.Sun;
            var sunShadows = sun != null ? sun.shadows : LightShadows.None;
            if (sun != null) sun.shadows = LightShadows.None;
            float[] lit = Frame(cam);
            if (sun != null) sun.shadows = LightShadows.Hard;
            Look.shadowSoftness = 0f; Look.Apply();
            if (sun != null) sun.shadowRadius = 0f;
            float[] hardImg = Frame(cam);
            if (sun != null) sun.shadows = LightShadows.Soft;
            Look.softShadows = true; Look.shadowSoftness = 0.6f; Look.Apply();
            float[] softImg = Frame(cam);
            float hardDepth, softDepth;
            float hardPx = Penumbra(lit, hardImg, out hardDepth);
            float softPx = Penumbra(lit, softImg, out softDepth);
            Debug.Log("QA sun shadow | edge=" + hardPx.ToString("0") + "px depth=" + hardDepth.ToString("0.00"));
            // the sun's radius is a no-op on built-in, so the area light has to be the soft lever:
            // one point light over the box against a 3x3 grid over the same rectangle
            if (sun != null) sun.shadows = LightShadows.None;
            QualitySettings.shadowResolution = ShadowResolution.Low;
            // isolate the emitter: the sky and ambient would otherwise wash the shadow out
            var ambMode = RenderSettings.ambientMode;
            var amb = RenderSettings.ambientLight;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.02f, 0.02f, 0.02f);
            var one = AreaLight.Add(new Vector3(0f, 3.6f, 0f), 0f);
            one.SetSize(3f, 1.8f);
            one.grid = 1; one.Build();
            one.gameObject.SetActive(false);
            float[] offImg = Frame(cam);          // the reference: same scene, emitter off
            one.gameObject.SetActive(true);
            float[] onOne = Frame(cam);           // one shadowed point light over the rectangle
            one.grid = 2; one.Build();            // 2x2: the cheap setting the phone gets
            float[] onFour = Frame(cam);
            float dOne, dFour;
            float pxOne = Penumbra(onOne, offImg, out dOne);
            float pxFour = Penumbra(onFour, offImg, out dFour);
            float meanOff = 0f; for (int i = 0; i < offImg.Length; i++) meanOff += offImg[i];
            meanOff /= offImg.Length;
            float meanOn = 0f; for (int i = 0; i < onFour.Length; i++) meanOn += onFour[i];
            meanOn /= onFour.Length;
            Debug.Log("QA area light frame | meanOff=" + meanOff.ToString("0.0000") + " meanOn=" + meanOn.ToString("0.0000")
                + " part0pos=" + one.Part(0).transform.position + " intensity=" + one.Part(0).intensity.ToString("0.00")
                + " shadow=" + one.Part(0).shadows + " pixelLights=" + QualitySettings.pixelLightCount);
            Debug.Log("QA area light shadow | 1 emitter=" + pxOne.ToString("0") + "px(depth " + dOne.ToString("0.00") + ")"
                + " 2x2=" + pxFour.ToString("0") + "px(depth " + dFour.ToString("0.00") + ") softer=" + (pxFour > pxOne));
            UnityEngine.Object.DestroyImmediate(one.gameObject);
            QualitySettings.shadowResolution = ShadowResolution.Medium;
            RenderSettings.ambientMode = ambMode;
            RenderSettings.ambientLight = amb;
            Look.shadowSoftness = 0.35f; Look.softShadows = true; Look.Apply();
            if (sun != null) sun.shadows = sunShadows;
            cam.transform.position = sp; cam.transform.rotation = sr; cam.fieldOfView = sf;
            UnityEngine.Object.DestroyImmediate(plane);
            UnityEngine.Object.DestroyImmediate(box);
            var al = AreaLight.Add(new Vector3(2.5f, 3.5f, 1.5f), 0f);
            int shadowed = 0;
            for (int i = 0; i < al.Parts; i++) if (al.Part(i) != null && al.Part(i).shadows != LightShadows.None) shadowed++;
            Debug.Log("QA area light | parts=" + al.Parts + " shadowed=" + shadowed + " range=" + al.Part(0).range
                + " intensityEach=" + al.Part(0).intensity.ToString("0.00"));
            // an area light has to survive a save and a reload, like the camera keys do
            var keep = AreaLight.Add(new Vector3(1.5f, 4f, -2f), 35f);
            keep.SetSize(3.2f, 1.6f);
            keep.grid = 2; keep.Build();
            var snap = App.I.Snapshot();
            int savedCount = snap.areaLights != null ? snap.areaLights.Count : -1;
            AreaLight.LoadAll(new ProjectData());
            int afterClear = AreaLight.All.Count;
            AreaLight.LoadAll(snap);
            var back = AreaLight.All.Count > 0 ? AreaLight.All[AreaLight.All.Count - 1] : null;
            Debug.Log("QA area light save | saved=" + savedCount + " afterClear=" + afterClear
                + " reloaded=" + AreaLight.All.Count
                + " pos=" + (back != null ? back.transform.position.ToString() : "none")
                + " size=" + (back != null ? back.width.ToString("0.0") + "x" + back.height.ToString("0.0") : "none")
                + " parts=" + (back != null ? back.Parts : 0)
                + " match=" + (back != null && Mathf.Abs(back.width - 3.2f) < 0.01f && Vector3.Distance(back.transform.position, new Vector3(1.5f, 4f, -2f)) < 0.01f));
            AreaLight.LoadAll(new ProjectData());
            UnityEngine.Object.DestroyImmediate(al.gameObject);
        }
        catch (System.Exception e7) { Debug.Log("QA look THREW " + e7.Message); }

        // a second Export tap while the first is writing has to be refused, not thrown
        try
        {
            var ui2 = UnityEngine.Object.FindObjectOfType<UI>();
            var eg = typeof(UI).GetMethod("ExportGlb", BindingFlags.NonPublic | BindingFlags.Instance);
            eg.Invoke(ui2, null);
            eg.Invoke(ui2, null);
            string second = ToastNow();
            Debug.Log("QA double export | second tap says=\"" + second + "\" refused=" + (second.Contains("already running")));
        }
        catch (System.Exception e8) { Debug.Log("QA double export THREW " + e8.Message); }

        Debug.Log("QA objects after the walk: " + App.I.nodes.Count);
        Debug.Log("QA done");
    }
}
