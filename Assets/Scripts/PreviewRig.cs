using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Live 3D previews for the Add sheet: each card gets its own camera, render texture and
// a copy of the primitive, turning slowly. Real geometry, not an icon.
public class PreviewRig : MonoBehaviour
{
    class Slot
    {
        public Transform body;
        public float tilt;
        public Camera cam;
        public RenderTexture rt;
    }

    readonly List<Slot> slots = new List<Slot>();
    Transform root;
    float spin;

    void Awake()
    {
        root = new GameObject("PreviewRoot").transform;
        root.position = new Vector3(0f, 300f, 0f);
        root.gameObject.layer = 9;

        var lightGo = new GameObject("PreviewLight");
        lightGo.transform.SetParent(root, false);
        lightGo.transform.rotation = Quaternion.Euler(35f, -30f, 0f);
        lightGo.layer = 9;
        var l = lightGo.AddComponent<Light>();
        l.type = LightType.Directional;
        l.color = Color.white;
        l.intensity = 1.15f;
        l.cullingMask = 1 << 9;
    }

    public RawImage Attach(Transform parent, string kind, Vector2 pos, Vector2 size)
    {
        int i = slots.Count;
        var slot = new Slot();

        var body = new GameObject("Preview_" + kind).transform;
        body.SetParent(root, false);
        body.localPosition = new Vector3(i * 6f, 0f, 0f);
        body.gameObject.layer = 9;
        var mf = body.gameObject.AddComponent<MeshFilter>();
        mf.sharedMesh = Prims.Build(kind, Prims.DefaultSegs(kind));
        var mr = body.gameObject.AddComponent<MeshRenderer>();
        var src = Resources.Load<Material>("Materials/MatPreview");
        mr.sharedMaterial = src != null ? new Material(src) : new Material(Shader.Find("Standard"));
        slot.body = body;
        slot.tilt = kind == "plane" ? -62f : 0f;

        var camGo = new GameObject("PreviewCam_" + kind);
        camGo.transform.SetParent(root, false);
        camGo.transform.localPosition = new Vector3(i * 6f, 0.35f, -2.6f);
        camGo.transform.LookAt(body.position);
        camGo.layer = 9;
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.13f, 0.13f, 0.13f, 1f);
        cam.cullingMask = 1 << 9;
        cam.fieldOfView = 32f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 30f;
        cam.enabled = false;
        var rt = new RenderTexture(256, 256, 16);
        rt.Create();
        cam.targetTexture = rt;
        slot.cam = cam;
        slot.rt = rt;
        slots.Add(slot);

        var imgRt = new GameObject("Preview", typeof(RectTransform)).GetComponent<RectTransform>();
        imgRt.SetParent(parent, false);
        imgRt.anchorMin = imgRt.anchorMax = new Vector2(0.5f, 0.5f);
        imgRt.anchoredPosition = pos;
        imgRt.sizeDelta = size;
        var raw = imgRt.gameObject.AddComponent<RawImage>();
        raw.texture = rt;
        raw.raycastTarget = false;
        return raw;
    }

    // Renders one frame at a chosen angle, so a capture can show the previews.
    public void RenderNow(float angle)
    {
        spin = angle;
        RenderAll();
    }

    void LateUpdate()
    {
        spin += Time.deltaTime * 42f;
        if (spin > 360f) spin -= 360f;
        RenderAll();
    }

    void RenderAll()
    {
        for (int i = 0; i < slots.Count; i++)
        {
            var s = slots[i];
            if (s.body == null || s.cam == null) continue;
            s.body.localRotation = Quaternion.Euler(s.tilt, spin + i * 24f, 0f);
            s.cam.Render();
        }
    }
}
