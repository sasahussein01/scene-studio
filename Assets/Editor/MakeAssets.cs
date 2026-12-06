using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Builds the materials the app loads at runtime as real assets, and makes sure every
// shader they use survives the player build. Run with -executeMethod MakeAssets.Run.
public static class MakeAssets
{
    const string Dir = "Assets/Resources/Materials";

    public static void Run()
    {
        System.IO.Directory.CreateDirectory(Dir);

        MakeStandard("MatDefault", new Color(0.62f, 0.66f, 0.72f), 0.45f, false);
        MakeStandard("MatGizmoRed", new Color(0.90f, 0.28f, 0.28f), 0.2f, true);
        MakeStandard("MatGizmoGreen", new Color(0.36f, 0.82f, 0.40f), 0.2f, true);
        MakeStandard("MatGizmoBlue", new Color(0.32f, 0.62f, 0.98f), 0.2f, true);
        MakeStandard("MatGizmoHot", new Color(0.98f, 0.86f, 0.35f), 0.2f, true);
        MakeStandard("MatPreview", new Color(0.70f, 0.72f, 0.76f), 0.35f, false);
        MakeOutline();
        MakeGrid();

        AddAlwaysIncluded(new[]
        {
            "Standard",
            "Sprites/Default",
            "UI/Default",
            "SceneStudio/Outline",
            "Unlit/Color",
            "Legacy Shaders/Diffuse"
        });

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("MAKEASSETS OK");
    }

    static Material MakeStandard(string name, Color c, float gloss, bool emissive)
    {
        var path = Dir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = Shader.Find("Standard");
        m.color = c;
        m.SetFloat("_Glossiness", gloss);
        if (emissive)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * 0.45f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static void MakeOutline()
    {
        var path = Dir + "/MatOutline.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        var sh = Shader.Find("SceneStudio/Outline");
        if (m == null)
        {
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = sh;
        m.color = new Color(0.851f, 0.627f, 0.357f, 1f);
        EditorUtility.SetDirty(m);
    }

    static void MakeGrid()
    {
        var path = Dir + "/MatGrid.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        var sh = Shader.Find("Sprites/Default");
        if (m == null)
        {
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = sh;
        m.color = Color.white;
        EditorUtility.SetDirty(m);
    }

    static void AddAlwaysIncluded(string[] names)
    {
        var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (gs == null || gs.Length == 0) return;
        var so = new SerializedObject(gs[0]);
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        var have = new List<string>();
        for (int i = 0; i < arr.arraySize; i++)
        {
            var sh = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
            if (sh != null) have.Add(sh.name);
        }
        foreach (var n in names)
        {
            var sh = Shader.Find(n);
            if (sh == null) { Debug.Log("MAKEASSETS missing shader " + n); continue; }
            if (have.Contains(n)) continue;
            arr.InsertArrayElementAtIndex(arr.arraySize);
            arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
            have.Add(n);
        }
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
    }
}

// Keeps the always-included list to shaders that are only ever found by name.
// Everything else is referenced by a material asset in Resources, so it is kept alive anyway
// and does not need to pay for every variant in the build.
public static class CleanAssets
{
    public static void Run()
    {
        var gs = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (gs == null || gs.Length == 0) return;
        var so = new UnityEditor.SerializedObject(gs[0]);
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        var drop = new System.Collections.Generic.List<string> { "Standard", "Sprites/Default", "Unlit/Color", "Legacy Shaders/Diffuse", "SceneStudio/Outline" };
        for (int i = arr.arraySize - 1; i >= 0; i--)
        {
            var sh = arr.GetArrayElementAtIndex(i).objectReferenceValue as UnityEngine.Shader;
            if (sh != null && drop.Contains(sh.name))
            {
                arr.DeleteArrayElementAtIndex(i);
                UnityEngine.Debug.Log("CLEAN removed " + sh.name);
            }
        }
        so.ApplyModifiedProperties();
        UnityEditor.AssetDatabase.SaveAssets();
        UnityEngine.Debug.Log("CLEAN OK");
    }
}
