using UnityEngine;
using UnityEngine.UI;

// Camera panel: put a key at the playhead, delete one, pick the easing, scrub and preview the
// move. Kept separate from the rig timeline so a project with no imported model still gets it.
public partial class UI
{
    GameObject camSheet;
    Slider camSlider;
    Text camInfo, camEaseLbl, camPrevLbl;
    bool camSetting;

    GameObject lookSheet;
    RenderFX lookFx;
    Slider lookExp, lookPunch, lookSat, lookVig, lookSoft;
    Text lookShadowLbl;

    void BuildCamSheet()
    {
        var img = RoundPanel(editorPage.transform, new Vector2(100f, -180f), new Vector2(1400f, 150f), new Color(0.122f, 0.122f, 0.122f, 0.96f), 18);
        camSheet = img.gameObject;
        var c = img.transform;
        Btn(c, "Key +", new Vector2(-600f, 42f), new Vector2(140f, 52f), Blue, () =>
        {
            var cam = App.I.cam;
            CamTrack.Insert(CamTrack.time, cam.transform.position, cam.transform.eulerAngles, cam.fieldOfView, CamTrack.easeMode);
            RefreshCamPanel();
            Toast("Camera key at " + CamTrack.time.ToString("0.00") + " s");
        }, 21, null, 13);
        Btn(c, "Delete", new Vector2(-450f, 42f), new Vector2(140f, 52f), Panel3, () =>
        {
            bool ok = CamTrack.DeleteNearest(CamTrack.time, 0.4f);
            RefreshCamPanel();
            Toast(ok ? "Key deleted" : "No key near the playhead");
        }, 21, null, 13);
        var easeBtn = Btn(c, "Ease: Linear", new Vector2(-290f, 42f), new Vector2(160f, 52f), Panel3, () =>
        {
            CamTrack.easeMode = CamTrack.easeMode == 0 ? 1 : 0;
            RefreshCamPanel();
        }, 20, null, 13);
        camEaseLbl = easeBtn.GetComponentInChildren<Text>();
        var prevBtn = Btn(c, "Preview: Off", new Vector2(-115f, 42f), new Vector2(180f, 52f), Panel3, () =>
        {
            CamTrack.preview = !CamTrack.preview;
            RefreshCamPanel();
        }, 20, null, 13);
        camPrevLbl = prevBtn.GetComponentInChildren<Text>();
        Btn(c, "Play", new Vector2(40f, 42f), new Vector2(120f, 52f), Blue, () =>
        {
            CamTrack.preview = true;
            CamTrack.playing = !CamTrack.playing;
            if (CamTrack.time >= CamTrack.dur - 0.001f) CamTrack.time = 0f;
            RefreshCamPanel();
        }, 21, null, 13);
        Btn(c, "Render", new Vector2(300f, 42f), new Vector2(130f, 52f), Blue, () =>
        {
            var msg = VideoExport.Start();
            if (!string.IsNullOrEmpty(msg)) Toast(msg);
            else Toast("Rendering the camera move to video...");
        }, 20, null, 13);
        Btn(c, "Clear", new Vector2(170f, 42f), new Vector2(110f, 52f), Panel3, () =>
        {
            CamTrack.Clear();
            CamTrack.preview = false; CamTrack.playing = false;
            RefreshCamPanel();
            Toast("Camera move cleared");
        }, 20, null, 13);
        Btn(c, "Look", new Vector2(650f, 42f), new Vector2(90f, 52f), Panel3, ToggleLookSheet, 20, null, 13);
        camInfo = Label(c, "", 20, TextDim, new Vector2(450f, 42f), new Vector2(300f, 30f), TextAnchor.MiddleRight);
        camSlider = Slider(c, new Vector2(0f, -42f), new Vector2(1320f, 34f), 0f, 1f, 0f, v =>
        {
            if (camSetting) return;
            CamTrack.playing = false;
            CamTrack.time = v * CamTrack.dur;
            if (CamTrack.preview) ApplyCam();
            RefreshCamPanel();
        });
        camSheet.SetActive(false);
    }

