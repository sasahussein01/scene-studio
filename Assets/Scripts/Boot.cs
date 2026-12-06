using UnityEngine;

public static class Boot
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Start()
    {
        if (Object.FindFirstObjectByType<App>() != null) return;
        var appGo = new GameObject("App");
        appGo.AddComponent<App>();
        var uiGo = new GameObject("UI");
        uiGo.AddComponent<UI>();
    }
}
