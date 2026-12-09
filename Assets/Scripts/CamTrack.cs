using System.Collections.Generic;
using UnityEngine;

// Camera animation track: keys holding position, rotation and field of view, sampled by time.
// Keys live in project JSON next to the scene nodes, so a saved project keeps its camera move.
[System.Serializable]
public class CamKeyData
{
    public float t;
    public float[] p;
    public float[] r;
    public float fov;
    public int ease; // 0 linear, 1 smooth (smoothstep on the segment)
}

public class CamKey
{
    public float t;
    public Vector3 pos;
    public Vector3 euler;
    public float fov;
    public int ease;
}

public static class CamTrack
{
    public static readonly List<CamKey> keys = new List<CamKey>();
    // the camera shares the object timeline, so a key at 2 s means the same thing in both panels
    public static float dur { get { return ObjAnim.dur; } set { ObjAnim.dur = value; } }
    public static int fps { get { return ObjAnim.fps; } set { ObjAnim.fps = value; } }
    public static float time { get { return ObjAnim.time; } set { ObjAnim.time = value; } }
    public static bool playing;
    public static bool preview;   // true while the viewport camera is driven by the track
    public static int easeMode = 1;   // easing applied to newly inserted keys: 0 linear, 1 smooth

    public static bool HasKeys { get { return keys.Count > 0; } }
    public static int Count { get { return keys.Count; } }
    public static int Dirty { get; private set; }   // bumped on every change, the path mesh watches it

    static void Touch() { Dirty++; }

    public static void Sort()
    {
        keys.Sort((a, b) => a.t.CompareTo(b.t));
        Touch();
    }

    public static int Insert(float t, Vector3 pos, Vector3 euler, float fov, int ease)
    {
        t = Mathf.Clamp(t, 0f, Mathf.Max(dur, 0.01f));
        for (int i = 0; i < keys.Count; i++)
            if (Mathf.Abs(keys[i].t - t) < 0.001f)
            {
                keys[i].pos = pos; keys[i].euler = euler; keys[i].fov = fov; keys[i].ease = ease;
                Touch();
                return i;
            }
        var k = new CamKey { t = t, pos = pos, euler = euler, fov = fov, ease = ease };
        keys.Add(k);
        Sort();
        return keys.IndexOf(k);
    }

