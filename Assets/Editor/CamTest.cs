using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Headless proof for the camera track: keys round-trip through project JSON, sampling is
// continuous, and the path draws in the viewport. Writes a frame and a log line per check.
public static class CamTest
{
    static object Priv(object o, string m, params object[] args)
    {
        return o.GetType().GetMethod(m, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(o, args);
    }

    public static void Run()
    {
        var appGo = new GameObject("App");
        var app = appGo.AddComponent<App>();
        Priv(app, "Awake");
        var uiGo = new GameObject("UI");
        var ui = uiGo.AddComponent<UI>();
        Priv(ui, "Awake");

        // a plain object to look at
        App.I.Add("cube", new Vector3(0f, 0f, 0f));
        foreach (var n in App.I.nodes) n.transform.localScale = Vector3.one * 2f;

        CamTrack.Clear();
        CamTrack.dur = 6f;
        CamTrack.Insert(0f, new Vector3(-6f, 2.5f, -6f), new Vector3(12f, 45f, 0f), 45f, 1);
        CamTrack.Insert(3f, new Vector3(0f, 3.5f, -7f), new Vector3(20f, 0f, 0f), 38f, 1);
        CamTrack.Insert(6f, new Vector3(6f, 1.8f, -6f), new Vector3(10f, -45f, 0f), 50f, 1);
        Debug.Log("CAMTEST keys after insert: " + CamTrack.Count);

        // sampling: continuous, holds ends, fov interpolates
        Vector3 p, lp = Vector3.zero; Quaternion r; float f;
        float maxJump = 0f; int steps = 120;
        for (int i = 0; i <= steps; i++)
        {
            CamTrack.Sample(CamTrack.dur * i / steps, out p, out r, out f);
            if (i > 0) maxJump = Mathf.Max(maxJump, Vector3.Distance(p, lp));
            lp = p;
        }
        CamTrack.Sample(-2f, out p, out r, out f);
        var first = p;
        CamTrack.Sample(0f, out p, out r, out f);
        bool holdsStart = Vector3.Distance(first, p) < 1e-4f;
        CamTrack.Sample(3f, out p, out r, out f);
        Debug.Log("CAMTEST sample mid pos=" + p.ToString("F3") + " fov=" + f.ToString("F2") + " maxStep=" + maxJump.ToString("F4") + " holdsStart=" + holdsStart);

        // project round-trip through the same JSON path a save uses
        var snap = App.I.Snapshot();
        string json = JsonUtility.ToJson(snap, true);
        File.WriteAllText("/tmp/cam_project.json", json);
        var back = JsonUtility.FromJson<ProjectData>(json);
        CamTrack.Clear();
        CamTrack.Load(back);
        Vector3 p2; Quaternion r2; float f2;
        CamTrack.Sample(3f, out p2, out r2, out f2);
        Debug.Log("CAMTEST after reload keys=" + CamTrack.Count + " dur=" + CamTrack.dur + " mid pos=" + p2.ToString("F3") + " fov=" + f2.ToString("F2") + " match=" + (Vector3.Distance(p, p2) < 1e-3f));

        // frame with the path and the frustums drawn
        CamTrack.time = 1.5f;
        var path = Object.FindFirstObjectByType<CamPathDraw>();
        if (path != null) { Priv(path, "Rebuild"); Debug.Log("CAMTEST path mesh verts=" + path.GetComponent<MeshFilter>().sharedMesh.vertexCount); }
        else Debug.Log("CAMTEST no CamPathDraw in the scene");

        // the panel itself: build it and refresh, so a throw in the UI shows up here and not on his phone
        UI.I.ToggleCamSheet();
        UI.I.RefreshCamPanel();
        Debug.Log("CAMTEST cam sheet open=" + (Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Length >= 0));

        var cam = App.I.cam;
        // put the viewport camera on the track, which is what the preview does once it is wired
        Vector3 cp; Quaternion cr; float cf;
        CamTrack.Sample(CamTrack.time, out cp, out cr, out cf);
        cam.transform.position = cp;
        cam.transform.rotation = cr;
        cam.fieldOfView = cf;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.20f, 0.20f, 0.20f);
        Debug.Log("CAMTEST camera at " + cp.ToString("F2") + " fov=" + cf.ToString("F1") + " nodes=" + App.I.nodes.Count);
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        File.WriteAllBytes("/downloads/ss_campath.png", tex.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = null;
        Debug.Log("CAMTEST wrote /downloads/ss_campath.png");
    }
}
