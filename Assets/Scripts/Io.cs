using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using GLTFast;
using GLTFast.Export;

[Serializable]
public class ProjectIndex
{
    public string id;
    public string name;
    public string date;
    public int nodes;
    public long size;
}

public static class Io
{
    public static string Root { get { return Path.Combine(Application.persistentDataPath, "scenestudio"); } }
    public static string ProjectsDir { get { return Path.Combine(Root, "projects"); } }
    public static string ExportDir { get { return Path.Combine(Root, "export"); } }

    public static void Ensure()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(ProjectsDir);
        Directory.CreateDirectory(ExportDir);
    }

    public static string NewId() { return DateTime.Now.ToString("yyyyMMdd_HHmmss"); }

    public static void Save(ProjectData d, byte[] thumb)
    {
        Ensure();
        string dir = Path.Combine(ProjectsDir, App.I.projectId);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "scene.json"), JsonUtility.ToJson(d, true));
        if (thumb != null) File.WriteAllBytes(Path.Combine(dir, "thumb.png"), thumb);
    }

    public static List<ProjectIndex> List()
    {
        Ensure();
        var list = new List<ProjectIndex>();
        foreach (var dir in Directory.GetDirectories(ProjectsDir))
        {
            var f = Path.Combine(dir, "scene.json");
            if (!File.Exists(f)) continue;
            try
            {
                var d = JsonUtility.FromJson<ProjectData>(File.ReadAllText(f));
                var pi = new ProjectIndex();
                pi.id = Path.GetFileName(dir);
                pi.name = d.name;
                pi.date = d.date;
                pi.nodes = d.nodes != null ? d.nodes.Count : 0;
                pi.size = new FileInfo(f).Length;
                list.Add(pi);
            }
            catch { }
        }
        list.Sort((a, b) => string.Compare(b.id, a.id));
        return list;
    }

    public static ProjectData Load(string id)
    {
        var f = Path.Combine(ProjectsDir, id, "scene.json");
        if (!File.Exists(f)) return null;
        return JsonUtility.FromJson<ProjectData>(File.ReadAllText(f));
    }

    public static Texture2D Thumb(string id)
    {
        var f = Path.Combine(ProjectsDir, id, "thumb.png");
        if (!File.Exists(f)) return null;
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(f));
        return t;
    }

    public static byte[] CaptureThumb(int size)
    {
        var app = App.I;
        if (app == null || app.cam == null) return null;
        var rt = new RenderTexture(size, size, 24);
        var prev = app.cam.targetTexture;
        float prevAspect = app.cam.aspect;
        app.cam.targetTexture = rt;
        app.cam.aspect = 1f;               // square tile: fill it instead of letterboxing
        app.cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        tex.Apply();
        app.cam.targetTexture = prev;
        app.cam.aspect = prevAspect;
        RenderTexture.active = null;
        var png = tex.EncodeToPNG();
        UnityEngine.Object.Destroy(tex);
        rt.Release();
        return png;
    }

    // ---------- GLB ----------
    public static async Task<string> ExportGLB()
    {
        Ensure();
        var roots = new List<GameObject>();
        foreach (var n in App.I.nodes) if (n != null && !n.hidden) roots.Add(n.gameObject);
        if (roots.Count == 0) return "Nothing to export";
        string path = Path.Combine(ExportDir, San(App.I.projectName) + ".glb");
        var settings = new ExportSettings { Format = GltfFormat.Binary };
        var export = new GameObjectExport(settings);
        // editor-only helpers (selection outline) must not end up in the file
        var hidden = new List<GameObject>();
        foreach (var r in roots)
            foreach (var t in r.GetComponentsInChildren<Transform>(false))
                if (t != null && t.name == "SelectionOutline") { hidden.Add(t.gameObject); t.gameObject.SetActive(false); }
        export.AddScene(roots.ToArray(), App.I.projectName);
        bool ok = await export.SaveToFileAndDispose(path);
        foreach (var h in hidden) if (h != null) h.SetActive(true);
        return ok ? "Exported GLB\n" + path : "GLB export failed";
    }

    public static async Task<string> ImportGLB(string path)
    {
        try
        {
            var gltf = Application.isPlaying ? new GltfImport() : new GltfImport(null, new UninterruptedDeferAgent());
            var uri = new Uri("file://" + Path.GetDirectoryName(path) + "/");
            bool loaded = await gltf.Load(File.ReadAllBytes(path), uri);
            if (!loaded) return "Could not read that GLB";
            var holder = new GameObject(Path.GetFileNameWithoutExtension(path));
            holder.transform.SetParent(App.I.world, false);
            bool ok = await gltf.InstantiateMainSceneAsync(holder.transform);
            if (!ok) return "Could not build the model";
            var n = holder.AddComponent<Node>();
            n.kind = "imported";
            n.src = path;
            var r = holder.GetComponentInChildren<MeshRenderer>();
            if (r != null) { n.rend = r; n.mat = r.material; }
            // bring any model (skinned ones included) to about 2 units tall and stand it on the grid
            Bounds nb = RigView.ModelBounds(holder);
            float ext = Mathf.Max(nb.size.x, Mathf.Max(nb.size.y, nb.size.z));
            if (ext > 0.0001f)
            {
                holder.transform.localScale = holder.transform.localScale * (2f / ext);
                var nb2 = RigView.ModelBounds(holder);
                holder.transform.position += new Vector3(-nb2.center.x, -nb2.min.y, -nb2.center.z);
            }
            App.I.nodes.Add(n);
            App.I.Select(n);
            var rig = RigView.Attach(holder);
            if (rig != null && UI.Inst != null) UI.Inst.ShowTimeline(rig, RigView.Show);
            if (rig != null) return "Imported " + holder.name + ": " + rig.BoneCount + " bones, " + rig.ClipCount + " clips";
            return "Imported " + holder.name;
        }
        catch (Exception e) { return "Import failed: " + e.Message; }
    }

    // ---------- OBJ ----------
    public static string ExportOBJ()
    {
        Ensure();
        var sb = new StringBuilder();
        sb.AppendLine("# Scene Studio export");
        int baseIndex = 1;
        foreach (var n in App.I.nodes)
        {
            if (n == null || n.hidden) continue;
            var mf = n.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            var m = mf.sharedMesh;
            var t = mf.transform;
            sb.AppendLine("o " + n.name);
            foreach (var v in m.vertices) sb.AppendLine("v " + F(t.TransformPoint(v)));
            foreach (var v in m.normals) sb.AppendLine("vn " + F(t.TransformDirection(v)));
            for (int i = 0; i < m.triangles.Length; i += 3)
            {
                int a = baseIndex + m.triangles[i], b = baseIndex + m.triangles[i + 1], c = baseIndex + m.triangles[i + 2];
                sb.AppendLine("f " + a + "//" + a + " " + b + "//" + b + " " + c + "//" + c);
            }
            baseIndex += m.vertexCount;
        }
        string path = Path.Combine(ExportDir, San(App.I.projectName) + ".obj");
        File.WriteAllText(path, sb.ToString());
        return "Exported OBJ\n" + path;
    }

    static string F(Vector3 v) { return v.x.ToString("0.#####") + " " + v.y.ToString("0.#####") + " " + v.z.ToString("0.#####"); }
    public static string San(string s) { foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_'); return s; }

    // ---------- files ----------
    public static List<string> Files(string dir, params string[] ext)
    {
        var list = new List<string>();
        try
        {
            if (!Directory.Exists(dir)) return list;
            foreach (var f in Directory.GetFiles(dir))
                foreach (var e in ext)
                    if (f.EndsWith(e, StringComparison.OrdinalIgnoreCase)) { list.Add(f); break; }
        }
        catch { }
        list.Sort();
        return list;
    }

    public static string[] BrowseDirs()
    {
        var cands = new List<string>();
        cands.Add(ExportDir);
        cands.Add("/storage/emulated/0/Download");
        cands.Add("/storage/emulated/0/Pictures");
        cands.Add("/storage/emulated/0/DCIM/Camera");
        cands.Add("/storage/emulated/0/Documents");
        var ok = new List<string>();
        foreach (var c in cands) { try { if (Directory.Exists(c)) ok.Add(c); } catch { } }
        return ok.ToArray();
    }
}
