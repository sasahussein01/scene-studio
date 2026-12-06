using System.Collections.Generic;
using UnityEngine;

// Shows the skeleton of an imported model: a line from each bone to its parent and a point
// at each joint, drawn on top of the mesh. Bones are the model's own transforms, so the
// overlay follows any animation that moves them.
public class RigView : MonoBehaviour
{
    public static bool Show = true;
    public static readonly List<RigView> All = new List<RigView>();

    public Transform[] bones;
    public Animation anim;
    LineRenderer[] lines;
    Transform[] dots;
    Material lineMat, dotMat;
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
        v.bones = new List<Transform>(set).ToArray();
        v.Build(set);
        All.Add(v);
        return v;
    }

    void Build(HashSet<Transform> set)
    {
        lineMat = Resources.Load<Material>("Materials/MatBoneLine");
        dotMat = Resources.Load<Material>("Materials/MatBoneDot");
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

    void OnDestroy() { All.Remove(this); }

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
                    dots[i].localScale = Vector3.one * (dist * 0.02f / Mathf.Max(0.0001f, transform.lossyScale.x));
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
