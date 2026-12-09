using UnityEditor;
using UnityEngine;

public class SetAndroidPaths
{
    public static void Apply()
    {
        var a = EditorApplication.applicationContentsPath + "/PlaybackEngines/AndroidPlayer";
        EditorPrefs.SetString("AndroidSdkRoot", a + "/SDK");
        EditorPrefs.SetString("AndroidNdkRoot", a + "/NDK");
        EditorPrefs.SetString("AndroidNdkRootR27C", a + "/NDK");
        EditorPrefs.SetString("JdkPath", a + "/OpenJDK");
        Debug.Log("PATHS ndk=" + EditorPrefs.GetString("AndroidNdkRootR27C"));
    }
}
