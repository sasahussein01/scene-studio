using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;

public class Node : MonoBehaviour
{
    public string kind = "cube";
    public Color color = new Color(0.62f, 0.66f, 0.72f);
    public string tex;
    public string anim;     // object keys as JSON, so a project keeps its animation
    public bool hidden;
    public int group = -1;
    public int segs = 1;
    public MeshRenderer rend;
    public Material mat;
    public float metallic = 0f;
    public float gloss = 0.45f;
    public int cull;        // 0 back faces culled, 2 both faces drawn
    public string src;      // GLB this model came from, so a project can rebuild it
    public List<ObjKey> keys;   // object animation keys, empty until he sets one
}

[Serializable]
public class NodeData
{
    public string kind;
    public float[] p = new float[3];
    public float[] r = new float[3];
    public float[] s = new float[3];
    public float[] col = new float[4];
    public string tex;
    public bool hidden;
    public int group;
    public float metallic;
    public float gloss = 0.45f;
    public int cull;
    public int segs;
    public string src;      // imported models: path of the GLB to rebuild from
    public string rig;      // imported models: authored keys as JSON (see RigView.RigData)
    public string anim;     // object animation keys as JSON (see ObjAnim)
}

[Serializable]
public class AreaLightData
{
    public float[] p = new float[3];
    public float yaw;
    public float w = 2f, h = 1.2f, intensity = 8f, range = 14f;
    public int grid = 2;
    public float[] col = new float[] { 1f, 0.97f, 0.92f, 1f };
}

[Serializable]
public class ProjectData
{
    public string name;
    public string date;
    public List<NodeData> nodes = new List<NodeData>();
    public List<CamKeyData> camKeys = new List<CamKeyData>();
    public float camDur = 6f;
    public int camFps = 30;
    public List<AreaLightData> areaLights = new List<AreaLightData>();
}

public class App : MonoBehaviour
{
    public static App I;

    public Camera cam;
    public Light sun;
    public Transform world;
    public Transform gizmoRoot;
    public List<Node> nodes = new List<Node>();
    public Node selected;
    public int mode;
    public float yaw = 35f, pitch = 26f, dist = 13f;
    public bool pivotLocal;
    public int selectMode;          // 0 object, 1 face, 2 edge, 3 vertex
    public int[] elemIdx;
    Transform elemMark;
    Transform outline;
    public Vector3 target = Vector3.zero;
    public string projectName = "Untitled";
    public string projectId = "untitled";

    Vector2 t0;
    bool dragged;
    float pinch0;

    void Awake()
    {
        I = this;
        Application.targetFrameRate = 60;
        Application.runInBackground = true;   // a render or an import must not stop when the app loses focus
        QualitySettings.vSyncCount = 0;
        BuildEnv();
    }

