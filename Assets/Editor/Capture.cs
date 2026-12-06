using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class Capture
{
    static Camera uiCam;

    static object Priv(object o, string m, params object[] args)
    {
        return o.GetType().GetMethod(m, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(o, args);
    }

    static void SetLayer(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform t in go.transform) SetLayer(t.gameObject, layer);
    }

    public static void Run()
    {
        Debug.Log("CAPTURE enter");
        var appGo = new GameObject("App");
        var app = appGo.AddComponent<App>();
        typeof(App).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(app, null);
        var uiGo = new GameObject("UI");
        var ui = uiGo.AddComponent<UI>();
        typeof(UI).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(ui, null);
        Debug.Log("CAPTURE ui built");
        // the editor has no frame loop, so objects a seed loaded are never destroyed by
        // Destroy(); clear them here so a frame cannot inherit another project's scene
        foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (mr == null || mr.gameObject.name == "Grid") continue;   // the viewport grid is ours
            Object.DestroyImmediate(mr.gameObject);
        }

        // flat unlit gizmo colour, and a neutral default material, both saved into the assets
        // so the player build carries them (Shader.Find at runtime would go pink)
        var flat = Shader.Find("SceneStudio/Flat");
        var giz = new[] { "MatGizmoRed", "MatGizmoGreen", "MatGizmoBlue", "MatGizmoHot" };
        var gizCols = new[] { new Color(0.769f, 0.184f, 0.200f), new Color(0.161f, 0.765f, 0.137f), new Color(0.043f, 0.251f, 0.871f), new Color(1f, 0.55f, 0.1f) };
        if (flat != null)
        {
            for (int i = 0; i < giz.Length; i++)
            {
                var m = Resources.Load<Material>("Materials/" + giz[i]);
                if (m == null) continue;
                m.shader = flat;
                m.SetColor("_Color", gizCols[i]);
                EditorUtility.SetDirty(m);
            }
        }
        var def = Resources.Load<Material>("Materials/MatDefault");
        if (def != null && def.HasProperty("_Color"))
        {
            def.SetColor("_Color", new Color(0.86f, 0.86f, 0.87f));
            if (def.HasProperty("_Glossiness")) def.SetFloat("_Glossiness", 0.12f);
            if (def.HasProperty("_Metallic")) def.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(def);
        }
        AssetDatabase.SaveAssets();

        var cam = App.I.cam;
        App.I.ApplyViewport();

        var canvas = Object.FindFirstObjectByType<Canvas>();
        SetLayer(canvas.gameObject, 5);
        var uiCamGo = new GameObject("UICam");
        uiCam = uiCamGo.AddComponent<Camera>();
        uiCam.orthographic = true;
        uiCam.orthographicSize = 360f;
        uiCam.clearFlags = CameraClearFlags.Depth;
        uiCam.cullingMask = 1 << 5;
        uiCam.depth = 10f;
        uiCam.nearClipPlane = 0.1f;
        uiCam.farClipPlane = 100f;
        uiCam.transform.position = new Vector3(0f, 0f, -1f);
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = uiCam;
        canvas.planeDistance = 10f;

        // keep the capture render target attached for the whole run, so camera pixel
        // sizes and aspect are the real 1600x720 ones while the frames are built
        Debug.Log("CAPTURE cam ok " + (cam != null));
        var capRt = new RenderTexture(1600, 720, 24);
        cam.targetTexture = capRt;
        uiCam.targetTexture = capRt;

        Shot("start", cam);

        Priv(ui, "NewProject", (string)null);
        var a = App.I;
        a.Add("cube", new Vector3(0f, 0.5f, 0f));
        a.Select(a.nodes[0]);
        a.SetMode(1);
        a.yaw = 32f;
        a.pitch = 24f;
        a.FitToNodes();
        Canvas.ForceUpdateCanvases();
        Priv(ui, "UpdatePill");
        Canvas.ForceUpdateCanvases();
        Shot("editor", cam);

        // rotate mode, to check the arcs and their arrowheads
        a.SetMode(2);
        Canvas.ForceUpdateCanvases();
        Priv(ui, "UpdatePill");
        Shot("rotate", cam);
        a.SetMode(1);

        a.Add("sphere", new Vector3(1.8f, 0.5f, 0.4f));
        a.Select(a.nodes[1]);
        a.FitToNodes();
        Canvas.ForceUpdateCanvases();
        Priv(ui, "UpdatePill");
        Shot("sphere", cam);

        // face selection, then stretch the face
        a.SetSelectMode(1);
        a.SetMode(3);
        var sp = (Vector2)a.cam.WorldToScreenPoint(a.nodes[0].transform.position);
        Priv(a, "Tap", sp);
        if (a.elemIdx != null) a.ElementScale(Vector3.up, 2.2f);
        a.FitToNodes();
        Canvas.ForceUpdateCanvases();
        Priv(ui, "UpdatePill");
        Shot("face", cam);

        a.SetSelectMode(0);
        a.SetMode(1);
        // the extra sphere was only there for the sphere frame; it must not sit in the
        // viewport behind the material sheet
        if (a.nodes.Count > 1) a.nodes[1].transform.gameObject.SetActive(false);
        a.Select(a.nodes[0]);
        var mf = typeof(UI).GetField("matSheet", BindingFlags.NonPublic | BindingFlags.Instance);
        var matGo = (GameObject)mf.GetValue(ui);
        ui.SheetSet(matGo, true);
        Priv(ui, "BindMaterial", a.selected);
        Canvas.ForceUpdateCanvases();
        Shot("material", cam);
        ui.SheetSet(matGo, false);
        Priv(ui, "Tool", "Smoothing");
        Canvas.ForceUpdateCanvases();
        Shot("smooth", cam);
        Priv(ui, "Tool", "Smoothing");
        Priv(ui, "OpenShapeSheet");
        Canvas.ForceUpdateCanvases();
        var rig = Object.FindFirstObjectByType<PreviewRig>();
        if (rig != null) rig.RenderNow(38f);
        Canvas.ForceUpdateCanvases();
        Shot("addsheet", cam);

        ui.OpenAssets(0);
        Canvas.ForceUpdateCanvases();
        Shot("textures", cam);
        ui.OpenAssets(1);
        Canvas.ForceUpdateCanvases();
        Shot("models", cam);
        ui.OpenAssets(2);
        Canvas.ForceUpdateCanvases();
        Shot("sketchfab", cam);

        Priv(ui, "ToggleSfTokenForShot");
        Canvas.ForceUpdateCanvases();
        Shot("sftoken", cam);
        Debug.Log("CAPTURE OK");
        EditorApplication.Exit(0);
    }


    public static void RigProof()
    {
        RigAssets.Ensure();
        var appGo = new GameObject("App");
        var app = appGo.AddComponent<App>();
        typeof(App).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(app, null);
        var uiGo = new GameObject("UI");
        var ui = uiGo.AddComponent<UI>();
        typeof(UI).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(ui, null);
        foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (mr != null && mr.gameObject.name != "Grid") Object.DestroyImmediate(mr.gameObject);
        var a = App.I;
        a.nodes.Clear();
        Priv(ui, "NewProject", (string)null);
        var capRt = new RenderTexture(1600, 720, 24);
        a.cam.targetTexture = capRt;
        var canvas = Object.FindFirstObjectByType<Canvas>();
        SetLayer(canvas.gameObject, 5);
        var uiCamGo = new GameObject("UICam");
        uiCam = uiCamGo.AddComponent<Camera>();
        uiCam.orthographic = true; uiCam.orthographicSize = 360f; uiCam.clearFlags = CameraClearFlags.Depth;
        uiCam.cullingMask = 1 << 5; uiCam.depth = 10f; uiCam.nearClipPlane = 0.1f; uiCam.farClipPlane = 100f;
        uiCam.transform.position = new Vector3(0f, 0f, -1f);
        canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = uiCam; canvas.planeDistance = 10f;
        uiCam.targetTexture = capRt;
        var task = Io.ImportGLB("/downloads/rig_Fox.glb");
        EditorApplication.update += () =>
        {
            if (!task.IsCompleted) return;
            Debug.Log("RIG result: " + task.Result);
            a.yaw = 35f; a.pitch = 15f;
            a.FitToNodes();
            Canvas.ForceUpdateCanvases();
            foreach (var r in RigView.All) r.Refresh();
            Shot("rig", a.cam);
            RigView.SetShow(false);
            RigView.SetShow(true);
            var rv = RigView.Current;
            rv.SelectClip(1);
            Canvas.ForceUpdateCanvases();
            rv.Seek(0.10f); Canvas.ForceUpdateCanvases(); Priv(ui, "LateUpdate");
            Shot("tl_a", a.cam);
            rv.Seek(0.45f); Canvas.ForceUpdateCanvases(); Priv(ui, "LateUpdate");
            Shot("tl_b", a.cam);
            RigView.SetShow(false);
            Shot("rig_off", a.cam);
            Debug.Log("RIG done");
            EditorApplication.Exit(0);
        };
    }

    public static void AuthorProof()
    {
        RigAssets.Ensure();
        var appGo = new GameObject("App");
        var app = appGo.AddComponent<App>();
        typeof(App).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(app, null);
        var uiGo = new GameObject("UI");
        var ui = uiGo.AddComponent<UI>();
        typeof(UI).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(ui, null);
        foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (mr != null && mr.gameObject.name != "Grid") Object.DestroyImmediate(mr.gameObject);
        var a = App.I;
        a.nodes.Clear();
        Priv(ui, "NewProject", (string)null);
        var capRt = new RenderTexture(1600, 720, 24);
        a.cam.targetTexture = capRt;
        var canvas = Object.FindFirstObjectByType<Canvas>();
        SetLayer(canvas.gameObject, 5);
        var uiCamGo = new GameObject("UICam");
        uiCam = uiCamGo.AddComponent<Camera>();
        uiCam.orthographic = true; uiCam.orthographicSize = 360f; uiCam.clearFlags = CameraClearFlags.Depth;
        uiCam.cullingMask = 1 << 5; uiCam.depth = 10f; uiCam.nearClipPlane = 0.1f; uiCam.farClipPlane = 100f;
        uiCam.transform.position = new Vector3(0f, 0f, -1f);
        canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = uiCam; canvas.planeDistance = 10f;
        uiCam.targetTexture = capRt;
        var task = Io.ImportGLB("/downloads/rig_Fox.glb");
        EditorApplication.update += () =>
        {
            if (!task.IsCompleted) return;
            Debug.Log("AUTH result: " + task.Result);
            a.yaw = 35f; a.pitch = 15f;
            a.FitToNodes();
            a.dist *= 0.55f;
            var rv = RigView.Current;
            var slF = (UnityEngine.UI.Slider[])typeof(UI).GetField("boneSl", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(ui);
            rv.SelectClip(rv.clips.Count);
            Canvas.ForceUpdateCanvases(); Priv(ui, "LateUpdate");
            int bi = 0;
            for (int i = 0; i < rv.bones.Length; i++) { Debug.Log("AUTH bone " + i + " " + rv.bones[i].name); if (rv.bones[i].name.ToLower().Contains("leg") && bi == 0) bi = i; }
            // simulate a tap on the joint
            a.UpdateCamera(); Canvas.ForceUpdateCanvases();
            var sp = a.cam.WorldToScreenPoint(rv.bones[bi].position);
            int picked = rv.PickBone(new Vector2(sp.x + 6f, sp.y - 5f));
            Debug.Log("AUTH tap pick expected " + bi + " got " + picked + " name " + (picked >= 0 ? rv.bones[picked].name : "-"));
            rv.Select(picked);
            Canvas.ForceUpdateCanvases(); Priv(ui, "LateUpdate");
            Shot("au_sel", a.cam);
            rv.Seek(0.5f);
            Priv(ui, "LateUpdate");
            slF[0].value = 70f;
            rv.SetKey(bi);
            var qA = rv.bones[bi].localRotation; var pA = rv.bones[bi].localPosition;
            rv.Seek(1.5f);
            Priv(ui, "LateUpdate");
            slF[1].value = -50f;
            rv.SetKey(bi);
            var qB = rv.bones[bi].localRotation; var pB = rv.bones[bi].localPosition;
            Debug.Log("AUTH keyA q=" + qA.ToString("F6") + " keyB q=" + qB.ToString("F6"));
            rv.Seek(0f); Canvas.ForceUpdateCanvases(); Priv(ui, "LateUpdate");
            Debug.Log("AUTH t=0.00 q=" + rv.bones[bi].localRotation.ToString("F6"));
            Shot("au_t0", a.cam);
            rv.Seek(0.5f); Canvas.ForceUpdateCanvases(); Priv(ui, "LateUpdate");
            var q1 = rv.bones[bi].localRotation;
            Debug.Log("AUTH t=0.50 q=" + q1.ToString("F6") + " exact=" + (q1 == qA && rv.bones[bi].localPosition == pA));
            Shot("au_a", a.cam);
            rv.Seek(1.0f); Canvas.ForceUpdateCanvases(); Priv(ui, "LateUpdate");
            Debug.Log("AUTH t=1.00 q=" + rv.bones[bi].localRotation.ToString("F6"));
            Shot("au_mid", a.cam);
            rv.Seek(1.5f); Canvas.ForceUpdateCanvases(); Priv(ui, "LateUpdate");
            var q2 = rv.bones[bi].localRotation;
            Debug.Log("AUTH t=1.50 q=" + q2.ToString("F6") + " exact=" + (q2 == qB && rv.bones[bi].localPosition == pB));
            Shot("au_b", a.cam);
            // scrub back many times
            bool allExact = true;
            for (int n = 0; n < 50; n++)
            {
                rv.Seek(n % 2 == 0 ? 0.5f : 1.5f); rv.Seek(Random.Range(0f, 3f));
                rv.Seek(0.5f); if (rv.bones[bi].localRotation != qA) allExact = false;
                rv.Seek(Random.Range(0f, 3f));
                rv.Seek(1.5f); if (rv.bones[bi].localRotation != qB) allExact = false;
            }
            Debug.Log("AUTH 100 scrub-backs exact=" + allExact);
            rv.Seek(0.5f); Canvas.ForceUpdateCanvases(); Priv(ui, "LateUpdate");
            Shot("au_a2", a.cam);
            // play the user's keys
            rv.time = 0f; rv.playing = true;
            for (int n = 0; n < 40; n++) { rv.time += 0.05f; rv.Sample(); }
            Debug.Log("AUTH played to t=" + rv.time.ToString("F2"));
            rv.playing = false;
            Debug.Log("AUTH done");
            EditorApplication.Exit(0);
        };
    }

    public static void ExportProof()
    {
        var appGo = new GameObject("App");
        var app = appGo.AddComponent<App>();
        typeof(App).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(app, null);
        var uiGo = new GameObject("UI");
        var ui = uiGo.AddComponent<UI>();
        typeof(UI).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(ui, null);
        foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (mr != null && mr.gameObject.name != "Grid") Object.DestroyImmediate(mr.gameObject);
        var a = App.I;
        a.nodes.Clear();
        a.projectName = "ExportProof";
        a.Add("cube", new Vector3(0f, 0.5f, 0f));
        a.Add("sphere", new Vector3(2f, 0.5f, 0f));
        a.Add("cylinder", new Vector3(-2f, 0.5f, 0f));
        Debug.Log("PROOF nodes " + a.nodes.Count);
        var task = Io.ExportGLB();
        EditorApplication.update += () =>
        {
            if (!task.IsCompleted) return;
            Debug.Log("PROOF result: " + task.Result.Replace("\n", " | "));
            EditorApplication.Exit(0);
        };
    }

    static void Shot(string name, Camera cam)
    {
        Canvas.ForceUpdateCanvases();
        int w = 1600, h = 720;
        var rt = cam.targetTexture;
        Graphics.SetRenderTarget(rt);
        GL.Clear(true, true, new Color(0.07f, 0.08f, 0.09f, 1f));

        cam.Render();
        uiCam.Render();

        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes("/downloads/ss_" + name + ".png", tex.EncodeToPNG());
        RenderTexture.active = null;
        Object.DestroyImmediate(tex);
        Debug.Log("CAPTURE saved " + name);
    }
}
