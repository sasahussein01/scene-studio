using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

[Serializable]
public class SfImage { public string url; public int width; public int height; }
[Serializable]
public class SfThumbs { public SfImage[] images; }
[Serializable]
public class SfModel { public string uid; public string name; public string viewerUrl; public bool isDownloadable; public SfThumbs thumbnails; }
[Serializable]
public class SfPage { public SfModel[] results; }
[Serializable]
public class SfFile { public string url; public long size; }
[Serializable]
public class SfDownload { public SfFile glb; public SfFile gltf; }

public class Net : MonoBehaviour
{
    static Net inst;
    public static Net I
    {
        get
        {
            if (inst == null)
            {
                var go = new GameObject("Net");
                inst = go.AddComponent<Net>();
                DontDestroyOnLoad(go);
            }
            return inst;
        }
    }
}

public static class Sketchfab
{
    public static string Token
    {
        get
        {
            var t = PlayerPrefs.GetString("sketchfab_token", "");
            if (!string.IsNullOrEmpty(t)) return t;
            // optional build-time default: Assets/Resources/default_token.txt, gitignored and
            // absent from the repo, so releases carry no token unless the file is added locally
            var d = Resources.Load<TextAsset>("default_token");
            return d != null ? d.text.Trim() : "";
        }
        set { PlayerPrefs.SetString("sketchfab_token", value); PlayerPrefs.Save(); }
    }

    public static IEnumerator Search(string q, Action<SfPage, string> done)
    {
        string url = "https://api.sketchfab.com/v3/search?type=models&count=24&q=" + UnityWebRequest.EscapeURL(q);
        using (var req = UnityWebRequest.Get(url))
        {
            req.SetRequestHeader("Accept", "application/json");
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                done(null, "Search failed: " + req.responseCode);
                yield break;
            }
            SfPage page = null;
            try { page = JsonUtility.FromJson<SfPage>(req.downloadHandler.text); }
            catch (Exception e) { done(null, "Could not read results: " + e.Message); yield break; }
            done(page, null);
        }
    }

    public static IEnumerator DownloadAndImport(string uid, Action<string> done)
    {
        if (string.IsNullOrEmpty(Token))
        {
            done("This model needs your Sketchfab token. Paste it above and tap Save.");
            yield break;
        }
        string url = "https://api.sketchfab.com/v3/models/" + uid + "/download";
        string glbUrl = null;
        using (var req = UnityWebRequest.Get(url))
        {
            req.SetRequestHeader("Authorization", "Token " + Token);
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                done("Download not available (HTTP " + req.responseCode + "). Only models marked downloadable can be pulled.");
                yield break;
            }
            try
            {
                var d = JsonUtility.FromJson<SfDownload>(req.downloadHandler.text);
                if (d != null && d.glb != null) glbUrl = d.glb.url;
                else if (d != null && d.gltf != null) glbUrl = d.gltf.url;
            }
            catch (Exception e) { done("Could not read the download reply"); yield break; }
        }
        if (string.IsNullOrEmpty(glbUrl)) { done("No glTF archive in the reply"); yield break; }

        using (var req = UnityWebRequest.Get(glbUrl))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { done("Archive download failed"); yield break; }
            Io.Ensure();
            string zip = Path.Combine(Io.ExportDir, "sketchfab_" + uid + ".zip");
            File.WriteAllBytes(zip, req.downloadHandler.data);
            string glb = TryUnzip(zip, uid);
            if (glb == null) { done("Saved the archive but could not unpack it: " + zip); yield break; }
            var task = Io.ImportGLB(glb);
            while (!task.IsCompleted) yield return null;
            done(task.Result);
        }
    }

    static string TryUnzip(string zip, string uid)
    {
        try
        {
            string dir = Path.Combine(Io.ExportDir, "sf_" + uid);
            Directory.CreateDirectory(dir);
            System.IO.Compression.ZipFile.ExtractToDirectory(zip, dir, true);
            var files = Directory.GetFiles(dir, "*.glb", SearchOption.AllDirectories);
            if (files.Length > 0) return files[0];
            var g = Directory.GetFiles(dir, "*.gltf", SearchOption.AllDirectories);
            if (g.Length > 0) return g[0];
        }
        catch (Exception e) { Debug.Log("unzip failed: " + e.Message); }
        return null;
    }
}

