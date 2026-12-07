using System.Collections.Generic;
using UnityEngine;

// Shows the skeleton of an imported model: a line from each bone to its parent and a point
// at each joint, drawn on top of the mesh. Bones are the model's own transforms, so the
// overlay follows any animation that moves them.
public class RigView : MonoBehaviour
{
    public static bool Show = true;
    public static RigView Current;
    public List<AnimationClip> clips = new List<AnimationClip>();
    public int cur;
    public bool playing;
    public float time;
    public const float AuthoredLength = 3f;
    public bool IsAuthored { get { return cur >= clips.Count; } }
    public float Length { get { if (IsAuthored) return AuthoredLength; return clips[cur] != null ? Mathf.Max(0.01f, clips[cur].length) : 1f; } }

    // ---- authoring: the user's own keys, one list per bone, stored as local position and rotation
    public class BoneKeys { public List<float> t = new List<float>(); public List<Vector3> p = new List<Vector3>(); public List<Quaternion> r = new List<Quaternion>(); }
    public Dictionary<int, BoneKeys> keys = new Dictionary<int, BoneKeys>();
    Vector3[] restP; Quaternion[] restR; Vector3[] restS;
    public int selected = -1;
    public System.Action OnChanged;
    public const float KeyEps = 0.02f;

    public string SelectedName { get { return selected >= 0 && selected < BoneCount ? bones[selected].name : ""; } }
    public Transform SelectedBone { get { return selected >= 0 && selected < BoneCount ? bones[selected] : null; } }

    public void Select(int i)
    {
        selected = i;
        Refresh();
        if (OnChanged != null) OnChanged();
    }

