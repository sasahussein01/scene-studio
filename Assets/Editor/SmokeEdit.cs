using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class SmokeEdit
{
    static float deadline;

    public static void Run()
    {
        var appGo = new GameObject("App");
        var app = appGo.AddComponent<App>();
        typeof(App).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(app, null);
        var uiGo = new GameObject("UI");
        var ui = uiGo.AddComponent<UI>();
        typeof(UI).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(ui, null);
        Debug.Log("SMOKE init app=" + (App.I != null) + " ui=" + (UI.I != null) + " editing=" + UI.I.Editing);
        deadline = Time.realtimeSinceStartup + 200f;
        EditorApplication.update += Pump;
        Chain();
    }

    static void Pump()
    {
        if (Time.realtimeSinceStartup > deadline) { Debug.Log("SMOKE TIMEOUT"); EditorApplication.Exit(2); }
    }

    static async void Chain()
    {
        try
        {
            var app = App.I;
            app.Add("cube", new Vector3(0f, 0.5f, 0f));
            app.Add("torus", new Vector3(2f, 0.5f, 0f));
            app.Add("pyramid", new Vector3(-2f, 0.5f, 0f));
            app.SetMode(1); app.SetMode(2); app.SetMode(3); app.SetMode(1);
            Debug.Log("SMOKE scene nodes=" + app.nodes.Count + " selected=" + (app.selected != null));
            app.projectName = "smoke";
            app.projectId = "smoke_" + DateTime.Now.ToString("HHmmss");
            Io.Save(app.Snapshot(), null);
            var reopened = Io.Load(app.projectId);
            Debug.Log("SMOKE project save/load nodes=" + (reopened != null ? reopened.nodes.Count : -1));
            Debug.Log("SMOKE obj " + Io.ExportOBJ().Replace("\n", " | "));
            string msg = await Io.ExportGLB();
            Debug.Log("SMOKE glb export " + msg.Replace("\n", " | "));
            var files = Directory.GetFiles(Io.ExportDir, "*.glb");
            foreach (var f in files)
            {
                var b = File.ReadAllBytes(f);
                bool magic = b.Length > 12 && b[0] == 'g' && b[1] == 'l' && b[2] == 'T' && b[3] == 'F';
                Debug.Log("SMOKE glb " + Path.GetFileName(f) + " bytes=" + b.Length + " magicOK=" + magic);
            }
            if (files.Length > 0)
            {
                string imp = await Io.ImportGLB(files[0]);
                Debug.Log("SMOKE glb import " + imp);
            }
            Debug.Log("SMOKE OK nodes=" + app.nodes.Count);
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.Log("SMOKE FAIL " + e); EditorApplication.Exit(3); }
    }
}
