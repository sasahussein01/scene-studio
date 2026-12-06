using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public class BuildScript
{
    // glTFast builds its materials at runtime from its own shaders, so nothing in the
    // scene references them and the player build strips them: the model then renders
    // magenta. Pin every glTFast shader into Always Included Shaders before building.
    static void IncludeGltfShaders()
    {
        var gsPath = "ProjectSettings/GraphicsSettings.asset";
        var objs = AssetDatabase.LoadAllAssetsAtPath(gsPath);
        if (objs == null || objs.Length == 0) { Debug.LogError("BUILD no GraphicsSettings.asset"); return; }
        var so = new SerializedObject(objs[0]);
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        if (arr == null) { Debug.LogError("BUILD no m_AlwaysIncludedShaders"); return; }
        var have = new System.Collections.Generic.HashSet<string>();
        for (int i = 0; i < arr.arraySize; i++)
        {
            var sh = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
            if (sh != null) have.Add(sh.name);
        }
        int added = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Shader"))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (path == null) continue;
            var lower = path.ToLowerInvariant();
            if (!lower.Contains("gltfast") && !lower.Contains("gltf")) continue;
            // only the shaders that draw a model at runtime; the six Hidden/glTFExport* shaders are
            // for the exporter and are left out until it ships, because each pinned shader adds a
            // full 3k-6k variant compile pass per architecture
            if (lower.Contains("export")) continue;
            var sh = AssetDatabase.LoadAssetAtPath<Shader>(path);
            if (sh == null || have.Contains(sh.name)) continue;
            arr.InsertArrayElementAtIndex(arr.arraySize);
            arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
            have.Add(sh.name);
            added++;
            Debug.Log("BUILD included shader " + sh.name + " from " + path);
        }
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
        Debug.Log("BUILD always-included shaders added: " + added + ", total " + arr.arraySize);
    }

    public static void BuildAndroid()
    {
        RigAssets.Ensure();
        IncludeGltfShaders();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        System.IO.Directory.CreateDirectory(Application.dataPath + "/Scenes");
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");

        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.mostafa.scenestudio");
        PlayerSettings.productName = "Scene Studio";
        PlayerSettings.companyName = "Mostafa";
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.Mono2x);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.forceInternetPermission = true;
        PlayerSettings.stripEngineCode = true;
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Disabled);
        PlayerSettings.Android.bundleVersionCode = 12;
        PlayerSettings.bundleVersion = "1.4.1";
        EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Disabled;

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = "Build/scenestudio.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("BUILDRESULT " + report.summary.result + " bytes=" + report.summary.totalSize + " errors=" + report.summary.totalErrors);
        if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
