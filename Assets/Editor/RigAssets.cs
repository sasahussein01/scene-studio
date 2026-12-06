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
