using System.Collections;
using System.IO;
using UnityEngine;

// Runs inside play mode: exports the open scene to GLB through the app's own export path,
// empties the scene, then imports that GLB back through the app's own import path and
// reports what landed in the scene.
public class PlayImportRunner : MonoBehaviour
{
    public static bool Finished, Ok;
    public static string Report = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoBoot()
    {
        if (!System.IO.File.Exists("/downloads/playimport_run")) return;
        if (UnityEngine.Object.FindFirstObjectByType<PlayImportRunner>() != null) return;
        var go = new GameObject("PlayImportRunner");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<PlayImportRunner>();
    }

    void Start()
    {
        StartCoroutine(Go());
    }

    IEnumerator Go()
    {
        yield return null;
        yield return null;
        var a = App.I;
        var sb = new System.Text.StringBuilder();

        a.Add("cube", new Vector3(-1.2f, 0.5f, 0f));
        a.Add("sphere", new Vector3(1.2f, 0.5f, 0f));
        a.Add("torus", new Vector3(0f, 0.4f, 1.4f));
        sb.Append("before=" + a.nodes.Count + "; ");
        Log("step start nodes=" + a.nodes.Count);

        var exp = Io.ExportGLB();
        while (!exp.IsCompleted) yield return null;
        if (exp.IsFaulted)
        {
            Finish(sb, false, "export threw " + Flatten(exp.Exception));
            yield break;
        }
        string msg = exp.Result;
        sb.Append("export=[" + msg.Replace("\n", " ") + "]; ");
        if (!msg.StartsWith("Exported GLB"))
        {
            Finish(sb, false, "export returned no file");
            yield break;
        }
        string path = msg.Substring(msg.IndexOf('\n') + 1).Trim();
        sb.Append("glbBytes=" + new FileInfo(path).Length + "; ");
        Log("exported " + path);

        a.Clear();
        sb.Append("afterClear=" + a.nodes.Count + "; ");
        yield return null;

        var imp = Io.ImportGLB(path);
        while (!imp.IsCompleted) yield return null;
        if (imp.IsFaulted)
        {
            Finish(sb, false, "import threw " + Flatten(imp.Exception));
            yield break;
        }
        sb.Append("import=[" + imp.Result + "]; ");
        Log("import returned");

        int meshes = 0, verts = 0;
        foreach (var n in a.nodes)
            foreach (var mf in n.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null) { meshes++; verts += mf.sharedMesh.vertexCount; }
        sb.Append("nodes=" + a.nodes.Count + "; meshes=" + meshes + "; verts=" + verts + "; ");

        a.FitToNodes();
        yield return null;
        Shot(a.cam, "/downloads/ss_import_play.png");

        Finish(sb, a.nodes.Count > 0 && meshes > 0 && verts > 0, null);
    }

    static string Flatten(System.Exception e)
    {
        while (e.InnerException != null) e = e.InnerException;
        return e.GetType().Name + ": " + e.Message;
    }

    static void Log(string m)
    {
        System.IO.File.AppendAllText("/downloads/playimport.txt", m + "\n");
    }

    static void Finish(System.Text.StringBuilder sb, bool ok, string why)
    {
        if (why != null) sb.Append(why + "; ");
        Ok = ok;
        sb.Append(ok ? "PLAYIMPORT OK" : "PLAYIMPORT FAIL");
        Report = sb.ToString();
        Log(Report);
        Finished = true;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.Exit(ok ? 0 : 1);
#endif
    }

    static void Shot(Camera cam, string file)
    {
        var old = cam.rect;
        cam.rect = new Rect(0f, 0f, 1f, 1f);
        int w = 1080, h = 1920;
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = null;
        Object.Destroy(tex);
        rt.Release();
        cam.rect = old;
        Debug.Log("PLAYIMPORT frame " + file);
    }
}
