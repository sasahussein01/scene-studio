using System.Collections.Generic;
using UnityEngine;

public static class Prims
{
    public static readonly string[] Kinds = { "cube", "sphere", "cylinder", "plane", "pyramid", "torus" };

    // Starting subdivision for each kind. "Segments" in the mesh sheet multiplies from here.
    public static int DefaultSegs(string kind)
    {
        switch (kind)
        {
            case "sphere": return 3;
            case "cylinder": return 3;
            case "pyramid": return 1;
            case "torus": return 4;
            default: return 1;
        }
    }

    public static GameObject Create(string kind)
    {
        var go = new GameObject(kind);
        var m = Build(kind, DefaultSegs(kind));
        go.AddComponent<MeshFilter>().sharedMesh = m;
        go.AddComponent<MeshRenderer>();
        go.AddComponent<MeshCollider>().sharedMesh = m;
        return go;
    }

    // One entry point for every primitive so a segment change can regenerate the mesh.
    public static Mesh Build(string kind, int segs)
    {
        segs = Mathf.Clamp(segs, 1, 12);
        switch (kind)
        {
            case "sphere": return Sphere(0.5f, Mathf.Clamp(segs * 6, 8, 48), Mathf.Clamp(segs * 3, 6, 32));
            case "cylinder": return Cylinder(0.5f, 1f, Mathf.Clamp(segs * 6, 6, 48));
            case "plane": return PlaneMesh(1f, segs);
            case "pyramid": return PyramidMesh(1f, 1f, Mathf.Clamp(segs + 2, 3, 32));
            case "torus": return Torus(0.45f, 0.18f, Mathf.Clamp(segs * 4, 8, 64), Mathf.Clamp(segs * 2, 6, 24));
            default: return Box(1f, segs);
        }
    }

    static Mesh Finish(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
    {
        var m = new Mesh();
        m.indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        m.SetVertices(v);
        m.SetNormals(n);
        m.SetUVs(0, uv);
        m.SetTriangles(t, 0);
        m.RecalculateBounds();
        return m;
    }

    // A subdivided quad grid on one plane. u x w must point along the normal.
    static void Face(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t,
                     Vector3 c, Vector3 u, Vector3 w, Vector3 nrm, int seg)
    {
        int b = v.Count;
        for (int i = 0; i <= seg; i++)
        {
            for (int j = 0; j <= seg; j++)
            {
                float a = i / (float)seg, e = j / (float)seg;
                v.Add(c + u * (a - 0.5f) + w * (e - 0.5f));
                n.Add(nrm);
                uv.Add(new Vector2(a, e));
            }
        }
        int row = seg + 1;
        for (int i = 0; i < seg; i++)
        {
            for (int j = 0; j < seg; j++)
            {
                int i0 = b + i * row + j;
                int i1 = i0 + row;
                t.Add(i0); t.Add(i1); t.Add(i1 + 1);
                t.Add(i0); t.Add(i1 + 1); t.Add(i0 + 1);
            }
        }
    }

    public static Mesh Box(float size, int seg)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>();
        var uv = new List<Vector2>(); var t = new List<int>();
        float h = size * 0.5f;
        Face(v, n, uv, t, new Vector3(0f, 0f, h), Vector3.right, Vector3.up, Vector3.forward, seg);
        Face(v, n, uv, t, new Vector3(0f, 0f, -h), Vector3.left, Vector3.up, Vector3.back, seg);
        Face(v, n, uv, t, new Vector3(h, 0f, 0f), Vector3.back, Vector3.up, Vector3.right, seg);
        Face(v, n, uv, t, new Vector3(-h, 0f, 0f), Vector3.forward, Vector3.up, Vector3.left, seg);
        Face(v, n, uv, t, new Vector3(0f, h, 0f), Vector3.right, Vector3.back, Vector3.up, seg);
        Face(v, n, uv, t, new Vector3(0f, -h, 0f), Vector3.right, Vector3.forward, Vector3.down, seg);
        return Finish(v, n, uv, t);
    }

