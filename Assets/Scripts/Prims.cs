using UnityEngine;

public static class Prims
{
    public static readonly string[] Kinds = { "cube", "sphere", "cylinder", "plane", "pyramid", "torus" };

    public static GameObject Create(string kind)
    {
        GameObject go;
        switch (kind)
        {
            case "sphere": go = GameObject.CreatePrimitive(PrimitiveType.Sphere); break;
            case "cylinder": go = GameObject.CreatePrimitive(PrimitiveType.Cylinder); break;
            case "plane":
                go = GameObject.CreatePrimitive(PrimitiveType.Plane);
                go.transform.localScale = new Vector3(0.25f, 1f, 0.25f);
                break;
            case "pyramid": go = Mesh(Pyramid(), "pyramid"); break;
            case "torus": go = Mesh(Torus(0.45f, 0.18f, 20, 12), "torus"); break;
            default: go = GameObject.CreatePrimitive(PrimitiveType.Cube); break;
        }
        go.name = kind;
        var col = go.GetComponent<Collider>();
        if (col == null) go.AddComponent<MeshCollider>();
        return go;
    }

    static GameObject Mesh(Mesh m, string name)
    {
        var go = new GameObject(name);
        go.AddComponent<MeshFilter>().sharedMesh = m;
        go.AddComponent<MeshRenderer>();
        go.AddComponent<MeshCollider>().sharedMesh = m;
        return go;
    }

    public static Mesh Pyramid()
    {
        var m = new Mesh();
        var v = new[]
        {
            new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f),
            new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f),
            new Vector3(0f, 1f, 0f)
        };
        var t = new[]
        {
            0, 1, 4, 1, 2, 4, 2, 3, 4, 3, 0, 4,
            0, 3, 2, 0, 2, 1
        };
        m.vertices = v;
        m.triangles = t;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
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
                float v = j / (float)side * Mathf.PI * 2f;
                var n = new Vector3(Mathf.Cos(u) * Mathf.Cos(v), Mathf.Sin(v), Mathf.Sin(u) * Mathf.Cos(v));
                int k = i * side + j;
                verts[k] = center + n * tube;
                norms[k] = n;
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
}
