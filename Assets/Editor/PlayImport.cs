using UnityEditor;
using UnityEngine;

public static class PlayImport
{
    static double t0;
    static bool booted;

    public static void Run()
    {
        t0 = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    static void Tick()
    {
        double elapsed = EditorApplication.timeSinceStartup - t0;
        if (EditorApplication.isPlaying && !booted)
        {
            booted = true;
            if (Object.FindFirstObjectByType<PlayImportRunner>() == null)
            {
                var go = new GameObject("PlayImportRunner");
                Object.DontDestroyOnLoad(go);
                go.AddComponent<PlayImportRunner>();
            }
        }
        if (PlayImportRunner.Finished)
        {
            EditorApplication.update -= Tick;
            Debug.Log(PlayImportRunner.Report);
            EditorApplication.Exit(PlayImportRunner.Ok ? 0 : 1);
        }
        else if (elapsed > 120.0)
        {
            EditorApplication.update -= Tick;
            Debug.Log("PLAYIMPORT TIMEOUT " + PlayImportRunner.Report);
            EditorApplication.Exit(2);
        }
    }
}