public static class SketchUI
{
    static GameObject page;
    static InputField searchField, tokenField;
    static Text status;
    static RectTransform listContent;
    static Font font;

    public static GameObject Build(Transform canvas, Font f)
    {
        font = f;
        page = new GameObject("SketchPage", typeof(RectTransform));
        page.transform.SetParent(canvas, false);
        var rt = (RectTransform)page.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        var bg = page.AddComponent<Image>();
        bg.color = new Color(0.07f, 0.08f, 0.09f, 1f);

        T(page.transform, "SKETCHFAB", 52, Color.white, new Vector2(-240f, 880f), new Vector2(500f, 70f), TextAnchor.MiddleLeft);
        B(page.transform, "x", new Vector2(480f, 880f), new Vector2(90f, 90f), () => page.SetActive(false));

        tokenField = Field(page.transform, "Paste your Sketchfab API token", new Vector2(-160f, 780f), new Vector2(620f, 90f), false);
        B(page.transform, "Save", new Vector2(300f, 780f), new Vector2(180f, 90f), () =>
        {
            Sketchfab.Token = tokenField.text.Trim();
            status.text = string.IsNullOrEmpty(Sketchfab.Token) ? "Token cleared" : "Token saved on this device";
        });

        searchField = Field(page.transform, "Search models", new Vector2(-160f, 660f), new Vector2(620f, 100f), false);
        B(page.transform, "Search", new Vector2(300f, 660f), new Vector2(180f, 100f), () => Net.I.StartCoroutine(DoSearch()));

        status = T(page.transform, "Browse is open. Downloading a model needs your own token.", 24, new Color(0.62f, 0.65f, 0.7f), new Vector2(0f, 570f), new Vector2(980f, 50f));

        var listRoot = new GameObject("List", typeof(RectTransform));
        listRoot.transform.SetParent(page.transform, false);
        var lr = (RectTransform)listRoot.transform;
        lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 0.5f);
        lr.sizeDelta = new Vector2(1000f, 1040f);
        lr.anchoredPosition = new Vector2(0f, -40f);
        var sr = listRoot.AddComponent<ScrollRect>();
        var content = new GameObject("Content", typeof(RectTransform));
        content.transform.SetParent(listRoot.transform, false);
        listContent = (RectTransform)content.transform;
        listContent.anchorMin = new Vector2(0f, 1f); listContent.anchorMax = new Vector2(1f, 1f);
        listContent.pivot = new Vector2(0.5f, 1f);
        listContent.sizeDelta = new Vector2(1000f, 1040f);
        sr.content = listContent;
        sr.viewport = lr;
        sr.horizontal = false;
        sr.vertical = true;
        listRoot.AddComponent<RectMask2D>();

