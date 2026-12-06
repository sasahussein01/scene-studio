using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

// Asset browser: Poly Haven textures and grab3d GLB models, with a disk cache.
[Serializable] class G3Name { public string en; }
[Serializable] class G3Media { public string og; }
[Serializable] class G3File { public string format; public string variant; public long bytes; public string url; }
[Serializable] class G3Model { public string slug; public G3Name name; public string tier; public G3Media media; public G3File[] files; }
[Serializable] class G3Doc { public G3Model[] models; }

public class AssetItem
{
    public string id, name, url, thumbUrl;
    public long size;
}

public static class AssetCache
{
    public static string Dir { get { var d = Path.Combine(Io.Root, "cache"); Directory.CreateDirectory(d); return d; } }
    public static string Sub(string s) { var d = Path.Combine(Dir, s); Directory.CreateDirectory(d); return d; }
    public static string Catalog(int kind) { return Path.Combine(Dir, kind == 0 ? "tex_catalog.txt" : "models_catalog.txt"); }
    public static string Thumb(int kind, string id) { return Path.Combine(Sub("thumbs"), (kind == 0 ? "t_" : "m_") + id + ".img"); }
    public static string File_(int kind, string id) { return Path.Combine(Sub(kind == 0 ? "textures" : "models"), id + (kind == 0 ? ".jpg" : ".glb")); }

    public static List<AssetItem> Load(int kind)
    {
        var list = new List<AssetItem>();
        var f = Catalog(kind);
        if (!File.Exists(f)) return list;
        foreach (var line in File.ReadAllLines(f))
        {
            var p = line.Split('|');
            if (p.Length < 5) continue;
            long sz; long.TryParse(p[2], out sz);
            list.Add(new AssetItem { id = p[0], name = p[1], size = sz, url = p[3], thumbUrl = p[4] });
        }
        return list;
    }

    public static void Save(int kind, List<AssetItem> l)
    {
        var lines = new List<string>();
        foreach (var a in l) lines.Add(a.id + "|" + a.name.Replace("|", " ") + "|" + a.size + "|" + a.url + "|" + a.thumbUrl);
        File.WriteAllLines(Catalog(kind), lines.ToArray());
    }

    public static long Bytes()
    {
        long t = 0;
        foreach (var f in Directory.GetFiles(Dir, "*", SearchOption.AllDirectories)) t += new FileInfo(f).Length;
        return t;
    }

    public static void Clear()
    {
        foreach (var s in new[] { "thumbs", "textures", "models" })
        {
            var d = Path.Combine(Dir, s);
            if (Directory.Exists(d)) Directory.Delete(d, true);
        }
    }

    public static string Size(long b)
    {
        if (b >= 1048576) return (b / 1048576f).ToString("0.0") + " MB";
        if (b >= 1024) return (b / 1024) + " KB";
        return b + " B";
    }
}

public partial class UI
{
    GameObject assetPage;
    RectTransform assetGrid;
    Text assetCacheLabel, assetStatus;
    int assetKind;
    int assetPageIdx;
    List<AssetItem> assetItems = new List<AssetItem>();
    readonly Dictionary<string, Sprite> thumbSprites = new Dictionary<string, Sprite>();
    Button tabTex, tabMod;

    void BuildAssetPage()
    {
        var img = RoundPanel(editorPage.transform, Vector2.zero, new Vector2(1600f, 720f), new Color(0.11f, 0.11f, 0.11f, 1f), 0);
        assetPage = img.gameObject;
        img.transform.SetAsLastSibling();
        IconBtn(img.transform, new Vector2(-696f, 317f), 44f, "chevron_back", () => SheetSet(assetPage, false), false, 12, 0.78f);
        tabTex = Btn(img.transform, "Textures", new Vector2(-520f, 317f), new Vector2(190f, 52f), Panel3, () => OpenAssets(0), 22, null, 14);
        tabMod = Btn(img.transform, "Models", new Vector2(-310f, 317f), new Vector2(190f, 52f), Panel2, () => OpenAssets(1), 22, null, 14);
        assetCacheLabel = Label(img.transform, "", 18, TextDim, new Vector2(400f, 317f), new Vector2(360f, 30f), TextAnchor.MiddleRight);
        Btn(img.transform, "Clear cache", new Vector2(680f, 317f), new Vector2(180f, 48f), Panel2, () => { AssetCache.Clear(); thumbSprites.Clear(); Toast("Cache cleared"); RefreshAssets(); }, 18, null, 12);
        assetStatus = Label(img.transform, "", 18, TextDim, new Vector2(0f, -334f), new Vector2(900f, 30f));
        Btn(img.transform, "Prev", new Vector2(-640f, -334f), new Vector2(110f, 44f), Panel2, () => { assetPageIdx = Mathf.Max(0, assetPageIdx - 1); RefreshAssets(); }, 18, null, 12);
        Btn(img.transform, "Next", new Vector2(640f, -334f), new Vector2(110f, 44f), Panel2, () => { assetPageIdx++; RefreshAssets(); }, 18, null, 12);
        var holder = Rect(img.transform, "Grid", new Vector2(0f, -10f), new Vector2(1500f, 600f));
        assetGrid = holder;
        assetPage.SetActive(false);
    }

