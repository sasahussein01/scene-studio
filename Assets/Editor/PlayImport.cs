using UnityEditor;
using UnityEngine;

public static class PlayImport
{
    static double t0;
    static bool booted;

    public static void Run()
    {
        t0 = EditorApplication.timeSinceStartup;
        System.IO.File.WriteAllText("/downloads/playimport.txt", "start\n");
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    static void Tick()
    {
        double elapsed = EditorApplication.timeSinceStartup - t0;
        if (!booted && elapsed > 3.0 && elapsed < 200.0)
        {
            System.IO.File.AppendAllText("/downloads/playimport.txt", "tick playing=" + EditorApplication.isPlaying + " t=" + (int)elapsed + "\n");
        }
        if (EditorApplication.isPlaying && !booted)
        {
            System.IO.File.AppendAllText("/downloads/playimport.txt", "boot runner\n");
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
        else if (elapsed > 240.0)
        {
            EditorApplication.update -= Tick;
            Debug.Log("PLAYIMPORT TIMEOUT " + PlayImportRunner.Report);
            EditorApplication.Exit(2);
        }
    }
}