        page.SetActive(false);
        return page;
    }

    public static void RefreshToken()
    {
        if (tokenField != null) tokenField.text = Sketchfab.Token;
    }

    static IEnumerator DoSearch()
    {
        status.text = "Searching...";
        SfPage page2 = null;
        string err = null;
        yield return Sketchfab.Search(searchField.text, (p, e) => { page2 = p; err = e; });
        if (err != null) { status.text = err; yield break; }
        if (page2 == null || page2.results == null) { status.text = "No results"; yield break; }
        status.text = page2.results.Length + " results";
        for (int i = listContent.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(listContent.GetChild(i).gameObject);
        float y = -10f;
        foreach (var m in page2.results)
        {
            var row = Row(m, y);
            y -= 200f;
        }
        listContent.sizeDelta = new Vector2(1000f, Mathf.Max(1040f, -y + 20f));
    }

    static GameObject Row(SfModel m, float y)
    {
        var row = new GameObject("Row", typeof(RectTransform));
        row.transform.SetParent(listContent, false);
        var rt = (RectTransform)row.transform;
        rt.anchorMin = new Vector2(0.5f, 1f); rt.anchorMax = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(960f, 190f);
        rt.anchoredPosition = new Vector2(0f, y - 95f);
        var img = row.AddComponent<Image>();
        img.color = new Color(0.13f, 0.14f, 0.16f, 1f);

        var thumb = new GameObject("Thumb", typeof(RectTransform));
        thumb.transform.SetParent(row.transform, false);
        var trt = (RectTransform)thumb.transform;
        trt.sizeDelta = new Vector2(200f, 150f);
        trt.anchoredPosition = new Vector2(-360f, 0f);
        var ti = thumb.AddComponent<Image>();
        ti.color = new Color(0.18f, 0.19f, 0.22f, 1f);

        T(row.transform, m.name, 28, Color.white, new Vector2(40f, 35f), new Vector2(600f, 40f), TextAnchor.MiddleLeft);
        T(row.transform, m.isDownloadable ? "downloadable" : "view only", 22,
            m.isDownloadable ? new Color(0.35f, 0.8f, 0.45f) : new Color(0.6f, 0.62f, 0.66f),
            new Vector2(40f, -20f), new Vector2(600f, 34f), TextAnchor.MiddleLeft);

        var b = row.AddComponent<Button>();
        b.targetGraphic = img;
        var uid = m.uid;
        b.onClick.AddListener(() => Net.I.StartCoroutine(Pull(uid)));

        if (m.thumbnails != null && m.thumbnails.images != null && m.thumbnails.images.Length > 0)
            Net.I.StartCoroutine(LoadThumb(m.thumbnails.images[0].url, ti));
        return row;
    }

    static IEnumerator LoadThumb(string url, Image target)
    {
        using (var req = UnityWebRequestTexture.GetTexture(url))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) yield break;
            var tex = DownloadHandlerTexture.GetContent(req);
            if (tex != null && target != null)
                target.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }
    }

    static IEnumerator Pull(string uid)
    {
        status.text = "Fetching model...";
        string msg = null;
        yield return Sketchfab.DownloadAndImport(uid, m => msg = m);
        status.text = msg;
    }

    static Text T(Transform parent, string s, int size, Color c, Vector2 pos, Vector2 box, TextAnchor a = TextAnchor.MiddleCenter)
    {
        var go = new GameObject("T", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = box;
        rt.anchoredPosition = pos;
        var t = go.AddComponent<Text>();
        t.font = font;
        t.text = s;
        t.fontSize = size;
        t.color = c;
        t.alignment = a;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        return t;
    }

    static Button B(Transform parent, string label, Vector2 pos, Vector2 size, Action onClick)
    {
        var go = new GameObject("B", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        var img = go.AddComponent<Image>();
        img.color = new Color(0.18f, 0.19f, 0.22f, 1f);
        var b = go.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(() => onClick());
        T(go.transform, label, 28, Color.white, Vector2.zero, size, TextAnchor.MiddleCenter);
        return b;
    }

    static InputField Field(Transform parent, string placeholder, Vector2 pos, Vector2 size, bool password)
    {
        var go = new GameObject("Field", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        var img = go.AddComponent<Image>();
        img.color = new Color(0.15f, 0.16f, 0.18f, 1f);
        var f = go.AddComponent<InputField>();

        var textGo = new GameObject("Text", typeof(RectTransform));
        textGo.transform.SetParent(go.transform, false);
        var trt = (RectTransform)textGo.transform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(16f, 6f); trt.offsetMax = new Vector2(-16f, -6f);
        var text = textGo.AddComponent<Text>();
        text.font = font;
        text.fontSize = 26;
        text.color = Color.white;
        text.supportRichText = false;

        var phGo = new GameObject("Placeholder", typeof(RectTransform));
        phGo.transform.SetParent(go.transform, false);
        var prt = (RectTransform)phGo.transform;
        prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
        prt.offsetMin = new Vector2(16f, 6f); prt.offsetMax = new Vector2(-16f, -6f);
        var ph = phGo.AddComponent<Text>();
        ph.font = font;
        ph.fontSize = 26;
        ph.color = new Color(0.5f, 0.52f, 0.56f);
        ph.text = placeholder;
        ph.alignment = TextAnchor.MiddleLeft;

        f.textComponent = text;
        f.placeholder = ph;
        f.targetGraphic = img;
        f.contentType = password ? InputField.ContentType.Password : InputField.ContentType.Standard;
        return f;
    }
}
