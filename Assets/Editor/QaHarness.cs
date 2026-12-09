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
            "shape_sphere","shape_cylinder","shape_plane","shape_torus","chevron","home","menu","undo","redo","refresh","gear","plus" };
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

        string[] tools = { "Move", "Rotate", "Scale", "Material", "Smoothing", "Copy", "Hide", "Delete", "Group", "Segments", "Pivot", "Rigging", "Add", "Export" };
        // Export goes last: in this harness it has killed the run before, so everything else must
        // have reported before it can take the process down
        tools = new[] { "Move", "Rotate", "Scale", "Material", "Smoothing", "Copy", "Hide", "Delete", "Group", "Segments", "Pivot", "Rigging", "Add", "Export" };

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

        // undo / redo, which are separate icon buttons
        try { Priv(ui, "Undo"); Debug.Log("QA Undo | toast=\"" + ToastNow() + "\""); }
        catch (Exception e) { Debug.Log("QA Undo | THREW " + e.Message); }
        try { Priv(ui, "Redo"); Debug.Log("QA Redo | toast=\"" + ToastNow() + "\""); }
        catch (Exception e) { Debug.Log("QA Redo | THREW " + e.Message); }

        Debug.Log("QA objects after the walk: " + App.I.nodes.Count);
        Debug.Log("QA done");
    }
}