    public void OpenAssets(int kind)
    {
        if (assetPage == null) BuildAssetPage();
        assetKind = kind;
        assetPageIdx = 0;
        assetPage.SetActive(true);
        assetPage.transform.SetAsLastSibling();
        if (fileSheet != null) fileSheet.SetActive(false);
        assetItems = AssetCache.Load(kind);
        RefreshAssets();
        if (Application.isPlaying) Net.I.StartCoroutine(LoadCatalog(kind));
    }

    IEnumerator LoadCatalog(int kind)
    {
        assetStatus.text = "Loading...";
        var list = new List<AssetItem>();
        if (kind == 0)
        {
            using (var req = UnityWebRequest.Get("https://api.polyhaven.com/assets?t=textures"))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { assetStatus.text = "Offline. Showing cached items."; yield break; }
                var txt = req.downloadHandler.text;
                foreach (Match m in Regex.Matches(txt, "\"([a-z0-9_]+)\":\\{\"type\":1,.*?\"name\":\"([^\"]+)\""))
                {
                    list.Add(new AssetItem { id = m.Groups[1].Value, name = m.Groups[2].Value, url = "", size = 0,
                        thumbUrl = "https://cdn.polyhaven.com/asset_img/thumbs/" + m.Groups[1].Value + ".png?height=256" });
                    if (list.Count >= 120) break;
                }
            }
        }
        else
        {
            using (var req = UnityWebRequest.Get("https://grab3d.com/api/v1/models.json"))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { assetStatus.text = "Offline. Showing cached items."; yield break; }
                G3Doc doc = null;
                try { doc = JsonUtility.FromJson<G3Doc>(req.downloadHandler.text); } catch { }
                if (doc == null || doc.models == null) { assetStatus.text = "Could not read the model list."; yield break; }
                foreach (var m in doc.models)
                {
                    if (m.tier != "lightweight" || m.files == null) continue;
                    foreach (var f in m.files)
                        if (f.format == "glb" && f.bytes > 0 && f.bytes < 6000000)
                        {
                            list.Add(new AssetItem { id = m.slug, name = m.name != null ? m.name.en : m.slug, url = f.url, size = f.bytes,
                                thumbUrl = m.media != null ? m.media.og : "" });
                            break;
                        }
                    if (list.Count >= 120) break;
                }
            }
        }
        // keep sizes already known
        var old = new Dictionary<string, AssetItem>();
        foreach (var a in assetItems) old[a.id] = a;
        foreach (var a in list) if (old.ContainsKey(a.id) && old[a.id].size > 0 && a.size == 0) { a.size = old[a.id].size; a.url = old[a.id].url; }
        assetItems = list;
        AssetCache.Save(kind, list);
        assetStatus.text = "";
        RefreshAssets();
    }

    IEnumerator LoadTexInfo(AssetItem a)
    {
        using (var req = UnityWebRequest.Get("https://api.polyhaven.com/files/" + a.id))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) yield break;
            var m = Regex.Match(req.downloadHandler.text, "\"Diffuse\":\\{.*?\"1k\":\\{\"jpg\":\\{\"size\":(\\d+),\"md5\":\"[^\"]*\",\"url\":\"([^\"]+)\"");
            if (!m.Success) yield break;
            a.size = long.Parse(m.Groups[1].Value); a.url = m.Groups[2].Value;
            AssetCache.Save(0, assetItems);
            if (assetPage.activeSelf && assetKind == 0) RefreshAssets();
        }
    }

    IEnumerator LoadThumb(AssetItem a, int kind)
    {
        if (string.IsNullOrEmpty(a.thumbUrl)) yield break;
        using (var req = UnityWebRequest.Get(a.thumbUrl))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) yield break;
            File.WriteAllBytes(AssetCache.Thumb(kind, a.id), req.downloadHandler.data);
            if (assetPage.activeSelf && assetKind == kind) RefreshAssets();
        }
    }

    IEnumerator DownloadAsset(AssetItem a, int kind)
    {
        if (string.IsNullOrEmpty(a.url)) { Toast("Size not known yet, try again"); yield break; }
        Toast("Downloading " + a.name + "...");
        using (var req = UnityWebRequest.Get(a.url))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { Toast("Download failed (" + req.responseCode + ")"); yield break; }
            File.WriteAllBytes(AssetCache.File_(kind, a.id), req.downloadHandler.data);
        }
        Toast("Downloaded " + a.name + " (" + AssetCache.Size(a.size) + ")");
        if (assetPage.activeSelf) RefreshAssets();
    }

    Sprite ThumbSprite(int kind, string id)
    {
        var f = AssetCache.Thumb(kind, id);
        if (!File.Exists(f)) return null;
        Sprite s;
        if (thumbSprites.TryGetValue(f, out s)) return s;
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!t.LoadImage(File.ReadAllBytes(f))) return null;
        // grab3d images carry the title on the left half; keep only the model on the right
        var r = kind == 1 ? new UnityEngine.Rect(t.width * 0.5f, 0, t.width * 0.5f, t.height) : new UnityEngine.Rect(0, 0, t.width, t.height);
        s = Sprite.Create(t, r, new Vector2(0.5f, 0.5f));
        thumbSprites[f] = s;
        return s;
    }

    void RefreshAssets()
    {
        if (assetGrid == null) return;
        for (int i = assetGrid.childCount - 1; i >= 0; i--) Kill(assetGrid.GetChild(i).gameObject);
        tabTex.GetComponent<Image>().color = assetKind == 0 ? Panel3 : Panel2;
        tabMod.GetComponent<Image>().color = assetKind == 1 ? Panel3 : Panel2;
        assetCacheLabel.text = "Cache " + AssetCache.Size(AssetCache.Bytes());
        float ch = ((RectTransform)canvas.transform).rect.height;
        int rows = Mathf.Clamp(Mathf.FloorToInt((ch - 150f) / 285f), 1, 3);
        int cols = 6;
        float gy0 = (rows - 1) * 150f;
        int per = cols * rows;
        int maxPage = Mathf.Max(0, (assetItems.Count - 1) / per);
        assetPageIdx = Mathf.Clamp(assetPageIdx, 0, maxPage);
        if (assetItems.Count == 0) { Label(assetGrid, assetKind == 0 ? "Loading textures from Poly Haven..." : "Loading models from grab3d...", 22, TextDim, Vector2.zero, new Vector2(800f, 40f)); return; }
        for (int i = 0; i < per; i++)
        {
            int idx = assetPageIdx * per + i;
            if (idx >= assetItems.Count) break;
            var a = assetItems[idx];
            int kind = assetKind;
            float x = -625f + (i % cols) * 250f;
            float y = gy0 - (i / cols) * 300f;
            var card = RoundPanel(assetGrid, new Vector2(x, y), new Vector2(232f, 280f), Panel2, 14);
            var th = Rect(card.transform, "Thumb", new Vector2(0f, 52f), new Vector2(208f, 160f));
            var ti = th.gameObject.AddComponent<Image>();
            var sp = ThumbSprite(kind, a.id);
            if (sp != null) { ti.sprite = sp; ti.color = Color.white; ti.preserveAspect = true; }
            else
            {
                ti.color = Panel3;
                if (Application.isPlaying && !File.Exists(AssetCache.Thumb(kind, a.id))) Net.I.StartCoroutine(LoadThumb(a, kind));
            }
            bool have = File.Exists(AssetCache.File_(kind, a.id));
            Label(card.transform, a.name, 18, Ink, new Vector2(0f, -66f), new Vector2(216f, 26f));
            if (a.size == 0 && kind == 0 && Application.isPlaying) Net.I.StartCoroutine(LoadTexInfo(a));
            if (a.size > 0) Label(card.transform, AssetCache.Size(a.size), 17, new Color(0.78f, 0.78f, 0.78f, 1f), new Vector2(0f, -92f), new Vector2(216f, 22f));
            else RoundPanel(card.transform, new Vector2(0f, -92f), new Vector2(70f, 10f), Panel3, 5);
            if (have)
            {
                var badge = RoundPanel(card.transform, new Vector2(0f, -122f), new Vector2(196f, 36f), new Color(0.16f, 0.42f, 0.22f, 1f), 10);
                Label(badge.transform, "\u2713 Downloaded", 17, Color.white, Vector2.zero, new Vector2(190f, 30f));
                var tap = th.gameObject.AddComponent<Button>();
                tap.targetGraphic = ti;
                var item = a;
                tap.onClick.AddListener(() => UseAsset(item, kind));
            }
            else
            {
                var item = a;
                Btn(card.transform, "Download", new Vector2(0f, -122f), new Vector2(196f, 36f), Blue, () => { if (Application.isPlaying) Net.I.StartCoroutine(DownloadAsset(item, kind)); }, 17, null, 10);
            }
        }
        assetStatus.text = "Page " + (assetPageIdx + 1) + " of " + (maxPage + 1) + "   " + assetItems.Count + " items";
    }

    void UseAsset(AssetItem a, int kind)
    {
        var path = AssetCache.File_(kind, a.id);
        if (!File.Exists(path)) return;
        if (kind == 0)
        {
            if (matTarget == null) { Toast("Select an object first"); return; }
            PushUndo();
            matTarget.SetTexture(path);
            BindMaterial(matTarget);
            Toast("Texture applied");
            SheetSet(assetPage, false);
        }
        else
        {
            Toast("Importing...");
            ImportAsync(path);
            SheetSet(assetPage, false);
        }
    }
}
