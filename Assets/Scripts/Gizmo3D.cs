using System.Collections.Generic;
using UnityEngine;

public class Handle : MonoBehaviour
{
    public int axis;
}

public static class Gizmo3D
{
    public static bool Dragging;
    static int axis = -1;
    static Vector2 startScreen, pivotScreen;
    static Vector3 startPos;
    static Quaternion startRot;
    static Vector3 startScale;
    static Vector3 axisWorld;
    static Vector2 axisScreen;

    static readonly string[] AxisMat = { "MatGizmoRed", "MatGizmoGreen", "MatGizmoBlue" };

    public static void Rebuild()
    {
        var app = App.I;
        if (app == null || app.gizmoRoot == null) return;
        for (int i = app.gizmoRoot.childCount - 1; i >= 0; i--)
            Object.Destroy(app.gizmoRoot.GetChild(i).gameObject);
        if (app.selected == null || app.mode == 0) return;

        var root = app.gizmoRoot;
        root.position = app.ElementPivot();
        root.rotation = app.pivotLocal ? app.selected.transform.rotation : Quaternion.identity;
        // constant on-screen size: scale with the world height the camera covers at that distance
        float worldHeight = 2f * app.dist * Mathf.Tan(app.cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float s = Mathf.Max(worldHeight * 0.16f, 0.12f);
        root.localScale = Vector3.one * s;

        for (int a = 0; a < 3; a++)
        {
            var dir = a == 0 ? Vector3.right : a == 1 ? Vector3.up : Vector3.forward;
            var rot = Quaternion.FromToRotation(Vector3.up, dir);
            var mat = Mat(AxisMat[a]);

            if (app.mode == 1 || app.mode == 3)
            {
                var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                shaft.transform.SetParent(root, false);
                shaft.transform.localRotation = rot;
                shaft.transform.localPosition = dir * 0.75f;
                shaft.transform.localScale = new Vector3(0.045f, 0.35f, 0.045f);
                Paint(shaft, mat, a);

                GameObject head;
                if (app.mode == 1)
                {
                    head = new GameObject("head");
                    head.AddComponent<MeshFilter>().sharedMesh = Prims.Cone(0.11f, 0.34f, 12);
                    head.AddComponent<MeshRenderer>();
                    head.AddComponent<MeshCollider>().sharedMesh = head.GetComponent<MeshFilter>().sharedMesh;
                    head.transform.SetParent(root, false);
                    head.transform.localRotation = rot;
                    head.transform.localPosition = dir * 1.44f;
                }
                else
                {
                    head = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    head.transform.SetParent(root, false);
                    head.transform.localPosition = dir * 1.52f;
                    head.transform.localScale = new Vector3(0.13f, 0.13f, 0.13f);
                }
                Paint(head, mat, a);
            }
            else if (app.mode == 2)
            {
                var ring = new GameObject("ring");
                var mf = ring.AddComponent<MeshFilter>();
                mf.sharedMesh = Prims.Torus(1.05f, 0.035f, 40, 8);
                ring.AddComponent<MeshRenderer>();
                var mc = ring.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                ring.transform.SetParent(root, false);
                ring.transform.localRotation = a == 0 ? Quaternion.Euler(0f, 0f, 90f) : a == 1 ? Quaternion.identity : Quaternion.Euler(90f, 0f, 0f);
                Paint(ring, mat, a);
            }
        }
    }

    static Material Mat(string name)
    {
        var src = Resources.Load<Material>("Materials/" + name);
        if (src != null) return new Material(src);
        var m = new Material(Shader.Find("Standard"));
        m.color = Color.magenta;
        return m;
    }

    static void Paint(GameObject go, Material m, int axis)
    {
        var r = go.GetComponent<MeshRenderer>();
        if (r != null) r.sharedMaterial = m;
        var c = go.GetComponent<Collider>();
        if (c != null) c.isTrigger = true;
        go.layer = 8;
        go.AddComponent<Handle>().axis = axis;
    }

    public static bool BeginDrag(Vector2 screen)
    {
        var app = App.I;
        if (app == null || app.selected == null || app.mode == 0) return false;
        var ray = app.cam.ScreenPointToRay(screen);
        RaycastHit hit;
        if (!Physics.Raycast(ray, out hit, 200f, 1 << 8)) return false;
        var h = hit.collider.GetComponentInParent<Handle>();
        if (h == null) return false;

        axis = h.axis;
        axisWorld = axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
        startPos = app.selected.transform.position;
        startRot = app.selected.transform.rotation;
        startScale = app.selected.transform.localScale;
        startScreen = screen;
        pivotScreen = app.cam.WorldToScreenPoint(startPos);
        var p1 = app.cam.WorldToScreenPoint(startPos + axisWorld);
        axisScreen = (Vector2)(p1 - app.cam.WorldToScreenPoint(startPos));
        Dragging = true;
        return true;
    }

    public static void Drag(Vector2 screen)
    {
        var app = App.I;
        if (!Dragging || app == null || app.selected == null) return;
        var t = app.selected.transform;

        if (app.elemIdx != null)
        {
            if (app.mode == 2)
            {
                var e0 = startScreen - pivotScreen;
                var e1 = screen - pivotScreen;
                float eang = Vector2.SignedAngle(e0, e1);
                var eworld = axis == 0 ? t.right : axis == 1 ? t.up : t.forward;
                app.ElementRotate(eworld, -eang);
            }
            else
            {
                float ealong = 0f;
                if (axisScreen.sqrMagnitude > 1f)
                    ealong = Vector2.Dot(screen - startScreen, axisScreen.normalized) / axisScreen.magnitude;
                if (app.mode == 1) app.ElementMove(axisWorld * ealong);
                else if (app.mode == 3) app.ElementScale(axisWorld, Mathf.Clamp(1f + ealong, 0.1f, 20f));
            }
            app.gizmoRoot.position = app.ElementPivot();
            return;
        }

        if (app.mode == 2)
        {
            var v0 = startScreen - pivotScreen;
            var v1 = screen - pivotScreen;
            float ang = Vector2.SignedAngle(v0, v1);
            var world = axis == 0 ? t.right : axis == 1 ? t.up : t.forward;
            t.rotation = Quaternion.AngleAxis(-ang, world) * startRot;
            return;
        }

        float along = 0f;
        if (axisScreen.sqrMagnitude > 1f)
            along = Vector2.Dot(screen - startScreen, axisScreen.normalized) / axisScreen.magnitude;

        if (app.mode == 1)
            t.position = startPos + axisWorld * along;
        else if (app.mode == 3)
        {
            float f = Mathf.Clamp(1f + along, 0.05f, 40f);
            var s = startScale;
            if (axis == 0) s.x = Mathf.Max(0.02f, startScale.x * f);
            if (axis == 1) s.y = Mathf.Max(0.02f, startScale.y * f);
            if (axis == 2) s.z = Mathf.Max(0.02f, startScale.z * f);
            t.localScale = s;
        }
        app.gizmoRoot.position = t.position;
    }

    public static void EndDrag()
    {
        Dragging = false;
        axis = -1;
        if (App.I != null) App.I.UpdateCamera();
    }
}
