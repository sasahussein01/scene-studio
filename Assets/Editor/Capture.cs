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

    public static void KeysProof()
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
        Directory.CreateDirectory("/downloads");
        var fox = File.ReadAllBytes("Assets/Resources/Samples/Fox.bytes");
        File.WriteAllBytes("/downloads/rig_Fox.glb", fox);
        var task = Io.ImportGLB("/downloads/rig_Fox.glb");
        string snapJson = null;
        Quaternion qA = Quaternion.identity, qB = Quaternion.identity;
        string boneName = null;
        float started = 0f;
        int stage = 0;
        EditorApplication.update += () =>
        {
            if (stage == 0)
            {
                if (!task.IsCompleted) return;
                var rv = RigView.Current;
                if (rv == null) { Debug.LogError("KEYS no rig"); EditorApplication.Exit(1); return; }
                rv.SelectClip(rv.clips.Count);
                int bi = 0;
                for (int i = 0; i < rv.bones.Length; i++) if (rv.bones[i].name == "b_LeftLeg01_015") bi = i;
                boneName = rv.bones[bi].name;
                rv.Select(bi);
                rv.Seek(0.5f);
                rv.bones[bi].localRotation = Quaternion.Euler(70f, 0f, 0f);
                rv.SetKey(bi);
                qA = rv.bones[bi].localRotation;
                rv.Seek(1.5f);
                rv.bones[bi].localRotation = Quaternion.Euler(-50f, 0f, 0f);
                rv.SetKey(bi);
                qB = rv.bones[bi].localRotation;
                var d = App.I.Snapshot();
                snapJson = JsonUtility.ToJson(d, true);
                Debug.Log("KEYS authored bone=" + boneName + " A=" + qA.ToString("F6") + " B=" + qB.ToString("F6"));
                Debug.Log("KEYS snapshot bytes=" + snapJson.Length + " hasRig=" + snapJson.Contains("rig") + " hasSrc=" + snapJson.Contains("src"));
                File.WriteAllText("/tmp/keys_scene.json", snapJson);
                App.I.Clear();
                RigView.Current = null;
                Debug.Log("KEYS scene cleared, nodes=" + App.I.nodes.Count);
                stage = 1;
                started = Time.realtimeSinceStartup;
                return;
            }
            if (stage == 1)
            {
                var reloaded = JsonUtility.FromJson<ProjectData>(File.ReadAllText("/tmp/keys_scene.json"));
                Debug.Log("KEYS reloaded json nodes=" + reloaded.nodes.Count + " kind=" + reloaded.nodes[0].kind + " src=" + reloaded.nodes[0].src);
                App.I.Load(reloaded);
                stage = 2;
                started = Time.realtimeSinceStartup;
                return;
            }
            if (stage == 2)
            {
                var rv = RigView.Current;
                bool ready = rv != null && rv.keys.Count > 0 && App.I.nodes.Count > 0;
                if (!ready)
                {
                    if (Time.realtimeSinceStartup - started > 60f) { Debug.LogError("KEYS restore timeout nodes=" + App.I.nodes.Count + " rig=" + (rv != null)); EditorApplication.Exit(1); }
                    return;
                }
                int bi = -1;
                for (int i = 0; i < rv.bones.Length; i++) if (rv.bones[i].name == boneName) bi = i;
                Debug.Log("KEYS restored bones=" + rv.BoneCount + " keyedBones=" + rv.keys.Count + " boneIndex=" + bi + " authoredClip=" + rv.IsAuthored + " cur=" + rv.cur);
                rv.Seek(0.5f);
                var q1 = rv.bones[bi].localRotation;
                rv.Seek(1.5f);
                var q2 = rv.bones[bi].localRotation;
                Debug.Log("KEYS after reload A=" + q1.ToString("F6") + " exact=" + (q1 == qA));
                Debug.Log("KEYS after reload B=" + q2.ToString("F6") + " exact=" + (q2 == qB));
                bool all = true;
                for (int n = 0; n < 30; n++)
                {
                    rv.Seek(Random.Range(0f, 3f));
                    rv.Seek(0.5f);
                    if (rv.bones[bi].localRotation != qA) all = false;
                }
                Debug.Log("KEYS 30 scrub-backs exact=" + all);
                a.yaw = 35f; a.pitch = 15f;
                a.FitToNodes();
                Canvas.ForceUpdateCanvases();
                foreach (var r in RigView.All) r.Refresh();
                Priv(ui, "LateUpdate");
                Shot("keys", a.cam);
                Debug.Log("KEYS done");
                EditorApplication.Exit(0);
            }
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
