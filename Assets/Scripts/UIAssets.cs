using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

// Asset browser: Poly Haven textures and grab3d GLB models, with a disk cache.
[Serializable] class G3Name { public string en; }
[Serializable] class G3Media { public string og; }
[Serializable] class G3File { public string format; public string variant; public long bytes; public string url; }
[Serializable] class G3Model { public string slug; public G3Name name; public string tier; public G3Media media; public G3File[] files; }
[Serializable] class SfSz { public long size; }
[Serializable] class SfArch { public SfSz glb; }
[Serializable] class S2Model { public string uid; public string name; public bool isDownloadable; public SfThumbs thumbnails; public SfArch archives; }
[Serializable] class S2Page { public S2Model[] results; }
[Serializable] class SfMe { public string username; }
[Serializable] class G3Doc { public G3Model[] models; }

public class AssetItem
{
    public string id, name, url, thumbUrl;
    public string cat, src;   // category chip and which site it came from
    public long size;
}

public static class AssetCache
{
    public static string Dir { get { var d = Path.Combine(Io.Root, "cache"); Directory.CreateDirectory(d); return d; } }
    public static string Sub(string s) { var d = Path.Combine(Dir, s); Directory.CreateDirectory(d); return d; }
    public static string Catalog(int kind) { return Path.Combine(Dir, kind == 0 ? "tex_catalog.txt" : kind == 1 ? "models_catalog.txt" : kind == 3 ? "hdri_catalog.txt" : "sf_catalog.txt"); }
    public static string Thumb(int kind, string id) { return Path.Combine(Sub("thumbs"), (kind == 0 ? "t_" : kind == 1 ? "m_" : kind == 3 ? "h_" : "s_") + id + ".img"); }
    public static string File_(int kind, string id)
    {
        if (kind == 3) return Path.Combine(Sub("hdris"), id + ".hdr");
        return Path.Combine(Sub(kind == 0 ? "textures" : "models"), (kind == 2 ? "sf_" : "") + id + (kind == 0 ? ".jpg" : ".glb"));
    }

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
            list.Add(new AssetItem { id = p[0], name = p[1], size = sz, url = p[3], thumbUrl = p[4],
                cat = p.Length > 5 ? p[5] : "", src = p.Length > 6 ? p[6] : "" });
        }
        return list;
    }

    public static void Save(int kind, List<AssetItem> l)
    {
        var lines = new List<string>();
        foreach (var a in l) lines.Add(a.id + "|" + a.name.Replace("|", " ") + "|" + a.size + "|" + a.url + "|" + a.thumbUrl
            + "|" + (a.cat ?? "").Replace("|", " ") + "|" + (a.src ?? ""));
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
    RectTransform catRow;
    string catFilter = "All";
    Text assetCacheLabel, assetStatus;
    int assetKind;
    int assetPageIdx;
    List<AssetItem> assetItems = new List<AssetItem>();
    readonly Dictionary<string, Sprite> thumbSprites = new Dictionary<string, Sprite>();
    Button tabTex, tabMod, tabHd, tabSf, sfFreeBtn, sfTokenBtn;
    InputField sfSearch, sfTokenField;
    GameObject sfTokenPanel;
    Text sfTokenStatus;
    Button sfShowBtn;
    bool sfFree = true;
    string sfQuery = "";

    void BuildAssetPage()
    {
        var img = RoundPanel(editorPage.transform, Vector2.zero, new Vector2(1600f, 720f), new Color(0.11f, 0.11f, 0.11f, 1f), 0);
        assetPage = img.gameObject;
        img.transform.SetAsLastSibling();
        IconBtn(img.transform, new Vector2(-696f, 317f), 44f, "chevron_back", () => SheetSet(assetPage, false), false, 12, 0.78f);
        tabTex = Btn(img.transform, "Textures", new Vector2(-660f, 317f), new Vector2(160f, 52f), Panel3, () => OpenAssets(0), 21, null, 14);
        tabMod = Btn(img.transform, "Models", new Vector2(-490f, 317f), new Vector2(160f, 52f), Panel2, () => OpenAssets(1), 21, null, 14);
        tabHd = Btn(img.transform, "HDRIs", new Vector2(-320f, 317f), new Vector2(160f, 52f), Panel2, () => OpenAssets(3), 21, null, 14);
        tabSf = Btn(img.transform, "Sketchfab", new Vector2(-150f, 317f), new Vector2(160f, 52f), Panel2, () => OpenAssets(2), 21, null, 14);
        assetCacheLabel = Label(img.transform, "", 18, TextDim, new Vector2(470f, 317f), new Vector2(300f, 30f), TextAnchor.MiddleRight);
        var sfield = RoundPanel(img.transform, new Vector2(285f, 317f), new Vector2(370f, 52f), Panel2, 14);
        sfSearch = sfield.gameObject.AddComponent<InputField>();
        var stx = Rect(sfield.transform, "Text", new Vector2(0f, 0f), new Vector2(370f, 40f)).gameObject.AddComponent<Text>();
        stx.font = font; stx.fontSize = 20; stx.color = Ink; stx.alignment = TextAnchor.MiddleLeft; stx.supportRichText = false;
        var sph = Rect(sfield.transform, "Placeholder", new Vector2(0f, 0f), new Vector2(370f, 40f)).gameObject.AddComponent<Text>();
        sph.font = font; sph.fontSize = 20; sph.color = Dim; sph.text = "Search Sketchfab"; sph.alignment = TextAnchor.MiddleLeft;
        sfSearch.textComponent = stx; sfSearch.placeholder = sph;
        sfSearch.onEndEdit.AddListener(q => { sfQuery = q; if (assetKind == 2 && Application.isPlaying) Net.I.StartCoroutine(LoadCatalog(2)); });
        sfTokenBtn = Btn(img.transform, "Token", new Vector2(540f, 317f), new Vector2(100f, 48f), Panel2, ToggleSfToken, 18, null, 12);
        sfFreeBtn = Btn(img.transform, "Downloadable only: On", new Vector2(-380f, -334f), new Vector2(250f, 44f), Panel3, () => { sfFree = !sfFree; sfFreeBtn.GetComponentInChildren<Text>().text = "Downloadable only: " + (sfFree ? "On" : "Off"); if (Application.isPlaying) Net.I.StartCoroutine(LoadCatalog(2)); }, 17, null, 12);
        BuildSfTokenPanel(img.transform);
        Btn(img.transform, "Clear cache", new Vector2(700f, 317f), new Vector2(140f, 48f), Panel2, () => { AssetCache.Clear(); thumbSprites.Clear(); Toast("Cache cleared"); RefreshAssets(); }, 18, null, 12);
        catRow = Rect(img.transform, "Cats", new Vector2(300f, 317f), new Vector2(700f, 52f));
        assetStatus = Label(img.transform, "", 18, TextDim, new Vector2(-40f, -334f), new Vector2(820f, 30f));
        Btn(img.transform, "Retry", new Vector2(420f, -334f), new Vector2(110f, 44f), Panel2, () =>
        {
            if (Application.isPlaying) Net.I.StartCoroutine(LoadCatalog(assetKind));
        }, 18, null, 12);
        Btn(img.transform, "Prev", new Vector2(-640f, -334f), new Vector2(110f, 44f), Panel2, () => { assetPageIdx = Mathf.Max(0, assetPageIdx - 1); RefreshAssets(); }, 18, null, 12);
        Btn(img.transform, "Next", new Vector2(640f, -334f), new Vector2(110f, 44f), Panel2, () => { assetPageIdx++; RefreshAssets(); }, 18, null, 12);
        var holder = Rect(img.transform, "Grid", new Vector2(0f, -10f), new Vector2(1500f, 600f));
        assetGrid = holder;
        assetPage.SetActive(false);
    }

    void BuildSfTokenPanel(Transform parent)
    {
        var pn = RoundPanel(parent, new Vector2(0f, 235f), new Vector2(1300f, 120f), new Color(0.15f, 0.15f, 0.15f, 1f), 16);
        sfTokenPanel = pn.gameObject;
        Label(pn.transform, "Sketchfab API token (free account: sketchfab.com > Settings > Password & API)", 17, TextDim, new Vector2(-170f, 40f), new Vector2(900f, 24f), TextAnchor.MiddleLeft);
        var f = RoundPanel(pn.transform, new Vector2(-190f, -4f), new Vector2(860f, 46f), new Color(0.10f, 0.10f, 0.10f, 1f), 10);
        sfTokenField = f.gameObject.AddComponent<InputField>();
        var tt = Rect(f.transform, "Text", Vector2.zero, new Vector2(830f, 36f)).gameObject.AddComponent<Text>();
        tt.font = font; tt.fontSize = 18; tt.color = Ink; tt.alignment = TextAnchor.MiddleLeft; tt.supportRichText = false;
        sfTokenField.textComponent = tt;
        sfTokenField.contentType = InputField.ContentType.Password;
        sfTokenField.onEndEdit.AddListener(v => { Sketchfab.Token = v.Trim(); });
        Btn(pn.transform, "Save and check", new Vector2(430f, -4f), new Vector2(200f, 46f), Blue, () =>
        {
            Sketchfab.Token = sfTokenField.text.Trim();
            if (Application.isPlaying) Net.I.StartCoroutine(CheckSfToken());
        }, 18, null, 10);
        sfShowBtn = Btn(pn.transform, "Show", new Vector2(262f, -4f), new Vector2(90f, 46f), Panel3, () =>
        {
            bool hide = sfTokenField.contentType == InputField.ContentType.Password;
            sfTokenField.contentType = hide ? InputField.ContentType.Standard : InputField.ContentType.Password;
            sfTokenField.ForceLabelUpdate();
            sfShowBtn.GetComponentInChildren<Text>().text = hide ? "Hide" : "Show";
        }, 16, null, 8);
        sfTokenStatus = Label(pn.transform, "", 17, Ink, new Vector2(-170f, -42f), new Vector2(900f, 24f), TextAnchor.MiddleLeft);
        sfTokenPanel.SetActive(false);
    }

    void ToggleSfTokenForShot() { ToggleSfToken(); }

    void ToggleSfToken()
    {
        sfTokenPanel.SetActive(!sfTokenPanel.activeSelf);
        sfTokenPanel.transform.SetAsLastSibling();
        sfTokenField.text = Sketchfab.Token;
        sfTokenStatus.text = string.IsNullOrEmpty(Sketchfab.Token) ? "No token set. Browsing works without one. Downloading needs one." : "Token saved on this device and kept across restarts and updates. Tap Save and check to test it.";
    }

    IEnumerator CheckSfToken()
    {
        if (string.IsNullOrEmpty(Sketchfab.Token)) { sfTokenStatus.text = "Token cleared."; yield break; }
        sfTokenStatus.text = "Checking...";
        using (var req = UnityWebRequest.Get("https://api.sketchfab.com/v3/me"))
        {
            req.SetRequestHeader("Authorization", "Token " + Sketchfab.Token);
            yield return req.SendWebRequest();
            if (req.responseCode == 200)
            {
                string u = "";
                try { u = JsonUtility.FromJson<SfMe>(req.downloadHandler.text).username; } catch { }
                sfTokenStatus.text = "Token works" + (string.IsNullOrEmpty(u) ? "." : " (account " + u + ").");
            }
            else if (req.responseCode == 401 || req.responseCode == 403) sfTokenStatus.text = "Sketchfab rejected this token.";
            else sfTokenStatus.text = "Could not check (network or HTTP " + req.responseCode + ").";
        }
    }

    IEnumerator DownloadSketchfab(AssetItem a)
    {
        Toast("Asking Sketchfab for the download...");
        string glbUrl = null;
        using (var req = UnityWebRequest.Get("https://api.sketchfab.com/v3/models/" + a.id + "/download"))
        {
            req.SetRequestHeader("Authorization", "Token " + Sketchfab.Token);
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                Toast(req.responseCode == 401 || req.responseCode == 403 ? "Sketchfab rejected your token or this model" : "Download not available (HTTP " + req.responseCode + ")");
                yield break;
            }
            try { var d = JsonUtility.FromJson<SfDownload>(req.downloadHandler.text); if (d != null && d.glb != null) glbUrl = d.glb.url; } catch { }
        }
        if (string.IsNullOrEmpty(glbUrl)) { Toast("No GLB offered for this model"); yield break; }
        Toast("Downloading " + a.name + "...");
        using (var req = UnityWebRequest.Get(glbUrl))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { Toast("Download failed (" + req.responseCode + ")"); yield break; }
            File.WriteAllBytes(AssetCache.File_(2, a.id), req.downloadHandler.data);
        }
        Toast("Downloaded " + a.name);
        if (assetPage.activeSelf) RefreshAssets();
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
        if (sfTokenPanel != null && kind != 2) sfTokenPanel.SetActive(false);
        RefreshAssets();
        if (Application.isPlaying) Net.I.StartCoroutine(LoadCatalog(kind));
    }

    static string Rx(string s, string pattern) { var m = Regex.Match(s ?? "", pattern); return m.Success ? m.Groups[1].Value : ""; }

    // ambientCG answers with one big object of assets; split it so each asset can be read on its own
    static List<string> SplitAssets(string json)
    {
        var list = new List<string>();
        int i = 0;
        while (list.Count < 200)
        {
            int a = json.IndexOf("\"assetId\"", i);
            if (a < 0) break;
            int next = json.IndexOf("\"assetId\"", a + 8);
            list.Add(json.Substring(a, (next < 0 ? json.Length : next) - a));
            if (next < 0) break;
            i = next;
        }
        return list;
    }

    void AssetState(string msg, bool bad)
    {
        if (assetStatus != null) { assetStatus.text = msg; assetStatus.color = bad ? new Color(1f, 0.45f, 0.4f) : TextDim; }
        if (bad) Debug.LogError("ASSETS " + msg); else Debug.Log("ASSETS " + msg);
    }

    IEnumerator LoadCatalog(int kind)
    {
        AssetState("Loading " + (kind == 0 ? "textures from Poly Haven and ambientCG" : kind == 1 ? "models" : kind == 3 ? "HDRIs from Poly Haven" : "Sketchfab") + "...", false);
        var list = new List<AssetItem>();
        if (kind == 2)
        {
            string url = "https://api.sketchfab.com/v3/search?type=models&count=24&sort_by=-likeCount" + (sfFree ? "&downloadable=true" : "") + "&q=" + UnityWebRequest.EscapeURL(sfQuery);
            using (var req = UnityWebRequest.Get(url))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { AssetState("Sketchfab search failed: HTTP " + req.responseCode + " " + req.error + ". Showing cached items.", true); yield break; }
                S2Page pg = null;
                try { pg = JsonUtility.FromJson<S2Page>(req.downloadHandler.text); } catch { }
                if (pg == null || pg.results == null) { AssetState("Sketchfab replied but the results could not be read (" + req.downloadHandler.text.Length + " bytes).", true); yield break; }
                foreach (var m in pg.results)
                {
                    string th = "";
                    if (m.thumbnails != null && m.thumbnails.images != null)
                    {
                        int best = int.MaxValue;
                        foreach (var im in m.thumbnails.images) if (im.width >= 200 && im.width < best) { best = im.width; th = im.url; }
                        if (th == "" && m.thumbnails.images.Length > 0) th = m.thumbnails.images[0].url;
                    }
                    long sz = m.archives != null && m.archives.glb != null ? m.archives.glb.size : 0;
                    list.Add(new AssetItem { id = m.uid, name = m.name ?? m.uid, size = sz, url = "", thumbUrl = th });
                }
            }
            assetItems = list;
            AssetCache.Save(2, list);
            if (list.Count == 0) AssetState("Sketchfab returned no models for this search.", true);
            else AssetState(list.Count + " models", false);
            RefreshAssets();
            yield break;
        }
        if (kind == 0)
        {
            using (var req = UnityWebRequest.Get("https://api.polyhaven.com/assets?t=textures"))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { AssetState("Poly Haven failed: HTTP " + req.responseCode + " " + req.error + ". Showing cached items.", true); yield break; }
                var txt = req.downloadHandler.text;
                foreach (Match m in Regex.Matches(txt, "\"([a-z0-9_]+)\":\\{\"type\":1,.*?\"name\":\"([^\"]+)\""))
                {
                    list.Add(new AssetItem { id = m.Groups[1].Value, name = m.Groups[2].Value, url = "", size = 0,
                        thumbUrl = "https://cdn.polyhaven.com/asset_img/thumbs/" + m.Groups[1].Value + ".png?height=256" });
                    if (list.Count >= 120) break;
                }
            }
            // a second source, so one site being down does not empty the library. ambientCG ships a
            // zip per material, so the colour map has to be pulled out of it after the download.
            using (var req2 = UnityWebRequest.Get("https://ambientcg.com/api/v2/full_json?type=Material&limit=60&include=downloadData"))
            {
                yield return req2.SendWebRequest();
                if (req2.result == UnityWebRequest.Result.Success)
                {
                    int n = 0;
                    foreach (var block in SplitAssets(req2.downloadHandler.text))
                    {
                        string id = Rx(block, "\"assetId\"\\s*:\\s*\"([^\"]+)\"");
                        string nm = Rx(block, "\"displayName\"\\s*:\\s*\"([^\"]+)\"");
                        string zip = Rx(block, "\"fullDownloadPath\"\\s*:\\s*\"([^\"]*1K-JPG\\.zip)\"");
                        string cat = Rx(block, "\"displayCategory\"\\s*:\\s*\"([^\"]+)\"");
                        long sz = 0; long.TryParse(Rx(block, "\"size\"\\s*:\\s*(\\d+)"), out sz);
                        if (id == "" || zip == "") continue;
                        list.Add(new AssetItem { id = "acg_" + id, name = nm == "" ? id : nm, url = zip, size = sz,
                            thumbUrl = "https://acg-media.struffelproductions.com/file/ambientCG-Web/media/thumbnail/256-PNG/" + id + ".png",
                            cat = cat, src = "ambientcg" });
                        if (++n >= 60) break;
                    }
                }
                else AssetState("ambientCG failed: HTTP " + req2.responseCode + " " + req2.error + ". Poly Haven items still shown.", true);
            }
        }
        else if (kind == 3)
        {
            using (var req = UnityWebRequest.Get("https://api.polyhaven.com/assets?t=hdris"))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { AssetState("Poly Haven HDRIs failed: HTTP " + req.responseCode + " " + req.error + ". Showing cached items.", true); yield break; }
                foreach (Match m in Regex.Matches(req.downloadHandler.text, "\"([a-z0-9_]+)\":\\{\"type\":0,.*?\"name\":\"([^\"]+)\""))
                {
                    list.Add(new AssetItem { id = m.Groups[1].Value, name = m.Groups[2].Value, url = "", size = 0,
                        thumbUrl = "https://cdn.polyhaven.com/asset_img/thumbs/" + m.Groups[1].Value + ".png?height=256",
                        cat = "", src = "polyhaven" });
                    if (list.Count >= 60) break;
                }
            }
        }
        else
        {
            using (var req3 = UnityWebRequest.Get("https://api.polyhaven.com/assets?t=models"))
            {
                yield return req3.SendWebRequest();
                if (req3.result == UnityWebRequest.Result.Success)
                {
                    foreach (Match m in Regex.Matches(req3.downloadHandler.text, "\"([A-Za-z0-9_]+)\":\\{\"type\":2,.*?\"name\":\"([^\"]+)\""))
                    {
                        list.Add(new AssetItem { id = "ph_" + m.Groups[1].Value, name = m.Groups[2].Value, url = "", size = 0,
                            thumbUrl = "https://cdn.polyhaven.com/asset_img/thumbs/" + m.Groups[1].Value + ".png?height=256",
                            cat = "", src = "polyhaven" });
                        if (list.Count >= 40) break;
                    }
                }
            }
            using (var req = UnityWebRequest.Get("https://grab3d.com/api/v1/models.json"))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { AssetState("grab3d failed: HTTP " + req.responseCode + " " + req.error + ". Showing cached items.", true); yield break; }
                G3Doc doc = null;
                try { doc = JsonUtility.FromJson<G3Doc>(req.downloadHandler.text); } catch { }
                if (doc == null || doc.models == null) { AssetState("grab3d replied but the list could not be read (" + req.downloadHandler.text.Length + " bytes).", true); yield break; }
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
        if (list.Count == 0) AssetState("The server answered but returned no items. Retry, or check the connection.", true);
        else AssetState(list.Count + " items", false);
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

    IEnumerator LoadHdriInfo(AssetItem a)
    {
        using (var req = UnityWebRequest.Get("https://api.polyhaven.com/files/" + a.id))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) yield break;
            // a 1k tone-mapped jpg is small enough to download and load as a texture on a phone
            // Poly Haven lists only exr and hdr for skies, and the entry order is exr then hdr
            var m = Regex.Match(req.downloadHandler.text, "\"1k\":\\{\"exr\":\\{[^{}]*\\},\"hdr\":\\{\"url\":\"([^\"]+)\"");
            if (!m.Success) m = Regex.Match(req.downloadHandler.text, "\"1k\":\\{\"hdr\":\\{\"url\":\"([^\"]+)\"");
            if (!m.Success) { AssetState("Poly Haven did not list a 1k HDR for " + a.name, true); yield break; }
            a.url = m.Groups[1].Value;
            a.size = 0;
            AssetCache.Save(3, assetItems);
            if (assetPage.activeSelf && assetKind == 3) RefreshAssets();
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
            // a download that shows nothing until it lands reads as a hang on a slow connection,
            // so the status line reports percent and megabytes as they arrive
            var op = req.SendWebRequest();
            while (!op.isDone)
            {
                float p = req.downloadProgress;
                if (p < 0f) AssetState("Downloading " + a.name + " - waiting for the server", false);
                else AssetState("Downloading " + a.name + " - " + Mathf.RoundToInt(p * 100f) + "% of " +
                    AssetCache.Size(a.size > 0 ? a.size : (long)req.downloadedBytes), false);
                yield return null;
            }
            if (req.result != UnityWebRequest.Result.Success) { AssetState("Download of " + a.name + " failed: HTTP " + req.responseCode + " " + req.error, true); Toast("Download failed (" + req.responseCode + ")"); yield break; }
            var dest = AssetCache.File_(kind, a.id);
            if (a.url.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                // ambientCG packs a whole PBR set in the zip; the app only wants the colour map
                AssetState("Unpacking " + a.name + "...", false);
                string tmp = dest + ".zip";
                File.WriteAllBytes(tmp, req.downloadHandler.data);
                string picked = null;
                try
                {
                    using (var fs = File.OpenRead(tmp))
                    using (var zf = new ZipArchive(fs, ZipArchiveMode.Read))
                    {
                        ZipArchiveEntry best = null;
                        foreach (var e in zf.Entries)
                        {
                            var n = e.Name.ToLowerInvariant();
                            if (!(n.EndsWith(".jpg") || n.EndsWith(".png"))) continue;
                            if (n.Contains("_color") || n.Contains("_diffuse") || n.Contains("_albedo")) { best = e; break; }
                            bool other = n.Contains("_normal") || n.Contains("_rough") || n.Contains("_ambient") || n.Contains("_displacement") || n.Contains("_metal");
                            if (!other && best == null) best = e;
                        }
                        if (best != null)
                        {
                            using (var es = best.Open())
                            using (var outFs = File.Create(dest)) es.CopyTo(outFs);
                            picked = best.Name;
                        }
                    }
                }
                catch (Exception ex) { AssetState("Could not unpack " + a.name + ": " + ex.Message, true); }
                try { File.Delete(tmp); } catch { }
                if (picked == null) { Toast("No colour map inside " + a.name); yield break; }
                AssetState("Unpacked " + picked + " from " + a.name, false);
            }
            else File.WriteAllBytes(dest, req.downloadHandler.data);
        }
        Toast("Downloaded " + a.name + " (" + AssetCache.Size(a.size) + ")");
        if (assetPage.activeSelf) RefreshAssets();
        // a download that lands and then waits for a second tap is a dead end; take it straight into
        // the scene or onto the selected material, which is what the tap was for
        UseAsset(a, kind);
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
        tabHd.GetComponent<Image>().color = assetKind == 3 ? Panel3 : Panel2;
        tabSf.GetComponent<Image>().color = assetKind == 2 ? Panel3 : Panel2;
        sfSearch.gameObject.SetActive(assetKind == 2);
        sfTokenBtn.gameObject.SetActive(assetKind == 2);
        sfFreeBtn.gameObject.SetActive(assetKind == 2);
        assetCacheLabel.gameObject.SetActive(assetKind != 2);
        assetCacheLabel.text = "Cache " + AssetCache.Size(AssetCache.Bytes());
        if (catRow != null)
        {
            for (int i = catRow.childCount - 1; i >= 0; i--) Kill(catRow.GetChild(i).gameObject);
            var cats = new List<string>();
            foreach (var it in assetItems)
                if (!string.IsNullOrEmpty(it.cat) && !cats.Contains(it.cat) && cats.Count < 4) cats.Add(it.cat);
            if (cats.Count > 0)
            {
                cats.Insert(0, "All");
                for (int i = 0; i < cats.Count; i++)
                {
                    var c = cats[i];
                    Btn(catRow, c, new Vector2(-240f + i * 158f, 0f), new Vector2(150f, 44f), c == catFilter ? Panel3 : Panel2,
                        () => { catFilter = c; assetPageIdx = 0; RefreshAssets(); }, 16, null, 12);
                }
            }
        }
        // the grid shows the filtered set, so a chip actually narrows what he is browsing
        var shown = new List<AssetItem>();
        foreach (var it in assetItems) if (catFilter == "All" || it.cat == catFilter) shown.Add(it);
        float ch = ((RectTransform)canvas.transform).rect.height;
        int rows = Mathf.Clamp(Mathf.FloorToInt((ch - 150f) / 285f), 1, 3);
        int cols = 6;
        float gy0 = (rows - 1) * 150f;
        int per = cols * rows;
        int maxPage = Mathf.Max(0, (shown.Count - 1) / per);
        assetPageIdx = Mathf.Clamp(assetPageIdx, 0, maxPage);
        if (shown.Count == 0) { Label(assetGrid, assetStatus != null && assetStatus.text.Length > 0 ? assetStatus.text : "Nothing loaded yet.", 22, TextDim, Vector2.zero, new Vector2(1100f, 40f)); return; }
        for (int i = 0; i < per; i++)
        {
            int idx = assetPageIdx * per + i;
            if (idx >= shown.Count) break;
            var a = shown[idx];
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
            bool have = File.Exists(AssetCache.File_(kind, a.id)) || (a.src == "polyhaven" && kind == 1 && PolyModels.Cached(a.id) != null);
            Label(card.transform, a.name, 18, Ink, new Vector2(0f, -66f), new Vector2(216f, 26f));
            if (a.size == 0 && kind == 0 && Application.isPlaying) Net.I.StartCoroutine(LoadTexInfo(a));
            if (a.size == 0 && kind == 3 && Application.isPlaying) Net.I.StartCoroutine(LoadHdriInfo(a));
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
                Btn(card.transform, "Download", new Vector2(0f, -122f), new Vector2(196f, 36f), Blue, () =>
                {
                    if (!Application.isPlaying) return;
                    if (kind == 2)
                    {
                        if (string.IsNullOrEmpty(Sketchfab.Token))
                        {
                            Toast("Sketchfab downloads need a free account token. Tap Token.");
                            if (!sfTokenPanel.activeSelf) ToggleSfToken();
                            return;
                        }
                        Net.I.StartCoroutine(DownloadSketchfab(item));
                    }
                    else if (kind == 1 && item.src == "polyhaven")
                        Net.I.StartCoroutine(PolyModels.Fetch(item.id.Substring(3), item.name,
                            msg => AssetState(msg, false),
                            path => { if (path != null && File.Exists(path)) { AssetState("Model ready", false); UseAsset(item, kind); } else { AssetState(path ?? "Model download failed", true); Toast(path ?? "Model download failed"); } }));
                    else Net.I.StartCoroutine(DownloadAsset(item, kind));
                }, 17, null, 10);
            }
        }
        assetStatus.text = "Page " + (assetPageIdx + 1) + " of " + (maxPage + 1) + "   " + shown.Count + " items" + (catFilter == "All" ? "" : " in " + catFilter);
    }

    void UseAsset(AssetItem a, int kind)
    {
        var path = a.src == "polyhaven" && kind == 1 ? (PolyModels.Cached(a.id) ?? AssetCache.File_(kind, a.id)) : AssetCache.File_(kind, a.id);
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
        else if (kind == 3)
        {
            string hdrErr;
            var t = HdrFile.Load(File.ReadAllBytes(path), out hdrErr);
            if (t == null) { Toast("That HDR could not be read: " + hdrErr); return; }
            var sh = Shader.Find("Skybox/Panoramic");
            if (sh == null) { Toast("The skybox shader is missing from this build"); return; }
            PushUndo();
            var m = new Material(sh);
            m.SetTexture("_MainTex", t);
            m.SetFloat("_Mapping", 1f);
            m.SetFloat("_Exposure", 1f);
            RenderSettings.skybox = m;
            Toast("Sky applied: " + a.name);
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