    public static int Nearest(float t)
    {
        int best = -1; float bd = 1e9f;
        for (int i = 0; i < keys.Count; i++)
        {
            float d = Mathf.Abs(keys[i].t - t);
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    public static bool DeleteNearest(float t, float tolerance = 0.25f)
    {
        int i = Nearest(t);
        if (i < 0 || Mathf.Abs(keys[i].t - t) > tolerance) return false;
        keys.RemoveAt(i);
        Touch();
        return true;
    }

    public static void Clear() { keys.Clear(); Touch(); }

    static float Ease(float local, int ease)
    {
        if (ease == 1) return local * local * (3f - 2f * local);   // smoothstep
        return local;
    }

    // Samples the track at time t. Before the first key it holds the first, after the last it
    // holds the last, so a preview never snaps away from the move he authored.
    public static bool Sample(float t, out Vector3 pos, out Quaternion rot, out float fov)
    {
        pos = Vector3.zero; rot = Quaternion.identity; fov = 45f;
        if (keys.Count == 0) return false;
        if (keys.Count == 1 || t <= keys[0].t)
        {
            var k0 = keys[0];
            pos = k0.pos; rot = Quaternion.Euler(k0.euler); fov = k0.fov;
            return true;
        }
        var last = keys[keys.Count - 1];
        if (t >= last.t) { pos = last.pos; rot = Quaternion.Euler(last.euler); fov = last.fov; return true; }
        for (int i = 0; i < keys.Count - 1; i++)
        {
            var a = keys[i]; var b = keys[i + 1];
            if (t < a.t || t > b.t) continue;
            float span = Mathf.Max(b.t - a.t, 1e-5f);
            float u = Ease(Mathf.Clamp01((t - a.t) / span), a.ease);
            pos = Vector3.Lerp(a.pos, b.pos, u);
            rot = Quaternion.Slerp(Quaternion.Euler(a.euler), Quaternion.Euler(b.euler), u);
            fov = Mathf.Lerp(a.fov, b.fov, u);
            return true;
        }
        pos = last.pos; rot = Quaternion.Euler(last.euler); fov = last.fov;
        return true;
    }

    public static void Save(ProjectData d)
    {
        d.camKeys = new List<CamKeyData>();
        foreach (var k in keys)
            d.camKeys.Add(new CamKeyData
            {
                t = k.t,
                p = new[] { k.pos.x, k.pos.y, k.pos.z },
                r = new[] { k.euler.x, k.euler.y, k.euler.z },
                fov = k.fov,
                ease = k.ease
            });
        d.camDur = dur; d.camFps = fps;
    }

    public static void Load(ProjectData d)
    {
        keys.Clear();
        dur = d.camDur > 0.01f ? d.camDur : 6f;
        fps = d.camFps > 0 ? d.camFps : 30;
        time = 0f; playing = false; preview = false;
        if (d.camKeys != null)
            foreach (var c in d.camKeys)
            {
                if (c.p == null || c.p.Length < 3 || c.r == null || c.r.Length < 3) continue;
                keys.Add(new CamKey
                {
                    t = c.t,
                    pos = new Vector3(c.p[0], c.p[1], c.p[2]),
                    euler = new Vector3(c.r[0], c.r[1], c.r[2]),
                    fov = c.fov > 0f ? c.fov : 45f,
                    ease = c.ease
                });
            }
        Sort();
    }
}

// Draws the camera move in the viewport: the path as a line, a small frustum at every key and a
// marker at the playhead. Rebuilt only when the track changes, so it costs nothing while idle.
public class CamPathDraw : MonoBehaviour
{
    Mesh mesh;
    MeshRenderer mr;
    Material mat;
    int seenDirty = -1;
    int seenFrames = 0;

    public static CamPathDraw Create(Transform parent)
    {
        var go = new GameObject("CamPath");
        if (parent != null) go.transform.SetParent(parent, false);
        var d = go.AddComponent<CamPathDraw>();
        d.Build();
        return d;
    }

    void Build()
    {
        if (mat == null)
        {
            mat = Resources.Load<Material>("Materials/MatCamPath");
            if (mat == null)
            {
                var sh = Shader.Find("Sprites/Default");
                if (sh != null) mat = new Material(sh);
            }
        }
        var mf = gameObject.GetComponent<MeshFilter>();
        if (mf == null) mf = gameObject.AddComponent<MeshFilter>();
        if (mr == null) mr = gameObject.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mesh = new Mesh();
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mf.sharedMesh = mesh;
    }

    void LateUpdate()
    {
        if (mesh == null) Build();
        if (seenDirty == CamTrack.Dirty && seenFrames == CamTrack.Count) return;
        seenDirty = CamTrack.Dirty; seenFrames = CamTrack.Count;
        Rebuild();
    }

    void Rebuild()
    {
        mesh.Clear();
        var verts = new List<Vector3>();
        var cols = new List<Color>();
        Color path = new Color(1f, 0.78f, 0.2f, 0.95f);
        Color fr = new Color(0.55f, 0.75f, 1f, 0.75f);
        Color ph = new Color(0.25f, 1f, 0.45f, 1f);
        Vector3 pos = Vector3.zero, outP = Vector3.zero; Quaternion rot; float fov;
        if (CamTrack.HasKeys)
        {
            int n = 96;
            float last = -1e9f;
            for (int i = 0; i <= n; i++)
            {
                float t = CamTrack.dur * i / n;
                if (!CamTrack.Sample(t, out pos, out rot, out fov)) break;
                if (last > -1e8f) { verts.Add(outP); cols.Add(path); verts.Add(pos); cols.Add(path); }
                outP = pos; last = t;
            }
            foreach (var k in CamTrack.keys) Frustum(k.pos, Quaternion.Euler(k.euler), k.fov, 1.1f, verts, cols, fr);
        }
        if (CamTrack.Sample(CamTrack.time, out pos, out rot, out fov))
        {
            Frustum(pos, rot, fov, 1.1f, verts, cols, ph);
            float s = 0.18f;
            verts.Add(pos + Vector3.left * s); cols.Add(ph); verts.Add(pos + Vector3.right * s); cols.Add(ph);
            verts.Add(pos + Vector3.down * s); cols.Add(ph); verts.Add(pos + Vector3.up * s); cols.Add(ph);
            verts.Add(pos + Vector3.back * s); cols.Add(ph); verts.Add(pos + Vector3.forward * s); cols.Add(ph);
        }
        if (verts.Count == 0) return;
        mesh.SetVertices(verts);
        mesh.SetColors(cols);
        var idx = new int[verts.Count];
        for (int i = 0; i < idx.Length; i++) idx[i] = i;
        mesh.SetIndices(idx, MeshTopology.Lines, 0);
        mesh.RecalculateBounds();
    }

    // A wire frustum: near rectangle, far rectangle, four connectors and a short up vector.
    static void Frustum(Vector3 p, Quaternion r, float fov, float len, List<Vector3> v, List<Color> c, Color col)
    {
        float h = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * len;
        float w = h * 1.78f;
        float nz = len * 0.12f;
        float nh = h * 0.12f, nw = w * 0.12f;
        Vector3 F(float x, float y, float z) { return p + r * new Vector3(x, y, z); }
        Vector3[] near = { F(-nw, -nh, nz), F(nw, -nh, nz), F(nw, nh, nz), F(-nw, nh, nz) };
        Vector3[] far = { F(-w, -h, len), F(w, -h, len), F(w, h, len), F(-w, h, len) };
        for (int i = 0; i < 4; i++)
        {
            v.Add(near[i]); c.Add(col); v.Add(near[(i + 1) % 4]); c.Add(col);
            v.Add(far[i]); c.Add(col); v.Add(far[(i + 1) % 4]); c.Add(col);
            v.Add(near[i]); c.Add(col); v.Add(far[i]); c.Add(col);
        }
        v.Add(p); c.Add(col); v.Add(F(0f, h * 1.35f, len * 0.55f)); c.Add(col);
    }
}
