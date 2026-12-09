using System.Collections.Generic;
using UnityEngine;

// Object animation: position, rotation and scale keys per object, on one shared timeline.
// Keys live with the node so they save with the project; sampling is the same shape as the
// camera track, linear by default with a smooth option per key.
[System.Serializable]
public class ObjKeyData
{
    public float t;
    public float[] p;
    public float[] r;
    public float[] s;
    public int ease;
}

public class ObjKey
{
    public float t;
    public Vector3 pos, euler, scale;
    public int ease;
}

public static class ObjAnim
{
    public static float dur = 4f;
    public static int fps = 30;
    public static float time;
    public static bool playing;

    public static int KeyCount(Node n) { return n == null || n.keys == null ? 0 : n.keys.Count; }
    public static bool AnyKeys()
    {
        foreach (var n in App.I.nodes) if (n != null && n.keys != null && n.keys.Count > 0) return true;
        return false;
    }

    public static void SetKey(Node n, float t)
    {
        if (n == null) return;
        if (n.keys == null) n.keys = new List<ObjKey>();
        t = Mathf.Clamp(t, 0f, dur);
        foreach (var k in n.keys)
            if (Mathf.Abs(k.t - t) < 0.001f)
            {
                k.pos = n.transform.position; k.euler = n.transform.eulerAngles; k.scale = n.transform.localScale;
                return;
            }
        n.keys.Add(new ObjKey
        {
            t = t,
            pos = n.transform.position,
            euler = n.transform.eulerAngles,
            scale = n.transform.localScale,
            ease = 1
        });
        n.keys.Sort((a, b) => a.t.CompareTo(b.t));
    }

    public static bool DeleteNearest(Node n, float t, float tol = 0.3f)
    {
        if (n == null || n.keys == null) return false;
        int best = -1; float bd = 1e9f;
        for (int i = 0; i < n.keys.Count; i++)
        {
            float d = Mathf.Abs(n.keys[i].t - t);
            if (d < bd) { bd = d; best = i; }
        }
        if (best < 0 || bd > tol) return false;
        n.keys.RemoveAt(best);
        return true;
    }

    static float Ease(float u, int ease) { return ease == 1 ? u * u * (3f - 2f * u) : u; }

    public static bool Sample(Node n, float t, out Vector3 p, out Quaternion r, out Vector3 s)
    {
        p = Vector3.zero; r = Quaternion.identity; s = Vector3.one;
        if (n == null || n.keys == null || n.keys.Count == 0) return false;
        var k0 = n.keys[0];
        if (n.keys.Count == 1 || t <= k0.t) { p = k0.pos; r = Quaternion.Euler(k0.euler); s = k0.scale; return true; }
        var kl = n.keys[n.keys.Count - 1];
        if (t >= kl.t) { p = kl.pos; r = Quaternion.Euler(kl.euler); s = kl.scale; return true; }
        for (int i = 0; i < n.keys.Count - 1; i++)
        {
            var a = n.keys[i]; var b = n.keys[i + 1];
            if (t < a.t || t > b.t) continue;
            float u = Ease(Mathf.Clamp01((t - a.t) / Mathf.Max(b.t - a.t, 1e-5f)), a.ease);
            p = Vector3.Lerp(a.pos, b.pos, u);
            r = Quaternion.Slerp(Quaternion.Euler(a.euler), Quaternion.Euler(b.euler), u);
            s = Vector3.Lerp(a.scale, b.scale, u);
            return true;
        }
        return false;
    }

    public static void Apply(float t)
    {
        foreach (var n in App.I.nodes)
        {
            if (n == null) continue;
            Vector3 p; Quaternion r; Vector3 s;
            if (!Sample(n, t, out p, out r, out s)) continue;
            n.transform.position = p;
            n.transform.rotation = r;
            n.transform.localScale = s;
        }
    }

    public static string SaveKeys(Node n)
    {
        if (n == null || n.keys == null || n.keys.Count == 0) return "";
        var list = new List<ObjKeyData>();
        foreach (var k in n.keys)
            list.Add(new ObjKeyData
            {
                t = k.t,
                p = new[] { k.pos.x, k.pos.y, k.pos.z },
                r = new[] { k.euler.x, k.euler.y, k.euler.z },
                s = new[] { k.scale.x, k.scale.y, k.scale.z },
                ease = k.ease
            });
        return JsonUtility.ToJson(new ObjKeyList { keys = list });
    }

    [System.Serializable] class ObjKeyList { public List<ObjKeyData> keys; }

    public static void LoadKeys(Node n, string json)
    {
        n.keys = new List<ObjKey>();
        if (string.IsNullOrEmpty(json)) return;
        ObjKeyList l = null;
        try { l = JsonUtility.FromJson<ObjKeyList>(json); } catch { return; }
        if (l == null || l.keys == null) return;
        foreach (var k in l.keys)
        {
            if (k.p == null || k.p.Length < 3) continue;
            n.keys.Add(new ObjKey
            {
                t = k.t,
                pos = new Vector3(k.p[0], k.p[1], k.p[2]),
                euler = k.r != null && k.r.Length >= 3 ? new Vector3(k.r[0], k.r[1], k.r[2]) : Vector3.zero,
                scale = k.s != null && k.s.Length >= 3 ? new Vector3(k.s[0], k.s[1], k.s[2]) : Vector3.one,
                ease = k.ease
            });
        }
        n.keys.Sort((a, b) => a.t.CompareTo(b.t));
    }
}

// Advances the shared timeline while playing and pushes the result onto every animated object.
public class ObjAnimTick : MonoBehaviour
{
    void Update()
    {
        if (!ObjAnim.playing) return;
        ObjAnim.time += Time.unscaledDeltaTime;
        if (ObjAnim.time >= ObjAnim.dur) { ObjAnim.time = ObjAnim.dur; ObjAnim.playing = false; }
        ObjAnim.Apply(ObjAnim.time);
    }
}
