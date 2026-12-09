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
    public static bool PinGltfShaders = true;
    public static bool PinAllGltf = true;

    // removes any glTF shader from Always Included Shaders, for the unpinned experiment
    static void PruneGltf()
    {
        var objs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (objs == null || objs.Length == 0) return;
        var so = new SerializedObject(objs[0]);
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        if (arr == null) return;
        for (int i = arr.arraySize - 1; i >= 0; i--)
        {
            var sh = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
            if (sh == null) continue;
            var lower = (AssetDatabase.GetAssetPath(sh) + "/" + sh.name).ToLowerInvariant();
            if (!lower.Contains("gltfast") && !lower.Contains("gltf")) continue;
            arr.DeleteArrayElementAtIndex(i);
            Debug.Log("BUILD pruned " + sh.name);
        }
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
        Debug.Log("BUILD always-included total after prune: " + arr.arraySize);
    }

    static void IncludeGltfShaders()
    {
        if (!PinGltfShaders) { PruneGltf(); Debug.Log("BUILD pinning skipped: relying on the Resources material reference"); return; }
        var gsPath = "ProjectSettings/GraphicsSettings.asset";
        var objs = AssetDatabase.LoadAllAssetsAtPath(gsPath);
        if (objs == null || objs.Length == 0) { Debug.LogError("BUILD no GraphicsSettings.asset"); return; }
        var so = new SerializedObject(objs[0]);
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        if (arr == null) { Debug.LogError("BUILD no m_AlwaysIncludedShaders"); return; }
        // drop any glTF shader already pinned (an earlier run pinned the six exporter shaders too,
        // and each pinned shader costs a full 3k-6k variant compile pass per architecture)
        for (int i = arr.arraySize - 1; i >= 0; i--)
        {
            var sh = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
            if (sh == null) continue;
            var path = AssetDatabase.GetAssetPath(sh);
            var lower = (path + "/" + sh.name).ToLowerInvariant();
            if (!lower.Contains("gltfast") && !lower.Contains("gltf")) continue;
            arr.DeleteArrayElementAtIndex(i);
            Debug.Log("BUILD unpinned " + sh.name);
        }
        var have = new System.Collections.Generic.HashSet<string>();
        for (int i = 0; i < arr.arraySize; i++)
        {
            var sh = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
            if (sh != null) have.Add(sh.name);
        }
        // the three that draw a model at runtime; the exporter shaders stay out until the exporter ships
        string[] want = PinAllGltf
            ? new[] { "glTF/PbrMetallicRoughness", "glTF/PbrSpecularGlossiness", "glTF/Unlit" }
            : new[] { "glTF/PbrMetallicRoughness" };
        int added = 0;
        foreach (var w in want)
        {
            if (have.Contains(w)) continue;
            Shader found = null;
            foreach (var guid in AssetDatabase.FindAssets("t:Shader"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path == null || !path.ToLowerInvariant().Contains("gltfast")) continue;
                var sh = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (sh != null && sh.name == w) { found = sh; break; }
            }
            if (found == null) { Debug.LogError("BUILD missing shader " + w); continue; }
            arr.InsertArrayElementAtIndex(arr.arraySize);
            arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = found;
            have.Add(found.name);
            added++;
            Debug.Log("BUILD included shader " + found.name);
        }
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
        Debug.Log("BUILD always-included shaders added: " + added + ", total " + arr.arraySize);
    }


    // This box OOM-kills the editor when it runs Gradle in-process, so the APK is made in two
    // steps: export the Gradle project here, then run Gradle outside the editor.
    public static void ExportAndroidProject()
    {
        RigAssets.Ensure();
        IncludeGltfShaders();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        System.IO.Directory.CreateDirectory(Application.dataPath + "/Scenes");
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
        ApplyPlayerSettings();
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = "/downloads/unity/apkexport",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        EditorUserBuildSettings.exportAsGoogleAndroidProject = true;
        Resources.UnloadUnusedAssets();
        System.GC.Collect();
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("EXPORT RESULT " + report.summary.result + " out=" + report.summary.outputPath);
        int gltfFiles = 0;
        foreach (var f in report.GetFiles())
            if (f.path != null && f.path.ToLowerInvariant().Contains("gltfpbr")) { gltfFiles++; Debug.Log("EXPORT included " + f.path + " role=" + f.role); }
        Debug.Log("EXPORT gltf shader files in build: " + gltfFiles + " of " + report.GetFiles().Length + " files");
        AddAndroidPermissions("/downloads/unity/apkexport/launcher/src/main/AndroidManifest.xml");
        CopyAndroidJava();
        if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }


    // The app reads images from Pictures/DCIM/Download for textures, so it has to declare that.
    static void AddAndroidPermissions(string manifest)
    {
        try
        {
            if (!System.IO.File.Exists(manifest)) { Debug.LogError("EXPORT no manifest at " + manifest); return; }
            var text = System.IO.File.ReadAllText(manifest);
            string[] perms =
            {
                "android.permission.READ_MEDIA_IMAGES",
                "android.permission.READ_EXTERNAL_STORAGE",
                "android.permission.INTERNET",
                "android.permission.FOREGROUND_SERVICE",
                "android.permission.FOREGROUND_SERVICE_DATA_SYNC",
                "android.permission.POST_NOTIFICATIONS"
            };
            var add = "";
            foreach (var p in perms)
                if (!text.Contains(p))
                    add += "    <uses-permission android:name=\"" + p + "\" />\n";
            if (add.Length == 0) { Debug.Log("EXPORT manifest already has the permissions"); }
            int at = text.IndexOf("<application");
            if (at < 0) { Debug.LogError("EXPORT manifest has no <application>"); return; }
            if (add.Length > 0) text = text.Insert(at, add);

            // the video render runs in a foreground service, and a service has to be declared inside
            // <application> or Android refuses to start it
            const string svc = "com.mostafa.scenestudio.VideoService";
            if (!text.Contains(svc))
            {
                const string tag = "    <service android:name=\"" + svc + "\" android:foregroundServiceType=\"dataSync\" android:exported=\"false\" />\n";
                int close = text.IndexOf("</application>");
                if (close > 0)
                {
                    text = text.Insert(close, tag);
                    Debug.Log("EXPORT service declared inside </application>");
                }
                else
                {
                    // Unity's exported manifest can carry a self-closing <application ... />, which has
                    // no closing tag to insert before
                    int app = text.IndexOf("<application");
                    int selfClose = app >= 0 ? text.IndexOf("/>", app) : -1;
                    if (selfClose > 0)
                    {
                        // replace the "/>" itself, otherwise the tag closes twice
                        text = text.Substring(0, selfClose) + ">\n" + tag + "</application>" + text.Substring(selfClose + 2);
                        Debug.Log("EXPORT service declared by expanding the self-closing application tag");
                    }
                    else Debug.LogError("EXPORT could not find a place for the service tag");
                }
            }
            System.IO.File.WriteAllText(manifest, text);
            Debug.Log("EXPORT manifest permissions added: " + add.Replace("\n", " "));
        }
        catch (System.Exception e) { Debug.LogError("EXPORT manifest patch failed: " + e.Message); }
    }

    // The Java encoder and the foreground service are compiled by the exported Gradle project, so
    // their sources have to land in it before Gradle runs.
    static void CopyAndroidJava()
    {
        try
        {
            var from = "/downloads/unity/editor3d/AndroidJava";
            var to = "/downloads/unity/apkexport/unityLibrary/src/main/java/com/mostafa/scenestudio";
            if (!System.IO.Directory.Exists(from)) { Debug.Log("EXPORT no AndroidJava sources"); return; }
            System.IO.Directory.CreateDirectory(to);
            int n = 0;
            foreach (var f in System.IO.Directory.GetFiles(from, "*.java"))
            {
                System.IO.File.Copy(f, System.IO.Path.Combine(to, System.IO.Path.GetFileName(f)), true);
                n++;
            }
            Debug.Log("EXPORT java sources copied: " + n);
        }
        catch (System.Exception e) { Debug.LogError("EXPORT java copy failed: " + e.Message); }
    }

    static void ApplyPlayerSettings()
    {
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.mostafa.scenestudio");
        PlayerSettings.productName = "Scene Studio";
        PlayerSettings.companyName = "Mostafa";
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        // Mono in this Unity install ships armeabi-v7a only, so a 64-bit build has to go through
        // IL2CPP. SS_ABI=arm64 tries that path; it was attempted twice on this 2 GB box and the OOM
        // killer ended both runs during the IL2CPP compile, so Mono + ARMv7 stays the shipped build.
        bool arm64 = System.Environment.GetEnvironmentVariable("SS_ABI") == "arm64";
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, arm64 ? ScriptingImplementation.IL2CPP : ScriptingImplementation.Mono2x);
        PlayerSettings.Android.targetArchitectures = arm64 ? (AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7) : AndroidArchitecture.ARMv7;
        if (arm64) PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSize);
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.forceInternetPermission = true;
        PlayerSettings.stripEngineCode = true;
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Disabled);
        PlayerSettings.Android.bundleVersionCode = 17;
        PlayerSettings.bundleVersion = "1.7.0";
        EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Disabled;
        // the panoramic sky shader is loaded from Resources at runtime, so it must not be pinned:
        // a pin compiles every variant of it, and this box has already lost builds to that
    }

    // an HDRI sky is drawn with the built-in panoramic skybox shader; a shader that no material in
    // the build references is stripped, so it has to be named here or the sky comes out pink
    static void IncludeSkyboxShader()
    {
        var sh = Shader.Find("Skybox/Panoramic");
        if (sh == null) { Debug.Log("BUILD skybox shader not found in this editor"); return; }
        var objs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (objs == null || objs.Length == 0) return;
        var so = new SerializedObject(objs[0]);
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        if (arr == null) return;
        for (int i = 0; i < arr.arraySize; i++)
            if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) return;
        arr.InsertArrayElementAtIndex(arr.arraySize);
        arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
        Debug.Log("BUILD pinned " + sh.name + " for the sky, always-included now " + arr.arraySize);
    }

    public static void ExportAndroidProjectUnpinned()
    {
        PinGltfShaders = false;
        ExportAndroidProject();
    }

    // pinning the three shaders costs ~20 MB of compiled variants; this measures pinning the
    // one glTFast draws a standard model with, and leaving the other two to the material reference
    public static void ExportAndroidProjectPinOne()
    {
        PinGltfShaders = true;
        PinAllGltf = false;
        ExportAndroidProject();
    }

    public static void BuildAndroid()
    {
        RigAssets.Ensure();
        IncludeGltfShaders();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        System.IO.Directory.CreateDirectory(Application.dataPath + "/Scenes");
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");

        ApplyPlayerSettings();

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = "Build/scenestudio.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        // this box has 2 GB of RAM and the build was being OOM-killed, so drop the editor's
        // cached assets and collect before the build allocates its own
        Resources.UnloadUnusedAssets();
        System.GC.Collect();
        System.GC.WaitForPendingFinalizers();
        System.GC.Collect();
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("BUILDRESULT " + report.summary.result + " bytes=" + report.summary.totalSize + " errors=" + report.summary.totalErrors);
        if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
