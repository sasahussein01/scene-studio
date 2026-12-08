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