    void BuildEnv()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.42f, 0.44f, 0.5f);
        RenderSettings.fog = false;

        var camGo = new GameObject("MainCamera");
        camGo.tag = "MainCamera";
        cam = camGo.AddComponent<Camera>();
        cam.cullingMask = ~(1 << 9);   // the preview rig lives on its own layer
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.20f, 0.20f, 0.20f);   // #333333, the reference viewport tone
        cam.fieldOfView = 45f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 600f;
        cam.allowHDR = true;                  // the look pass needs values above 1 to work with
        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<RenderFX>();

        var l = new GameObject("Sun").AddComponent<Light>();
        l.type = LightType.Directional;
        l.color = new Color(1f, 0.97f, 0.92f);
        l.intensity = 1.05f;
        l.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        sun = l;
        Look.Apply();

        world = new GameObject("Scene").transform;
        gizmoRoot = new GameObject("Gizmos").transform;
        gameObject.AddComponent<ObjAnimTick>();
        CamPathDraw.Create(world);
        BuildGrid();
        BuildBackdrop();
        ApplyViewport();
        dist = FitRadius(3.2f);
        UpdateCamera();
    }

    // The 3D view sits in the area the UI leaves free: right of the primitive rail and
    // above the bottom toolbar, so nothing in the scene is ever drawn under a panel.
    public const float ViewLeft = 0.0375f;
    public const float ViewBottom = 0.139f;

    public void ApplyViewport()
    {
        if (cam == null) return;
        cam.rect = new UnityEngine.Rect(ViewLeft, ViewBottom, 1f - ViewLeft, 1f - ViewBottom);
    }

    // Distance at which a sphere of the given radius fits inside the current viewport,
    // horizontally and vertically, with a small margin.
    public float FitRadius(float radius)
    {
        float vf = cam.fieldOfView * Mathf.Deg2Rad;
        float hf = 2f * Mathf.Atan(Mathf.Tan(vf * 0.5f) * Mathf.Max(cam.aspect, 0.2f));
        float dv = radius / Mathf.Sin(vf * 0.5f);
        float dh = radius / Mathf.Sin(hf * 0.5f);
        // the reference frames frame a fresh object at about a fifth of the view height
        return Mathf.Max(dv, dh) * 2.2f;
    }

    public void FitToNodes()
    {
        if (nodes.Count == 0)
        {
            target = Vector3.zero;
            dist = FitRadius(3.2f);
            UpdateCamera();
            return;
        }
        var b = new Bounds(nodes[0].transform.position, Vector3.zero);
        foreach (var n in nodes)
        {
            b.Encapsulate(RigView.ModelBounds(n.gameObject));
        }
        target = b.center;
        dist = FitRadius(Mathf.Max(b.extents.magnitude, 1.2f));
        UpdateCamera();
    }

    void BuildGrid()
    {
        var grid = new GameObject("Grid");
        var mf = grid.AddComponent<MeshFilter>();
        var mr = grid.AddComponent<MeshRenderer>();
        var mesh = new Mesh();
        int n = 41;
        float half = (n - 1) * 0.5f;
        var verts = new List<Vector3>();
        var cols = new List<Color>();
        var idx = new List<int>();
        for (int i = 0; i < n; i++)
        {
            float o = i - half;
            bool axis = Mathf.Abs(o) < 0.01f;
            var c = axis ? new Color(0.29f, 0.29f, 0.30f) : new Color(0.24f, 0.24f, 0.25f);
            int b = verts.Count;
            verts.Add(new Vector3(o, 0f, -half)); verts.Add(new Vector3(o, 0f, half));
            verts.Add(new Vector3(-half, 0f, o)); verts.Add(new Vector3(half, 0f, o));
            for (int k = 0; k < 4; k++) cols.Add(c);
            idx.AddRange(new[] { b, b + 1, b + 2, b + 3 });
        }
        mesh.SetVertices(verts);
        mesh.SetColors(cols);
        mesh.SetIndices(idx.ToArray(), MeshTopology.Lines, 0);
        mesh.RecalculateBounds();
        mf.sharedMesh = mesh;
        var gridSrc = Resources.Load<Material>("Materials/MatGrid");
        var mat = gridSrc != null ? new Material(gridSrc) : new Material(Shader.Find("Sprites/Default"));
        mat.color = Color.white;
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    // Faint gradient behind the scene: #2a2a2a at the top edge fading into #333333 over
    // roughly the top tenth of the view, flat below. A quad parked far behind the objects
    // so it never draws over them.
    void BuildBackdrop()
    {
        var tex = new Texture2D(4, 256, TextureFormat.RGBA32, false);
        var top = new Color(0.165f, 0.165f, 0.165f);    // #2a2a2a
        var flat = new Color(0.20f, 0.20f, 0.20f);      // #333333
        for (int y = 0; y < 256; y++)
        {
            float f = (y - 231f) / 24f;                 // ramp lives in the top ~9% of the view
            var c = Color.Lerp(flat, top, Mathf.Clamp01(f));
            for (int x = 0; x < 4; x++) tex.SetPixel(x, y, c);
        }
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        var go = new GameObject("Backdrop");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, 300f);
        go.transform.localScale = new Vector3(700f, 400f, 1f);
        go.AddComponent<MeshFilter>().sharedMesh = Prims.Quad();
        var mr = go.AddComponent<MeshRenderer>();
        var src = Resources.Load<Material>("Materials/MatBackdrop");
        var m = src != null ? new Material(src) : new Material(Shader.Find("Sprites/Default"));
        m.mainTexture = tex;
        m.color = Color.white;
        mr.sharedMaterial = m;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    public void UpdateCamera()
    {
        if (cam == null) return;
        if (CamTrack.preview && CamTrack.HasKeys)
        {
            // preview owns the viewport while it is on, otherwise the orbit controls would fight it
            Vector3 pp; Quaternion pr; float pf;
            if (CamTrack.Sample(CamTrack.time, out pp, out pr, out pf))
            {
                cam.transform.position = pp;
                cam.transform.rotation = pr;
                cam.fieldOfView = pf;
                Gizmo3D.Fit();
                return;
            }
        }
        float cy = Mathf.Cos(pitch * Mathf.Deg2Rad), sy = Mathf.Sin(pitch * Mathf.Deg2Rad);
        var dir = new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad) * cy, sy, Mathf.Cos(yaw * Mathf.Deg2Rad) * cy);
        cam.transform.position = target + dir * dist;
        cam.transform.LookAt(target);
        Gizmo3D.Fit();
    }

    void Update()
    {
        if (UI.I == null || !UI.I.Editing) return;
        HandleTouch();
        UpdateCamera();
    }

    bool OverUI(int finger)
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(finger);
    }

    void HandleTouch()
    {
        if (Input.touchCount >= 2)
        {
            Gizmo3D.EndDrag();
            var a = Input.GetTouch(0); var b = Input.GetTouch(1);
            float d = Vector2.Distance(a.position, b.position);
            if (pinch0 <= 0f) pinch0 = d;
            if (Mathf.Abs(d - pinch0) > 0.5f) { dist = Mathf.Clamp(dist * (pinch0 / Mathf.Max(d, 1f)), 1.5f, 120f); pinch0 = d; }
            var mid = (a.deltaPosition + b.deltaPosition) * 0.5f;
            target -= (cam.transform.right * mid.x + cam.transform.up * mid.y) * (dist * 0.0016f);
            dragged = true;
            return;
        }
        pinch0 = 0f;

        if (Input.touchCount == 1)
        {
            var t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Began)
            {
                dragged = false;
                if (OverUI(t.fingerId)) return;
                t0 = t.position;
                Gizmo3D.BeginDrag(t.position);
            }
            else if (t.phase == TouchPhase.Moved)
            {
                if (Gizmo3D.Dragging) { Gizmo3D.Drag(t.position); return; }
                if (OverUI(t.fingerId)) return;
                var d = t.position - t0;
                if (d.magnitude > 8f) { dragged = true; yaw += d.x * 0.25f; pitch = Mathf.Clamp(pitch - d.y * 0.2f, -20f, 85f); t0 = t.position; }
            }
            else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                if (Gizmo3D.Dragging) { Gizmo3D.EndDrag(); return; }
                if (!dragged && !OverUI(t.fingerId)) Tap(t.position);
            }
            return;
        }

        if (Input.GetMouseButtonDown(0) && !OverUI(-1))
        {
            t0 = Input.mousePosition; dragged = false;
            Gizmo3D.BeginDrag(t0);
        }
        else if (Input.GetMouseButton(0))
        {
            if (Gizmo3D.Dragging) { Gizmo3D.Drag(Input.mousePosition); return; }
            var d = (Vector2)Input.mousePosition - t0;
            if (d.magnitude > 10f) { dragged = true; yaw += d.x * 0.25f; pitch = Mathf.Clamp(pitch - d.y * 0.2f, -20f, 85f); t0 = Input.mousePosition; }
        }
        else if (Input.GetMouseButtonUp(0))
        {
            if (Gizmo3D.Dragging) { Gizmo3D.EndDrag(); return; }
            if (!dragged && !OverUI(-1)) Tap(Input.mousePosition);
        }
    }

    void Tap(Vector2 screen)
    {
        var rv = RigView.Current;
        if (rv != null && RigView.Show)
        {
            int bi = rv.PickBone(screen);
            if (bi >= 0) { rv.Select(bi); return; }
            if (rv.selected >= 0) rv.Select(-1);
        }
        var ray = cam.ScreenPointToRay(screen);
        RaycastHit hit;
        if (!Physics.Raycast(ray, out hit, 800f, ~(1 << 8)))
        {
            ClearElement();
            Select(null);
            return;
        }
        var n = hit.collider.GetComponentInParent<Node>();
        if (n == null) { ClearElement(); Select(null); return; }
        Select(n);
        if (selectMode == 0) { ClearElement(); return; }
        PickElement(n, hit);
    }

    public void SetSelectMode(int m)
    {
        selectMode = m;
        ClearElement();
        Gizmo3D.Rebuild();
        if (UI.I != null) UI.I.RefreshRail();
    }

    public void ClearElement()
    {
        elemIdx = null;
        if (elemMark != null) { Destroy(elemMark.gameObject); elemMark = null; }
    }

    void PickElement(Node n, RaycastHit hit)
    {
        var mf = n.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        var mesh = mf.sharedMesh;
        var tris = mesh.triangles;
        var verts = mesh.vertices;
        int tri = hit.triangleIndex;
        if (tri < 0 || tri * 3 + 2 >= tris.Length) return;
        int a = tris[tri * 3], b = tris[tri * 3 + 1], c = tris[tri * 3 + 2];
        var p = n.transform.InverseTransformPoint(hit.point);

        if (selectMode == 1)
        {
            elemIdx = new[] { a, b, c };
        }
        else if (selectMode == 2)
        {
            float d0 = DistToSeg(p, verts[a], verts[b]);
            float d1 = DistToSeg(p, verts[b], verts[c]);
            float d2 = DistToSeg(p, verts[c], verts[a]);
            if (d0 <= d1 && d0 <= d2) elemIdx = new[] { a, b };
            else if (d1 <= d2) elemIdx = new[] { b, c };
            else elemIdx = new[] { c, a };
        }
        else
        {
            float da = (p - verts[a]).sqrMagnitude, db = (p - verts[b]).sqrMagnitude, dc = (p - verts[c]).sqrMagnitude;
            int best = da <= db && da <= dc ? a : (db <= dc ? b : c);
            elemIdx = new[] { best };
        }
        BuildMark(mesh, verts);
        Gizmo3D.Rebuild();
    }

    static float DistToSeg(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-5f));
        return (p - (a + ab * t)).magnitude;
    }

    void BuildMark(Mesh mesh, Vector3[] verts)
    {
        if (elemMark != null) { Destroy(elemMark.gameObject); elemMark = null; }
        if (elemIdx == null || selected == null) return;
        var src = Resources.Load<Material>("Materials/MatOutline");
        var mat = src != null ? new Material(src) : new Material(Shader.Find("Standard"));
        mat.color = new Color(0.851f, 0.627f, 0.357f);

        if (selectMode == 1)
        {
            var go = new GameObject("FaceMark");
            go.transform.SetParent(selected.transform, false);
            var m = new Mesh();
            var vs = new Vector3[elemIdx.Length];
            for (int i = 0; i < elemIdx.Length; i++) vs[i] = verts[elemIdx[i]] + mesh.normals[elemIdx[i]] * 0.004f;
            m.vertices = vs;
            m.triangles = new[] { 0, 1, 2 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            elemMark = go.transform;
        }
        else
        {
            var go = new GameObject("ElemMark");
            go.transform.SetParent(selected.transform, false);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = Prims.Build("cube", 1);
            var center = Vector3.zero;
            foreach (var i in elemIdx) center += verts[i];
            center /= elemIdx.Length;
            go.transform.localPosition = center;
            float s = 0.06f;
            if (elemIdx.Length == 2)
            {
                var d = (verts[elemIdx[0]] - verts[elemIdx[1]]).magnitude;
                go.transform.localScale = new Vector3(s, s, Mathf.Max(d, s));
                go.transform.localRotation = Quaternion.LookRotation(verts[elemIdx[0]] - verts[elemIdx[1]]);
            }
            else go.transform.localScale = Vector3.one * s;
            elemMark = go.transform;
        }
    }

    public Vector3 ElementPivot()
    {
        if (selected == null) return Vector3.zero;
        if (elemIdx == null || elemIdx.Length == 0) return selected.transform.position;
        var mf = selected.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return selected.transform.position;
        var vs = mf.sharedMesh.vertices;
        var c = Vector3.zero;
        foreach (var i in elemIdx) c += vs[i];
        c /= elemIdx.Length;
        return selected.transform.TransformPoint(c);
    }

    void ApplyVerts(Mesh m, Vector3[] vs)
    {
        m.vertices = vs;
        m.RecalculateNormals();
        m.RecalculateBounds();
        var mc = selected.GetComponent<MeshCollider>();
        if (mc != null) mc.sharedMesh = m;
        if (elemMark != null && selectMode == 1)
        {
            var mf = elemMark.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                var normals = m.normals;
                var markVerts = new Vector3[elemIdx.Length];
                for (int i = 0; i < elemIdx.Length; i++) markVerts[i] = vs[elemIdx[i]] + normals[elemIdx[i]] * 0.004f;
                mf.sharedMesh.vertices = markVerts;
                mf.sharedMesh.RecalculateBounds();
            }
        }
        else if (elemMark != null)
        {
            var c = Vector3.zero;
            foreach (var i in elemIdx) c += vs[i];
            elemMark.localPosition = c / elemIdx.Length;
        }
    }

    public void ElementMove(Vector3 worldDelta)
    {
        if (selected == null || elemIdx == null) return;
        var mf = selected.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        var m = mf.sharedMesh;
        var vs = m.vertices;
        var local = selected.transform.InverseTransformVector(worldDelta);
        foreach (var i in elemIdx) vs[i] += local;
        ApplyVerts(m, vs);
    }

    public void ElementScale(Vector3 axisWorld, float f)
    {
        if (selected == null || elemIdx == null) return;
        var mf = selected.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        var m = mf.sharedMesh;
        var vs = m.vertices;
        var pivot = selected.transform.InverseTransformPoint(ElementPivot());
        var axis = selected.transform.InverseTransformDirection(axisWorld.normalized);
        foreach (var i in elemIdx)
        {
            var rel = vs[i] - pivot;
            float along = Vector3.Dot(rel, axis);
            vs[i] = vs[i] + axis * (along * (f - 1f));
        }
        ApplyVerts(m, vs);
    }

    public void ElementRotate(Vector3 axisWorld, float deg)
    {
        if (selected == null || elemIdx == null) return;
        var mf = selected.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        var m = mf.sharedMesh;
        var vs = m.vertices;
        var pivot = selected.transform.InverseTransformPoint(ElementPivot());
        var axis = selected.transform.InverseTransformDirection(axisWorld.normalized);
        var q = Quaternion.AngleAxis(deg, axis);
        foreach (var i in elemIdx) vs[i] = pivot + q * (vs[i] - pivot);
        ApplyVerts(m, vs);
    }

    public void TogglePivot()
    {
        pivotLocal = !pivotLocal;
        Gizmo3D.Rebuild();
        if (UI.I != null) UI.I.Toast(pivotLocal ? "Pivot: local axes" : "Pivot: world axes");
    }

    // Tan rim on the selected object.
    void UpdateOutline(Node n)
    {
        if (outline != null) { Destroy(outline.gameObject); outline = null; }
        if (n == null) return;
        var mf = n.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        var go = new GameObject("SelectionOutline");
        go.transform.SetParent(n.transform, false);
        go.transform.localScale = Vector3.one * 1.035f;
        go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
        var r = go.AddComponent<MeshRenderer>();
        var src = Resources.Load<Material>("Materials/MatOutline");
        var m = src != null ? new Material(src) : new Material(Shader.Find("SceneStudio/Outline"));
        m.color = new Color(0.851f, 0.627f, 0.357f);
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        outline = go.transform;
    }

    public void Select(Node n)
    {
        if (n != selected) ClearElement();
        selected = n;
        UpdateOutline(n);
        UI.I.RefreshSelection();
        Gizmo3D.Rebuild();
    }

    public void SetMode(int m)
    {
        mode = m;
        Gizmo3D.Rebuild();
        UI.I.RefreshToolbar();
    }

    // one place that pushes a node's material values into its material, so a reload and a tap
    // always end up the same
    public static void ApplyMat(Node n)
    {
        if (n == null || n.mat == null) return;
        n.mat.color = n.color;
        if (n.mat.HasProperty("_Metallic")) n.mat.SetFloat("_Metallic", n.metallic);
        if (n.mat.HasProperty("_Glossiness")) n.mat.SetFloat("_Glossiness", n.gloss);
        if (n.mat.HasProperty("_Cull")) n.mat.SetFloat("_Cull", n.cull);
        if (n.mat.HasProperty("_GlossMapScale")) n.mat.SetFloat("_GlossMapScale", n.gloss);
    }

    public Node Add(string kind, Vector3? pos = null)
    {
        var go = Prims.Create(kind);
        go.transform.SetParent(world, false);
        go.transform.position = pos ?? InFront();
        var n = go.AddComponent<Node>();
        n.kind = kind;
        n.segs = Prims.DefaultSegs(kind);
        n.rend = go.GetComponentInChildren<MeshRenderer>();
        var srcMat = Resources.Load<Material>("Materials/MatDefault");
        n.mat = srcMat != null ? new Material(srcMat) : new Material(Shader.Find("Standard"));
        n.mat.color = n.color;
        n.gloss = 0.45f;
        ApplyMat(n);
        n.rend.sharedMaterial = n.mat;
        nodes.Add(n);
        Select(n);
        return n;
    }

    // Regenerates a primitive at a new subdivision count.
    public void SetSegments(Node n, int segs)
    {
        if (n == null) return;
        if (System.Array.IndexOf(Prims.Kinds, n.kind) < 0) return;
        n.segs = Mathf.Clamp(segs, 1, 12);
        var m = Prims.Build(n.kind, n.segs);
        var mf = n.GetComponent<MeshFilter>();
        if (mf != null) mf.sharedMesh = m;
        var mc = n.GetComponent<MeshCollider>();
        if (mc != null) mc.sharedMesh = m;
    }

    public Vector3 InFront()
    {
        var fwd = cam.transform.forward; fwd.y = 0f; fwd.Normalize();
        var p = target + fwd * Mathf.Clamp(dist * 0.35f, 2f, 8f);
        p.y = 0.6f;
        return p;
    }

    public void Delete(Node n)
    {
        if (n == null) return;
        nodes.Remove(n);
        if (selected == n) Select(null);
        Destroy(n.gameObject);
    }

    public void Duplicate(Node n)
    {
        if (n == null) return;
        var c = Add(n.kind, n.transform.position + new Vector3(0.9f, 0f, 0.9f));
        c.transform.rotation = n.transform.rotation;
        c.transform.localScale = n.transform.localScale;
        c.SetColor(n.color);
        c.SetTexture(n.tex);
    }

    public void ToggleHide(Node n)
    {
        if (n == null) return;
        n.hidden = !n.hidden;
        n.gameObject.SetActive(!n.hidden);
        if (n.hidden) Select(null);
    }

    public void GroupSelected()
    {
        if (selected == null) return;
        int g = 0;
        foreach (var n in nodes) g = Mathf.Max(g, n.group + 1);
        int from = selected.group;
        if (from >= 0) foreach (var n in nodes) if (n.group == from) n.group = g;
        selected.group = g;
        UI.I.Toast("Grouped");
    }

    public ProjectData Snapshot()
    {
        var d = new ProjectData();
        d.name = projectName;
        d.date = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        foreach (var n in nodes)
        {
            if (n == null) continue;
            var nd = new NodeData();
            nd.kind = n.kind;
            nd.p = new[] { n.transform.position.x, n.transform.position.y, n.transform.position.z };
            nd.r = new[] { n.transform.eulerAngles.x, n.transform.eulerAngles.y, n.transform.eulerAngles.z };
            nd.s = new[] { n.transform.localScale.x, n.transform.localScale.y, n.transform.localScale.z };
            nd.col = new[] { n.color.r, n.color.g, n.color.b, n.color.a };
            nd.tex = n.tex;
            nd.hidden = n.hidden;
            nd.group = n.group;
            nd.segs = n.segs;
            nd.src = n.src;
            nd.metallic = n.metallic; nd.gloss = n.gloss; nd.cull = n.cull;
            nd.anim = ObjAnim.SaveKeys(n);
            var rv = n.GetComponent<RigView>();
            if (rv != null) nd.rig = JsonUtility.ToJson(rv.SaveKeys());
            d.nodes.Add(nd);
        }
        CamTrack.Save(d);
        AreaLight.SaveAll(d);
        return d;
    }

    public void Clear()
    {
        foreach (var n in nodes) if (n != null) Destroy(n.gameObject);
        nodes.Clear();
        AreaLight.LoadAll(new ProjectData());   // a new project starts with no emitters either
        Select(null);
    }

    public void Load(ProjectData d)
    {
        Clear();
        projectName = d.name;
        foreach (var nd in d.nodes)
        {
            if (nd.kind == "imported" && !string.IsNullOrEmpty(nd.src) && File.Exists(nd.src))
            {
                RestoreImported(nd);
                continue;
            }
            var n = Add(nd.kind, new Vector3(nd.p[0], nd.p[1], nd.p[2]));
            n.transform.eulerAngles = new Vector3(nd.r[0], nd.r[1], nd.r[2]);
            n.transform.localScale = new Vector3(nd.s[0], nd.s[1], nd.s[2]);
            n.SetColor(new Color(nd.col[0], nd.col[1], nd.col[2], nd.col[3]));
            n.SetTexture(nd.tex);
            if (nd.segs > 0) SetSegments(n, nd.segs);
            n.hidden = nd.hidden;
            n.group = nd.group;
            n.metallic = nd.metallic; n.gloss = nd.gloss > 0f ? nd.gloss : 0.45f; n.cull = nd.cull;
            ApplyMat(n);
            ObjAnim.LoadKeys(n, nd.anim);
            n.gameObject.SetActive(!nd.hidden);
        }
        CamTrack.Load(d);
        AreaLight.LoadAll(d);
        Select(null);
    }

    // Rebuilds an imported model from its GLB and puts back its transform, colour and keys.
    // Async because the importer is; the rest of the project is already in place by then.
    async void RestoreImported(NodeData nd)
    {
        int before = nodes.Count;
        var msg = await Io.ImportGLB(nd.src);
        if (nodes.Count <= before) { Debug.LogWarning("RESTORE failed for " + nd.src + ": " + msg); return; }
        var n = nodes[nodes.Count - 1];
        n.transform.position = new Vector3(nd.p[0], nd.p[1], nd.p[2]);
        n.transform.eulerAngles = new Vector3(nd.r[0], nd.r[1], nd.r[2]);
        n.transform.localScale = new Vector3(nd.s[0], nd.s[1], nd.s[2]);
        if (nd.col != null && nd.col.Length == 4) n.SetColor(new Color(nd.col[0], nd.col[1], nd.col[2], nd.col[3]));
        n.hidden = nd.hidden;
        n.group = nd.group;
        n.gameObject.SetActive(!nd.hidden);
        var rv = n.GetComponent<RigView>();
        if (rv != null && !string.IsNullOrEmpty(nd.rig))
        {
            RigView.RigData rd = null;
            try { rd = JsonUtility.FromJson<RigView.RigData>(nd.rig); } catch { }
            rv.LoadKeys(rd);
        }
        if (UI.Inst != null) UI.Inst.ShowTimeline(RigView.Current, RigView.Show);
        Debug.Log("RESTORE " + n.name + " keys=" + (nd.rig != null ? nd.rig.Length : 0) + " bytes");
    }
}

public static class NodeExt
{
    public static void SetColor(this Node n, Color c)
    {
        n.color = c;
        if (n.mat != null) n.mat.color = c;
    }

    public static void SetTexture(this Node n, string path)
    {
        n.tex = path;
        if (n.mat == null) return;
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) { n.mat.mainTexture = null; return; }
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
        t.LoadImage(File.ReadAllBytes(path));
        n.mat.mainTexture = t;
    }
}