    // Lighting and look controls: the sun's shadow softness, and the area light that gives a
    // rectangle of light with a real penumbra instead of one hard cone.
    void BuildLookSheet()
    {
        var img = RoundPanel(editorPage.transform, new Vector2(0f, -20f), new Vector2(1000f, 430f), new Color(0.11f, 0.11f, 0.11f, 0.98f), 18);
        lookSheet = img.gameObject;
        var c = img.transform;
        Label(c, "LOOK", 17, TextDim, new Vector2(-450f, 180f), new Vector2(160f, 26f), TextAnchor.MiddleLeft);
        Btn(c, "Done", new Vector2(440f, 180f), new Vector2(84f, 34f), Panel3, () => SheetSet(lookSheet, false), 15, null, 10);

        lookFx = App.I.cam != null ? App.I.cam.GetComponent<RenderFX>() : null;

        lookExp = Slider(c, new Vector2(0f, 110f), new Vector2(760f, 34f), 0.1f, 4f, lookFx != null ? lookFx.exposure : 1f, v =>
        { if (lookFx != null) { lookFx.exposure = v; lookFx.on = true; } });
        Label(c, "Exposure", 18, Ink, new Vector2(-420f, 110f), new Vector2(200f, 26f), TextAnchor.MiddleLeft);

        lookPunch = Slider(c, new Vector2(0f, 50f), new Vector2(760f, 34f), 0.5f, 2f, lookFx != null ? lookFx.punch : 1f, v =>
        { if (lookFx != null) { lookFx.punch = v; lookFx.on = true; } });
        Label(c, "Punch", 18, Ink, new Vector2(-420f, 50f), new Vector2(200f, 26f), TextAnchor.MiddleLeft);

        lookSat = Slider(c, new Vector2(0f, -10f), new Vector2(760f, 34f), 0f, 2f, lookFx != null ? lookFx.saturation : 1f, v =>
        { if (lookFx != null) { lookFx.saturation = v; lookFx.on = true; } });
        Label(c, "Saturation", 18, Ink, new Vector2(-420f, -10f), new Vector2(200f, 26f), TextAnchor.MiddleLeft);

        lookVig = Slider(c, new Vector2(0f, -70f), new Vector2(760f, 34f), 0f, 1f, lookFx != null ? lookFx.vignette : 0f, v =>
        { if (lookFx != null) { lookFx.vignette = v; lookFx.on = true; } });
        Label(c, "Vignette", 18, Ink, new Vector2(-420f, -70f), new Vector2(200f, 26f), TextAnchor.MiddleLeft);

        lookSoft = Slider(c, new Vector2(0f, -130f), new Vector2(760f, 34f), 0.2f, 5f, 2f, v =>
        {
            var a = AreaLight.Current;
            if (a == null) { Toast("Add an area light first"); return; }
            a.SetSize(v, v * 0.6f);
            Toast("Area light " + a.width.ToString("0.0") + " x " + a.height.ToString("0.0") + ", " + a.Parts + " emitters");
        });
        Label(c, "Area size", 18, Ink, new Vector2(-420f, -130f), new Vector2(200f, 26f), TextAnchor.MiddleLeft);

        var shadowBtn = Btn(c, "Shadows: Soft", new Vector2(-330f, -180f), new Vector2(200f, 44f), Panel3, () =>
        {
            Look.softShadows = !Look.softShadows;
            Look.Apply();
            RefreshLook();
            Toast(Look.softShadows ? "Soft shadows on" : "Hard shadows on");
        }, 18, null, 11);
        lookShadowLbl = shadowBtn.GetComponentInChildren<Text>();

        Btn(c, "Add area light", new Vector2(-90f, -180f), new Vector2(210f, 44f), Blue, () =>
        {
            var sel = App.I.selected;
            Vector3 p = sel != null ? sel.transform.position + Vector3.up * 3f : new Vector3(0f, 3.5f, 0f);
            var a = AreaLight.Add(p, 0f);
            Toast("Area light: " + a.Parts + " shadowed emitters over a " + a.width.ToString("0.0") + " x " + a.height.ToString("0.0") + " rectangle");
        }, 18, null, 11);

        Btn(c, "Grid 2x2", new Vector2(380f, -180f), new Vector2(140f, 44f), Panel3, () =>
        {
            var a = AreaLight.Current;
            if (a == null) { Toast("Add an area light first"); return; }
            a.grid = a.grid >= 3 ? 1 : a.grid + 1;
            a.Build();
            Toast("Area light grid " + a.grid + "x" + a.grid + ", " + a.Parts + " shadowed emitters");
        }, 18, null, 11);

        Btn(c, "Reset look", new Vector2(150f, -180f), new Vector2(190f, 44f), Panel3, () =>
        {
            if (lookFx != null) { lookFx.exposure = 1f; lookFx.punch = 1f; lookFx.saturation = 1f; lookFx.vignette = 0f; lookFx.on = true; }
            lookExp.SetValueWithoutNotify(1f); lookPunch.SetValueWithoutNotify(1f);
            lookSat.SetValueWithoutNotify(1f); lookVig.SetValueWithoutNotify(0f);
            Toast("Look reset");
        }, 18, null, 11);

        lookSheet.SetActive(false);
    }

