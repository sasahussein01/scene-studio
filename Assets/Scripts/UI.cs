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
    GameObject startPage, editorPage, matSheet, fileSheet, sketchPage;
    Text toastText, selText, projectLabel;
    float toastT;
    readonly List<Button> toolButtons = new List<Button>();
    Node matTarget;
    Slider metalSlider, alphaSlider;
    Image texSwatch;

    static readonly Color Bg = new Color(0.07f, 0.08f, 0.09f, 1f);
    static readonly Color Panel2 = new Color(0.13f, 0.14f, 0.16f, 1f);
    static readonly Color Panel3 = new Color(0.18f, 0.19f, 0.22f, 1f);
    static readonly Color Accent = new Color(0.29f, 0.62f, 1f, 1f);
    static readonly Color TextDim = new Color(0.62f, 0.65f, 0.7f, 1f);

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
        sc.referenceResolution = new Vector2(1080f, 1920f);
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
        BuildFileSheet();
        ShowStart();
    }

    void Update()
    {
        if (toastT > 0f)
        {
            toastT -= Time.deltaTime;
            if (toastText != null) toastText.color = new Color(1f, 1f, 1f, Mathf.Clamp01(toastT));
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

    Button Btn(Transform parent, string label, Vector2 pos, Vector2 size, Color bg, Action onClick, int fontSize = 34, Sprite icon = null)
    {
        var img = Panel(parent, pos, size, bg);
        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var cb = b.colors;
        cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        b.colors = cb;
        if (icon != null)
        {
            var ir = Rect(img.transform, "Icon", Vector2.zero, new Vector2(size.y * 0.52f, size.y * 0.52f));
            var ii = ir.gameObject.AddComponent<Image>();
            ii.sprite = icon;
            ii.color = Color.white;
            ii.raycastTarget = false;
        }
        if (!string.IsNullOrEmpty(label)) Label(img.transform, label, fontSize, Color.white, new Vector2(0f, icon != null ? -size.y * 0.3f : 0f), size * 0.95f);
        b.onClick.AddListener(() => onClick());
        return b;
    }

    void BuildStart()
    {
        startPage = new GameObject("StartPage", typeof(RectTransform));
        startPage.transform.SetParent(canvas.transform, false);
        var rt = (RectTransform)startPage.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        var bg = startPage.AddComponent<Image>();
        bg.color = Bg;

        Label(startPage.transform, "SCENE STUDIO", 64, Color.white, new Vector2(0f, 830f), new Vector2(900f, 90f));
        Label(startPage.transform, "3D editor for Android", 28, TextDim, new Vector2(0f, 770f), new Vector2(900f, 50f));

        Btn(startPage.transform, "New Project", new Vector2(0f, 620f), new Vector2(900f, 150f), Accent, () => NewProject(null), 44);

        Label(startPage.transform, "PROJECTS", 30, TextDim, new Vector2(0f, 490f), new Vector2(900f, 50f), TextAnchor.MiddleLeft);

        var listRoot = Rect(startPage.transform, "Projects", new Vector2(0f, 30f), new Vector2(920f, 830f));
        var sr = listRoot.gameObject.AddComponent<ScrollRect>();
        var content = Rect(listRoot, "Content", Vector2.zero, new Vector2(920f, 830f));
        content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        sr.content = content;
        sr.horizontal = false;
        sr.vertical = true;
        sr.viewport = listRoot;
        listRoot.gameObject.AddComponent<RectMask2D>();
        RefreshProjects(content);

        Label(startPage.transform, "RECOMMENDED FOR YOU", 26, TextDim, new Vector2(0f, -450f), new Vector2(900f, 40f), TextAnchor.MiddleLeft);
        string[] kinds = { "cube", "sphere", "cylinder", "plane", "pyramid", "torus" };
        for (int i = 0; i < kinds.Length; i++)
        {
            float x = -375f + i * 150f;
            var k = kinds[i];
            Btn(startPage.transform, k, new Vector2(x, -560f), new Vector2(130f, 130f), Panel2, () => NewProject(k), 22, IconGen.Get(k));
        }

        Btn(startPage.transform, "Sketchfab", new Vector2(-260f, -760f), new Vector2(400f, 110f), Panel3, ShowSketch, 32);
        Btn(startPage.transform, "Settings", new Vector2(260f, -760f), new Vector2(400f, 110f), Panel3, ShowSettings, 32);
        toastText = Label(canvas.transform, "", 30, new Color(1f, 1f, 1f, 0f), new Vector2(0f, -880f), new Vector2(900f, 60f));
    }

    void RefreshProjects(RectTransform content)
    {
        for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
        var list = Io.List();
        float y = -10f;
        if (list.Count == 0)
        {
            Label(content, "No projects yet. Tap New Project.", 28, TextDim, new Vector2(0f, y - 40f), new Vector2(900f, 60f));
            content.sizeDelta = new Vector2(920f, 200f);
            return;
        }
        foreach (var p in list)
        {
            var row = Panel(content, new Vector2(0f, y - 70f), new Vector2(900f, 140f), Panel2);
            row.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            row.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            var th = Rect(row.transform, "Thumb", new Vector2(-380f, 0f), new Vector2(120f, 120f));
            var ti = th.gameObject.AddComponent<Image>();
            var tex = Io.Thumb(p.id);
            if (tex != null) ti.sprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            else ti.color = Panel3;
            Label(row.transform, p.name, 34, Color.white, new Vector2(-180f, 28f), new Vector2(380f, 46f), TextAnchor.MiddleLeft);
            Label(row.transform, p.date + "   " + p.nodes + " objects   " + (p.size / 1024) + " KB", 24, TextDim, new Vector2(-180f, -22f), new Vector2(420f, 40f), TextAnchor.MiddleLeft);
            var b = row.gameObject.AddComponent<Button>();
            b.targetGraphic = row;
            var id = p.id;
            b.onClick.AddListener(() => OpenProject(id));
            y -= 155f;
        }
        content.sizeDelta = new Vector2(920f, Mathf.Max(830f, -y + 20f));
    }

    void ShowStart()
    {
        Editing = false;
        startPage.SetActive(true);
        editorPage.SetActive(false);
        matSheet.SetActive(false);
        fileSheet.SetActive(false);
        if (sketchPage != null) sketchPage.SetActive(false);
        if (App.I != null) App.I.Clear();
        var content = startPage.transform.Find("Projects/Content") as RectTransform;
        if (content != null) RefreshProjects(content);
    }

    void NewProject(string kind)
    {
        App.I.projectName = "Untitled " + DateTime.Now.ToString("d MMM HH:mm");
        App.I.projectId = Io.NewId();
        Editing = true;
        startPage.SetActive(false);
        editorPage.SetActive(true);
        App.I.Clear();
        if (kind != null) App.I.Add(kind, new Vector3(0f, 0.6f, 0f));
        projectLabel.text = App.I.projectName;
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
        projectLabel.text = d.name;
        Toast("Opened " + d.name);
    }

    void BuildEditor()
    {
        editorPage = new GameObject("Editor", typeof(RectTransform));
        editorPage.transform.SetParent(canvas.transform, false);
        var rt = (RectTransform)editorPage.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

        var top = Panel(editorPage.transform, new Vector2(0f, 880f), new Vector2(1080f, 130f), new Color(0.10f, 0.11f, 0.13f, 0.98f));
        top.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        top.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        Btn(top.transform, "<", new Vector2(-480f, 0f), new Vector2(90f, 90f), Panel3, ShowStart, 40);
        projectLabel = Label(top.transform, "Untitled", 30, Color.white, new Vector2(-120f, 0f), new Vector2(560f, 70f), TextAnchor.MiddleLeft);
        Btn(top.transform, "Save", new Vector2(210f, 0f), new Vector2(150f, 90f), Panel3, SaveProject, 28);
        Btn(top.transform, "GLB", new Vector2(370f, 0f), new Vector2(150f, 90f), Accent, () => ExportGlb(), 28);
        Btn(top.transform, "Import", new Vector2(500f, 0f), new Vector2(90f, 90f), Panel3, () => OpenFileSheet("glb"), 18);

        var rail = Panel(editorPage.transform, new Vector2(-480f, 240f), new Vector2(120f, 700f), new Color(0.10f, 0.11f, 0.13f, 0.96f));
        string[] kinds = { "cube", "sphere", "cylinder", "plane", "pyramid", "torus" };
        for (int i = 0; i < kinds.Length; i++)
        {
            var k = kinds[i];
            Btn(rail.transform, "", new Vector2(0f, 260f - i * 105f), new Vector2(96f, 96f), Panel2, () => App.I.Add(k), 20, IconGen.Get(k));
        }

        selText = Label(editorPage.transform, "", 24, TextDim, new Vector2(0f, -430f), new Vector2(700f, 40f));

        var bar = Panel(editorPage.transform, new Vector2(0f, -790f), new Vector2(1080f, 150f), new Color(0.10f, 0.11f, 0.13f, 0.98f));
        bar.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        bar.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        var vp = Rect(bar.transform, "Viewport", Vector2.zero, new Vector2(1060f, 140f));
        var sr = vp.gameObject.AddComponent<ScrollRect>();
        var content = Rect(vp, "Content", Vector2.zero, new Vector2(1060f, 140f));
        content.anchorMin = new Vector2(0f, 0f); content.anchorMax = new Vector2(0f, 1f);
        content.pivot = new Vector2(0f, 0.5f);
        sr.content = content;
        sr.horizontal = true;
        sr.vertical = false;
        sr.viewport = vp;

        string[] tools = { "Move", "Rotate", "Scale", "Material", "Copy", "Hide", "Delete", "Group", "Export" };
        for (int i = 0; i < tools.Length; i++)
        {
            var name = tools[i];
            var b = Btn(content, name, new Vector2(70f + i * 145f, 0f), new Vector2(135f, 120f), Panel2, () => Tool(name), 26);
            toolButtons.Add(b);
        }
        content.sizeDelta = new Vector2(tools.Length * 145f + 20f, 140f);
    }

    public void RefreshSelection()
    {
        if (selText == null) return;
        var n = App.I.selected;
        selText.text = n == null ? "" : n.kind + "  selected";
        if (matSheet.activeSelf && n != null) BindMaterial(n);
    }

    public void RefreshToolbar()
    {
        for (int i = 0; i < toolButtons.Count; i++)
        {
            var img = toolButtons[i].targetGraphic as Image;
            if (img == null) continue;
            bool on = (i == 0 && App.I.mode == 1) || (i == 1 && App.I.mode == 2) || (i == 2 && App.I.mode == 3);
            img.color = on ? new Color(0.22f, 0.42f, 0.72f) : Panel2;
        }
    }

    void Tool(string name)
    {
        var app = App.I;
        switch (name)
        {
            case "Move": app.SetMode(app.mode == 1 ? 0 : 1); break;
            case "Rotate": app.SetMode(app.mode == 2 ? 0 : 2); break;
            case "Scale": app.SetMode(app.mode == 3 ? 0 : 3); break;
            case "Material":
                if (app.selected == null) { Toast("Select an object first"); return; }
                matSheet.SetActive(!matSheet.activeSelf);
                if (matSheet.activeSelf) BindMaterial(app.selected);
                break;
            case "Copy":
                if (app.selected == null) { Toast("Select an object first"); return; }
                app.Duplicate(app.selected); Toast("Copied");
                break;
            case "Hide":
                if (app.selected == null) { Toast("Select an object first"); return; }
                app.ToggleHide(app.selected); Toast("Hidden");
                break;
            case "Delete":
                if (app.selected == null) { Toast("Select an object first"); return; }
                app.Delete(app.selected); Toast("Deleted");
                break;
            case "Group": app.GroupSelected(); break;
            case "Export": ExportGlb(); break;
        }
    }

    void BuildMaterialSheet()
    {
        var img = Panel(editorPage.transform, new Vector2(0f, -520f), new Vector2(1000f, 420f), new Color(0.12f, 0.13f, 0.15f, 0.99f));
        matSheet = img.gameObject;
        img.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        img.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        Label(matSheet.transform, "MATERIAL", 28, TextDim, new Vector2(-360f, 165f), new Vector2(280f, 40f), TextAnchor.MiddleLeft);
        Btn(matSheet.transform, "x", new Vector2(450f, 165f), new Vector2(70f, 70f), Panel3, () => matSheet.SetActive(false), 30);

        Color[] sw = {
            new Color(0.62f, 0.66f, 0.72f), new Color(0.9f, 0.9f, 0.92f), new Color(0.16f, 0.17f, 0.2f),
            new Color(0.86f, 0.29f, 0.29f), new Color(0.95f, 0.66f, 0.24f), new Color(0.35f, 0.78f, 0.42f),
            new Color(0.29f, 0.62f, 1f), new Color(0.62f, 0.42f, 0.9f)
        };
        for (int i = 0; i < sw.Length; i++)
        {
            var c = sw[i];
            Btn(matSheet.transform, "", new Vector2(-350f + i * 100f, 85f), new Vector2(80f, 80f), c, () =>
            {
                if (matTarget == null) return;
                var col = c; col.a = matTarget.color.a;
                matTarget.SetColor(col);
            });
        }

        texSwatch = Panel(matSheet.transform, new Vector2(-330f, -40f), new Vector2(150f, 110f), Panel3);
        Btn(matSheet.transform, "Texture", new Vector2(-140f, -40f), new Vector2(220f, 110f), Panel3, () => OpenFileSheet("img"), 26);

        Label(matSheet.transform, "Reflection", 24, TextDim, new Vector2(160f, 5f), new Vector2(200f, 40f));
        metalSlider = Slider(matSheet.transform, new Vector2(380f, 5f), new Vector2(260f, 40f), 0f, 1f, 0.45f, v => { if (matTarget != null) matTarget.mat.SetFloat("_Glossiness", v); });
        Label(matSheet.transform, "Transparency", 24, TextDim, new Vector2(160f, -85f), new Vector2(220f, 40f));
        alphaSlider = Slider(matSheet.transform, new Vector2(380f, -85f), new Vector2(260f, 40f), 0.05f, 1f, 1f, v =>
        {
            if (matTarget == null) return;
            var c = matTarget.color; c.a = v;
            matTarget.mat.color = c;
            bool transparent = v < 0.99f;
            matTarget.mat.SetFloat("_Mode", transparent ? 3f : 0f);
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
        });
        matSheet.SetActive(false);
    }

    Slider Slider(Transform parent, Vector2 pos, Vector2 size, float min, float max, float val, Action<float> onChange)
    {
        var rt = Rect(parent, "Slider", pos, size);
        var s = rt.gameObject.AddComponent<Slider>();
        Panel(rt, Vector2.zero, new Vector2(size.x, 8f), new Color(0.28f, 0.3f, 0.34f));
        var fillArea = Rect(rt, "Fill", Vector2.zero, new Vector2(size.x, 8f));
        var fill = Panel(fillArea, Vector2.zero, new Vector2(size.x, 8f), Accent);
        var handleArea = Rect(rt, "Handle", Vector2.zero, new Vector2(size.x, size.y));
        var handle = Panel(handleArea, Vector2.zero, new Vector2(34f, 34f), Color.white);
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

    string fileMode;

    void BuildFileSheet()
    {
        var img = Panel(editorPage.transform, Vector2.zero, new Vector2(1000f, 1100f), new Color(0.11f, 0.12f, 0.14f, 0.99f));
        fileSheet = img.gameObject;
        Label(fileSheet.transform, "FILES", 30, TextDim, new Vector2(-380f, 500f), new Vector2(300f, 40f), TextAnchor.MiddleLeft);
        Btn(fileSheet.transform, "x", new Vector2(440f, 500f), new Vector2(70f, 70f), Panel3, () => fileSheet.SetActive(false), 30);
        fileSheet.SetActive(false);
    }

    void OpenFileSheet(string mode)
    {
        fileMode = mode;
        fileSheet.SetActive(true);
        var old = fileSheet.transform.Find("List");
        if (old != null) Destroy(old.gameObject);
        var listRoot = Rect(fileSheet.transform, "List", new Vector2(0f, -60f), new Vector2(940f, 980f));
        var sr = listRoot.gameObject.AddComponent<ScrollRect>();
        var inner = Rect(listRoot, "Content", Vector2.zero, new Vector2(940f, 980f));
        inner.anchorMin = new Vector2(0f, 1f); inner.anchorMax = new Vector2(1f, 1f); inner.pivot = new Vector2(0.5f, 1f);
        sr.content = inner; sr.viewport = listRoot; sr.horizontal = false; sr.vertical = true;
        listRoot.gameObject.AddComponent<RectMask2D>();

        float y = -10f;
        string[] ext = mode == "glb" ? new[] { ".glb", ".gltf" } : new[] { ".png", ".jpg", ".jpeg" };
        var files = new List<string>();
        foreach (var d in Io.BrowseDirs()) files.AddRange(Io.Files(d, ext));
        if (files.Count == 0)
            Label(inner, "No " + (mode == "glb" ? "GLB" : "image") + " files found on this device yet.", 26, TextDim, new Vector2(0f, -60f), new Vector2(900f, 60f));
        foreach (var f in files)
        {
            var name = Path.GetFileName(f);
            var path = f;
            var b = Btn(inner, name, new Vector2(0f, y - 45f), new Vector2(900f, 90f), Panel2, () => PickFile(path), 24);
            var brt = b.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 1f);
            brt.anchorMax = new Vector2(0.5f, 1f);
            y -= 100f;
        }
        inner.sizeDelta = new Vector2(940f, Mathf.Max(980f, -y + 20f));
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
        toastText.color = Color.white;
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
