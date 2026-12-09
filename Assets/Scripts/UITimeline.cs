using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Timeline for an imported model's clips: clip chips, play/pause, scrub slider, time.
public partial class UI
{
    public static UI Inst;
    GameObject timelineSheet;
    Slider tlSlider;
    Text tlTime, tlPlayLabel, tlEmpty;
    RectTransform tlChips;
    readonly List<Image> tlChipBg = new List<Image>();
    bool tlSettingSlider;
    GameObject bonePanel, boneControls, boneTag;
    Text boneTitle, boneTagText, boneHint;
    Slider[] boneSl = new Slider[3];
    Text[] boneSlVal = new Text[3];
    Image boneRotBtn, boneMoveBtn;
    int boneMode; // 0 rotate, 1 move
    bool boneSetting;
    Vector3 moveBase;
    float moveRange = 0.1f;
    float lastTlTime = -1f;
    readonly List<GameObject> tlTicks = new List<GameObject>();

    static float Wrap180(float a) { a %= 360f; if (a > 180f) a -= 360f; if (a < -180f) a += 360f; return a; }

    void BuildBonePanel()
    {
        var img = RoundPanel(editorPage.transform, new Vector2(505f, 50f), new Vector2(390f, 280f), new Color(0.122f, 0.122f, 0.122f, 0.96f), 18);
        bonePanel = img.gameObject;
        boneTitle = Label(img.transform, "Tap a joint to pick a bone", 24, Ink, new Vector2(0f, 112f), new Vector2(370f, 36f));
        boneControls = Rect(img.transform, "Controls", Vector2.zero, new Vector2(390f, 280f)).gameObject;
        var c = boneControls.transform;
        boneRotBtn = Btn(c, "Rotate", new Vector2(-125f, 62f), new Vector2(118f, 44f), Accent, () => SetBoneMode(0), 20, null, 12).GetComponent<Image>();
        boneMoveBtn = Btn(c, "Move", new Vector2(0f, 62f), new Vector2(118f, 44f), Panel3, () => SetBoneMode(1), 20, null, 12).GetComponent<Image>();
        Btn(c, "Reset", new Vector2(125f, 62f), new Vector2(118f, 44f), Panel3, () =>
        {
            var r = RigView.Current; if (r == null || r.SelectedBone == null) return;
            r.Sample(); RefreshBonePanel();
        }, 20, null, 12);
        string[] ax = { "X", "Y", "Z" };
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            float y = 14f - i * 44f;
            Label(c, ax[i], 22, TextDim, new Vector2(-170f, y), new Vector2(30f, 30f));
            boneSl[i] = Slider(c, new Vector2(-20f, y), new Vector2(220f, 34f), -180f, 180f, 0f, v => OnBoneSlider());
            boneSlVal[i] = Label(c, "0", 19, Ink, new Vector2(150f, y), new Vector2(80f, 30f));
        }
        Btn(c, "Set key", new Vector2(-125f, -116f), new Vector2(118f, 48f), Blue, () =>
        {
            var r = RigView.Current; if (r == null || r.SelectedBone == null) return;
            if (!r.IsAuthored) { Toast("Switch to My clip to set keys"); return; }
            r.SetKey(r.selected); Toast("Key set on " + r.SelectedName);
        }, 20, null, 12);
        Btn(c, "Key all", new Vector2(0f, -116f), new Vector2(118f, 48f), Panel3, () =>
        {
            var r = RigView.Current; if (r == null) return;
            if (!r.IsAuthored) { Toast("Switch to My clip to set keys"); return; }
            r.SetKeyAll(); Toast("Keyed all bones at " + r.time.ToString("0.00") + " s");
        }, 20, null, 12);
        Btn(c, "Del key", new Vector2(125f, -116f), new Vector2(118f, 48f), Panel3, () =>
        {
            var r = RigView.Current; if (r == null || r.SelectedBone == null) return;
            Toast(r.DeleteKey(r.selected) ? "Key deleted" : "No key at this time");
        }, 20, null, 12);
        // name tag that sits next to the active joint
        var tag = RoundPanel(editorPage.transform, Vector2.zero, new Vector2(220f, 40f), new Color(0.05f, 0.05f, 0.05f, 0.92f), 12);
        boneTag = tag.gameObject;
        boneTagText = Label(tag.transform, "", 22, new Color(0.25f, 1f, 0.45f), Vector2.zero, new Vector2(210f, 36f));
        boneTag.SetActive(false);
        bonePanel.SetActive(false);
    }

    void SetBoneMode(int m)
    {
        boneMode = m;
        boneRotBtn.color = m == 0 ? Accent : Panel3;
        boneMoveBtn.color = m == 1 ? Accent : Panel3;
        RefreshBonePanel();
    }

    void OnBoneSlider()
    {
        if (boneSetting) return;
        var r = RigView.Current; if (r == null || r.SelectedBone == null) return;
        var b = r.SelectedBone;
        if (boneMode == 0)
        {
            b.localRotation = Quaternion.Euler(boneSl[0].value, boneSl[1].value, boneSl[2].value);
            for (int i = 0; i < 3; i++) boneSlVal[i].text = Mathf.RoundToInt(boneSl[i].value) + "\u00b0";
        }
        else
        {
            b.localPosition = moveBase + new Vector3(boneSl[0].value, boneSl[1].value, boneSl[2].value) / 180f * moveRange;
            for (int i = 0; i < 3; i++) boneSlVal[i].text = (boneSl[i].value / 180f * moveRange).ToString("0.00");
        }
        r.Refresh();
    }

    public void RefreshBonePanel()
    {
        var r = RigView.Current;
        if (bonePanel == null || r == null) return;
        bool has = r.SelectedBone != null;
        boneControls.SetActive(has);
        boneTitle.text = has ? r.SelectedName : "Tap a joint to pick a bone";
        boneTitle.color = has ? new Color(0.25f, 1f, 0.45f) : TextDim;
        boneTitle.rectTransform.anchoredPosition = new Vector2(0f, has ? 112f : 0f);
        if (has)
        {
            var b = r.SelectedBone;
            boneSetting = true;
            if (boneMode == 0)
            {
                var e = b.localEulerAngles;
                float[] v = { Wrap180(e.x), Wrap180(e.y), Wrap180(e.z) };
                for (int i = 0; i < 3; i++) { boneSl[i].SetValueWithoutNotify(v[i]); boneSlVal[i].text = Mathf.RoundToInt(v[i]) + "\u00b0"; }
            }
            else
            {
                moveBase = b.localPosition;
                float ps = b.parent != null ? Mathf.Max(0.0001f, b.parent.lossyScale.x) : 1f;
                moveRange = 0.3f / ps;
                for (int i = 0; i < 3; i++) { boneSl[i].SetValueWithoutNotify(0f); boneSlVal[i].text = "0.00"; }
            }
            boneSetting = false;
        }
        RefreshTicks();
    }

    void RefreshTicks()
    {
        foreach (var t in tlTicks) if (t != null) Kill(t);
        tlTicks.Clear();
        var r = RigView.Current;
        if (r == null || timelineSheet == null || !r.IsAuthored || r.selected < 0) return;
        RigView.BoneKeys k; if (!r.keys.TryGetValue(r.selected, out k)) return;
        foreach (var kt in k.t)
        {
            var rt = Rect(timelineSheet.transform, "Tick", new Vector2(-420f + kt / r.Length * 980f, -28f), new Vector2(10f, 30f));
            var im = rt.gameObject.AddComponent<Image>();
            im.color = new Color(1f, 0.78f, 0.2f); im.raycastTarget = false;
            tlTicks.Add(rt.gameObject);
        }
    }

    void UpdateBoneTag()
    {
        var r = RigView.Current;
        bool on = boneTag != null && bonePanel != null && bonePanel.activeSelf && r != null && r.SelectedBone != null && RigView.Show;
        if (boneTag == null) return;
        if (!on) { boneTag.SetActive(false); return; }
        var cam = Camera.main != null ? Camera.main : App.I.cam;
        var sp = cam.WorldToScreenPoint(r.SelectedBone.position);
        var canvas = editorPage.GetComponentInParent<Canvas>();
        var ucam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 lp;
        if (sp.z <= 0f || !RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)editorPage.transform, new Vector2(sp.x, sp.y), ucam, out lp)) { boneTag.SetActive(false); return; }
        boneTagText.text = r.SelectedName;
        var rt = (RectTransform)boneTag.transform;
        rt.sizeDelta = new Vector2(Mathf.Max(90f, 14f * r.SelectedName.Length + 30f), 40f);
        boneTagText.rectTransform.sizeDelta = rt.sizeDelta;
        rt.anchoredPosition = lp + new Vector2(0f, 44f);
        boneTag.SetActive(true);
        boneTag.transform.SetAsLastSibling();
    }

    void BuildTimeline()
    {
        Inst = this;
        var img = RoundPanel(editorPage.transform, new Vector2(100f, -180f), new Vector2(1400f, 150f), new Color(0.122f, 0.122f, 0.122f, 0.96f), 18);
        timelineSheet = img.gameObject;
        img.transform.SetAsLastSibling();
        tlChips = Rect(img.transform, "Chips", new Vector2(0f, 40f), new Vector2(1340f, 54f));
        Btn(img.transform, "Play", new Vector2(-600f, -28f), new Vector2(130f, 56f), Blue, () =>
        {
            if (RigView.Current == null) return;
            RigView.Current.TogglePlay();
        }, 22, null, 14);
        tlPlayLabel = null;
        tlSlider = Slider(img.transform, new Vector2(70f, -28f), new Vector2(980f, 34f), 0f, 1f, 0f, v =>
        {
            if (tlSettingSlider || RigView.Current == null) return;
            RigView.Current.playing = false;
            RigView.Current.Seek(v * RigView.Current.Length);
        });
        tlTime = Label(img.transform, "0.00 / 0.00 s", 20, Ink, new Vector2(-170f - 330f + 1030f, -28f), new Vector2(200f, 30f));
        tlTime.rectTransform.anchoredPosition = new Vector2(610f, -28f);
        tlEmpty = Label(img.transform, "This model has no animation clips.", 20, TextDim, new Vector2(0f, -28f), new Vector2(600f, 30f));
        timelineSheet.SetActive(false);
    }

    void LateUpdate()
    {
        var r = RigView.Current;
        if (timelineSheet != null && timelineSheet.activeSelf && r != null && tlSlider != null)
        {
            tlSettingSlider = true;
            tlSlider.SetValueWithoutNotify(r.time / r.Length);
            tlSettingSlider = false;
            tlTime.text = r.time.ToString("0.00") + " / " + r.Length.ToString("0.00") + " s";
            for (int k = 0; k < tlChipBg.Count; k++) tlChipBg[k].color = k == r.cur ? Accent : Panel3;
        }
        if (r != null && timelineSheet != null && timelineSheet.activeSelf && bonePanel != null && (r.playing || Mathf.Abs(r.time - lastTlTime) > 0.0001f))
        {
            lastTlTime = r.time;
            RefreshBonePanel();
        }
        UpdateBoneTag();
        CamTick();
        AnimTick();
        // play button caption follows state
        if (timelineSheet != null && timelineSheet.activeSelf && r != null)
        {
            foreach (var t in timelineSheet.GetComponentsInChildren<Text>())
                if (t.text == "Play" || t.text == "Pause") t.text = r.playing ? "Pause" : "Play";
        }
    }

    public void ShowTimeline(RigView r, bool show)
    {
        if (timelineSheet == null) BuildTimeline();
        if (!show || r == null) { timelineSheet.SetActive(false); if (bonePanel != null) bonePanel.SetActive(false); if (boneTag != null) boneTag.SetActive(false); return; }
        for (int i = tlChips.childCount - 1; i >= 0; i--) Kill(tlChips.GetChild(i).gameObject);
        tlChipBg.Clear();
        tlEmpty.gameObject.SetActive(false);
        float x = -660f;
        for (int i = 0; i <= r.clips.Count; i++)
        {
            int idx = i;
            string nm = i == r.clips.Count ? "My clip" : (string.IsNullOrEmpty(r.clips[i].name) ? "Clip " + (i + 1) : r.clips[i].name);
            var b = Btn(tlChips, nm, new Vector2(x + 90f, 0f), new Vector2(180f, 46f), Panel3, () =>
            {
                r.SelectClip(idx);
                for (int k = 0; k < tlChipBg.Count; k++) tlChipBg[k].color = k == idx ? Accent : Panel3;
            }, 19, null, 12);
            tlChipBg.Add(b.GetComponent<Image>());
            x += 190f;
        }
        for (int k = 0; k < tlChipBg.Count; k++) tlChipBg[k].color = k == r.cur ? Accent : Panel3;
        timelineSheet.SetActive(true);
        timelineSheet.transform.SetAsLastSibling();
        if (bonePanel == null) BuildBonePanel();
        bonePanel.SetActive(true);
        bonePanel.transform.SetAsLastSibling();
        r.OnChanged = RefreshBonePanel;
        RefreshBonePanel();
    }
}
