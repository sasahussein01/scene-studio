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
    GameObject startPage, editorPage, matSheet, fileSheet, sketchPage, meshSheet;
    Text toastText, selText, projectLabel;
    float toastT;
    readonly List<Button> toolButtons = new List<Button>();
    readonly List<Text> toolLabels = new List<Text>();
    Node matTarget;
    Slider metalSlider, alphaSlider, segSlider;
    Text segVal;
    Image texSwatch;
    Button undoBtn, redoBtn;
    readonly List<ProjectData> undoStack = new List<ProjectData>();
    readonly List<ProjectData> redoStack = new List<ProjectData>();

    // Flat dark chrome, one warm accent. No gradients, no glass.
    static readonly Color Bg = new Color(0.106f, 0.106f, 0.106f, 1f);       // #1b1b1b
    static readonly Color Panel2 = new Color(0.173f, 0.173f, 0.173f, 1f);    // #2c2c2c
    static readonly Color Panel3 = new Color(0.184f, 0.184f, 0.184f, 1f);    // #2f2f2f
    static readonly Color Accent = new Color(0.851f, 0.627f, 0.357f, 1f);    // #d9a05b warm tan
    static readonly Color Blue = new Color(0.29f, 0.639f, 0.878f, 1f);       // #4aa3e0 start page action only
    static readonly Color Ink = new Color(0.91f, 0.91f, 0.91f, 1f);          // #e8e8e8
    static readonly Color TextDim = new Color(0.60f, 0.60f, 0.60f, 1f);
    static readonly Color Dim = new Color(0.45f, 0.45f, 0.45f, 1f);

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
        return t;
    }

    Button Btn(Transform parent, string label, Vector2 pos, Vector2 size, Color bg, Action onClick, int fontSize = 24, Sprite icon = null)
    {
        var img = Panel(parent, pos, size, bg);
        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var cb = b.colors;
        cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        cb.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.5f);
        b.colors = cb;
        if (icon != null)
        {
            float side = size.y * 0.46f;
            var ir = Rect(img.transform, "Icon", new Vector2(0f, label != null && label.Length > 0 ? size.y * 0.14f : 0f), new Vector2(side, side));
            var ii = ir.gameObject.AddComponent<Image>();
            ii.sprite = icon;
            ii.color = Ink;
            ii.raycastTarget = false;
        }
        if (!string.IsNullOrEmpty(label)) Label(img.transform, label, fontSize, Ink, new Vector2(0f, icon != null ? -size.y * 0.3f : 0f), size * 0.95f);
        b.onClick.AddListener(() => onClick());
        return b;
    }

    // A square rail / chrome button with a thin rounded border.
    Button Square(Transform parent, Vector2 pos, float side, Sprite icon, Action onClick, bool active = false)
    {
        var img = Panel(parent, pos, new Vector2(side, side), active ? Panel3 : new Color(0.14f, 0.14f, 0.14f, 0.92f));
        var outline = img.gameObject.AddComponent<Outline>();
        outline.effectColor = active ? Accent : new Color(1f, 1f, 1f, 0.14f);
        outline.effectDistance = new Vector2(1.5f, 1.5f);
        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        if (icon != null)
        {
            var ir = Rect(img.transform, "Icon", Vector2.zero, new Vector2(side * 0.5f, side * 0.5f));
            var ii = ir.gameObject.AddComponent<Image>();
            ii.sprite = icon;
            ii.color = active ? Accent : Ink;
            ii.raycastTarget = false;
        }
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
        var bg = startPage.AddComponent<Image>();
        bg.color = Bg;

        Label(startPage.transform, "SCENE STUDIO", 54, Ink, new Vector2(-440f, 260f), new Vector2(700f, 70f), TextAnchor.MiddleLeft);
        Label(startPage.transform, "3D editor for Android", 22, TextDim, new Vector2(-440f, 212f), new Vector2(700f, 40f), TextAnchor.MiddleLeft);

        var np = Panel(startPage.transform, new Vector2(-400f, 100f), new Vector2(560f, 96f), Blue);
        np.gameObject.AddComponent<Button>().onClick.AddListener(() => NewProject(null));
        var plus = Rect(np.transform, "Icon", new Vector2(-230f, 0f), new Vector2(34f, 34f));
        var pi = plus.gameObject.AddComponent<Image>();
        pi.sprite = IconGen.Get("plus"); pi.color = Color.white; pi.raycastTarget = false;
        Label(np.transform, "New Project", 32, Color.white, new Vector2(20f, 0f), new Vector2(420f, 50f));
        var badge = Panel(np.transform, new Vector2(-248f, 44f), new Vector2(58f, 26f), Accent);
        Label(badge.transform, "PRO", 15, new Color(0.12f, 0.10f, 0.08f), Vector2.zero, new Vector2(58f, 26f));

        Label(startPage.transform, "PROJECTS", 20, TextDim, new Vector2(-440f, 20f), new Vector2(500f, 30f), TextAnchor.MiddleLeft);
        var listRoot = Rect(startPage.transform, "Projects", new Vector2(-400f, -150f), new Vector2(600f, 290f));
        var sr = listRoot.gameObject.AddComponent<ScrollRect>();
        var content = Rect(listRoot, "Content", Vector2.zero, new Vector2(600f, 290f));
        content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        sr.content = content; sr.horizontal = false; sr.vertical = true; sr.viewport = listRoot;
        listRoot.gameObject.AddComponent<RectMask2D>();
        RefreshProjects(content);

        Label(startPage.transform, "RECOMMENDED FOR YOU", 20, TextDim, new Vector2(430f, 190f), new Vector2(600f, 30f), TextAnchor.MiddleLeft);
        string[] kinds = { "cube", "sphere", "cylinder", "plane", "pyramid", "torus" };
        for (int i = 0; i < kinds.Length; i++)
        {
            int col = i % 3, row = i / 3;
            float x = 290f + col * 150f;
            float y = 90f - row * 160f;
            var k = kinds[i];
            var tile = Panel(startPage.transform, new Vector2(x, y), new Vector2(110f, 110f), Panel2);
            var t = tile.gameObject.AddComponent<Button>();
            t.onClick.AddListener(() => NewProject(k));
            var ic = Rect(tile.transform, "Icon", new Vector2(0f, 8f), new Vector2(54f, 54f));
            var ii = ic.gameObject.AddComponent<Image>();
            ii.sprite = IconGen.Get(k); ii.color = Ink; ii.raycastTarget = false;
            Label(tile.transform, k, 15, TextDim, new Vector2(0f, -36f), new Vector2(100f, 22f));
        }

        Btn(startPage.transform, "Sketchfab", new Vector2(-330f, -330f), new Vector2(200f, 52f), Panel2, ShowSketch, 22);
        Btn(startPage.transform, "Import GLB", new Vector2(-110f, -330f), new Vector2(200f, 52f), Panel2, () => { NewProject(null); OpenFileSheet("glb"); }, 22);

        Square(startPage.transform, new Vector2(700f, 280f), 52f, IconGen.Get("gear"), ShowSettings);
        Square(startPage.transform, new Vector2(744f, 120f), 44f, IconGen.Get("chevron"), null);
        Square(startPage.transform, new Vector2(744f, 60f), 44f, IconGen.Get("square"), null);
        Square(startPage.transform, new Vector2(744f, 0f), 44f, IconGen.Get("menu"), null);

        toastText = Label(canvas.transform, "", 22, new Color(Ink.r, Ink.g, Ink.b, 0f), new Vector2(0f, 300f), new Vector2(900f, 40f));
    }

    void RefreshProjects(RectTransform content)
    {
        for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
        var list = Io.List();
        float y = -8f;
        if (list.Count == 0)
        {
            Label(content, "No projects yet", 22, TextDim, new Vector2(0f, y - 30f), new Vector2(560f, 40f));
            content.sizeDelta = new Vector2(600f, 100f);
            return;
        }
        foreach (var p in list)
        {
            var row = Panel(content, new Vector2(0f, y - 45f), new Vector2(580f, 90f), Panel2);
            row.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            row.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            var th = Rect(row.transform, "Thumb", new Vector2(-235f, 0f), new Vector2(74f, 74f));
            var ti = th.gameObject.AddComponent<Image>();
            var tex = Io.Thumb(p.id);
            if (tex != null) ti.sprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            else ti.color = Panel3;
            Label(row.transform, p.name, 22, Ink, new Vector2(-90f, 16f), new Vector2(300f, 30f), TextAnchor.MiddleLeft);
            Label(row.transform, p.date + "   " + p.nodes + " objects   " + (p.size / 1024) + " KB", 16, TextDim, new Vector2(-90f, -18f), new Vector2(320f, 24f), TextAnchor.MiddleLeft);
            var b = row.gameObject.AddComponent<Button>();
            b.targetGraphic = row;
            var id = p.id;
            b.onClick.AddListener(() => OpenProject(id));
            y -= 100f;
        }
        content.sizeDelta = new Vector2(600f, Mathf.Max(290f, -y + 10f));
    }

    void ShowStart()
    {
        Editing = false;
        startPage.SetActive(true);
        editorPage.SetActive(false);
        matSheet.SetActive(false);
        if (meshSheet != null) meshSheet.SetActive(false);
        fileSheet.SetActive(false);
        if (sketchPage != null) sketchPage.SetActive(false);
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
        projectLabel.text = App.I.projectName;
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
        projectLabel.text = d.name;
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
        var leftStrip = Panel(editorPage.transform, Vector2.zero, new Vector2(122f, 720f), Bg);
        leftStrip.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        leftStrip.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        leftStrip.rectTransform.anchoredPosition = new Vector2(61f, 0f);
        leftStrip.raycastTarget = false;
        var bottomStrip = Panel(editorPage.transform, Vector2.zero, new Vector2(1600f, 122f), Bg);
        bottomStrip.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        bottomStrip.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        bottomStrip.rectTransform.anchoredPosition = new Vector2(0f, 61f);
        bottomStrip.raycastTarget = false;

        projectLabel = Label(editorPage.transform, "Untitled", 18, TextDim, new Vector2(0f, 316f), new Vector2(700f, 28f));

        Square(editorPage.transform, new Vector2(-746f, 300f), 52f, IconGen.Get("home"), ShowStart);
        Square(editorPage.transform, new Vector2(624f, 300f), 52f, IconGen.Get("refresh"), () => { App.I.FitToNodes(); Toast("View reset"); });
        Square(editorPage.transform, new Vector2(686f, 300f), 52f, IconGen.Get("export"), ExportGlb);
        Square(editorPage.transform, new Vector2(748f, 0f), 52f, IconGen.Get("menu"), ToggleMeshSheet);

        // left rail: primitives, then the mesh tool drawer behind the last button
        string[] kinds = { "cube", "sphere", "cylinder", "plane", "pyramid", "torus" };
        for (int i = 0; i < kinds.Length; i++)
        {
            var k = kinds[i];
            float y = 200f - i * 62f;
            Square(editorPage.transform, new Vector2(-746f, y), 54f, IconGen.Get(k), () => { PushUndo(); App.I.Add(k); RefreshUndo(); });
        }
        Square(editorPage.transform, new Vector2(-746f, 200f - kinds.Length * 62f), 54f, IconGen.Get("grid"), ToggleMeshSheet);

        selText = Label(editorPage.transform, "", 18, TextDim, new Vector2(0f, -258f), new Vector2(700f, 26f));

        // undo / redo over the viewport, bottom-left
        undoBtn = Square(editorPage.transform, new Vector2(-706f, -238f), 44f, IconGen.Get("undo"), Undo);
        redoBtn = Square(editorPage.transform, new Vector2(-654f, -238f), 44f, IconGen.Get("redo"), Redo);

        var bar = Panel(editorPage.transform, Vector2.zero, new Vector2(1600f, 108f), Panel2);
        bar.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        bar.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        bar.rectTransform.anchoredPosition = new Vector2(0f, 54f);
        Square(bar.transform, new Vector2(-762f, 0f), 46f, IconGen.Get("chevron_back"), ShowStart);

        string[] tools = { "Move", "Rotate", "Scale", "Material", "Copy", "Hide", "Delete", "Group", "Export" };
        string[] icons = { "move", "rotate", "scale", "material", "copy", "hide", "delete", "group", "export" };
        for (int i = 0; i < tools.Length; i++)
        {
            var name = tools[i];
            var img = Panel(bar.transform, new Vector2(-650f + i * 142f, 0f), new Vector2(120f, 92f), new Color(0f, 0f, 0f, 0f));
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var ir = Rect(img.transform, "Icon", new Vector2(0f, 12f), new Vector2(34f, 34f));
            var ii = ir.gameObject.AddComponent<Image>();
            ii.sprite = IconGen.Get(icons[i]); ii.color = Ink; ii.raycastTarget = false;
            var tl = Label(img.transform, name, 15, TextDim, new Vector2(0f, -26f), new Vector2(110f, 22f));
            b.onClick.AddListener(() => Tool(name));
            toolButtons.Add(b);
            toolLabels.Add(tl);
        }

        toastText = Label(editorPage.transform, "", 22, new Color(Ink.r, Ink.g, Ink.b, 0f), new Vector2(0f, 250f), new Vector2(900f, 40f));
    }

    public void RefreshSelection()
    {
        if (selText == null) return;
        var n = App.I.selected;
        selText.text = n == null ? "" : n.kind + "  selected";
        if (matSheet.activeSelf && n != null) BindMaterial(n);
        if (meshSheet != null && meshSheet.activeSelf) BindMesh();
        RefreshUndo();
    }

    public void RefreshToolbar()
    {
        for (int i = 0; i < toolButtons.Count; i++)
        {
            bool on = (i == 0 && App.I.mode == 1) || (i == 1 && App.I.mode == 2) || (i == 2 && App.I.mode == 3);
            var iconImg = toolButtons[i].transform.Find("Icon");
            var ii = iconImg != null ? iconImg.GetComponent<Image>() : null;
            if (ii != null) ii.color = on ? Accent : Ink;
            if (i < toolLabels.Count) toolLabels[i].color = on ? Accent : TextDim;
        }
    }

    void RefreshUndo()
    {
        if (undoBtn != null)
        {
            var t = undoBtn.transform.Find("Icon");
            var ii = t != null ? t.GetComponent<Image>() : null;
            if (ii != null) ii.color = undoStack.Count > 0 ? Ink : Dim;
        }
        if (redoBtn != null)
        {
            var t = redoBtn.transform.Find("Icon");
            var ii = t != null ? t.GetComponent<Image>() : null;
            if (ii != null) ii.color = redoStack.Count > 0 ? Ink : Dim;
        }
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
            case "Move": app.SetMode(app.mode == 1 ? 0 : 1); break;
            case "Rotate": app.SetMode(app.mode == 2 ? 0 : 2); break;
            case "Scale": app.SetMode(app.mode == 3 ? 0 : 3); break;
            case "Pivot": app.SetMode(app.mode == 4 ? 0 : 4); break;
            case "Material":
                if (app.selected == null) { Toast("Select an object first"); return; }
                matSheet.SetActive(!matSheet.activeSelf);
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
            case "Export": ExportGlb(); break;
        }
        RefreshToolbar();
    }

    void ToggleMeshSheet()
    {
        meshSheet.SetActive(!meshSheet.activeSelf);
        if (meshSheet.activeSelf) BindMesh();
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

    void BuildMeshSheet()
    {
        var img = Panel(editorPage.transform, Vector2.zero, new Vector2(1600f, 210f), new Color(0.145f, 0.145f, 0.145f, 0.995f));
        meshSheet = img.gameObject;
        img.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        img.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        img.rectTransform.anchoredPosition = new Vector2(0f, 105f);

        Label(img.transform, "MESH", 18, TextDim, new Vector2(-700f, 76f), new Vector2(200f, 26f), TextAnchor.MiddleLeft);
        Btn(img.transform, "Done", new Vector2(730f, 76f), new Vector2(90f, 34f), Panel3, () => meshSheet.SetActive(false), 16);

        Label(img.transform, "Segments", 20, Ink, new Vector2(-690f, 18f), new Vector2(160f, 30f), TextAnchor.MiddleLeft);
        segSlider = Slider(img.transform, new Vector2(-460f, 18f), new Vector2(300f, 30f), 1f, 12f, 1f, v => ApplySegments((int)Mathf.Round(v)));
        segVal = Label(img.transform, "1", 20, Accent, new Vector2(-270f, 18f), new Vector2(60f, 30f), TextAnchor.MiddleLeft);
        Label(img.transform, "regenerates the selected primitive", 16, Dim, new Vector2(-100f, 18f), new Vector2(340f, 26f), TextAnchor.MiddleLeft);

        string[] extra = { "Extrude", "Line Cut", "Loop Cut", "Mirror", "Detach", "Dissolve", "Fill" };
        for (int i = 0; i < extra.Length; i++)
        {
            var e = Panel(img.transform, new Vector2(-660f + i * 118f, -54f), new Vector2(108f, 58f), new Color(0.13f, 0.13f, 0.13f, 1f));
            Label(e.transform, extra[i], 14, Dim, new Vector2(0f, 10f), new Vector2(104f, 20f));
            Label(e.transform, "soon", 11, new Color(0.35f, 0.35f, 0.35f, 1f), new Vector2(0f, -12f), new Vector2(104f, 16f));
        }
        meshSheet.SetActive(false);
    }

    // ---------- material sheet ----------
    void BuildMaterialSheet()
    {
        var img = Panel(editorPage.transform, Vector2.zero, new Vector2(1600f, 300f), new Color(0.145f, 0.145f, 0.145f, 0.995f));
        matSheet = img.gameObject;
        img.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        img.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        img.rectTransform.anchoredPosition = new Vector2(0f, 150f);

        Label(matSheet.transform, "MATERIAL", 18, TextDim, new Vector2(-640f, 112f), new Vector2(240f, 26f), TextAnchor.MiddleLeft);
        Btn(matSheet.transform, "Done", new Vector2(730f, 112f), new Vector2(90f, 34f), Panel3, () => matSheet.SetActive(false), 16);

        var plusTile = Panel(matSheet.transform, new Vector2(-740f, 20f), new Vector2(60f, 60f), Panel3);
        var pb = plusTile.gameObject.AddComponent<Button>();
        pb.onClick.AddListener(() => Toast("New material slots come with the material library"));
        var pIc = Rect(plusTile.transform, "Icon", Vector2.zero, new Vector2(26f, 26f));
        var pI = pIc.gameObject.AddComponent<Image>();
        pI.sprite = IconGen.Get("plus"); pI.color = TextDim; pI.raycastTarget = false;

        Color[] sw = {
            new Color(0.72f, 0.74f, 0.78f), new Color(0.92f, 0.92f, 0.94f), new Color(0.16f, 0.17f, 0.2f),
            new Color(0.86f, 0.29f, 0.29f), new Color(0.95f, 0.66f, 0.24f), new Color(0.35f, 0.78f, 0.42f),
            new Color(0.42f, 0.55f, 0.95f), new Color(0.72f, 0.48f, 0.92f)
        };
        for (int i = 0; i < sw.Length; i++)
        {
            var c = sw[i];
            var tile = Panel(matSheet.transform, new Vector2(-656f + i * 68f, 26f), new Vector2(54f, 54f), c);
            var b = tile.gameObject.AddComponent<Button>();
            b.onClick.AddListener(() =>
            {
                if (matTarget == null) return;
                var col = c; col.a = matTarget.color.a;
                matTarget.SetColor(col);
                Toast("Colour applied");
            });
            Label(matSheet.transform, "mat " + (i + 1), 12, TextDim, new Vector2(-656f + i * 68f, -14f), new Vector2(66f, 18f));
        }

        // property columns: only the four that do something are live
        string[] cols = { "Color", "Texture", "Reflection", "Transparency", "Normal", "Pixel Blur", "Cull", "Rename" };
        for (int i = 0; i < cols.Length; i++)
        {
            float x = -92f + i * 92f;
            bool live = i <= 3;
            var cell = Panel(matSheet.transform, new Vector2(x, 20f), new Vector2(84f, 88f), live ? Panel3 : new Color(0.13f, 0.13f, 0.13f, 1f));
            Label(cell.transform, cols[i], 12, live ? Ink : Dim, new Vector2(0f, -32f), new Vector2(82f, 18f));
        }

        texSwatch = Panel(matSheet.transform, new Vector2(-92f, 40f), new Vector2(40f, 40f), Panel3);
        var texBtn = texSwatch.gameObject.AddComponent<Button>();
        texBtn.onClick.AddListener(() => OpenFileSheet("img"));

        metalSlider = Slider(matSheet.transform, new Vector2(92f, 40f), new Vector2(64f, 24f), 0f, 1f, 0.45f, v => { if (matTarget != null) matTarget.mat.SetFloat("_Glossiness", v); });
        alphaSlider = Slider(matSheet.transform, new Vector2(184f, 40f), new Vector2(64f, 24f), 0.05f, 1f, 1f, v => SetAlpha(v));

        matSheet.SetActive(false);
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
        float knob = Mathf.Min(18f, size.y);
        var track = Rect(rt, "Track", Vector2.zero, Vector2.zero);
        track.anchorMin = new Vector2(0f, 0.5f); track.anchorMax = new Vector2(1f, 0.5f);
        track.offsetMin = new Vector2(knob * 0.5f, -3f); track.offsetMax = new Vector2(-knob * 0.5f, 3f);
        var trackImg = track.gameObject.AddComponent<Image>();
        trackImg.color = new Color(0.26f, 0.26f, 0.26f); trackImg.raycastTarget = false;
        var fillArea = Rect(rt, "Fill", Vector2.zero, Vector2.zero);
        fillArea.anchorMin = new Vector2(0f, 0.5f); fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.offsetMin = new Vector2(knob * 0.5f, -3f); fillArea.offsetMax = new Vector2(-knob * 0.5f, 3f);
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
        if (texSwatch != null)
        {
            if (!string.IsNullOrEmpty(n.tex) && File.Exists(n.tex))
            {
                var t = new Texture2D(2, 2);
                t.LoadImage(File.ReadAllBytes(n.tex));
                texSwatch.sprite = Sprite.Create(t, new UnityEngine.Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
                texSwatch.color = Color.white;
            }
            else { texSwatch.sprite = null; texSwatch.color = Panel3; }
        }
    }

    // ---------- file sheet ----------
    string fileMode;

    void BuildFileSheet()
    {
        var img = Panel(editorPage.transform, Vector2.zero, new Vector2(900f, 560f), new Color(0.145f, 0.145f, 0.145f, 0.995f));
        fileSheet = img.gameObject;
        Label(fileSheet.transform, "FILES", 20, TextDim, new Vector2(-360f, 240f), new Vector2(300f, 30f), TextAnchor.MiddleLeft);
        Btn(fileSheet.transform, "Done", new Vector2(380f, 240f), new Vector2(90f, 34f), Panel3, () => fileSheet.SetActive(false), 16);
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
            Label(inner, "No " + (mode == "glb" ? "GLB" : "image") + " files found on this device yet.", 20, TextDim, new Vector2(0f, -50f), new Vector2(800f, 40f));
        foreach (var f in files)
        {
            var name = Path.GetFileName(f);
            var path = f;
            var b = Btn(inner, name, new Vector2(0f, y - 34f), new Vector2(800f, 62f), Panel2, () => PickFile(path), 20);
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
