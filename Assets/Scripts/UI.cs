using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class UI : MonoBehaviour
{
    public static UI I;
    public bool Editing { get; private set; }

    Canvas canvas;
    Font font;
    GameObject startPage, editorPage, matSheet, fileSheet, sketchPage, meshSheet, shapeSheet, listSheet;
    Text toastText, selText, projectLabel, pillLabel, segVal, smoothVal;
    RectTransform pill;
    float toastT;
    readonly List<Button> toolButtons = new List<Button>();
    readonly List<Image> toolIcons = new List<Image>();
    readonly List<Text> toolLabels = new List<Text>();
    Node matTarget;
    Slider metalSlider, alphaSlider, segSlider;
    Image texSwatch, colorSwatch;
    Button undoBtn, redoBtn;
    InputField searchField;
    PreviewRig rig;
    List<Image> railIcons;
    readonly List<GameObject> shapeCards = new List<GameObject>();
    readonly List<string> shapeNames = new List<string>();
    readonly List<ProjectData> undoStack = new List<ProjectData>();
    readonly List<ProjectData> redoStack = new List<ProjectData>();
    readonly Dictionary<int, Sprite> roundCache = new Dictionary<int, Sprite>();
    Sprite dashed;

    // Flat dark chrome, one warm accent, one blue only for the start page action.
    static readonly Color Bg = new Color(0.106f, 0.106f, 0.106f, 1f);        // #1b1b1b
    static readonly Color Panel2 = new Color(0.173f, 0.173f, 0.173f, 1f);     // #2c2c2c
    static readonly Color Panel3 = new Color(0.216f, 0.216f, 0.216f, 1f);     // #373737
    static readonly Color Accent = new Color(0.851f, 0.627f, 0.357f, 1f);     // #d9a05b
    static readonly Color Blue = new Color(0.29f, 0.639f, 0.878f, 1f);        // #4aa3e0
    static readonly Color Ink = new Color(0.91f, 0.91f, 0.91f, 1f);           // #e8e8e8
    static readonly Color TextDim = new Color(0.60f, 0.60f, 0.60f, 1f);
    static readonly Color Dim = new Color(0.42f, 0.42f, 0.42f, 1f);

    void Awake()
    {
        I = this;
        Io.Ensure();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var cgo = new GameObject("Canvas", typeof(RectTransform));
        canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var sc = cgo.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1600f, 720f);
        sc.matchWidthOrHeight = 0.5f;
        cgo.AddComponent<GraphicRaycaster>();
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }
        BuildStart();
        BuildEditor();
        BuildMaterialSheet();
        BuildMeshSheet();
        BuildShapeSheet();
        BuildListSheet();
        BuildFileSheet();
        ShowStart();
    }

    void Update()
    {
        if (toastT > 0f)
        {
            toastT -= Time.deltaTime;
            if (toastText != null) toastText.color = new Color(Ink.r, Ink.g, Ink.b, Mathf.Clamp01(toastT));
        }
        UpdatePill();
    }

    void UpdatePill()
    {
        if (pill != null)
        {
            var n = App.I != null ? App.I.selected : null;
            bool show = Editing && n != null && !matSheet.activeSelf && !shapeSheet.activeSelf;
            if (pill.gameObject.activeSelf != show) pill.gameObject.SetActive(show);
            if (show)
            {
                pillLabel.text = n.kind;
                var cam3 = App.I.cam;
                var rend = n.GetComponent<Renderer>();
                float topY = rend != null ? rend.bounds.max.y : n.transform.position.y + 0.5f;
                var sp = cam3.WorldToScreenPoint(new Vector3(n.transform.position.x, topY, n.transform.position.z));
                sp.y += 46f;    // clear above the object's top edge
                if (rend != null)
                {
                    // highest point the object covers on screen, so the gap is the gap
                    var b = rend.bounds;
                    float topScreen = sp.y - 46f;
                    for (int i = 0; i < 8; i++)
                    {
                        var c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                        var cp = cam3.WorldToScreenPoint(c);
                        if (cp.z > 0f && cp.y > topScreen) topScreen = cp.y;
                    }
                    sp.y = topScreen + 46f;
                    // sit clear of the Y shaft: the pill starts just right of the object
                    var edge = cam3.WorldToScreenPoint(new Vector3(b.max.x, topY, n.transform.position.z));
                    sp.x = edge.x + 12f + 95f;
                }
                else sp.x += 117f;
                if (sp.z > 0f)
                {
                    // keep the whole pill inside the 3D viewport rect
                    var vr = cam3.pixelRect;
                    sp.x = Mathf.Clamp(sp.x, vr.xMin + 105f, vr.xMax - 105f);
                    sp.y = Mathf.Clamp(sp.y, vr.yMin + 26f, vr.yMax - 26f);
                    Vector2 local;
                    var uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)canvas.transform, sp, uiCam, out local))
                    {
                        pill.anchoredPosition = local;
                    }
                }
            }
        }
    }

    readonly Dictionary<GameObject, float> sheetBase = new Dictionary<GameObject, float>();

    // Sheets slide up from below the bar instead of appearing.
    public void SheetSet(GameObject go, bool show)
    {
        if (go == null) return;
        var rt = go.GetComponent<RectTransform>();
        float baseY;
        if (!sheetBase.TryGetValue(go, out baseY)) { baseY = rt.anchoredPosition.y; sheetBase[go] = baseY; }
        if (!Application.isPlaying)
        {
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, baseY);
            go.SetActive(show);
            return;
        }
        if (show)
        {
            go.SetActive(true);
            StartCoroutine(Slide(rt, baseY - rt.sizeDelta.y - 30f, baseY, 0.24f));
        }
        else
        {
            StartCoroutine(SlideOut(go, rt, baseY));
        }
    }

    System.Collections.IEnumerator Slide(RectTransform rt, float from, float to, float dur)
    {
        float t = 0f;
        float x = rt.anchoredPosition.x;
        rt.anchoredPosition = new Vector2(x, from);
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
            rt.anchoredPosition = new Vector2(x, Mathf.Lerp(from, to, k));
            yield return null;
        }
        rt.anchoredPosition = new Vector2(x, to);
    }

    System.Collections.IEnumerator SlideOut(GameObject go, RectTransform rt, float baseY)
    {
        yield return Slide(rt, baseY, baseY - rt.sizeDelta.y - 30f, 0.18f);
        go.SetActive(false);
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, baseY);
    }

    // ---------- primitives ----------
    Sprite Round(int radius)
    {
        Sprite s;
        if (roundCache.TryGetValue(radius, out s)) return s;
        int size = radius * 2 + 4;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color[size * size];
        float half = (size - 1) * 0.5f;
        float inner = half - radius;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Abs(x - half) - inner);
                float dy = Mathf.Max(0f, Mathf.Abs(y - half) - inner);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(radius - d + 0.5f);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        var border = new Vector4(radius + 1, radius + 1, radius + 1, radius + 1);
        s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        roundCache[radius] = s;
        return s;
    }

    Sprite Dashed()
    {
        if (dashed != null) return dashed;
        int n = 80, r = 14;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var px = new Color[n * n];
        float half = (n - 1) * 0.5f;
        float inner = half - r;
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Abs(x - half) - inner);
                float dy = Mathf.Max(0f, Mathf.Abs(y - half) - inner);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                bool edge = d > r - 2.2f && d < r;
                bool dash = ((x + y) / 7) % 2 == 0;
                float a = edge && dash ? 1f : 0f;
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        dashed = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        return dashed;
    }

    RectTransform Rect(Transform parent, string name, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    Image RoundPanel(Transform parent, Vector2 pos, Vector2 size, Color c, int radius = 14)
    {
        var rt = Rect(parent, "Panel", pos, size);
        var img = rt.gameObject.AddComponent<Image>();
        if (radius > 0)
        {
            img.sprite = Round(radius);
            img.type = Image.Type.Sliced;
        }
        img.color = c;
        return img;
    }

    Image Panel(Transform parent, Vector2 pos, Vector2 size, Color c)
    {
        var rt = Rect(parent, "Panel", pos, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = c;
        return img;
    }

    Text Label(Transform parent, string s, int size, Color c, Vector2 pos, Vector2 box, TextAnchor anchor = TextAnchor.MiddleCenter)
    {
        var rt = Rect(parent, "Label", pos, box);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.text = s;
        t.fontSize = size;
        t.color = c;
        t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    Image Glyph(Transform parent, string icon, Vector2 pos, float side, Color c)
    {
        var rt = Rect(parent, "Icon", pos, new Vector2(side, side));
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = IconGen.Get(icon);
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    Button Btn(Transform parent, string label, Vector2 pos, Vector2 size, Color bg, Action onClick, int fontSize = 22, Sprite icon = null, int radius = 14)
    {
        var img = RoundPanel(parent, pos, size, bg, radius);
        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var cb = b.colors;
        cb.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
        cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        b.colors = cb;
        if (icon != null)
        {
            var iconRt = Rect(img.transform, "Icon", new Vector2(0f, label != null && label.Length > 0 ? size.y * 0.14f : 0f), new Vector2(size.y * 0.46f, size.y * 0.46f));
            var ii = iconRt.gameObject.AddComponent<Image>();
            ii.sprite = icon;
            ii.color = Ink;
            ii.raycastTarget = false;
        }
        if (!string.IsNullOrEmpty(label)) Label(img.transform, label, fontSize, Ink, new Vector2(0f, icon != null ? -size.y * 0.3f : 0f), size * 0.95f);
        b.gameObject.AddComponent<PressFx>();
        b.onClick.AddListener(() => onClick());
        return b;
    }

    Button IconBtn(Transform parent, Vector2 pos, float side, string icon, Action onClick, bool active = false, int radius = 14)
    {
        var img = RoundPanel(parent, pos, new Vector2(side, side), active ? new Color(0.24f, 0.24f, 0.24f, 1f) : new Color(0f, 0f, 0f, 0f), radius);
        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        Glyph(img.transform, icon, Vector2.zero, side * 0.52f, active ? Accent : Ink);
        img.gameObject.AddComponent<PressFx>();
        if (onClick != null) b.onClick.AddListener(() => onClick());
        return b;
    }

    // ---------- start page ----------
    void BuildStart()
    {
        startPage = new GameObject("StartPage", typeof(RectTransform));
        startPage.transform.SetParent(canvas.transform, false);
        var rt = (RectTransform)startPage.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        startPage.AddComponent<Image>().color = Bg;

        var pro = RoundPanel(startPage.transform, new Vector2(-742f, 318f), new Vector2(58f, 26f), Accent, 8);
        Label(pro.transform, "PRO", 14, new Color(0.13f, 0.11f, 0.08f), Vector2.zero, new Vector2(58f, 26f));

        var np = RoundPanel(startPage.transform, new Vector2(0f, 296f), new Vector2(460f, 76f), Blue, 16);
        var npb = np.gameObject.AddComponent<Button>();
        npb.onClick.AddListener(() => NewProject(null));
        Glyph(np.transform, "plus", new Vector2(-170f, 0f), 26f, Color.white);
        Label(np.transform, "New Project", 30, Color.white, new Vector2(14f, 0f), new Vector2(320f, 40f));

        IconBtn(startPage.transform, new Vector2(744f, 300f), 44f, "gear", ShowSettings);

        Label(startPage.transform, "Recommended for you", 20, TextDim, new Vector2(-492f, 232f), new Vector2(500f, 30f), TextAnchor.MiddleLeft);

        string[] kinds = { "shape_cube", "shape_sphere", "shape_cylinder", "shape_plane", "shape_pyramid", "shape_torus" };
        for (int i = 0; i < kinds.Length; i++)
        {
            var k = kinds[i];
            var plain = k.Replace("shape_", "");
            var card = RoundPanel(startPage.transform, new Vector2(-680f + i * 232f, 140f), new Vector2(196f, 130f), Panel2, 16);
            var b = card.gameObject.AddComponent<Button>();
            b.onClick.AddListener(() => NewProject(plain));
            Glyph(card.transform, k, new Vector2(0f, 16f), 52f, Ink);
            Label(card.transform, char.ToUpper(plain[0]) + plain.Substring(1), 16, Ink, new Vector2(0f, -42f), new Vector2(180f, 24f));
        }

        Label(startPage.transform, "Projects", 20, TextDim, new Vector2(-542f, 40f), new Vector2(400f, 30f), TextAnchor.MiddleLeft);

        var listRoot = Rect(startPage.transform, "Projects", new Vector2(0f, -150f), new Vector2(1480f, 320f));
        var sr = listRoot.gameObject.AddComponent<ScrollRect>();
        var content = Rect(listRoot, "Content", Vector2.zero, new Vector2(1480f, 320f));
        content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        sr.content = content; sr.horizontal = false; sr.vertical = true; sr.viewport = listRoot;
        listRoot.gameObject.AddComponent<RectMask2D>();
        RefreshProjects(content);

        IconBtn(startPage.transform, new Vector2(756f, 170f), 44f, "chevron", null);
        IconBtn(startPage.transform, new Vector2(756f, 110f), 44f, "square", null);
        IconBtn(startPage.transform, new Vector2(756f, 50f), 44f, "dots", null);

        var banner = RoundPanel(startPage.transform, new Vector2(0f, -326f), new Vector2(1480f, 58f), Panel2, 14);
        Glyph(banner.transform, "sparkle", new Vector2(-700f, 0f), 24f, Accent);
        Label(banner.transform, "Pick a shape to drop it in front of the camera, then drag the arrows to move it.", 17, TextDim, new Vector2(-10f, 0f), new Vector2(1300f, 30f), TextAnchor.MiddleLeft);

        toastText = Label(canvas.transform, "", 20, new Color(Ink.r, Ink.g, Ink.b, 0f), new Vector2(0f, 250f), new Vector2(900f, 34f));
    }

    void RefreshProjects(RectTransform content)
    {
        for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
        var list = Io.List();
        float y = -4f;
        if (list.Count == 0)
        {
            Label(content, "No projects yet", 20, TextDim, new Vector2(0f, y - 34f), new Vector2(600f, 40f));
            content.sizeDelta = new Vector2(1480f, 100f);
            return;
        }
        foreach (var p in list)
        {
            var row = RoundPanel(content, new Vector2(0f, y - 55f), new Vector2(1440f, 108f), Panel2, 16);
            row.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            row.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            var th = Rect(row.transform, "Thumb", new Vector2(-660f, 0f), new Vector2(84f, 84f));
            var ti = th.gameObject.AddComponent<Image>();
            var tex = Io.Thumb(p.id);
            if (tex != null)
            {
                ti.sprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                ti.color = Color.white;
            }
            else ti.color = Panel3;
            Label(row.transform, p.name, 22, Ink, new Vector2(-290f, 18f), new Vector2(500f, 30f), TextAnchor.MiddleLeft);
            Glyph(row.transform, "clock", new Vector2(-560f, -22f), 18f, TextDim);
            Label(row.transform, p.date + "    " + (p.size / 1024) + " KB    " + p.nodes + " objects", 16, TextDim, new Vector2(-280f, -22f), new Vector2(520f, 24f), TextAnchor.MiddleLeft);
            var dots = IconBtn(row.transform, new Vector2(660f, 0f), 40f, "dots", null);
            var b = row.gameObject.AddComponent<Button>();
            b.targetGraphic = row;
            var id = p.id;
            b.onClick.AddListener(() => OpenProject(id));
            y -= 120f;
        }
        content.sizeDelta = new Vector2(1480f, Mathf.Max(320f, -y + 8f));
    }

    void ShowStart()
    {
        Editing = false;
        startPage.SetActive(true);
        editorPage.SetActive(false);
        matSheet.SetActive(false);
        if (meshSheet != null) meshSheet.SetActive(false);
        if (shapeSheet != null) shapeSheet.SetActive(false);
        if (listSheet != null) listSheet.SetActive(false);
        fileSheet.SetActive(false);
        if (sketchPage != null) sketchPage.SetActive(false);
        if (pill != null) pill.gameObject.SetActive(false);
        if (App.I != null) App.I.Clear();
        var content = startPage.transform.Find("Projects/Content") as RectTransform;
        if (content != null) RefreshProjects(content);
    }

    void NewProject(string kind)
    {
        App.I.projectName = "Project " + DateTime.Now.ToString("d MMM HH:mm");
        App.I.projectId = Io.NewId();
        Editing = true;
        startPage.SetActive(false);
        editorPage.SetActive(true);
        App.I.Clear();
        App.I.ApplyViewport();
        undoStack.Clear();
        redoStack.Clear();
        if (kind != null) App.I.Add(kind, new Vector3(0f, 0.6f, 0f));
        if (projectLabel != null) projectLabel.text = App.I.projectName;
        RefreshUndo();
        Toast("New project");
    }

    void OpenProject(string id)
    {
        var d = Io.Load(id);
        if (d == null) { Toast("Could not open"); return; }
        App.I.projectId = id;
        App.I.Load(d);
        Editing = true;
        startPage.SetActive(false);
        editorPage.SetActive(true);
        App.I.ApplyViewport();
        undoStack.Clear();
        redoStack.Clear();
        if (projectLabel != null) projectLabel.text = d.name;
        RefreshUndo();
        Toast("Opened " + d.name);
    }

    // ---------- editor ----------
    void BuildEditor()
    {
        editorPage = new GameObject("Editor", typeof(RectTransform));
        editorPage.transform.SetParent(canvas.transform, false);
        var rt = (RectTransform)editorPage.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

        // only the chrome strips are painted, so the 3D view is never covered
        var leftStrip = Panel(editorPage.transform, Vector2.zero, new Vector2(120f, 720f), Bg);
        leftStrip.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        leftStrip.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        leftStrip.rectTransform.anchoredPosition = new Vector2(60f, 0f);
        leftStrip.raycastTarget = false;
        var bottomStrip = Panel(editorPage.transform, Vector2.zero, new Vector2(1600f, 120f), Bg);
        bottomStrip.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        bottomStrip.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        bottomStrip.rectTransform.anchoredPosition = new Vector2(0f, 60f);
        bottomStrip.raycastTarget = false;

        projectLabel = Label(editorPage.transform, "", 17, TextDim, new Vector2(0f, 316f), new Vector2(700f, 26f));
        projectLabel.gameObject.SetActive(false);

        IconBtn(editorPage.transform, new Vector2(-748f, 302f), 44f, "home", ShowStart);
        IconBtn(editorPage.transform, new Vector2(642f, 302f), 44f, "refresh", () => { App.I.FitToNodes(); Toast("View reset"); });
        IconBtn(editorPage.transform, new Vector2(702f, 302f), 44f, "share", ExportGlb);
        IconBtn(editorPage.transform, new Vector2(748f, 210f), 48f, "menu", ToggleListSheet, false, 14);

        // left rail: 57 gutter then a 78 icon column, anchored to the left edge so the
        // column stays on screen instead of sliding off it
        var gutter = Panel(editorPage.transform, Vector2.zero, new Vector2(57f, 720f), new Color(0.086f, 0.086f, 0.086f, 1f));
        gutter.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        gutter.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        gutter.rectTransform.anchoredPosition = new Vector2(28.5f, 0f);
        gutter.raycastTarget = false;
        var rail = Panel(editorPage.transform, Vector2.zero, new Vector2(78f, 720f), new Color(0.125f, 0.125f, 0.125f, 1f));
        rail.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        rail.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        rail.rectTransform.anchoredPosition = new Vector2(96f, 0f);
        rail.raycastTarget = false;
        string[] modeIcons = { "mode_object", "mode_face", "mode_edge", "mode_vertex" };
        railIcons = new List<Image>();
        for (int i = 0; i < 4; i++)
        {
            var block = RoundPanel(rail.transform, new Vector2(0f, 173f - i * 80f), new Vector2(78f, 77f), new Color(0f, 0f, 0f, 0f), 13);
            var b = block.gameObject.AddComponent<Button>();
            b.targetGraphic = block;
            block.gameObject.AddComponent<PressFx>();
            // the pack's mode glyphs are already tan, so they are never tinted
            var ic = Glyph(block.transform, modeIcons[i], Vector2.zero, 40f, Color.white);
            ic.raycastTarget = false;
            int idx = i;
            b.onClick.AddListener(() => App.I.SetSelectMode(idx));
            railIcons.Add(ic);
        }

        undoBtn = IconBtn(editorPage.transform, new Vector2(-706f, -218f), 44f, "undo", Undo, false, 12);
        redoBtn = IconBtn(editorPage.transform, new Vector2(-654f, -218f), 44f, "redo", Redo, false, 12);

        // selected-object pill, follows the object
        pill = Rect(editorPage.transform, "Pill", Vector2.zero, new Vector2(190f, 40f));
        Glyph(pill, "pencil", new Vector2(-58f, 0f), 22f, new Color(0.725f, 0.725f, 0.725f, 1f));
        pillLabel = Label(pill, "Cube", 23, new Color(0.725f, 0.725f, 0.725f, 1f), new Vector2(12f, 0f), new Vector2(140f, 30f));
        pill.gameObject.SetActive(false);

        // bottom toolbar
        var bar = RoundPanel(editorPage.transform, new Vector2(0f, -310f), new Vector2(1600f, 100f), new Color(0.122f, 0.122f, 0.122f, 1f), 0);
        var backTile = RoundPanel(bar.transform, new Vector2(-690f, 0f), new Vector2(78f, 78f), new Color(0.169f, 0.169f, 0.169f, 1f), 18);
        backTile.raycastTarget = false;
        IconBtn(bar.transform, new Vector2(-690f, 0f), 81f, "chevron", ShowStart, false, 7);
        var vp = Rect(bar.transform, "Viewport", new Vector2(56f, 0f), new Vector2(1480f, 100f));
        var sr = vp.gameObject.AddComponent<ScrollRect>();
        var content = Rect(vp, "Content", Vector2.zero, new Vector2(1480f, 100f));
        content.anchorMin = new Vector2(0f, 0f); content.anchorMax = new Vector2(0f, 1f);
        content.pivot = new Vector2(0f, 0.5f);
        sr.content = content; sr.horizontal = true; sr.vertical = false; sr.viewport = vp;
        vp.gameObject.AddComponent<RectMask2D>();

        string[] tools = { "Add", "Move", "Rotate", "Scale", "Material", "Smoothing", "Copy", "Hide", "Delete", "Group", "Pivot", "Export" };
        string[] icons = { "segments", "move", "rotate", "scale", "material", "segments", "copy", "hide", "delete", "group", "pivot", "export" };
        for (int i = 0; i < tools.Length; i++)
        {
            var name = tools[i];
            var item = Rect(content, name, new Vector2(62f + i * 125f, 0f), new Vector2(125f, 100f));
            item.anchorMin = new Vector2(0f, 0.5f);
            item.anchorMax = new Vector2(0f, 0.5f);
            var bg = item.gameObject.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0f);
            var b = item.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            Image ic;
            if (name == "Smoothing")
            {
                smoothVal = Label(item, "30", 28, Ink, new Vector2(0f, 16f), new Vector2(90f, 34f));
                ic = null;
            }
            else ic = Glyph(item, icons[i], new Vector2(0f, 16f), 37f, Ink);
            var tl = Label(item, name, 19, TextDim, new Vector2(0f, -30f), new Vector2(125f, 24f));
            b.onClick.AddListener(() => Tool(name));
            toolButtons.Add(b);
            toolIcons.Add(ic);
            toolLabels.Add(tl);
        }
        content.sizeDelta = new Vector2(tools.Length * 125f + 40f, 100f);
        content.anchoredPosition = Vector2.zero;
        sr.horizontalNormalizedPosition = 0f;

        toastText = Label(editorPage.transform, "", 19, new Color(Ink.r, Ink.g, Ink.b, 0f), new Vector2(0f, -236f), new Vector2(900f, 30f));
    }

    public void RefreshSelection()
    {
        UpdatePill();
        var n = App.I.selected;
        if (matSheet.activeSelf && n != null) BindMaterial(n);
        if (meshSheet != null && meshSheet.activeSelf) BindMesh();
        if (listSheet != null && listSheet.activeSelf) RefreshList();
        RefreshUndo();
    }

    public void RefreshRail()
    {
        if (railIcons == null) return;
        for (int i = 0; i < railIcons.Count; i++)
        {
            if (railIcons[i] == null) continue;
            railIcons[i].color = Color.white;
            var bg = railIcons[i].transform.parent.GetComponent<Image>();
            if (bg != null) bg.color = App.I.selectMode == i ? new Color(0.20f, 0.20f, 0.20f, 1f) : new Color(0.169f, 0.169f, 0.169f, 1f);
        }
    }

    public void RefreshToolbar()
    {
        for (int i = 0; i < toolButtons.Count; i++)
        {
            bool on = (i == 0 && App.I.mode == 1) || (i == 1 && App.I.mode == 2) || (i == 2 && App.I.mode == 3);
            if (i < toolIcons.Count && toolIcons[i] != null) toolIcons[i].color = on ? Accent : Ink;
            if (i < toolLabels.Count) toolLabels[i].color = on ? Accent : TextDim;
        }
    }

    void RefreshUndo()
    {
        SetGlyphColor(undoBtn, undoStack.Count > 0 ? Ink : Dim);
        SetGlyphColor(redoBtn, redoStack.Count > 0 ? Ink : Dim);
    }

    void SetGlyphColor(Button b, Color c)
    {
        if (b == null) return;
        var t = b.transform.Find("Icon");
        if (t == null) return;
        var img = t.GetComponent<Image>();
        if (img != null) img.color = c;
    }

    void PushUndo()
    {
        undoStack.Add(App.I.Snapshot());
        if (undoStack.Count > 24) undoStack.RemoveAt(0);
        redoStack.Clear();
    }

    void Undo()
    {
        if (undoStack.Count == 0) { Toast("Nothing to undo"); return; }
        redoStack.Add(App.I.Snapshot());
        App.I.Load(undoStack[undoStack.Count - 1]);
        undoStack.RemoveAt(undoStack.Count - 1);
        RefreshUndo();
        Toast("Undo");
    }

    void Redo()
    {
        if (redoStack.Count == 0) { Toast("Nothing to redo"); return; }
        undoStack.Add(App.I.Snapshot());
        App.I.Load(redoStack[redoStack.Count - 1]);
        redoStack.RemoveAt(redoStack.Count - 1);
        RefreshUndo();
        Toast("Redo");
    }

    void Tool(string name)
    {
        var app = App.I;
        switch (name)
        {
            case "Add": OpenShapeSheet(); break;
            case "Move": app.SetMode(app.mode == 1 ? 0 : 1); break;
            case "Rotate": app.SetMode(app.mode == 2 ? 0 : 2); break;
            case "Scale": app.SetMode(app.mode == 3 ? 0 : 3); break;
            case "Smoothing":
                if (app.selected == null) { Toast("Select an object first"); return; }
                {
                    float g = app.selected.mat.GetFloat("_Glossiness");
                    g = g >= 0.9f ? 0.1f : g + 0.2f;
                    PushUndo();
                    app.selected.mat.SetFloat("_Glossiness", g);
                    if (smoothVal != null) smoothVal.text = Mathf.RoundToInt(g * 100f).ToString();
                    Toast("Smoothing " + Mathf.RoundToInt(g * 100f));
                    RefreshUndo();
                }
                break;
            case "Material":
                if (app.selected == null) { Toast("Select an object first"); return; }
                SheetSet(matSheet, !matSheet.activeSelf);
                if (matSheet.activeSelf) BindMaterial(app.selected);
                break;
            case "Copy":
                if (app.selected == null) { Toast("Select an object first"); return; }
                PushUndo(); app.Duplicate(app.selected); Toast("Copied"); RefreshUndo();
                break;
            case "Hide":
                if (app.selected == null) { Toast("Select an object first"); return; }
                PushUndo(); app.ToggleHide(app.selected); Toast("Hidden"); RefreshUndo();
                break;
            case "Delete":
                if (app.selected == null) { Toast("Select an object first"); return; }
                PushUndo(); app.Delete(app.selected); Toast("Deleted"); RefreshUndo();
                break;
            case "Group":
                PushUndo(); app.GroupSelected(); RefreshUndo();
                break;
            case "Pivot": app.TogglePivot(); break;
            case "Export": ExportGlb(); break;
        }
        RefreshToolbar();
    }

    // ---------- object list ----------
    void ToggleListSheet()
    {
        SheetSet(listSheet, !listSheet.activeSelf);
        if (listSheet.activeSelf) RefreshList();
    }

    void BuildListSheet()
    {
        var img = RoundPanel(editorPage.transform, new Vector2(470f, 90f), new Vector2(560f, 430f), new Color(0.11f, 0.11f, 0.11f, 1f), 18);
        listSheet = img.gameObject;
        Label(img.transform, "OBJECTS", 17, TextDim, new Vector2(-190f, 180f), new Vector2(220f, 26f), TextAnchor.MiddleLeft);
        Btn(img.transform, "Done", new Vector2(220f, 180f), new Vector2(84f, 32f), Panel3, () => SheetSet(listSheet, false), 15, null, 10);
        listSheet.SetActive(false);
    }

    void RefreshList()
    {
        var old = listSheet.transform.Find("Rows");
        if (old != null) Destroy(old.gameObject);
        var rows = Rect(listSheet.transform, "Rows", new Vector2(0f, -30f), new Vector2(520f, 340f));
        var sr = rows.gameObject.AddComponent<ScrollRect>();
        var inner = Rect(rows, "Content", Vector2.zero, new Vector2(520f, 340f));
        inner.anchorMin = new Vector2(0f, 1f); inner.anchorMax = new Vector2(1f, 1f); inner.pivot = new Vector2(0.5f, 1f);
        sr.content = inner; sr.viewport = rows; sr.horizontal = false; sr.vertical = true;
        rows.gameObject.AddComponent<RectMask2D>();
        float y = -4f;
        foreach (var n in App.I.nodes)
        {
            if (n == null) continue;
            var node = n;
            var row = RoundPanel(inner, new Vector2(0f, y - 26f), new Vector2(500f, 52f), node == App.I.selected ? new Color(0.24f, 0.24f, 0.24f, 1f) : Panel2, 10);
            row.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            row.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            var b = row.gameObject.AddComponent<Button>();
            b.onClick.AddListener(() => { App.I.Select(node); RefreshList(); });
            Glyph(row.transform, node.kind == "imported" ? "cube" : node.kind, new Vector2(-210f, 0f), 24f, node == App.I.selected ? Accent : Ink);
            Label(row.transform, node.kind + (node.hidden ? "  (hidden)" : ""), 18, Ink, new Vector2(-40f, 0f), new Vector2(300f, 24f), TextAnchor.MiddleLeft);
            y -= 60f;
        }
        inner.sizeDelta = new Vector2(520f, Mathf.Max(340f, -y + 8f));
    }

    // ---------- shape sheet ----------
    void OpenShapeSheet()
    {
        SheetSet(shapeSheet, true);
        if (searchField != null) searchField.text = "";
        FilterShapes("");
    }

    void BuildShapeSheet()
    {
        var img = RoundPanel(editorPage.transform, new Vector2(0f, -125f), new Vector2(1600f, 470f), new Color(0.11f, 0.11f, 0.11f, 1f), 0);
        shapeSheet = img.gameObject;
        IconBtn(img.transform, new Vector2(-740f, 200f), 44f, "chevron_back", () => SheetSet(shapeSheet, false), false, 12);

        var field = RoundPanel(img.transform, new Vector2(-60f, 200f), new Vector2(900f, 54f), new Color(0.10f, 0.10f, 0.10f, 1f), 14);
        Glyph(field.transform, "search", new Vector2(-410f, 0f), 22f, TextDim);
        searchField = field.gameObject.AddComponent<InputField>();
        var textGo = Rect(field.transform, "Text", new Vector2(20f, 0f), new Vector2(820f, 40f));
        var txt = textGo.gameObject.AddComponent<Text>();
        txt.font = font; txt.fontSize = 18; txt.color = Ink;
        txt.alignment = TextAnchor.MiddleLeft; txt.supportRichText = false;
        var phGo = Rect(field.transform, "Placeholder", new Vector2(20f, 0f), new Vector2(820f, 40f));
        var ph = phGo.gameObject.AddComponent<Text>();
        ph.font = font; ph.fontSize = 18; ph.color = Dim; ph.text = "Search for 3D models";
        ph.alignment = TextAnchor.MiddleLeft;
        searchField.textComponent = txt;
        searchField.placeholder = ph;
        searchField.onValueChanged.AddListener(FilterShapes);

        Label(img.transform, "Shapes", 17, TextDim, new Vector2(-600f, 130f), new Vector2(300f, 26f), TextAnchor.MiddleLeft);
        string[] kinds = { "shape_cube", "shape_sphere", "shape_cylinder", "shape_plane", "shape_pyramid", "shape_torus" };
        for (int i = 0; i < kinds.Length; i++)
        {
            var k = kinds[i];
            var card = RoundPanel(img.transform, new Vector2(-660f + i * 230f, 20f), new Vector2(196f, 150f), Panel2, 16);
            var b = card.gameObject.AddComponent<Button>();
            var kindName = k.Replace("shape_", "");
            b.onClick.AddListener(() => { SheetSet(shapeSheet, false); PushUndo(); App.I.Add(kindName); RefreshUndo(); Toast(kindName + " added"); });
            if (rig == null) rig = gameObject.AddComponent<PreviewRig>();
            rig.Attach(card.transform, k.Replace("shape_", ""), new Vector2(0f, 16f), new Vector2(150f, 96f));
            Label(card.transform, char.ToUpper(k.Replace("shape_", "")[0]) + k.Replace("shape_", "").Substring(1), 16, Ink, new Vector2(0f, -52f), new Vector2(180f, 24f));
            shapeCards.Add(card.gameObject);
            shapeNames.Add(k);
        }

        Label(img.transform, "Custom", 17, TextDim, new Vector2(-600f, -78f), new Vector2(300f, 26f), TextAnchor.MiddleLeft);
        Btn(img.transform, "Create", new Vector2(-660f, -155f), new Vector2(196f, 100f), Panel2, () => { SheetSet(shapeSheet, false); NewProject(null); }, 18, null, 16);
        Btn(img.transform, "Import", new Vector2(-430f, -155f), new Vector2(196f, 100f), Panel2, () => { SheetSet(shapeSheet, false); OpenFileSheet("glb"); }, 18, null, 16);
        shapeSheet.SetActive(false);
    }

    void FilterShapes(string q)
    {
        q = (q ?? "").Trim().ToLowerInvariant();
        for (int i = 0; i < shapeCards.Count; i++)
        {
            bool show = q.Length == 0 || shapeNames[i].Contains(q);
            shapeCards[i].SetActive(show);
        }
    }

    // ---------- material sheet ----------
    void BuildMaterialSheet()
    {
        var img = RoundPanel(editorPage.transform, new Vector2(0f, -180f), new Vector2(1600f, 360f), new Color(0.11f, 0.11f, 0.11f, 1f), 0);
        matSheet = img.gameObject;

        var plusTile = Panel(matSheet.transform, new Vector2(-716f, 40f), new Vector2(84f, 84f), new Color(0f, 0f, 0f, 0f));
        plusTile.sprite = Dashed();
        plusTile.type = Image.Type.Simple;
        plusTile.color = new Color(0.55f, 0.55f, 0.55f, 1f);
        var pb = plusTile.gameObject.AddComponent<Button>();
        pb.targetGraphic = plusTile;
        pb.onClick.AddListener(() => Toast("New material slots come with the material library"));
        Glyph(plusTile.transform, "plus", Vector2.zero, 26f, TextDim);

        // two circular swatches: Material (active) and Default
        string[] swNames = { "Material", "Default" };
        for (int i = 0; i < 2; i++)
        {
            float x = -560f + i * 130f;
            var circ = Rect(matSheet.transform, "Swatch", new Vector2(x, 54f), new Vector2(62f, 62f));
            var ci = circ.gameObject.AddComponent<Image>();
            ci.sprite = Round(31);
            ci.color = i == 0 ? new Color(0.72f, 0.74f, 0.78f) : new Color(0.9f, 0.9f, 0.92f);
            var cb2 = circ.gameObject.AddComponent<Button>();
            cb2.targetGraphic = ci;
            var idx = i;
            cb2.onClick.AddListener(() => { if (idx == 0 && matTarget != null) Toast("Material slot"); });
            Label(matSheet.transform, swNames[i], 14, i == 0 ? Ink : TextDim, new Vector2(x, 8f), new Vector2(120f, 20f));
            if (i == 0)
            {
                var ul = Panel(matSheet.transform, new Vector2(x, -6f), new Vector2(58f, 2f), Accent);
                ul.raycastTarget = false;
            }
        }

        // property row
        string[] cols = { "Color", "Texture", "Reflection", "Transpar...", "Normal...", "Reflectio...", "Pixel Ble...", "Cull", "Rename" };
        for (int i = 0; i < cols.Length; i++)
        {
            float x = -380f + i * 130f;
            bool live = i <= 3;
            var cell = RoundPanel(matSheet.transform, new Vector2(x, -40f), new Vector2(120f, 120f), live ? Panel3 : new Color(0.13f, 0.13f, 0.13f, 1f), 12);
            Label(cell.transform, cols[i], 12, live ? TextDim : Dim, new Vector2(0f, -42f), new Vector2(130f, 18f));
            if (i == 0)
            {
                colorSwatch = Panel(cell.transform, new Vector2(0f, 8f), new Vector2(46f, 46f), new Color(0.72f, 0.74f, 0.78f));
                var cbtn = colorSwatch.gameObject.AddComponent<Button>();
                cbtn.targetGraphic = colorSwatch;
                cbtn.onClick.AddListener(() => CycleColour());
            }
            else if (i == 1)
            {
                texSwatch = Panel(cell.transform, new Vector2(0f, 8f), new Vector2(46f, 46f), Panel2);
                var tbtn = texSwatch.gameObject.AddComponent<Button>();
                tbtn.targetGraphic = texSwatch;
                tbtn.onClick.AddListener(() => OpenFileSheet("img"));
            }
            else if (i == 2)
            {
                metalSlider = Slider(cell.transform, new Vector2(0f, 6f), new Vector2(104f, 26f), 0f, 1f, 0.45f, v => { if (matTarget != null) matTarget.mat.SetFloat("_Glossiness", v); });
            }
            else if (i == 3)
            {
                alphaSlider = Slider(cell.transform, new Vector2(0f, 6f), new Vector2(104f, 26f), 0.05f, 1f, 1f, v => SetAlpha(v));
            }
            else if (i == 4 || i == 5 || i == 6)
            {
                Label(cell.transform, "-", 18, Dim, new Vector2(0f, 6f), new Vector2(120f, 26f));
            }
            else if (i == 7)
            {
                Label(cell.transform, "Off", 16, Dim, new Vector2(0f, 6f), new Vector2(120f, 26f));
            }
            else
            {
                Label(cell.transform, "name", 16, Dim, new Vector2(0f, 6f), new Vector2(120f, 26f));
            }
        }

        Btn(matSheet.transform, "Done", new Vector2(716f, 150f), new Vector2(90f, 34f), Panel3, () => SheetSet(matSheet, false), 15, null, 10);
        matSheet.SetActive(false);
    }

    void CycleColour()
    {
        if (matTarget == null) return;
        Color[] sw = {
            new Color(0.72f, 0.74f, 0.78f), new Color(0.92f, 0.92f, 0.94f), new Color(0.16f, 0.17f, 0.2f),
            new Color(0.86f, 0.29f, 0.29f), new Color(0.95f, 0.66f, 0.24f), new Color(0.35f, 0.78f, 0.42f),
            new Color(0.42f, 0.55f, 0.95f), new Color(0.72f, 0.48f, 0.92f)
        };
        int best = 0;
        float bd = 99f;
        for (int i = 0; i < sw.Length; i++)
        {
            float d = Mathf.Abs(sw[i].r - matTarget.color.r) + Mathf.Abs(sw[i].g - matTarget.color.g) + Mathf.Abs(sw[i].b - matTarget.color.b);
            if (d < bd) { bd = d; best = i; }
        }
        var c = sw[(best + 1) % sw.Length];
        c.a = matTarget.color.a;
        PushUndo();
        matTarget.SetColor(c);
        if (colorSwatch != null) colorSwatch.color = c;
        RefreshUndo();
        Toast("Colour applied");
    }

    void SetAlpha(float v)
    {
        if (matTarget == null) return;
        var c = matTarget.color; c.a = v;
        matTarget.mat.color = c;
        bool transparent = v < 0.99f;
        if (transparent)
        {
            matTarget.mat.SetOverrideTag("RenderType", "Transparent");
            matTarget.mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            matTarget.mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            matTarget.mat.SetInt("_ZWrite", 0);
            matTarget.mat.EnableKeyword("_ALPHABLEND_ON");
            matTarget.mat.renderQueue = 3000;
        }
        else
        {
            matTarget.mat.SetOverrideTag("RenderType", "Opaque");
            matTarget.mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            matTarget.mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            matTarget.mat.SetInt("_ZWrite", 1);
            matTarget.mat.DisableKeyword("_ALPHABLEND_ON");
            matTarget.mat.renderQueue = -1;
        }
    }

    Slider Slider(Transform parent, Vector2 pos, Vector2 size, float min, float max, float val, Action<float> onChange)
    {
        var rt = Rect(parent, "Slider", pos, size);
        var s = rt.gameObject.AddComponent<Slider>();
        float knob = Mathf.Min(16f, size.y);
        var track = Rect(rt, "Track", Vector2.zero, Vector2.zero);
        track.anchorMin = new Vector2(0f, 0.5f); track.anchorMax = new Vector2(1f, 0.5f);
        track.offsetMin = new Vector2(knob * 0.5f, -2.5f); track.offsetMax = new Vector2(-knob * 0.5f, 2.5f);
        var trackImg = track.gameObject.AddComponent<Image>();
        trackImg.color = new Color(0.30f, 0.30f, 0.30f); trackImg.raycastTarget = false;
        var fillArea = Rect(rt, "Fill", Vector2.zero, Vector2.zero);
        fillArea.anchorMin = new Vector2(0f, 0.5f); fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.offsetMin = new Vector2(knob * 0.5f, -2.5f); fillArea.offsetMax = new Vector2(-knob * 0.5f, 2.5f);
        var fill = Panel(fillArea, Vector2.zero, Vector2.zero, Accent);
        fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = Vector2.one;
        fill.rectTransform.offsetMin = Vector2.zero; fill.rectTransform.offsetMax = Vector2.zero;
        fill.raycastTarget = false;
        var handleArea = Rect(rt, "Handle", Vector2.zero, Vector2.zero);
        handleArea.anchorMin = new Vector2(0f, 0.5f); handleArea.anchorMax = new Vector2(1f, 0.5f);
        handleArea.offsetMin = new Vector2(knob * 0.5f, -knob * 0.5f); handleArea.offsetMax = new Vector2(-knob * 0.5f, knob * 0.5f);
        var handle = Panel(handleArea, Vector2.zero, new Vector2(knob, knob), Ink);
        s.fillRect = fill.rectTransform;
        s.handleRect = handle.rectTransform;
        s.targetGraphic = handle;
        s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        s.minValue = min;
        s.maxValue = max;
        s.value = val;
        s.onValueChanged.AddListener(v => onChange(v));
        return s;
    }

    void BindMaterial(Node n)
    {
        matTarget = n;
        if (metalSlider != null) metalSlider.SetValueWithoutNotify(n.mat.GetFloat("_Glossiness"));
        if (alphaSlider != null) alphaSlider.SetValueWithoutNotify(n.color.a);
        if (colorSwatch != null) colorSwatch.color = new Color(n.color.r, n.color.g, n.color.b, 1f);
        if (texSwatch != null)
        {
            if (!string.IsNullOrEmpty(n.tex) && File.Exists(n.tex))
            {
                var t = new Texture2D(2, 2);
                t.LoadImage(File.ReadAllBytes(n.tex));
                texSwatch.sprite = Sprite.Create(t, new UnityEngine.Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
                texSwatch.color = Color.white;
            }
            else { texSwatch.sprite = null; texSwatch.color = Panel2; }
        }
    }

    // ---------- mesh sheet ----------
    void ToggleMeshSheet()
    {
        SheetSet(meshSheet, !meshSheet.activeSelf);
        if (meshSheet.activeSelf) BindMesh();
    }

    void BuildMeshSheet()
    {
        var img = RoundPanel(editorPage.transform, new Vector2(0f, -180f), new Vector2(1600f, 360f), new Color(0.11f, 0.11f, 0.11f, 1f), 0);
        meshSheet = img.gameObject;
        Label(img.transform, "MESH", 17, TextDim, new Vector2(-640f, 150f), new Vector2(200f, 26f), TextAnchor.MiddleLeft);
        Btn(img.transform, "Done", new Vector2(716f, 150f), new Vector2(90f, 34f), Panel3, () => SheetSet(meshSheet, false), 15, null, 10);

        Label(img.transform, "Segments", 18, Ink, new Vector2(-620f, 80f), new Vector2(160f, 30f), TextAnchor.MiddleLeft);
        segSlider = Slider(img.transform, new Vector2(-400f, 80f), new Vector2(300f, 30f), 1f, 12f, 1f, v => ApplySegments((int)Mathf.Round(v)));
        segVal = Label(img.transform, "1", 18, Accent, new Vector2(-210f, 80f), new Vector2(60f, 30f), TextAnchor.MiddleLeft);
        Label(img.transform, "regenerates the selected primitive", 15, Dim, new Vector2(60f, 80f), new Vector2(340f, 26f), TextAnchor.MiddleLeft);

        string[] extra = { "Extrude", "Line Cut", "Loop Cut", "Mirror", "Detach", "Dissolve", "Fill" };
        for (int i = 0; i < extra.Length; i++)
        {
            var e = RoundPanel(img.transform, new Vector2(-660f + i * 128f, -30f), new Vector2(118f, 66f), new Color(0.13f, 0.13f, 0.13f, 1f), 12);
            Label(e.transform, extra[i], 13, Dim, new Vector2(0f, 12f), new Vector2(112f, 20f));
            Label(e.transform, "soon", 10, new Color(0.33f, 0.33f, 0.33f, 1f), new Vector2(0f, -12f), new Vector2(112f, 16f));
        }
        meshSheet.SetActive(false);
    }

    void BindMesh()
    {
        var n = App.I.selected;
        if (segSlider == null) return;
        bool ok = n != null && System.Array.IndexOf(Prims.Kinds, n.kind) >= 0;
        segSlider.interactable = ok;
        if (ok)
        {
            segSlider.SetValueWithoutNotify(n.segs);
            if (segVal != null) { segVal.text = n.segs.ToString(); segVal.color = Accent; }
        }
        else if (segVal != null) { segVal.text = "-"; segVal.color = Dim; }
    }

    void ApplySegments(int segs)
    {
        var n = App.I.selected;
        if (n == null) return;
        PushUndo();
        App.I.SetSegments(n, segs);
        if (segVal != null) segVal.text = n.segs.ToString();
        RefreshUndo();
        Toast(n.kind + "  " + n.segs + " segments");
    }

    // ---------- file sheet ----------
    string fileMode;

    void BuildFileSheet()
    {
        var img = RoundPanel(editorPage.transform, Vector2.zero, new Vector2(900f, 560f), new Color(0.11f, 0.11f, 0.11f, 1f), 18);
        fileSheet = img.gameObject;
        Label(fileSheet.transform, "FILES", 18, TextDim, new Vector2(-360f, 240f), new Vector2(300f, 30f), TextAnchor.MiddleLeft);
        Btn(fileSheet.transform, "Done", new Vector2(380f, 240f), new Vector2(90f, 34f), Panel3, () => fileSheet.SetActive(false), 15, null, 10);
        fileSheet.SetActive(false);
    }

    void OpenFileSheet(string mode)
    {
        fileMode = mode;
        fileSheet.SetActive(true);
        var old = fileSheet.transform.Find("List");
        if (old != null) Destroy(old.gameObject);
        var listRoot = Rect(fileSheet.transform, "List", new Vector2(0f, -30f), new Vector2(840f, 460f));
        var sr = listRoot.gameObject.AddComponent<ScrollRect>();
        var inner = Rect(listRoot, "Content", Vector2.zero, new Vector2(840f, 460f));
        inner.anchorMin = new Vector2(0f, 1f); inner.anchorMax = new Vector2(1f, 1f); inner.pivot = new Vector2(0.5f, 1f);
        sr.content = inner; sr.viewport = listRoot; sr.horizontal = false; sr.vertical = true;
        listRoot.gameObject.AddComponent<RectMask2D>();

        float y = -8f;
        string[] ext = mode == "glb" ? new[] { ".glb", ".gltf" } : new[] { ".png", ".jpg", ".jpeg" };
        var files = new List<string>();
        foreach (var d in Io.BrowseDirs()) files.AddRange(Io.Files(d, ext));
        if (files.Count == 0)
            Label(inner, "No " + (mode == "glb" ? "GLB" : "image") + " files found on this device yet.", 18, TextDim, new Vector2(0f, -50f), new Vector2(800f, 40f));
        foreach (var f in files)
        {
            var name = Path.GetFileName(f);
            var path = f;
            var b = Btn(inner, name, new Vector2(0f, y - 34f), new Vector2(800f, 62f), Panel2, () => PickFile(path), 18, null, 12);
            var brt = b.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 1f);
            brt.anchorMax = new Vector2(0.5f, 1f);
            y -= 72f;
        }
        inner.sizeDelta = new Vector2(840f, Mathf.Max(460f, -y + 10f));
    }

    void PickFile(string path)
    {
        fileSheet.SetActive(false);
        if (fileMode == "img")
        {
            if (matTarget == null) return;
            PushUndo();
            matTarget.SetTexture(path);
            BindMaterial(matTarget);
            Toast("Texture applied");
            return;
        }
        Toast("Importing...");
        ImportAsync(path);
    }

    async void ImportAsync(string path)
    {
        var msg = await Io.ImportGLB(path);
        Toast(msg);
    }

    async void ExportGlb()
    {
        Toast("Exporting GLB...");
        var msg = await Io.ExportGLB();
        Toast(msg);
    }

    void SaveProject()
    {
        var d = App.I.Snapshot();
        Io.Save(d, Io.CaptureThumb(512));
        Toast("Saved " + d.nodes.Count + " objects");
    }

    public void Toast(string msg)
    {
        if (toastText == null) return;
        toastText.text = msg;
        toastT = 2.6f;
        toastText.color = Ink;
    }

    void ShowSettings()
    {
        var token = PlayerPrefs.GetString("sketchfab_token", "");
        Toast(string.IsNullOrEmpty(token) ? "No Sketchfab token saved" : "Sketchfab token saved");
        ShowSketch();
    }

    void ShowSketch()
    {
        if (sketchPage == null) sketchPage = SketchUI.Build(canvas.transform, font);
        sketchPage.SetActive(!sketchPage.activeSelf);
        if (sketchPage.activeSelf) SketchUI.RefreshToken();
    }
}
