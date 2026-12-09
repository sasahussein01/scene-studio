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
        camInfo = Label(c, "", 20, TextDim, new Vector2(440f, 42f), new Vector2(460f, 30f), TextAnchor.MiddleRight);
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
