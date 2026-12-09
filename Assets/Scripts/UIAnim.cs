using UnityEngine;
using UnityEngine.UI;

// Animation panel: keys on the selected object's position, rotation and scale, with a timeline to
// scrub and play. Kept in its own sheet so the rig timeline and this one never fight.
public partial class UI
{
    GameObject animSheet;
    Slider animSlider;
    Text animInfo;
    bool animSetting;

    void BuildAnimSheet()
    {
        var img = RoundPanel(editorPage.transform, new Vector2(100f, -180f), new Vector2(1400f, 150f), new Color(0.122f, 0.122f, 0.122f, 0.96f), 18);
        animSheet = img.gameObject;
        var c = img.transform;
        Btn(c, "Key +", new Vector2(-600f, 42f), new Vector2(140f, 52f), Blue, () =>
        {
            var n = App.I.selected;
            if (n == null) { Toast("Select an object first"); return; }
            PushUndo();
            ObjAnim.SetKey(n, ObjAnim.time);
            RefreshAnimPanel(); RefreshUndo();
            Toast("Key at " + ObjAnim.time.ToString("0.00") + " s on " + n.kind);
        }, 21, null, 13);
        Btn(c, "Delete", new Vector2(-450f, 42f), new Vector2(140f, 52f), Panel3, () =>
        {
            var n = App.I.selected;
            if (n == null) { Toast("Select an object first"); return; }
            PushUndo();
            bool ok = ObjAnim.DeleteNearest(n, ObjAnim.time);
            RefreshAnimPanel(); RefreshUndo();
            Toast(ok ? "Key deleted" : "No key near the playhead");
        }, 21, null, 13);
        Btn(c, "Play", new Vector2(-300f, 42f), new Vector2(120f, 52f), Blue, () =>
        {
            if (!ObjAnim.AnyKeys()) { Toast("Set a key first: Key + records the object where it is now"); return; }
            ObjAnim.playing = !ObjAnim.playing;
            if (ObjAnim.time >= ObjAnim.dur - 0.001f) ObjAnim.time = 0f;
            RefreshAnimPanel();
        }, 21, null, 13);
        Btn(c, "Clear", new Vector2(-160f, 42f), new Vector2(120f, 52f), Panel3, () =>
        {
            var n = App.I.selected;
            if (n == null) { Toast("Select an object first"); return; }
            PushUndo();
            n.keys = null;
            ObjAnim.playing = false;
            RefreshAnimPanel(); RefreshUndo();
            Toast("Animation cleared on " + n.kind);
        }, 20, null, 13);
        animInfo = Label(c, "", 20, TextDim, new Vector2(430f, 42f), new Vector2(520f, 30f), TextAnchor.MiddleRight);
        animSlider = Slider(c, new Vector2(0f, -42f), new Vector2(1320f, 34f), 0f, 1f, 0f, v =>
        {
            if (animSetting) return;
            ObjAnim.playing = false;
            ObjAnim.time = v * ObjAnim.dur;
            ObjAnim.Apply(ObjAnim.time);
            RefreshAnimPanel();
        });
        animSheet.SetActive(false);
    }

    public void ToggleAnimSheet()
    {
        if (animSheet == null) BuildAnimSheet();
        bool on = !animSheet.activeSelf;
        animSheet.SetActive(on);
        if (on)
        {
            animSheet.transform.SetAsLastSibling();
            if (timelineSheet != null) timelineSheet.SetActive(false);
            if (bonePanel != null) bonePanel.SetActive(false);
        }
        else ObjAnim.playing = false;
        RefreshAnimPanel();
    }

    void RefreshAnimPanel()
    {
        if (animSheet == null || !animSheet.activeSelf) return;
        var n = App.I.selected;
        if (animInfo != null)
            animInfo.text = (n == null ? "no object" : n.kind + ", " + ObjAnim.KeyCount(n) + " keys") +
                "  ·  " + ObjAnim.dur.ToString("0.00") + " s  ·  " + ObjAnim.time.ToString("0.00") + " s";
        if (animSlider != null)
        {
            animSetting = true;
            animSlider.SetValueWithoutNotify(ObjAnim.dur > 0.001f ? ObjAnim.time / ObjAnim.dur : 0f);
            animSetting = false;
        }
    }

    void AnimTick()
    {
        if (animSheet == null || !animSheet.activeSelf) return;
        RefreshAnimPanel();
        foreach (var t in animSheet.GetComponentsInChildren<Text>())
            if (t.text == "Play" || t.text == "Pause") t.text = ObjAnim.playing ? "Pause" : "Play";
    }
}
