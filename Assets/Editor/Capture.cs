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
        var appGo = new GameObject("App");
        var app = appGo.AddComponent<App>();
        typeof(App).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(app, null);
        var uiGo = new GameObject("UI");
        var ui = uiGo.AddComponent<UI>();
        typeof(UI).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(ui, null);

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

        Shot("start", cam);

        Priv(ui, "NewProject", (string)null);
        var a = App.I;
        a.Add("cube", new Vector3(0f, 0.5f, 0f));
        a.Add("sphere", new Vector3(-2.4f, 0.5f, 0.6f));
        a.Add("cylinder", new Vector3(2.4f, 0.75f, 0.6f));
        a.Add("torus", new Vector3(0.2f, 0.35f, 2.6f));
        a.Add("pyramid", new Vector3(-1.2f, 0.5f, 2.8f));
        a.Add("plane", new Vector3(1.6f, 0.01f, -2.2f));
        a.Select(a.nodes[0]);
        a.SetMode(1);
        a.yaw = 35f;
        a.pitch = 26f;
        a.FitToNodes();
        Shot("editor_move", cam);

        a.Select(a.nodes[0]);
        a.SetMode(3);
        Priv(ui, "Tool", "Material");
        Canvas.ForceUpdateCanvases();
        Shot("editor_material", cam);

        Priv(ui, "Tool", "Material");
        a.Select(a.nodes[1]);
        a.SetSegments(a.nodes[1], 8);
        Priv(ui, "ToggleMeshSheet");
        Canvas.ForceUpdateCanvases();
        Shot("editor_mesh", cam);

        Debug.Log("CAPTURE OK");
        EditorApplication.Exit(0);
    }

    static void Shot(string name, Camera cam)
    {
        Canvas.ForceUpdateCanvases();
        int w = 1600, h = 720;
        var rt = new RenderTexture(w, h, 24);
        Graphics.SetRenderTarget(rt);
        GL.Clear(true, true, new Color(0.07f, 0.08f, 0.09f, 1f));

        cam.targetTexture = rt;
        cam.Render();
        uiCam.targetTexture = rt;
        uiCam.Render();

        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes("/downloads/ss_" + name + ".png", tex.EncodeToPNG());
        cam.targetTexture = null;
        uiCam.targetTexture = null;
        RenderTexture.active = null;
        Object.DestroyImmediate(tex);
        rt.Release();
        Debug.Log("CAPTURE saved " + name);
    }
}
