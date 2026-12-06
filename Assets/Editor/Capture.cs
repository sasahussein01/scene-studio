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

        // keep the capture render target attached for the whole run, so camera pixel
        // sizes and aspect are the real 1600x720 ones while the frames are built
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
        Priv(ui, "OpenShapeSheet");
        Canvas.ForceUpdateCanvases();
        var rig = Object.FindFirstObjectByType<PreviewRig>();
        if (rig != null) rig.RenderNow(38f);
        Canvas.ForceUpdateCanvases();
        Shot("addsheet", cam);

        Debug.Log("CAPTURE OK");
        EditorApplication.Exit(0);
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
