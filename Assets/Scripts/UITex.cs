using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

// Textures, in one place and obvious: a library you can tap straight away, and the images already
// on the phone. Tapping either one puts it on the selected object's material and says so.
public partial class UI
{
    GameObject texSheet;
    RectTransform texDeviceRow;
    Text texHint;

    public void OpenTexSheet()
    {
        if (App.I.selected == null) { Toast("Select an object first, then pick its texture"); return; }
        if (texSheet == null) BuildTexSheet();
        SheetSet(texSheet, true);
        RefreshDeviceImages();
    }

    void BuildTexSheet()
    {
        var img = RoundPanel(editorPage.transform, new Vector2(0f, 0f), new Vector2(1360f, 600f), new Color(0.10f, 0.10f, 0.10f, 1f), 18);
        texSheet = img.gameObject;
        img.transform.SetAsLastSibling();
        Label(img.transform, "TEXTURES", 19, TextDim, new Vector2(-560f, 258f), new Vector2(260f, 30f), TextAnchor.MiddleLeft);
        Btn(img.transform, "Done", new Vector2(600f, 258f), new Vector2(96f, 40f), Panel3, () => SheetSet(texSheet, false), 17, null, 10);

        Label(img.transform, "Library", 18, Ink, new Vector2(-560f, 196f), new Vector2(300f, 28f), TextAnchor.MiddleLeft);
        Label(img.transform, "tap one to put it on the selected object", 15, Dim, new Vector2(-300f, 196f), new Vector2(420f, 28f), TextAnchor.MiddleLeft);
        for (int i = 0; i < TexLib.Names.Length; i++)
        {
            var nm = TexLib.Names[i];
            float x = -560f + (i % 4) * 288f;
            float y = 96f - (i / 4) * 150f;
            var card = RoundPanel(img.transform, new Vector2(x, y), new Vector2(262f, 132f), Panel2, 14);
            var b = card.gameObject.AddComponent<Button>();
            b.targetGraphic = card;
            var pic = Rect(card.transform, "Pic", new Vector2(-84f, 0f), new Vector2(84f, 84f));
            var pim = pic.gameObject.AddComponent<Image>();
            pim.sprite = TexLib.Thumb(nm);
            pim.raycastTarget = false;
            Label(card.transform, nm, 19, Ink, new Vector2(34f, 0f), new Vector2(150f, 30f));
            b.onClick.AddListener(() => ApplyTexPath(TexLib.SaveToDisk(nm), nm));
        }

        Label(img.transform, "On this device", 18, Ink, new Vector2(-560f, -134f), new Vector2(320f, 28f), TextAnchor.MiddleLeft);
        texHint = Label(img.transform, "", 15, Dim, new Vector2(180f, -134f), new Vector2(760f, 28f), TextAnchor.MiddleLeft);
        Btn(img.transform, "Allow photo access", new Vector2(560f, -134f), new Vector2(240f, 40f), Panel3, AskPhotoPermission, 15, null, 10).gameObject.name = "PermBtn";

        var row = Rect(img.transform, "DeviceRow", new Vector2(0f, -222f), new Vector2(1300f, 132f));
        var sr = row.gameObject.AddComponent<ScrollRect>();
        var inner = Rect(row, "Content", Vector2.zero, new Vector2(1300f, 132f));
        inner.anchorMin = new Vector2(0f, 0f); inner.anchorMax = new Vector2(0f, 1f); inner.pivot = new Vector2(0f, 0.5f);
        sr.content = inner; sr.horizontal = true; sr.vertical = false; sr.viewport = row;
        row.gameObject.AddComponent<RectMask2D>();
        texDeviceRow = inner;
        texSheet.SetActive(false);
    }

    void AskPhotoPermission()
    {
        if (Application.platform != RuntimePlatform.Android) { Toast("Photo access is only needed on the phone"); return; }
        try
        {
            string p = "android.permission.READ_EXTERNAL_STORAGE";
#if UNITY_ANDROID
            using (var v = new AndroidJavaClass("android.os.Build$VERSION"))
                if (v.GetStatic<int>("SDK_INT") >= 33) p = "android.permission.READ_MEDIA_IMAGES";
#endif
            UnityEngine.Android.Permission.RequestUserPermission(p);
            Toast("Asked Android for photo access. Say Allow, then reopen Textures");
        }
        catch (System.Exception e) { Toast("Could not ask for permission: " + e.Message); }
    }

    void RefreshDeviceImages()
    {
        if (texDeviceRow == null) return;
        for (int i = texDeviceRow.childCount - 1; i >= 0; i--) Kill(texDeviceRow.GetChild(i).gameObject);
        var files = new List<string>();
        foreach (var d in Io.BrowseDirs()) files.AddRange(Io.Files(d, ".png", ".jpg", ".jpeg"));
        bool android = Application.platform == RuntimePlatform.Android;
        bool granted = !android || UnityEngine.Android.Permission.HasUserAuthorizedPermission("android.permission.READ_MEDIA_IMAGES")
                                  || UnityEngine.Android.Permission.HasUserAuthorizedPermission("android.permission.READ_EXTERNAL_STORAGE");
        if (files.Count == 0)
        {
            texHint.text = android
                ? (granted ? "No images found in Pictures, DCIM or Download yet" : "Android has not given photo access yet")
                : "No images found in this machine's folders";
            return;
        }
        texHint.text = files.Count + (files.Count == 1 ? " image found" : " images found") + ", newest first";
        int shown = 0;
        for (int i = files.Count - 1; i >= 0 && shown < 20; i--, shown++)
        {
            var path = files[i];
            var card = RoundPanel(texDeviceRow, new Vector2(60f + shown * 150f, 0f), new Vector2(138f, 118f), Panel2, 12);
            var b = card.gameObject.AddComponent<Button>();
            b.targetGraphic = card;
            var pic = Rect(card.transform, "Pic", new Vector2(0f, 14f), new Vector2(96f, 72f));
            var pim = pic.gameObject.AddComponent<Image>();
            pim.raycastTarget = false;
            try
            {
                var t = new Texture2D(2, 2);
                t.LoadImage(File.ReadAllBytes(path));
                pim.sprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
            }
            catch { }
            var nm = Path.GetFileName(path);
            Label(card.transform, nm.Length > 16 ? nm.Substring(0, 15) + "." : nm, 12, Dim, new Vector2(0f, -44f), new Vector2(130f, 18f));
            b.onClick.AddListener(() => ApplyTexPath(path, Path.GetFileName(path)));
        }
        texDeviceRow.sizeDelta = new Vector2(60f + shown * 150f + 40f, 132f);
    }

    void ApplyTexPath(string path, string label)
    {
        var n = App.I.selected;
        if (n == null) { Toast("Select an object first, then pick its texture"); return; }
        PushUndo();
        n.SetTexture(path);
        App.ApplyMat(n);
        BindMaterial(n);
        RefreshUndo();
        Toast("Texture \"" + label + "\" applied to " + n.kind);
    }
}
