using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public partial class UI : MonoBehaviour
{
    public static UI I;
    public bool Editing { get; private set; }

    Canvas canvas;
    Font font;
    GameObject startPage, editorPage, matSheet, fileSheet, sketchPage, meshSheet, shapeSheet, listSheet, smoothSheet;
    Text toastText, selText, projectLabel, pillLabel, segVal, smoothVal;
    Text matMetalVal, matGlossVal, matCullVal;
    RectTransform pill;
    float toastT;
    readonly List<Button> toolButtons = new List<Button>();
    readonly List<Image> toolIcons = new List<Image>();
    readonly List<Text> toolLabels = new List<Text>();
    Node matTarget;
    Slider metalSlider, alphaSlider, segSlider;
    Image texSwatch, colorSwatch;
    Button undoBtn, redoBtn;
    Slider smoothSlider;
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
        SeedFirstProject();
        BuildStart();
        BuildEditor();
        BuildMaterialSheet();
        BuildSmoothSheet();
        BuildMeshSheet();
        BuildShapeSheet();
        BuildListSheet();
        BuildFileSheet();
        BuildAssetPage();
        BuildTimeline();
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
                var kindName = string.IsNullOrEmpty(n.kind) ? "" : char.ToUpper(n.kind[0]) + n.kind.Substring(1);
                pillLabel.text = kindName;
                // fixed chip at the bottom centre of the viewport, as in the reference:
                // it never follows the object and never sits over the bar
                float half = ((RectTransform)canvas.transform).rect.width * 0.5f;
                float cx = Mathf.Clamp(30f, -half + 105f, half - 105f);
                pill.anchoredPosition = new Vector2(cx, -219f);
            }
        }
    }

    readonly Dictionary<GameObject, float> sheetBase = new Dictionary<GameObject, float>();

    // Sheets slide up from below the bar instead of appearing.
    // While any sheet is open the rig overlay, the timeline and the bone tag are hidden and the
    // sheet is the topmost sibling, so nothing from the rigging UI can draw over a sheet.
    readonly List<GameObject> openSheets = new List<GameObject>();
    bool rigWasOn;

    void SheetOverlays(bool on)
    {
        if (on)
        {
            rigWasOn = RigView.Show;
            if (RigView.Show) RigView.SetShow(false);
            ShowTimeline(null, false);
            if (boneTag != null) boneTag.SetActive(false);
        }
        else if (rigWasOn && RigView.All.Count > 0)
        {
            RigView.SetShow(true);
            ShowTimeline(RigView.Current, true);
        }
    }

    public void SheetSet(GameObject go, bool show)
    {
        if (go == null) return;
        if (show)
        {
            if (!openSheets.Contains(go)) openSheets.Add(go);
            if (openSheets.Count == 1) SheetOverlays(true);
            go.transform.SetAsLastSibling();
        }
        else if (openSheets.Remove(go) && openSheets.Count == 0) SheetOverlays(false);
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

    // "v1.6.0 - 2026-12-08": the app version plus the date this install was written, read from the
    // apk itself so it needs no generated source file at build time
    public static string VerString()
    {
        string d = "";
        try
        {
            var t = System.IO.File.GetLastWriteTime(System.IO.File.Exists(Application.dataPath) ? Application.dataPath : Application.persistentDataPath);
            d = " \u00b7 " + t.ToString("yyyy-MM-dd");
        }
        catch { }
        return "v" + Application.version + d;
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
        if (img.gameObject.GetComponent<PressFx>() == null) img.gameObject.AddComponent<PressFx>();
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

    Button IconBtn(Transform parent, Vector2 pos, float side, string icon, Action onClick, bool active = false, int radius = 14, float glyphScale = 0.52f)
    {
        var img = RoundPanel(parent, pos, new Vector2(side, side), active ? new Color(0.24f, 0.24f, 0.24f, 1f) : new Color(0f, 0f, 0f, 0f), radius);
        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        Glyph(img.transform, icon, Vector2.zero, side * glyphScale, active ? Accent : Ink);
        img.gameObject.AddComponent<PressFx>();
        if (onClick != null) b.onClick.AddListener(() => onClick());
        return b;
    }

    // ---------- start page ----------
    // first run: give the start page one real project with a real rendered preview
    // instead of an empty list; projects saved before previews existed get one too
    void SeedFirstProject()
    {
        if (App.I == null || App.I.cam == null) return;
        if (Io.List().Count == 0)
        {
            App.I.projectName = "New Project 1";
            App.I.projectId = Io.NewId();
            App.I.Clear();
            App.I.ApplyViewport();
            App.I.Add("cube", new Vector3(0f, 0.6f, 0f));
            Io.Save(App.I.Snapshot(), Io.CaptureThumb(512));
        }
        foreach (var p in Io.List())
        {
            if (Io.Thumb(p.id) != null) continue;
            var d = Io.Load(p.id);
            if (d == null) continue;
            App.I.projectId = p.id;
            App.I.Load(d);
            App.I.ApplyViewport();
            Io.Save(d, Io.CaptureThumb(512));
        }
        App.I.Clear();
    }

    void BuildStart()
    {
        startPage = new GameObject("StartPage", typeof(RectTransform));
        startPage.transform.SetParent(canvas.transform, false);
        var rt = (RectTransform)startPage.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        startPage.AddComponent<Image>().color = Bg;

        var pro = RoundPanel(startPage.transform, new Vector2(-674f, 319f), new Vector2(68f, 38f), Accent, 10);
        Label(pro.transform, "PRO", 18, new Color(0.13f, 0.11f, 0.08f), Vector2.zero, new Vector2(68f, 38f));

        var np = RoundPanel(startPage.transform, new Vector2(-16f, 313f), new Vector2(402f, 75f), Blue, 14);
        var npb = np.gameObject.AddComponent<Button>();
        npb.onClick.AddListener(() => NewProject(null));
        Glyph(np.transform, "plus", new Vector2(-150f, 0f), 30f, Color.white);
        Label(np.transform, "New Project", 34, Color.white, new Vector2(16f, 0f), new Vector2(300f, 44f));

        IconBtn(startPage.transform, new Vector2(744f, 300f), 44f, "gear", ShowSettings);

        Label(startPage.transform, "Recommended for you", 22, Ink, new Vector2(-460f, 235f), new Vector2(500f, 30f), TextAnchor.MiddleLeft);

        string[] kinds = { "shape_cube", "shape_sphere", "shape_cylinder", "shape_plane", "shape_pyramid", "shape_torus" };
        for (int i = 0; i < kinds.Length; i++)
        {
            var k = kinds[i];
            var plain = k.Replace("shape_", "");
            var card = RoundPanel(startPage.transform, new Vector2(-595f + i * 236f, 88f), new Vector2(220f, 215f), Panel2, 14);
            var b = card.gameObject.AddComponent<Button>();
            b.onClick.AddListener(() => NewProject(plain));
            Glyph(card.transform, k, new Vector2(0f, 24f), 52f, Ink);
            Label(card.transform, char.ToUpper(plain[0]) + plain.Substring(1), 20, Ink, new Vector2(0f, -58f), new Vector2(200f, 26f));
        }

        Label(startPage.transform, "Projects", 22, Ink, new Vector2(-560f, -85f), new Vector2(400f, 30f), TextAnchor.MiddleLeft);

        var listRoot = Rect(startPage.transform, "Projects", new Vector2(0f, -240f), new Vector2(1480f, 230f));
        var sr = listRoot.gameObject.AddComponent<ScrollRect>();
        var content = Rect(listRoot, "Content", Vector2.zero, new Vector2(1480f, 320f));
        content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        sr.content = content; sr.horizontal = false; sr.vertical = true; sr.viewport = listRoot;
        listRoot.gameObject.AddComponent<RectMask2D>();
        RefreshProjects(content);

        IconBtn(startPage.transform, new Vector2(750f, 202f), 40f, "chevron", null);
        IconBtn(startPage.transform, new Vector2(748f, 3f), 36f, "square", null);
        IconBtn(startPage.transform, new Vector2(748f, -200f), 40f, "dots", null);

        var banner = Rect(startPage.transform, "Banner", new Vector2(0f, -305f), new Vector2(1480f, 70f));
        Glyph(banner, "sparkle", new Vector2(-330f, 0f), 34f, Ink);
        Label(banner, "Try it early: background removal,\nfocus effect & more", 24, TextDim, new Vector2(40f, 0f), new Vector2(620f, 60f), TextAnchor.MiddleLeft);

        toastText = Label(canvas.transform, "", 20, new Color(Ink.r, Ink.g, Ink.b, 0f), new Vector2(0f, 250f), new Vector2(900f, 34f));
    }

    void RefreshProjects(RectTransform content)
    {
        for (int i = content.childCount - 1; i >= 0; i--) Kill(content.GetChild(i).gameObject);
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

        var refreshDisc = RoundPanel(editorPage.transform, new Vector2(675f, 318f), new Vector2(44f, 44f), new Color(0.475f, 0.475f, 0.475f, 1f), 22);
        refreshDisc.raycastTarget = false;
        // camera track is frozen until the app is usable: its panel stays built but unexposed
        // always-visible build tag, so a screenshot from his phone says which build it is
        var verTxt = Label(editorPage.transform, VerString(), 16, new Color(1f, 1f, 1f, 0.42f), new Vector2(636f, -338f), new Vector2(300f, 22f), TextAnchor.MiddleRight);
        verTxt.raycastTarget = false;
        verTxt.gameObject.name = "BuildTag";
        IconBtn(editorPage.transform, new Vector2(675f, 318f), 44f, "refresh", () => { App.I.FitToNodes(); Toast("View reset"); });
        IconBtn(editorPage.transform, new Vector2(715f, 318f), 40f, "share", ExportGlb);
        var menuTile = RoundPanel(editorPage.transform, new Vector2(760f, 225f), new Vector2(79f, 71f), new Color(0.125f, 0.125f, 0.125f, 1f), 15);
        menuTile.raycastTarget = false;
        IconBtn(editorPage.transform, new Vector2(760f, 225f), 48f, "menu", ToggleListSheet, false, 29);

        // left rail: 57 gutter then a 78 icon column, anchored to the left edge so the
        // column stays on screen instead of sliding off it
        var gutter = Panel(editorPage.transform, Vector2.zero, new Vector2(57f, 720f), new Color(0.086f, 0.086f, 0.086f, 1f));
        gutter.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        gutter.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        gutter.rectTransform.anchoredPosition = new Vector2(28.5f, 0f);
        gutter.raycastTarget = false;
        // three layers, as in the reference: gutter #161616 full height, rail column #202020,
        // then a #2A2A2A icon panel sitting on both
        var rail = Panel(editorPage.transform, Vector2.zero, new Vector2(78f, 720f), new Color(0.125f, 0.125f, 0.125f, 1f));
        rail.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        rail.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        rail.rectTransform.anchoredPosition = new Vector2(96f, 0f);
        rail.raycastTarget = false;
        var iconPanel = RoundPanel(rail.transform, new Vector2(26.5f, 65.5f), new Vector2(131f, 311f), new Color(0.165f, 0.165f, 0.165f, 1f), 20);
        iconPanel.raycastTarget = false;
        string[] modeIcons = { "mode_object", "mode_face", "mode_edge", "mode_vertex" };
        railIcons = new List<Image>();
        for (int i = 0; i < 4; i++)
        {
            var block = RoundPanel(rail.transform, new Vector2(0f, 183f - i * 78f), new Vector2(78f, 77f), new Color(0f, 0f, 0f, 0f), 13);
            var b = block.gameObject.AddComponent<Button>();
            b.targetGraphic = block;
            block.gameObject.AddComponent<PressFx>();
            // the pack's mode glyphs are already tan, so they are never tinted
            // rect sized so the drawn glyph is 50 reference px (the sprites are cropped tight)
            float[] glyphRect = { 43f, 47f, 47f, 47f };
            var ic = Glyph(block.transform, modeIcons[i], Vector2.zero, glyphRect[i], Color.white);
            ic.raycastTarget = false;
            int idx = i;
            b.onClick.AddListener(() => App.I.SetSelectMode(idx));
            railIcons.Add(ic);
        }
        // home sits at the top of the rail column, as in the reference
        IconBtn(rail.transform, new Vector2(0f, 305f), 40f, "home", ShowStart, false, 14, 1.1f);

        undoBtn = IconBtn(editorPage.transform, new Vector2(-706f, -218f), 44f, "undo", Undo, false, 12, 0.91f);
        redoBtn = IconBtn(editorPage.transform, new Vector2(-654f, -218f), 44f, "redo", Redo, false, 12, 0.91f);

        // selected-object pill, follows the object
        pill = Rect(editorPage.transform, "Pill", Vector2.zero, new Vector2(190f, 40f));
        Glyph(pill, "pencil", new Vector2(-58f, 0f), 26f, new Color(0.80f, 0.80f, 0.80f, 1f));
        pillLabel = Label(pill, "Cube", 23, new Color(0.725f, 0.725f, 0.725f, 1f), new Vector2(12f, 0f), new Vector2(140f, 30f));
        pill.gameObject.SetActive(false);

        // bottom toolbar
        var bar = RoundPanel(editorPage.transform, new Vector2(0f, -310f), new Vector2(1600f, 100f), new Color(0.122f, 0.122f, 0.122f, 1f), 0);
        var backTile = RoundPanel(bar.transform, new Vector2(-696f, 0f), new Vector2(62f, 81f), new Color(0.173f, 0.173f, 0.173f, 1f), 7);
        backTile.raycastTarget = false;
        IconBtn(bar.transform, new Vector2(-696f, 0f), 60f, "chevron", ShowStart, false, 29);
        var vp = Rect(bar.transform, "Viewport", new Vector2(56f, 0f), new Vector2(1480f, 100f));
        var sr = vp.gameObject.AddComponent<ScrollRect>();
        var content = Rect(vp, "Content", Vector2.zero, new Vector2(1480f, 100f));
        content.anchorMin = new Vector2(0f, 0f); content.anchorMax = new Vector2(0f, 1f);
        content.pivot = new Vector2(0f, 0.5f);
        sr.content = content; sr.horizontal = true; sr.vertical = false; sr.viewport = vp;
        vp.gameObject.AddComponent<RectMask2D>();

        string[] tools = { "Move", "Rotate", "Scale", "Material", "Smoothing", "Copy", "Hide", "Delete", "Group", "Segments", "Pivot", "Rigging", "Add", "Export" };
        string[] icons = { "move", "rotate", "scale", "material", "segments", "copy", "hide", "delete", "group", "segments", "pivot", "rigging", "segments", "export" };
        for (int i = 0; i < tools.Length; i++)
        {
            var name = tools[i];
            var item = Rect(content, name, new Vector2(97f + i * 124.7f, 0f), new Vector2(124f, 100f));
            item.anchorMin = new Vector2(0f, 0.5f);
            item.anchorMax = new Vector2(0f, 0.5f);
            var bg = item.gameObject.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0f);
            var b = item.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            item.gameObject.AddComponent<PressFx>();
            Image ic;
            if (name == "Smoothing")
            {
                smoothVal = Label(item, "30", 28, Ink, new Vector2(0f, 16f), new Vector2(90f, 34f));
                ic = null;
            }
            else ic = Glyph(item, icons[i], new Vector2(0f, 16f), 37f, Ink);
            var tl = Label(item, name, 19, TextDim, new Vector2(0f, -30f), new Vector2(132f, 24f));
            b.onClick.AddListener(() => Tool(name));
            toolButtons.Add(b);
            toolIcons.Add(ic);
            toolLabels.Add(tl);
        }
        content.sizeDelta = new Vector2(97f + tools.Length * 124.7f + 30f, 100f);
        content.anchoredPosition = Vector2.zero;
        sr.horizontalNormalizedPosition = 0f;

        // A toast row of its own, just above the bar. Without it every refusal ("Select an object
        // first") and every result ("Exported") is invisible, and a working button reads as dead.
        toastText = Label(editorPage.transform, "", 19, new Color(Ink.r, Ink.g, Ink.b, 0f), new Vector2(0f, -246f), new Vector2(1180f, 30f));
        toastText.raycastTarget = false;
        toastText.gameObject.name = "Toast";
    }

    public void RefreshSelection()
    {
        UpdatePill();
        var n = App.I.selected;
        if (matSheet != null && matSheet.activeSelf && n != null) BindMaterial(n);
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
                if (smoothSheet != null) SheetSet(smoothSheet, !smoothSheet.activeSelf);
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
                PushUndo();
                var hn = app.selected;
                app.ToggleHide(hn);
                // hiding clears the selection, so say so instead of leaving the user wondering
                Toast(hn != null && hn.hidden ? "Hidden - selection cleared" : "Shown again");
                RefreshUndo();
                break;
            case "Delete":
                if (app.selected == null) { Toast("Select an object first"); return; }
                PushUndo(); app.Delete(app.selected); Toast("Deleted"); RefreshUndo();
                break;
            case "Group":
                if (app.selected == null) { Toast("Select an object first"); return; }
                PushUndo(); app.GroupSelected(); Toast("Grouped"); RefreshUndo();
                break;
            case "Segments":
                if (app.selected == null) { Toast("Select an object first"); return; }
                ToggleMeshSheet();
                break;
            case "Pivot": app.TogglePivot(); break;
            case "Rigging":
                if (RigView.All.Count == 0) { Toast("No skeleton in this scene. Import a rigged GLB."); break; }
                RigView.SetShow(!RigView.Show);
                ShowTimeline(RigView.Current, RigView.Show);
                Toast(RigView.Show ? "Bones shown" : "Bones hidden");
                break;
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
        if (old != null) Kill(old.gameObject);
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

    void BuildSmoothSheet()
    {
        // sampled off image-07348aaa.jpg: pure white row from the rail's right edge to the
        // screen edge, y916..1080 -> 1542.7 x 109.3 ui at y -305.3
        var img = RoundPanel(editorPage.transform, new Vector2(28.7f, -305.3f), new Vector2(1542.7f, 109.3f), Color.white, 0);
        smoothSheet = img.gameObject;
        img.transform.SetAsLastSibling();

        // slider: fill x157..795, track to x1969, knob 34 ui at the fill edge
        smoothSlider = Slider(img.transform, new Vector2(-120f, 0f), new Vector2(1208f, 34f), 0f, 64f, 30f, v =>
        {
            if (smoothVal != null) smoothVal.text = Mathf.RoundToInt(v).ToString();
        });
        var simgs = smoothSlider.GetComponentsInChildren<Image>();
        if (simgs.Length >= 3)
        {
            simgs[0].color = new Color(0.898f, 0.898f, 0.898f);   // track #E5E5E5
            simgs[1].color = new Color(0.071f, 0.071f, 0.071f);   // filled part #121212
            simgs[2].color = new Color(0.137f, 0.137f, 0.137f);   // knob #232323
            simgs[2].rectTransform.sizeDelta = new Vector2(34f, 34f);
        }
        smoothVal = Label(img.transform, "30", 28, new Color(0.071f, 0.071f, 0.071f), new Vector2(565f, 2.6f), new Vector2(120f, 40f));
        Panel(img.transform, new Vector2(565f, -14f), new Vector2(52f, 2f), new Color(0.071f, 0.071f, 0.071f));
        Panel(img.transform, new Vector2(704f, 0f), new Vector2(2f, 109f), new Color(0.86f, 0.86f, 0.86f));
        var chk = Label(img.transform, "\u2713", 44, new Color(0.141f, 0.671f, 0.784f), new Vector2(753f, -3f), new Vector2(90f, 60f));
        chk.raycastTarget = true;
        var cb = chk.gameObject.AddComponent<Button>();
        cb.onClick.AddListener(() => SheetSet(smoothSheet, false));
        smoothSheet.SetActive(false);
    }

    void BuildShapeSheet()
    {
        // full-screen page, measured off chrome/refs (search bar across the top, six shape
        // cards, then the Custom row; no bottom bar behind it)
        var img = RoundPanel(editorPage.transform, Vector2.zero, new Vector2(1600f, 720f), new Color(0.11f, 0.11f, 0.11f, 1f), 0);
        shapeSheet = img.gameObject;
        img.transform.SetAsLastSibling();

        IconBtn(img.transform, new Vector2(-696f, 317f), 44f, "chevron_back", () => SheetSet(shapeSheet, false), false, 12, 0.78f);

        var field = RoundPanel(img.transform, new Vector2(27f, 321f), new Vector2(760f, 61f), new Color(0.10f, 0.10f, 0.10f, 1f), 14);
        Glyph(field.transform, "search", new Vector2(-345f, 0f), 26f, TextDim);
        searchField = field.gameObject.AddComponent<InputField>();
        var textGo = Rect(field.transform, "Text", new Vector2(30f, 0f), new Vector2(680f, 44f));
        var txt = textGo.gameObject.AddComponent<Text>();
        txt.font = font; txt.fontSize = 20; txt.color = Ink;
        txt.alignment = TextAnchor.MiddleLeft; txt.supportRichText = false;
        var phGo = Rect(field.transform, "Placeholder", new Vector2(30f, 0f), new Vector2(680f, 44f));
        var ph = phGo.gameObject.AddComponent<Text>();
        ph.font = font; ph.fontSize = 20; ph.color = Dim; ph.text = "Search for 3D models";
        ph.alignment = TextAnchor.MiddleLeft;
        searchField.textComponent = txt;
        searchField.placeholder = ph;
        searchField.onValueChanged.AddListener(FilterShapes);

        Label(img.transform, "\u2713", 38, Ink, new Vector2(758f, 317f), new Vector2(70f, 54f));

        Label(img.transform, "Shapes", 21, TextDim, new Vector2(-562f, 199f), new Vector2(300f, 30f), TextAnchor.MiddleLeft);
        string[] kinds = { "shape_cube", "shape_sphere", "shape_cylinder", "shape_plane", "shape_pyramid", "shape_torus" };
        for (int i = 0; i < kinds.Length; i++)
        {
            var k = kinds[i];
            var card = RoundPanel(img.transform, new Vector2(-604f + i * 243f, 63f), new Vector2(216f, 205f), Panel2, 16);
            var b = card.gameObject.AddComponent<Button>();
            var kindName = k.Replace("shape_", "");
            b.onClick.AddListener(() => { SheetSet(shapeSheet, false); PushUndo(); App.I.Add(kindName); RefreshUndo(); Toast(kindName + " added"); });
            Glyph(card.transform, k, new Vector2(0f, 13f), 61f, Ink);
            Label(card.transform, char.ToUpper(kindName[0]) + kindName.Substring(1), 21, Ink, new Vector2(0f, -55f), new Vector2(200f, 30f));
            shapeCards.Add(card.gameObject);
            shapeNames.Add(k);
        }

        Label(img.transform, "Custom", 21, TextDim, new Vector2(-562f, -112f), new Vector2(300f, 30f), TextAnchor.MiddleLeft);
        var c1 = RoundPanel(img.transform, new Vector2(-604f, -253f), new Vector2(216f, 213f), Panel2, 16);
        var cb1 = c1.gameObject.AddComponent<Button>();
        cb1.onClick.AddListener(() => { SheetSet(shapeSheet, false); NewProject(null); });
        Glyph(c1.transform, "shape_cube", new Vector2(0f, 21f), 61f, Ink);
        Label(c1.transform, "Create", 21, Ink, new Vector2(0f, -35f), new Vector2(200f, 30f));

        var c2 = RoundPanel(img.transform, new Vector2(-361f, -253f), new Vector2(216f, 213f), Panel2, 16);
        var cb2 = c2.gameObject.AddComponent<Button>();
        cb2.onClick.AddListener(() => { SheetSet(shapeSheet, false); OpenFileSheet("glb"); });
        Glyph(c2.transform, "import", new Vector2(0f, 21f), 52f, Ink);

        var c3 = RoundPanel(img.transform, new Vector2(-118f, -253f), new Vector2(216f, 213f), Panel2, 16);
        var cb3 = c3.gameObject.AddComponent<Button>();
        cb3.onClick.AddListener(() => { SheetSet(shapeSheet, false); OpenAssets(1); });
        Glyph(c3.transform, "shape_pyramid", new Vector2(0f, 21f), 61f, Ink);
        Label(c3.transform, "Models", 21, Ink, new Vector2(0f, -35f), new Vector2(200f, 30f));
        Label(c2.transform, "Import", 21, Ink, new Vector2(0f, -35f), new Vector2(200f, 30f));

        var c4 = RoundPanel(img.transform, new Vector2(125f, -253f), new Vector2(216f, 213f), Panel2, 16);
        var cb4 = c4.gameObject.AddComponent<Button>();
        cb4.onClick.AddListener(() => { SheetSet(shapeSheet, false); ImportSample("Fox"); });
        Glyph(c4.transform, "rigging", new Vector2(0f, 21f), 56f, Ink);
        Label(c4.transform, "Fox (rigged)", 21, Ink, new Vector2(0f, -35f), new Vector2(210f, 30f));

        shapeSheet.SetActive(false);
    }

    // a rigged sample with 3 animation clips, bundled so the skeleton tools can be tried at once
    void ImportSample(string name)
    {
        var ta = Resources.Load<TextAsset>("Samples/" + name);
        if (ta == null) { Toast("Sample missing"); return; }
        Io.Ensure();
        var path = Path.Combine(Io.ExportDir, "sample_" + name + ".glb");
        File.WriteAllBytes(path, ta.bytes);
        Toast("Importing...");
        ImportAsync(path);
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
        var img = RoundPanel(editorPage.transform, new Vector2(0f, -221.5f), new Vector2(1600f, 277f), new Color(0.122f, 0.122f, 0.122f, 1f), 0);
        matSheet = img.gameObject;
        img.transform.SetAsLastSibling();

        var plusTile = Panel(matSheet.transform, new Vector2(-649f, 51.5f), new Vector2(127f, 150f), new Color(0f, 0f, 0f, 0f));
        plusTile.sprite = Dashed();
        plusTile.type = Image.Type.Simple;
        plusTile.color = new Color(0.55f, 0.55f, 0.55f, 1f);
        var pb = plusTile.gameObject.AddComponent<Button>();
        pb.targetGraphic = plusTile;
        pb.onClick.AddListener(() => { Toast("One material per object. Pick an object to edit its material"); });
        Glyph(plusTile.transform, "plus", Vector2.zero, 40f, TextDim);

        // two circular swatches: Material (active) and Default
        string[] swNames = { "Material", "Default" };
        for (int i = 0; i < 2; i++)
        {
            float x = -484f + i * 169f;
            var circ = Rect(matSheet.transform, "Swatch", new Vector2(x, 68.5f), new Vector2(67f, 67f));
            var ci = circ.gameObject.AddComponent<Image>();
            ci.sprite = IconGen.Get("material");
            ci.color = i == 0 ? new Color(0.72f, 0.74f, 0.78f) : new Color(0.9f, 0.9f, 0.92f);
            var cb2 = circ.gameObject.AddComponent<Button>();
            cb2.targetGraphic = ci;
            var idx = i;
            cb2.onClick.AddListener(() => { if (idx == 0 && matTarget != null) Toast("Material slot"); });
            Label(matSheet.transform, swNames[i], 16, i == 0 ? Ink : TextDim, new Vector2(x, 1.5f), new Vector2(140f, 22f));
            if (i == 0)
            {
                var ul = Panel(matSheet.transform, new Vector2(x, -14f), new Vector2(153f, 2f), Accent);
                ul.raycastTarget = false;
            }
        }

        // property row
        // back tile in front of the property row, as in the reference
        var propBack = RoundPanel(matSheet.transform, new Vector2(-696f, -81.5f), new Vector2(62f, 81f), new Color(0.173f, 0.173f, 0.173f, 1f), 7);
        propBack.raycastTarget = false;
        Glyph(propBack.transform, "chevron", Vector2.zero, 34f, Ink);
        // six cells, every one of them does something real. The old row had nine and five of them
        // were painted labels with no behaviour, which is what made this sheet feel fake.
        string[] cols = { "Colour", "Texture", "Metallic", "Gloss", "Cull", "Duplicate" };
        for (int i = 0; i < cols.Length; i++)
        {
            float x = -587f + i * 124.7f;
            var cell = RoundPanel(matSheet.transform, new Vector2(x, -81.5f), new Vector2(118f, 96f), new Color(0f, 0f, 0f, 0f), 12);
            Label(cell.transform, cols[i], 13, TextDim, new Vector2(0f, -30f), new Vector2(126f, 18f));
            var cbtn = cell.gameObject.AddComponent<Button>();
            cbtn.targetGraphic = cell;
            if (i == 0)
            {
                colorSwatch = Panel(cell.transform, new Vector2(0f, 8f), new Vector2(46f, 46f), new Color(0.72f, 0.74f, 0.78f));
                colorSwatch.raycastTarget = false;
                cbtn.onClick.AddListener(() => CycleColour());
            }
            else if (i == 1)
            {
                texSwatch = Panel(cell.transform, new Vector2(0f, 8f), new Vector2(46f, 46f), Panel2);
                texSwatch.raycastTarget = false;
                cbtn.onClick.AddListener(() => OpenAssets(0));
            }
            else if (i == 2)
            {
                matMetalVal = Label(cell.transform, "0", 26, Ink, new Vector2(0f, 10f), new Vector2(118f, 34f));
                cbtn.onClick.AddListener(() =>
                {
                    if (matTarget == null) return;
                    matTarget.metallic = Mathf.Repeat(matTarget.metallic + 0.25f, 1.25f);
                    App.ApplyMat(matTarget); BindMaterial(matTarget);
                });
            }
            else if (i == 3)
            {
                matGlossVal = Label(cell.transform, "0.45", 26, Ink, new Vector2(0f, 10f), new Vector2(118f, 34f));
                cbtn.onClick.AddListener(() =>
                {
                    if (matTarget == null) return;
                    matTarget.gloss = Mathf.Repeat(matTarget.gloss + 0.15f, 1.0f);
                    App.ApplyMat(matTarget); BindMaterial(matTarget);
                });
            }
            else if (i == 4)
            {
                matCullVal = Label(cell.transform, "Back", 24, Ink, new Vector2(0f, 10f), new Vector2(118f, 32f));
                cbtn.onClick.AddListener(() =>
                {
                    if (matTarget == null) return;
                    matTarget.cull = matTarget.cull == 0 ? 2 : 0;
                    App.ApplyMat(matTarget); BindMaterial(matTarget);
                    Toast(matTarget.cull == 2 ? "Both faces drawn" : "Back faces culled");
                });
            }
            else
            {
                Glyph(cell.transform, "copy", new Vector2(0f, 12f), 34f, Ink);
                cbtn.onClick.AddListener(() =>
                {
                    if (App.I.selected == null) { Toast("Select an object first"); return; }
                    PushUndo(); App.I.Duplicate(App.I.selected); Toast("Duplicated"); RefreshUndo();
                });
            }
        }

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

        var refreshDisc = RoundPanel(editorPage.transform, new Vector2(675f, 318f), new Vector2(44f, 44f), new Color(0.475f, 0.475f, 0.475f, 1f), 22);
        refreshDisc.raycastTarget = false;
        // camera track is frozen until the app is usable: its panel stays built but unexposed
        // always-visible build tag, so a screenshot from his phone says which build it is
        var verTxt = Label(editorPage.transform, VerString(), 16, new Color(1f, 1f, 1f, 0.42f), new Vector2(636f, -338f), new Vector2(300f, 22f), TextAnchor.MiddleRight);
        verTxt.raycastTarget = false;
        verTxt.gameObject.name = "BuildTag";
        IconBtn(editorPage.transform, new Vector2(675f, 318f), 44f, "refresh", () => { App.I.FitToNodes(); Toast("View reset"); });
        IconBtn(editorPage.transform, new Vector2(715f, 318f), 40f, "share", ExportGlb);
        var menuTile = RoundPanel(editorPage.transform, new Vector2(760f, 225f), new Vector2(79f, 71f), new Color(0.125f, 0.125f, 0.125f, 1f), 15);
        menuTile.raycastTarget = false;
        IconBtn(editorPage.transform, new Vector2(760f, 225f), 48f, "menu", ToggleListSheet, false, 29);

        // left rail: 57 gutter then a 78 icon column, anchored to the left edge so the
        // column stays on screen instead of sliding off it
        var gutter = Panel(editorPage.transform, Vector2.zero, new Vector2(57f, 720f), new Color(0.086f, 0.086f, 0.086f, 1f));
        gutter.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        gutter.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        gutter.rectTransform.anchoredPosition = new Vector2(28.5f, 0f);
        gutter.raycastTarget = false;
        // three layers, as in the reference: gutter #161616 full height, rail column #202020,
        // then a #2A2A2A icon panel sitting on both
        var rail = Panel(editorPage.transform, Vector2.zero, new Vector2(78f, 720f), new Color(0.125f, 0.125f, 0.125f, 1f));
        rail.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        rail.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        rail.rectTransform.anchoredPosition = new Vector2(96f, 0f);
        rail.raycastTarget = false;
        var iconPanel = RoundPanel(rail.transform, new Vector2(26.5f, 65.5f), new Vector2(131f, 311f), new Color(0.165f, 0.165f, 0.165f, 1f), 20);
        iconPanel.raycastTarget = false;
        string[] modeIcons = { "mode_object", "mode_face", "mode_edge", "mode_vertex" };
        railIcons = new List<Image>();
        for (int i = 0; i < 4; i++)
        {
            var block = RoundPanel(rail.transform, new Vector2(0f, 183f - i * 78f), new Vector2(78f, 77f), new Color(0f, 0f, 0f, 0f), 13);
            var b = block.gameObject.AddComponent<Button>();
            b.targetGraphic = block;
            block.gameObject.AddComponent<PressFx>();
            // the pack's mode glyphs are already tan, so they are never tinted
            // rect sized so the drawn glyph is 50 reference px (the sprites are cropped tight)
            float[] glyphRect = { 43f, 47f, 47f, 47f };
            var ic = Glyph(block.transform, modeIcons[i], Vector2.zero, glyphRect[i], Color.white);
            ic.raycastTarget = false;
            int idx = i;
            b.onClick.AddListener(() => App.I.SetSelectMode(idx));
            railIcons.Add(ic);
        }
        // home sits at the top of the rail column, as in the reference
        IconBtn(rail.transform, new Vector2(0f, 305f), 40f, "home", ShowStart, false, 14, 1.1f);

        undoBtn = IconBtn(editorPage.transform, new Vector2(-706f, -218f), 44f, "undo", Undo, false, 12, 0.91f);
        redoBtn = IconBtn(editorPage.transform, new Vector2(-654f, -218f), 44f, "redo", Redo, false, 12, 0.91f);

        // selected-object pill, follows the object
        pill = Rect(editorPage.transform, "Pill", Vector2.zero, new Vector2(190f, 40f));
        Glyph(pill, "pencil", new Vector2(-58f, 0f), 26f, new Color(0.80f, 0.80f, 0.80f, 1f));
        pillLabel = Label(pill, "Cube", 23, new Color(0.725f, 0.725f, 0.725f, 1f), new Vector2(12f, 0f), new Vector2(140f, 30f));
        pill.gameObject.SetActive(false);

        // bottom toolbar
        var bar = RoundPanel(editorPage.transform, new Vector2(0f, -310f), new Vector2(1600f, 100f), new Color(0.122f, 0.122f, 0.122f, 1f), 0);
        var backTile = RoundPanel(bar.transform, new Vector2(-696f, 0f), new Vector2(62f, 81f), new Color(0.173f, 0.173f, 0.173f, 1f), 7);
        backTile.raycastTarget = false;
        IconBtn(bar.transform, new Vector2(-696f, 0f), 60f, "chevron", ShowStart, false, 29);
        var vp = Rect(bar.transform, "Viewport", new Vector2(56f, 0f), new Vector2(1480f, 100f));
        var sr = vp.gameObject.AddComponent<ScrollRect>();
        var content = Rect(vp, "Content", Vector2.zero, new Vector2(1480f, 100f));
        content.anchorMin = new Vector2(0f, 0f); content.anchorMax = new Vector2(0f, 1f);
        content.pivot = new Vector2(0f, 0.5f);
        sr.content = content; sr.horizontal = true; sr.vertical = false; sr.viewport = vp;
        vp.gameObject.AddComponent<RectMask2D>();

        string[] tools = { "Move", "Rotate", "Scale", "Material", "Smoothing", "Copy", "Hide", "Delete", "Group", "Segments", "Pivot", "Rigging", "Add", "Export" };
        string[] icons = { "move", "rotate", "scale", "material", "segments", "copy", "hide", "delete", "group", "segments", "pivot", "rigging", "segments", "export" };
        for (int i = 0; i < tools.Length; i++)
        {
            var name = tools[i];
            var item = Rect(content, name, new Vector2(97f + i * 124.7f, 0f), new Vector2(124f, 100f));
            item.anchorMin = new Vector2(0f, 0.5f);
            item.anchorMax = new Vector2(0f, 0.5f);
            var bg = item.gameObject.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0f);
            var b = item.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            item.gameObject.AddComponent<PressFx>();
            Image ic;
            if (name == "Smoothing")
            {
                smoothVal = Label(item, "30", 28, Ink, new Vector2(0f, 16f), new Vector2(90f, 34f));
                ic = null;
            }
            else ic = Glyph(item, icons[i], new Vector2(0f, 16f), 37f, Ink);
            var tl = Label(item, name, 19, TextDim, new Vector2(0f, -30f), new Vector2(132f, 24f));
            b.onClick.AddListener(() => Tool(name));
            toolButtons.Add(b);
            toolIcons.Add(ic);
            toolLabels.Add(tl);
        }
        content.sizeDelta = new Vector2(97f + tools.Length * 124.7f + 30f, 100f);
        content.anchoredPosition = Vector2.zero;
        sr.horizontalNormalizedPosition = 0f;

        // A toast row of its own, just above the bar. Without it every refusal ("Select an object
        // first") and every result ("Exported") is invisible, and a working button reads as dead.
        toastText = Label(editorPage.transform, "", 19, new Color(Ink.r, Ink.g, Ink.b, 0f), new Vector2(0f, -246f), new Vector2(1180f, 30f));
        toastText.raycastTarget = false;
        toastText.gameObject.name = "Toast";
    }

    public void RefreshSelection()
    {
        UpdatePill();
        var n = App.I.selected;
        if (matSheet != null && matSheet.activeSelf && n != null) BindMaterial(n);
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
                if (smoothSheet != null) SheetSet(smoothSheet, !smoothSheet.activeSelf);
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
                PushUndo();
                var hn = app.selected;
                app.ToggleHide(hn);
                // hiding clears the selection, so say so instead of leaving the user wondering
                Toast(hn != null && hn.hidden ? "Hidden - selection cleared" : "Shown again");
                RefreshUndo();
                break;
            case "Delete":
                if (app.selected == null) { Toast("Select an object first"); return; }
                PushUndo(); app.Delete(app.selected); Toast("Deleted"); RefreshUndo();
                break;
            case "Group":
                if (app.selected == null) { Toast("Select an object first"); return; }
                PushUndo(); app.GroupSelected(); Toast("Grouped"); RefreshUndo();
                break;
            case "Segments":
                if (app.selected == null) { Toast("Select an object first"); return; }
                ToggleMeshSheet();
                break;
            case "Pivot": app.TogglePivot(); break;
            case "Rigging":
                if (RigView.All.Count == 0) { Toast("No skeleton in this scene. Import a rigged GLB."); break; }
                RigView.SetShow(!RigView.Show);
                ShowTimeline(RigView.Current, RigView.Show);
                Toast(RigView.Show ? "Bones shown" : "Bones hidden");
                break;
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
        if (old != null) Kill(old.gameObject);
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

    void BuildSmoothSheet()
    {
        // sampled off image-07348aaa.jpg: pure white row from the rail's right edge to the
        // screen edge, y916..1080 -> 1542.7 x 109.3 ui at y -305.3
        var img = RoundPanel(editorPage.transform, new Vector2(28.7f, -305.3f), new Vector2(1542.7f, 109.3f), Color.white, 0);
        smoothSheet = img.gameObject;
        img.transform.SetAsLastSibling();

        // slider: fill x157..795, track to x1969, knob 34 ui at the fill edge
        smoothSlider = Slider(img.transform, new Vector2(-120f, 0f), new Vector2(1208f, 34f), 0f, 64f, 30f, v =>
        {
            if (smoothVal != null) smoothVal.text = Mathf.RoundToInt(v).ToString();
        });
        var simgs = smoothSlider.GetComponentsInChildren<Image>();
        if (simgs.Length >= 3)
        {
            simgs[0].color = new Color(0.898f, 0.898f, 0.898f);   // track #E5E5E5
            simgs[1].color = new Color(0.071f, 0.071f, 0.071f);   // filled part #121212
            simgs[2].color = new Color(0.137f, 0.137f, 0.137f);   // knob #232323
            simgs[2].rectTransform.sizeDelta = new Vector2(34f, 34f);
        }
        smoothVal = Label(img.transform, "30", 28, new Color(0.071f, 0.071f, 0.071f), new Vector2(565f, 2.6f), new Vector2(120f, 40f));
        Panel(img.transform, new Vector2(565f, -14f), new Vector2(52f, 2f), new Color(0.071f, 0.071f, 0.071f));
        Panel(img.transform, new Vector2(704f, 0f), new Vector2(2f, 109f), new Color(0.86f, 0.86f, 0.86f));
        var chk = Label(img.transform, "\u2713", 44, new Color(0.141f, 0.671f, 0.784f), new Vector2(753f, -3f), new Vector2(90f, 60f));
        chk.raycastTarget = true;
        var cb = chk.gameObject.AddComponent<Button>();
        cb.onClick.AddListener(() => SheetSet(smoothSheet, false));
        smoothSheet.SetActive(false);
    }

    void BuildShapeSheet()
    {
        // full-screen page, measured off chrome/refs (search bar across the top, six shape
        // cards, then the Custom row; no bottom bar behind it)
        var img = RoundPanel(editorPage.transform, Vector2.zero, new Vector2(1600f, 720f), new Color(0.11f, 0.11f, 0.11f, 1f), 0);
        shapeSheet = img.gameObject;
        img.transform.SetAsLastSibling();

        IconBtn(img.transform, new Vector2(-696f, 317f), 44f, "chevron_back", () => SheetSet(shapeSheet, false), false, 12, 0.78f);

        var field = RoundPanel(img.transform, new Vector2(27f, 321f), new Vector2(760f, 61f), new Color(0.10f, 0.10f, 0.10f, 1f), 14);
        Glyph(field.transform, "search", new Vector2(-345f, 0f), 26f, TextDim);
        searchField = field.gameObject.AddComponent<InputField>();
        var textGo = Rect(field.transform, "Text", new Vector2(30f, 0f), new Vector2(680f, 44f));
        var txt = textGo.gameObject.AddComponent<Text>();
        txt.font = font; txt.fontSize = 20; txt.color = Ink;
        txt.alignment = TextAnchor.MiddleLeft; txt.supportRichText = false;
        var phGo = Rect(field.transform, "Placeholder", new Vector2(30f, 0f), new Vector2(680f, 44f));
        var ph = phGo.gameObject.AddComponent<Text>();
        ph.font = font; ph.fontSize = 20; ph.color = Dim; ph.text = "Search for 3D models";
        ph.alignment = TextAnchor.MiddleLeft;
        searchField.textComponent = txt;
        searchField.placeholder = ph;
        searchField.onValueChanged.AddListener(FilterShapes);

        Label(img.transform, "\u2713", 38, Ink, new Vector2(758f, 317f), new Vector2(70f, 54f));

        Label(img.transform, "Shapes", 21, TextDim, new Vector2(-562f, 199f), new Vector2(300f, 30f), TextAnchor.MiddleLeft);
        string[] kinds = { "shape_cube", "shape_sphere", "shape_cylinder", "shape_plane", "shape_pyramid", "shape_torus" };
        for (int i = 0; i < kinds.Length; i++)
        {
            var k = kinds[i];
            var card = RoundPanel(img.transform, new Vector2(-604f + i * 243f, 63f), new Vector2(216f, 205f), Panel2, 16);
            var b = card.gameObject.AddComponent<Button>();
            var kindName = k.Replace("shape_", "");
            b.onClick.AddListener(() => { SheetSet(shapeSheet, false); PushUndo(); App.I.Add(kindName); RefreshUndo(); Toast(kindName + " added"); });
            Glyph(card.transform, k, new Vector2(0f, 13f), 61f, Ink);
            Label(card.transform, char.ToUpper(kindName[0]) + kindName.Substring(1), 21, Ink, new Vector2(0f, -55f), new Vector2(200f, 30f));
            shapeCards.Add(card.gameObject);
            shapeNames.Add(k);
        }

        Label(img.transform, "Custom", 21, TextDim, new Vector2(-562f, -112f), new Vector2(300f, 30f), TextAnchor.MiddleLeft);
        var c1 = RoundPanel(img.transform, new Vector2(-604f, -253f), new Vector2(216f, 213f), Panel2, 16);
        var cb1 = c1.gameObject.AddComponent<Button>();
        cb1.onClick.AddListener(() => { SheetSet(shapeSheet, false); NewProject(null); });
        Glyph(c1.transform, "shape_cube", new Vector2(0f, 21f), 61f, Ink);
        Label(c1.transform, "Create", 21, Ink, new Vector2(0f, -35f), new Vector2(200f, 30f));

        var c2 = RoundPanel(img.transform, new Vector2(-361f, -253f), new Vector2(216f, 213f), Panel2, 16);
        var cb2 = c2.gameObject.AddComponent<Button>();
        cb2.onClick.AddListener(() => { SheetSet(shapeSheet, false); OpenFileSheet("glb"); });
        Glyph(c2.transform, "import", new Vector2(0f, 21f), 52f, Ink);

        var c3 = RoundPanel(img.transform, new Vector2(-118f, -253f), new Vector2(216f, 213f), Panel2, 16);
        var cb3 = c3.gameObject.AddComponent<Button>();
        cb3.onClick.AddListener(() => { SheetSet(shapeSheet, false); OpenAssets(1); });
        Glyph(c3.transform, "shape_pyramid", new Vector2(0f, 21f), 61f, Ink);
        Label(c3.transform, "Models", 21, Ink, new Vector2(0f, -35f), new Vector2(200f, 30f));
        Label(c2.transform, "Import", 21, Ink, new Vector2(0f, -35f), new Vector2(200f, 30f));

        var c4 = RoundPanel(img.transform, new Vector2(125f, -253f), new Vector2(216f, 213f), Panel2, 16);
        var cb4 = c4.gameObject.AddComponent<Button>();
        cb4.onClick.AddListener(() => { SheetSet(shapeSheet, false); ImportSample("Fox"); });
        Glyph(c4.transform, "rigging", new Vector2(0f, 21f), 56f, Ink);
        Label(c4.transform, "Fox (rigged)", 21, Ink, new Vector2(0f, -35f), new Vector2(210f, 30f));

        shapeSheet.SetActive(false);
    }

    // a rigged sample with 3 animation clips, bundled so the skeleton tools can be tried at once
    void ImportSample(string name)
    {
        var ta = Resources.Load<TextAsset>("Samples/" + name);
        if (ta == null) { Toast("Sample missing"); return; }
        Io.Ensure();
        var path = Path.Combine(Io.ExportDir, "sample_" + name + ".glb");
        File.WriteAllBytes(path, ta.bytes);
        Toast("Importing...");
        ImportAsync(path);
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
        var img = RoundPanel(editorPage.transform, new Vector2(0f, -221.5f), new Vector2(1600f, 277f), new Color(0.122f, 0.122f, 0.122f, 1f), 0);
        matSheet = img.gameObject;
        img.transform.SetAsLastSibling();

        var plusTile = Panel(matSheet.transform, new Vector2(-649f, 51.5f), new Vector2(127f, 150f), new Color(0f, 0f, 0f, 0f));
        plusTile.sprite = Dashed();
        plusTile.type = Image.Type.Simple;
        plusTile.color = new Color(0.55f, 0.55f, 0.55f, 1f);
        var pb = plusTile.gameObject.AddComponent<Button>();
        pb.targetGraphic = plusTile;
        pb.onClick.AddListener(() => Toast("New material slots come with the material library"));
        Glyph(plusTile.transform, "plus", Vector2.zero, 40f, TextDim);

        // two circular swatches: Material (active) and Default
        string[] swNames = { "Material", "Default" };
        for (int i = 0; i < 2; i++)
        {
            float x = -484f + i * 169f;
            var circ = Rect(matSheet.transform, "Swatch", new Vector2(x, 68.5f), new Vector2(67f, 67f));
            var ci = circ.gameObject.AddComponent<Image>();
            ci.sprite = IconGen.Get("material");
            ci.color = i == 0 ? new Color(0.72f, 0.74f, 0.78f) : new Color(0.9f, 0.9f, 0.92f);
            var cb2 = circ.gameObject.AddComponent<Button>();
            cb2.targetGraphic = ci;
            var idx = i;
            cb2.onClick.AddListener(() => { if (idx == 0 && matTarget != null) Toast("Material slot"); });
            Label(matSheet.transform, swNames[i], 16, i == 0 ? Ink : TextDim, new Vector2(x, 1.5f), new Vector2(140f, 22f));
            if (i == 0)
            {
                var ul = Panel(matSheet.transform, new Vector2(x, -14f), new Vector2(153f, 2f), Accent);
                ul.raycastTarget = false;
            }
        }

        // property row
        // back tile in front of the property row, as in the reference
        var propBack = RoundPanel(matSheet.transform, new Vector2(-696f, -81.5f), new Vector2(62f, 81f), new Color(0.173f, 0.173f, 0.173f, 1f), 7);
        propBack.raycastTarget = false;
        Glyph(propBack.transform, "chevron", Vector2.zero, 34f, Ink);
        string[] cols = { "Color", "Texture", "Reflection", "Transpar...", "Normal ...", "Reflectio...", "Pixel Ble...", "Cull", "Rename" };
        for (int i = 0; i < cols.Length; i++)
        {
            float x = -587f + i * 124.7f;
            bool live = i <= 3;
            var cell = RoundPanel(matSheet.transform, new Vector2(x, -81.5f), new Vector2(118f, 96f), new Color(0f, 0f, 0f, 0f), 12);
            Label(cell.transform, cols[i], 13, TextDim, new Vector2(0f, -30f), new Vector2(126f, 18f));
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
                tbtn.onClick.AddListener(() => OpenAssets(0));
            }
            else if (i == 2 || i == 3)
            {
                Label(cell.transform, i == 2 ? "0" : "1", 26, Ink, new Vector2(0f, 16f), new Vector2(118f, 34f));
            }
            else if (i == 4 || i == 5)
            {
                Panel(cell.transform, new Vector2(0f, 16f), new Vector2(40f, 40f), new Color(0.72f, 0.74f, 0.78f));
            }
            else if (i == 6)
            {
                Label(cell.transform, "True", 22, Ink, new Vector2(0f, 16f), new Vector2(118f, 30f));
            }
            else if (i == 7)
            {
                Label(cell.transform, "Auto", 22, Ink, new Vector2(0f, 16f), new Vector2(118f, 30f));
            }
            else
            {
                Glyph(cell.transform, "pencil", new Vector2(0f, 16f), 34f, Ink);
            }
        }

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
        if (matMetalVal != null) matMetalVal.text = n.metallic.ToString("0.00");
        if (matGlossVal != null) matGlossVal.text = n.gloss.ToString("0.00");
        if (matCullVal != null) matCullVal.text = n.cull == 2 ? "Both" : "Back";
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
        if (old != null) Kill(old.gameObject);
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
        // a rigged model with the user's own keys goes through our own writer, because
        // glTFast's exporter does not write skins or animation
        var rv = RigView.Current;
        if (rv != null && rv.keys.Count > 0)
        {
            Toast("Exporting animated GLB...");
            Io.Ensure();
            string ap = Path.Combine(Io.ExportDir, Io.San(App.I.projectName) + "_animated.glb");
            string am;
            try { am = GlbWriter.ExportAnimated(rv.gameObject, rv, ap); }
            catch (System.Exception e) { am = "Animated export failed: " + e.Message; }
            Toast(am);
            Debug.Log("EXPORT " + am.Replace("\n", " | "));
            return;
        }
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

    // the editor has no frame loop to defer Destroy to, so the capture harness needs immediate
    static void Kill(GameObject go)
    {
        if (go == null) return;
        if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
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
