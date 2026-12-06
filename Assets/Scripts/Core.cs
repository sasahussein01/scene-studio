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
    public bool hidden;
    public int group = -1;
    public int segs = 1;
    public MeshRenderer rend;
    public Material mat;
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
    public int segs;
}

[Serializable]
public class ProjectData
{
    public string name;
    public string date;
    public List<NodeData> nodes = new List<NodeData>();
}

public class App : MonoBehaviour
{
    public static App I;

    public Camera cam;
    public Transform world;
    public Transform gizmoRoot;
    public List<Node> nodes = new List<Node>();
    public Node selected;
    public int mode;
    public float yaw = 35f, pitch = 26f, dist = 13f;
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
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.09f, 0.10f, 0.12f);
        cam.fieldOfView = 45f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 600f;
        camGo.AddComponent<AudioListener>();

        var l = new GameObject("Sun").AddComponent<Light>();
        l.type = LightType.Directional;
        l.color = new Color(1f, 0.97f, 0.92f);
        l.intensity = 1.05f;
        l.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

        world = new GameObject("Scene").transform;
        gizmoRoot = new GameObject("Gizmos").transform;
        BuildGrid();
        ApplyViewport();
        dist = FitRadius(3.2f);
        UpdateCamera();
    }

    // The 3D view sits in the area the UI leaves free: right of the primitive rail and
    // above the bottom toolbar, so nothing in the scene is ever drawn under a panel.
    public const float ViewLeft = 0.072f;
    public const float ViewBottom = 0.165f;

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
        return Mathf.Max(dv, dh) * 1.12f;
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
            if (n.rend != null) b.Encapsulate(n.rend.bounds);
            else b.Encapsulate(n.transform.position);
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
            var c = axis ? new Color(0.30f, 0.33f, 0.38f) : new Color(0.19f, 0.20f, 0.23f);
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
        var mat = new Material(Shader.Find("Sprites/Default"));
        mat.color = Color.white;
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    public void UpdateCamera()
    {
        if (cam == null) return;
        float cy = Mathf.Cos(pitch * Mathf.Deg2Rad), sy = Mathf.Sin(pitch * Mathf.Deg2Rad);
        var dir = new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad) * cy, sy, Mathf.Cos(yaw * Mathf.Deg2Rad) * cy);
        cam.transform.position = target + dir * dist;
        cam.transform.LookAt(target);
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
                if (d.magnitude > 8f) { dragged = true; yaw -= d.x * 0.25f; pitch = Mathf.Clamp(pitch + d.y * 0.2f, -20f, 85f); t0 = t.position; }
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
            if (d.magnitude > 10f) { dragged = true; yaw -= d.x * 0.25f; pitch = Mathf.Clamp(pitch + d.y * 0.2f, -20f, 85f); t0 = Input.mousePosition; }
        }
        else if (Input.GetMouseButtonUp(0))
        {
            if (Gizmo3D.Dragging) { Gizmo3D.EndDrag(); return; }
            if (!dragged && !OverUI(-1)) Tap(Input.mousePosition);
        }
    }

    void Tap(Vector2 screen)
    {
        var ray = cam.ScreenPointToRay(screen);
        RaycastHit hit;
        if (Physics.Raycast(ray, out hit, 800f, ~(1 << 8)))
            Select(hit.collider.GetComponentInParent<Node>());
        else Select(null);
    }

    public void Select(Node n)
    {
        selected = n;
        UI.I.RefreshSelection();
        Gizmo3D.Rebuild();
    }

    public void SetMode(int m)
    {
        mode = m;
        Gizmo3D.Rebuild();
        UI.I.RefreshToolbar();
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
        n.mat = new Material(Shader.Find("Standard"));
        n.mat.color = n.color;
        n.mat.SetFloat("_Glossiness", 0.45f);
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
            d.nodes.Add(nd);
        }
        return d;
    }

    public void Clear()
    {
        foreach (var n in nodes) if (n != null) Destroy(n.gameObject);
        nodes.Clear();
        Select(null);
    }

    public void Load(ProjectData d)
    {
        Clear();
        projectName = d.name;
        foreach (var nd in d.nodes)
        {
            var n = Add(nd.kind, new Vector3(nd.p[0], nd.p[1], nd.p[2]));
            n.transform.eulerAngles = new Vector3(nd.r[0], nd.r[1], nd.r[2]);
            n.transform.localScale = new Vector3(nd.s[0], nd.s[1], nd.s[2]);
            n.SetColor(new Color(nd.col[0], nd.col[1], nd.col[2], nd.col[3]));
            n.SetTexture(nd.tex);
            if (nd.segs > 0) SetSegments(n, nd.segs);
            n.hidden = nd.hidden;
            n.group = nd.group;
            n.gameObject.SetActive(!nd.hidden);
        }
        Select(null);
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