    // nearest joint to a screen point, within a finger-sized radius; -1 if none
    public int PickBone(Vector2 screen)
    {
        var cam = Camera.main != null ? Camera.main : (App.I != null ? App.I.cam : null);
        if (cam == null || bones == null) return -1;
        float best = Screen.height * 0.075f; int bi = -1;
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] == null) continue;
            var sp = cam.WorldToScreenPoint(bones[i].position);
            if (sp.z <= 0f) continue;
            float d = Vector2.Distance(new Vector2(sp.x, sp.y), screen);
            if (d < best) { best = d; bi = i; }
        }
        return bi;
    }

    public int KeyIndex(int bone, float t)
    {
        BoneKeys k; if (!keys.TryGetValue(bone, out k)) return -1;
        for (int j = 0; j < k.t.Count; j++) if (Mathf.Abs(k.t[j] - t) <= KeyEps) return j;
        return -1;
    }

    public void SetKey(int bone)
    {
        if (bone < 0 || bone >= BoneCount) return;
        BoneKeys k; if (!keys.TryGetValue(bone, out k)) { k = new BoneKeys(); keys[bone] = k; }
        int j = KeyIndex(bone, time);
        var tr = bones[bone];
        if (j >= 0) { k.t[j] = time; k.p[j] = tr.localPosition; k.r[j] = tr.localRotation; }
        else
        {
            int at = 0; while (at < k.t.Count && k.t[at] < time) at++;
            k.t.Insert(at, time); k.p.Insert(at, tr.localPosition); k.r.Insert(at, tr.localRotation);
        }
        if (OnChanged != null) OnChanged();
    }
    public void SetKeyAll() { for (int i = 0; i < BoneCount; i++) SetKey(i); }

    public bool DeleteKey(int bone)
    {
        int j = KeyIndex(bone, time); if (j < 0) return false;
        var k = keys[bone]; k.t.RemoveAt(j); k.p.RemoveAt(j); k.r.RemoveAt(j);
        if (k.t.Count == 0) keys.Remove(bone);
        Sample();
        if (OnChanged != null) OnChanged();
        return true;
    }

    public void SampleAuthored(float t)
    {
        for (int i = 0; i < bones.Length; i++)
        {
            var tr = bones[i]; if (tr == null) continue;
            tr.localPosition = restP[i]; tr.localRotation = restR[i]; tr.localScale = restS[i];
            BoneKeys k; if (!keys.TryGetValue(i, out k) || k.t.Count == 0) continue;
            int n = k.t.Count;
            if (t <= k.t[0]) { tr.localPosition = k.p[0]; tr.localRotation = k.r[0]; continue; }
            if (t >= k.t[n - 1]) { tr.localPosition = k.p[n - 1]; tr.localRotation = k.r[n - 1]; continue; }
            int a = 0; while (a < n - 2 && t >= k.t[a + 1]) a++;
            float u = (t - k.t[a]) / (k.t[a + 1] - k.t[a]);
            tr.localPosition = Vector3.Lerp(k.p[a], k.p[a + 1], u);
            tr.localRotation = Quaternion.Slerp(k.r[a], k.r[a + 1], u);
        }
    }

    // ---- persistence: keys are addressed by bone name, so they still land on the right
    // joint when the model is rebuilt from its GLB after the app is closed
    [System.Serializable] public class KeyRec { public string bone; public List<float> t = new List<float>(); public List<float> p = new List<float>(); public List<float> r = new List<float>(); }
    [System.Serializable] public class RigData { public List<KeyRec> bones = new List<KeyRec>(); public int cur; public float time; }

    public RigData SaveKeys()
    {
        var d = new RigData(); d.cur = cur; d.time = time;
        foreach (var kv in keys)
        {
            if (kv.Key < 0 || kv.Key >= bones.Length || bones[kv.Key] == null) continue;
            var rec = new KeyRec(); rec.bone = bones[kv.Key].name;
            var k = kv.Value;
            for (int i = 0; i < k.t.Count; i++)
            {
                rec.t.Add(k.t[i]);
                rec.p.Add(k.p[i].x); rec.p.Add(k.p[i].y); rec.p.Add(k.p[i].z);
                rec.r.Add(k.r[i].x); rec.r.Add(k.r[i].y); rec.r.Add(k.r[i].z); rec.r.Add(k.r[i].w);
            }
            d.bones.Add(rec);
        }
        return d;
    }

    public void LoadKeys(RigData d)
    {
        keys.Clear();
        if (d != null && bones != null)
        {
            var byName = new Dictionary<string, int>();
            for (int i = 0; i < bones.Length; i++) if (bones[i] != null) byName[bones[i].name] = i;
            foreach (var rec in d.bones)
            {
                int bi;
                if (rec == null || string.IsNullOrEmpty(rec.bone) || !byName.TryGetValue(rec.bone, out bi)) continue;
                var k = new BoneKeys();
                int n = rec.t.Count;
                for (int j = 0; j < n; j++)
                {
                    if (j * 3 + 2 >= rec.p.Count || j * 4 + 3 >= rec.r.Count) break;
                    k.t.Add(rec.t[j]);
                    k.p.Add(new Vector3(rec.p[j * 3], rec.p[j * 3 + 1], rec.p[j * 3 + 2]));
                    k.r.Add(new Quaternion(rec.r[j * 4], rec.r[j * 4 + 1], rec.r[j * 4 + 2], rec.r[j * 4 + 3]));
                }
                if (k.t.Count > 0) keys[bi] = k;
            }
        }
        cur = Mathf.Clamp(d != null ? d.cur : 0, 0, clips.Count);
        time = d != null ? Mathf.Clamp(d.time, 0f, Length) : 0f;
        Sample();
        if (OnChanged != null) OnChanged();
    }

    public void SelectClip(int i)
    {
        cur = Mathf.Clamp(i, 0, clips.Count);
        time = 0f;
        Sample();
        if (OnChanged != null) OnChanged();
    }
    public void Seek(float t) { time = Mathf.Clamp(t, 0f, Length); Sample(); }
    public void TogglePlay() { playing = !playing; }
    public void Sample()
    {
        if (restP == null) return;
        if (IsAuthored) SampleAuthored(time);
        else if (clips[cur] != null) clips[cur].SampleAnimation(anim != null ? anim.gameObject : gameObject, time);
        Refresh();
    }
    void Update()
    {
        if (playing)
        {
            time += Time.deltaTime;
            if (time > Length) time -= Length;
            Sample();
        }
    }
    public static readonly List<RigView> All = new List<RigView>();

    public Transform[] bones;
    public Animation anim;
    LineRenderer[] lines;
    Transform[] dots;
    Material lineMat, dotMat, selMat;
    Mesh dotMesh;

    public int BoneCount { get { return bones == null ? 0 : bones.Length; } }
    public int ClipCount { get { int c = 0; if (anim != null) foreach (AnimationState s in anim) c++; return c; } }

    // bounds of a model for framing: skinned meshes report stale or oversized bounds, so use
    // the bone positions (padded) when there are any, and renderer bounds otherwise
    public static Bounds ModelBounds(GameObject root)
    {
        var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        bool any = false; var b = new Bounds();
        foreach (var sm in smrs)
            if (sm.bones != null)
                foreach (var t in sm.bones)
                    if (t != null) { if (!any) { b = new Bounds(t.position, Vector3.zero); any = true; } else b.Encapsulate(t.position); }
        if (any) { b.Expand(b.size.magnitude * 0.12f); return b; }
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            if (r.gameObject.name == "SelectionOutline" || r.transform.parent != null && r.transform.parent.name == "RigOverlay") continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (!any) b = new Bounds(root.transform.position, Vector3.zero);
        return b;
    }

    public static RigView Attach(GameObject root)
    {
        var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var set = new HashSet<Transform>();
        foreach (var s in smrs)
            if (s.bones != null) foreach (var b in s.bones) if (b != null) set.Add(b);
        if (set.Count == 0) return null;
        var v = root.AddComponent<RigView>();
        v.anim = root.GetComponentInChildren<Animation>(true);
        if (v.anim != null)
        {
            v.anim.playAutomatically = false;
            v.anim.Stop();
            foreach (AnimationState st in v.anim) if (st.clip != null) v.clips.Add(st.clip);
        }
        Current = v;
        v.bones = new List<Transform>(set).ToArray();
        v.restP = new Vector3[v.bones.Length]; v.restR = new Quaternion[v.bones.Length]; v.restS = new Vector3[v.bones.Length];
        for (int i = 0; i < v.bones.Length; i++) { v.restP[i] = v.bones[i].localPosition; v.restR[i] = v.bones[i].localRotation; v.restS[i] = v.bones[i].localScale; }
        v.cur = v.clips.Count > 0 ? 0 : 0;
        v.Build(set);
        All.Add(v);
        return v;
    }

    void Build(HashSet<Transform> set)
    {
        lineMat = Resources.Load<Material>("Materials/MatBoneLine");
        dotMat = Resources.Load<Material>("Materials/MatBoneDot");
        selMat = Resources.Load<Material>("Materials/MatBoneSel");
        var sph = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        dotMesh = sph.GetComponent<MeshFilter>().sharedMesh;
        if (Application.isPlaying) Destroy(sph); else DestroyImmediate(sph);

        lines = new LineRenderer[bones.Length];
        dots = new Transform[bones.Length];
        var holder = new GameObject("RigOverlay").transform;
        holder.SetParent(transform, false);
        for (int i = 0; i < bones.Length; i++)
        {
            var d = new GameObject("Joint");
            d.transform.SetParent(holder, false);
            d.AddComponent<MeshFilter>().sharedMesh = dotMesh;
            d.AddComponent<MeshRenderer>().sharedMaterial = dotMat;
            dots[i] = d.transform;
            if (bones[i].parent != null && set.Contains(bones[i].parent))
            {
                var l = new GameObject("Bone").AddComponent<LineRenderer>();
                l.transform.SetParent(holder, false);
                l.useWorldSpace = true;
                l.positionCount = 2;
                l.sharedMaterial = lineMat;
                l.numCapVertices = 0;
                lines[i] = l;
            }
        }
        Refresh();
    }

    void OnDestroy() { All.Remove(this); if (Current == this) Current = null; }

    public static void SetShow(bool on)
    {
        Show = on;
        foreach (var r in All) if (r != null) r.Refresh();
    }

    public void Refresh()
    {
        if (bones == null) return;
        var cam = Camera.main != null ? Camera.main : (App.I != null ? App.I.cam : null);
        for (int i = 0; i < bones.Length; i++)
        {
            bool on = Show && bones[i] != null;
            if (dots[i] != null)
            {
                dots[i].gameObject.SetActive(on);
                if (on)
                {
                    float dist = cam != null ? Vector3.Distance(cam.transform.position, bones[i].position) : 5f;
                    dots[i].position = bones[i].position;
                    bool sel = i == selected;
                    dots[i].localScale = Vector3.one * (dist * (sel ? 0.06f : 0.02f) / Mathf.Max(0.0001f, transform.lossyScale.x));
                    dots[i].GetComponent<MeshRenderer>().sharedMaterial = sel && selMat != null ? selMat : dotMat;
                }
            }
            if (lines[i] != null)
            {
                lines[i].gameObject.SetActive(on);
                if (on)
                {
                    float dist = cam != null ? Vector3.Distance(cam.transform.position, bones[i].position) : 5f;
                    lines[i].SetPosition(0, bones[i].parent.position);
                    lines[i].SetPosition(1, bones[i].position);
                    lines[i].widthMultiplier = dist * 0.006f;
                }
            }
        }
    }

    void LateUpdate() { if (Show) Refresh(); }
}
