using UnityEditor;
using UnityEngine;

public static class RigAssets
{
    // overlay materials must be real assets so the player build carries their shader
    public static void Ensure()
    {
        Make("MatBoneLine", new Color(0.35f, 0.80f, 1f));
        Make("MatBoneDot", new Color(1f, 0.78f, 0.2f));
        Make("MatBoneSel", new Color(0.25f, 1f, 0.45f));
        // one material that uses the glTF shader, so the shader is referenced by an asset in a
        // Resources folder instead of only by Always Included Shaders. A reference keeps the
        // shader and the variants this material needs, without compiling every variant.
        var cp = "Assets/Resources/Materials/MatCamPath.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(cp) == null)
        {
            var csh = Shader.Find("Sprites/Default");
            if (csh != null)
            {
                var cm = new Material(csh);
                cm.SetColor("_Color", Color.white);
                AssetDatabase.CreateAsset(cm, cp);
                Debug.Log("BUILD cam path material at " + cp);
            }
        }
        // glTFast turns these keywords on at runtime, and a build only compiles the combinations a
        // material in the build actually asks for. Pinning the shader compiles all 1328 and
        // OOM-kills this box; declaring the dozen combinations that matter compiles those and no
        // more, which is the shader-variant-collection idea without a collection asset.
        System.IO.Directory.CreateDirectory("Assets/Resources/Materials/GltfVariants");
        var vsh = Shader.Find("glTF/PbrMetallicRoughness");
        var ush = Shader.Find("glTF/Unlit");
        string[][] combos =
        {
            new string[0],
            new[] { "_NORMALMAP" },
            new[] { "_EMISSION" },
            new[] { "_METALLICGLOSSMAP" },
            new[] { "_METALLICGLOSSMAP", "_NORMALMAP" },
            new[] { "_OCCLUSION" },
            new[] { "_OCCLUSION", "_METALLICGLOSSMAP" },
            new[] { "_ALPHABLEND_ON" },
            new[] { "_ALPHATEST_ON" },
            new[] { "_ALPHAPREMULTIPLY_ON" },
            new[] { "_TEXTURE_TRANSFORM" },
            new[] { "_NORMALMAP", "_EMISSION", "_METALLICGLOSSMAP" },
            new[] { "_ALPHABLEND_ON", "_NORMALMAP" },
            new[] { "_ALPHABLEND_ON", "_METALLICGLOSSMAP" }
        };
        if (vsh != null)
            for (int i = 0; i < combos.Length; i++)
            {
                var path = "Assets/Resources/Materials/GltfVariants/MatGltfVar" + i.ToString("00") + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(vsh); AssetDatabase.CreateAsset(m, path); }
                m.shader = vsh;
                m.SetColor("_Color", Color.white);
                foreach (var kw in combos[i]) m.EnableKeyword(kw);
                EditorUtility.SetDirty(m);
            }
        if (ush != null)
        {
            var up = "Assets/Resources/Materials/GltfVariants/MatGltfUnlitAlpha.mat";
            var um = AssetDatabase.LoadAssetAtPath<Material>(up);
            if (um == null) { um = new Material(ush); AssetDatabase.CreateAsset(um, up); }
            um.shader = ush;
            um.EnableKeyword("_ALPHABLEND_ON");
            EditorUtility.SetDirty(um);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("BUILD gltf variant materials: " + combos.Length + " lit, 1 unlit");

        var gp = "Assets/Resources/Materials/MatGltfDefault.mat";
        var gm = AssetDatabase.LoadAssetAtPath<Material>(gp);
        var gsh = Shader.Find("glTF/PbrMetallicRoughness");
        if (gsh != null)
        {
            if (gm == null) { gm = new Material(gsh); AssetDatabase.CreateAsset(gm, gp); }
            gm.shader = gsh;
            gm.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(gm);
            Debug.Log("BUILD gltf reference material at " + gp);
        }
        AssetDatabase.SaveAssets();
    }

    static void Make(string name, Color c)
    {
        string path = "Assets/Resources/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        var sh = Shader.Find("SceneStudio/FlatTop");
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        m.SetColor("_Color", c);
        EditorUtility.SetDirty(m);
    }
}
