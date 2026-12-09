using UnityEngine;

// Full-screen look pass on the main camera: AgX tone mapping with the punchy grade, exposure and an
// optional vignette. One pass, one shader, so the variant cost stays small on a 32-bit phone build.
[RequireComponent(typeof(Camera))]
public class RenderFX : MonoBehaviour
{
    public static RenderFX I;

    public bool on = true;
    public float exposure = 1.0f;
    public float punch = 1.0f;
    public float saturation = 1.0f;
    public float vignette = 0.0f;

    Material mat;
    bool tried;

    public bool Ready { get { Ensure(); return mat != null; } }

    // built on first use rather than in Awake, so a harness that drives the camera outside play mode
    // gets the same pass the phone gets
    void Ensure()
    {
        if (mat != null || tried) return;
        tried = true;
        var sh = Resources.Load<Shader>("Shaders/Agx");
        if (sh == null) { Debug.Log("FX agx shader missing from Resources"); return; }
        if (!sh.isSupported) { Debug.Log("FX agx shader not supported on this device"); return; }
        mat = new Material(sh) { hideFlags = HideFlags.DontSave };
        // defaults belong on the material itself: a float the CPU never sets reads as 0, and an
        // exposure of 0 turns the whole frame black
        mat.SetFloat("_Exposure", 1f);
        mat.SetFloat("_Punch", 1f);
        mat.SetFloat("_Saturation", 1f);
        mat.SetFloat("_Vignette", 0f);
        Debug.Log("FX agx ready");
    }

    void Awake() { I = this; Ensure(); }

    public static int Calls;

    // the pass material, for a harness that cannot enter play mode to drive OnRenderImage
    public Material Pass { get { Ensure(); return mat; } }

    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        Calls++;
        Ensure();
        if (!on || mat == null) { Graphics.Blit(src, dst); return; }
        mat.SetFloat("_Exposure", exposure);
        mat.SetFloat("_Punch", punch);
        mat.SetFloat("_Saturation", saturation);
        mat.SetFloat("_Vignette", vignette);
        Graphics.Blit(src, dst, mat);
    }
}