    public static Mesh PlaneMesh(float size, int seg)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>();
        var uv = new List<Vector2>(); var t = new List<int>();
        Face(v, n, uv, t, Vector3.zero, Vector3.right * size, Vector3.forward * size, Vector3.up, seg);
        return Finish(v, n, uv, t);
    }

    public static Mesh Sphere(float radius, int lon, int lat)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>();
        var uv = new List<Vector2>(); var t = new List<int>();
        for (int i = 0; i <= lat; i++)
        {
            float p = i / (float)lat * Mathf.PI;
            for (int j = 0; j <= lon; j++)
            {
                float a = j / (float)lon * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Sin(p) * Mathf.Cos(a), Mathf.Cos(p), Mathf.Sin(p) * Mathf.Sin(a));
                v.Add(dir * radius);
                n.Add(dir);
                uv.Add(new Vector2(j / (float)lon, 1f - i / (float)lat));
            }
        }
        int row = lon + 1;
        for (int i = 0; i < lat; i++)
        {
            for (int j = 0; j < lon; j++)
            {
                int a = i * row + j, b = a + 1, c = a + row, d = c + 1;
                t.Add(a); t.Add(b); t.Add(d);
                t.Add(a); t.Add(d); t.Add(c);
            }
        }
        return Finish(v, n, uv, t);
    }

    public static Mesh Cylinder(float radius, float height, int seg)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>();
        var uv = new List<Vector2>(); var t = new List<int>();
        float h = height * 0.5f;
        int b = v.Count;
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            v.Add(dir * radius + Vector3.up * h); n.Add(dir); uv.Add(new Vector2(i / (float)seg, 1f));
            v.Add(dir * radius - Vector3.up * h); n.Add(dir); uv.Add(new Vector2(i / (float)seg, 0f));
        }
        for (int i = 0; i < seg; i++)
        {
            int a = b + i * 2, c = a + 1, e = a + 2, f = a + 3;
            t.Add(a); t.Add(c); t.Add(f);
            t.Add(a); t.Add(f); t.Add(e);
        }
        // caps
        int topCenter = v.Count;
        v.Add(Vector3.up * h); n.Add(Vector3.up); uv.Add(new Vector2(0.5f, 0.5f));
        int topStart = v.Count;
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            v.Add(new Vector3(Mathf.Cos(a) * radius, h, Mathf.Sin(a) * radius));
            n.Add(Vector3.up);
            uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
        }
        for (int i = 0; i < seg; i++) { t.Add(topCenter); t.Add(topStart + i); t.Add(topStart + i + 1); }

        int botCenter = v.Count;
        v.Add(Vector3.down * h); n.Add(Vector3.down); uv.Add(new Vector2(0.5f, 0.5f));
        int botStart = v.Count;
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            v.Add(new Vector3(Mathf.Cos(a) * radius, -h, Mathf.Sin(a) * radius));
            n.Add(Vector3.down);
            uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
        }
        for (int i = 0; i < seg; i++) { t.Add(botCenter); t.Add(botStart + i + 1); t.Add(botStart + i); }
        return Finish(v, n, uv, t);
    }

    public static Mesh PyramidMesh(float size, float height, int sides)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>();
        var uv = new List<Vector2>(); var t = new List<int>();
        float r = size * 0.5f;
        var apex = new Vector3(0f, height, 0f);
        var ring = new List<Vector3>();
        for (int i = 0; i < sides; i++)
        {
            float a = i / (float)sides * Mathf.PI * 2f;
            ring.Add(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
        }
        // base
        int c0 = v.Count;
        v.Add(Vector3.zero); n.Add(Vector3.down); uv.Add(new Vector2(0.5f, 0.5f));
        for (int i = 0; i < sides; i++)
        {
            v.Add(ring[i]); n.Add(Vector3.down);
            uv.Add(new Vector2(0.5f + Mathf.Cos(i / (float)sides * Mathf.PI * 2f) * 0.5f, 0.5f + Mathf.Sin(i / (float)sides * Mathf.PI * 2f) * 0.5f));
        }
        for (int i = 0; i < sides; i++)
        {
            int a = c0 + 1 + i, b = c0 + 1 + (i + 1) % sides;
            t.Add(c0); t.Add(b); t.Add(a);
        }
        // sides
        for (int i = 0; i < sides; i++)
        {
            var p0 = ring[i];
            var p1 = ring[(i + 1) % sides];
            var nrm = Vector3.Cross(p1 - p0, apex - p0).normalized;
            if (nrm.y < 0f) nrm = -nrm;
            int b = v.Count;
            v.Add(p0); v.Add(p1); v.Add(apex);
            n.Add(nrm); n.Add(nrm); n.Add(nrm);
            uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(1f, 0f)); uv.Add(new Vector2(0.5f, 1f));
            t.Add(b); t.Add(b + 1); t.Add(b + 2);
        }
        return Finish(v, n, uv, t);
    }

    public static Mesh Torus(float radius, float tube, int seg, int side)
    {
        var m = new Mesh();
        var verts = new Vector3[seg * side];
        var norms = new Vector3[verts.Length];
        var uv = new Vector2[verts.Length];
        var tris = new int[seg * side * 6];
        for (int i = 0; i < seg; i++)
        {
            float u = i / (float)seg * Mathf.PI * 2f;
            var center = new Vector3(Mathf.Cos(u) * radius, 0f, Mathf.Sin(u) * radius);
            for (int j = 0; j < side; j++)
            {
                float w = j / (float)side * Mathf.PI * 2f;
                var nrm = new Vector3(Mathf.Cos(u) * Mathf.Cos(w), Mathf.Sin(w), Mathf.Sin(u) * Mathf.Cos(w));
                int k = i * side + j;
                verts[k] = center + nrm * tube;
                norms[k] = nrm;
                uv[k] = new Vector2(i / (float)seg, j / (float)side);
            }
        }
        int ti = 0;
        for (int i = 0; i < seg; i++)
        {
            for (int j = 0; j < side; j++)
            {
                int a = i * side + j;
                int b = ((i + 1) % seg) * side + j;
                int c = ((i + 1) % seg) * side + (j + 1) % side;
                int d = i * side + (j + 1) % side;
                tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = d;
            }
        }
        m.vertices = verts;
        m.normals = norms;
        m.uv = uv;
        m.triangles = tris;
        m.RecalculateBounds();
        return m;
    }

    // Unit quad in the XY plane, used for the viewport backdrop.
    public static Mesh Quad()
    {
        var m = new Mesh();
        m.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f)
        };
        m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    public static Mesh Cone(float radius, float height, int seg)
    {
        var m = new Mesh();
        var verts = new Vector3[seg + 2];
        var tris = new int[seg * 6];
        verts[0] = Vector3.zero;
        for (int i = 0; i < seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            verts[i + 1] = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
        }
        verts[seg + 1] = new Vector3(0f, height, 0f);
        int t = 0;
        for (int i = 0; i < seg; i++)
        {
            int a = i + 1, b = (i + 1) % seg + 1;
            tris[t++] = a; tris[t++] = b; tris[t++] = seg + 1;
            tris[t++] = 0; tris[t++] = b; tris[t++] = a;
        }
        m.vertices = verts;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // Partial torus: an arc in the XZ plane, centred on +X, sweeping `sweep` degrees.
    public static Mesh Arc(float radius, float tube, float sweep, int seg, int side)
    {
        var m = new Mesh();
        var verts = new Vector3[seg * side];
        var norms = new Vector3[verts.Length];
        var uv = new Vector2[verts.Length];
        var tris = new int[seg * side * 6];
        float half = sweep * 0.5f * Mathf.Deg2Rad;
        for (int i = 0; i < seg; i++)
        {
            float u = -half + (i / (float)(seg - 1)) * 2f * half;
            var center = new Vector3(Mathf.Cos(u) * radius, 0f, Mathf.Sin(u) * radius);
            for (int j = 0; j < side; j++)
            {
                float w = j / (float)side * Mathf.PI * 2f;
                var nrm = new Vector3(Mathf.Cos(u) * Mathf.Cos(w), Mathf.Sin(w), Mathf.Sin(u) * Mathf.Cos(w));
                int k = i * side + j;
                verts[k] = center + nrm * tube;
                norms[k] = nrm;
                uv[k] = new Vector2(i / (float)seg, j / (float)side);
            }
        }
        int ti = 0;
        for (int i = 0; i < seg - 1; i++)
            for (int j = 0; j < side; j++)
            {
                int a = i * side + j;
                int b = (i + 1) * side + j;
                int c = (i + 1) * side + (j + 1) % side;
                int d = i * side + (j + 1) % side;
                tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = d;
            }
        m.vertices = verts;
        m.normals = norms;
        m.uv = uv;
        m.triangles = tris;
        m.RecalculateBounds();
        return m;
    }
}