    public void ToggleLookSheet()
    {
        if (lookSheet == null) BuildLookSheet();
        bool on = !lookSheet.activeSelf;
        lookSheet.SetActive(on);
        if (on) lookSheet.transform.SetAsLastSibling();
        RefreshLook();
    }

    void RefreshLook()
    {
        if (lookShadowLbl != null) lookShadowLbl.text = Look.softShadows ? "Shadows: Soft" : "Shadows: Hard";
    }

    void ApplyCam()
    {
        Vector3 p; Quaternion r; float f;
        if (!CamTrack.Sample(CamTrack.time, out p, out r, out f)) return;
        var cam = App.I.cam;
        cam.transform.position = p;
        cam.transform.rotation = r;
        cam.fieldOfView = f;
    }

    public void ToggleCamSheet()
    {
        if (camSheet == null) BuildCamSheet();
        bool on = !camSheet.activeSelf;
        camSheet.SetActive(on);
        if (on)
        {
            camSheet.transform.SetAsLastSibling();
            if (timelineSheet != null) timelineSheet.SetActive(false);
            if (bonePanel != null) bonePanel.SetActive(false);
            if (boneTag != null) boneTag.SetActive(false);
        }
        else
        {
            CamTrack.preview = false;
            CamTrack.playing = false;
        }
        RefreshCamPanel();
    }

    public void RefreshCamPanel()
    {
        if (camSheet == null || !camSheet.activeSelf) return;
        if (camEaseLbl != null) camEaseLbl.text = CamTrack.easeMode == 0 ? "Ease: Linear" : "Ease: Smooth";
        if (camPrevLbl != null) camPrevLbl.text = CamTrack.preview ? "Preview: On" : "Preview: Off";
        if (camInfo != null)
            camInfo.text = CamTrack.Count + (CamTrack.Count == 1 ? " key" : " keys") + "  ·  " +
                CamTrack.dur.ToString("0.00") + " s  ·  " + CamTrack.fps + " fps  ·  " +
                CamTrack.time.ToString("0.00") + " s";
        if (camSlider != null)
        {
            camSetting = true;
            camSlider.SetValueWithoutNotify(CamTrack.dur > 0.001f ? CamTrack.time / CamTrack.dur : 0f);
            camSetting = false;
        }
    }

    // called from the UI frame loop: advance the playhead and drive the viewport when preview is on
    void CamTick()
    {
        if (camSheet == null || !camSheet.activeSelf) return;
        if (CamTrack.playing)
        {
            CamTrack.time += Time.unscaledDeltaTime;
            if (CamTrack.time > CamTrack.dur) CamTrack.time = CamTrack.dur;
            if (CamTrack.time >= CamTrack.dur) CamTrack.playing = false;
            ApplyCam();
            RefreshCamPanel();
        }
        foreach (var t in camSheet.GetComponentsInChildren<Text>())
            if (t.text == "Play" || t.text == "Pause") t.text = CamTrack.playing ? "Pause" : "Play";
    }
}
