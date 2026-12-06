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
        if (!show || r == null) { timelineSheet.SetActive(false); return; }
        for (int i = tlChips.childCount - 1; i >= 0; i--) Kill(tlChips.GetChild(i).gameObject);
        tlChipBg.Clear();
        tlEmpty.gameObject.SetActive(r.clips.Count == 0);
        float x = -660f;
        for (int i = 0; i < r.clips.Count; i++)
        {
            int idx = i;
            string nm = string.IsNullOrEmpty(r.clips[i].name) ? "Clip " + (i + 1) : r.clips[i].name;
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
    }
}
