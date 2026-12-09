using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

// Poly Haven ships models as multi-file glTF: one .gltf, a .bin and loose textures in relative
// folders. This pulls the whole set into one cache folder so the importer can resolve it.
public static class PolyModels
{
    // the folder is the cache: if a .gltf is in it, the set came down complete
    public static string Cached(string id)
    {
        try
        {
            var dir = Path.Combine(AssetCache.Sub("models"), id);
            if (!Directory.Exists(dir)) return null;
            var f = Directory.GetFiles(dir, "*.gltf", SearchOption.TopDirectoryOnly);
            return f.Length > 0 ? f[0] : null;
        }
        catch { return null; }
    }

    public static IEnumerator Fetch(string id, string name, Action<string> status, Action<string> done)
    {
        string json = null;
        status("Listing the files for " + name + "...");
        using (var req = UnityWebRequest.Get("https://api.polyhaven.com/files/" + id))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { done("Could not list the files for " + name + " (HTTP " + req.responseCode + ")"); yield break; }
            json = req.downloadHandler.text;
        }

        // the file list nests resolution under format, so the 1k glTF set is "1k":{"gltf":{
        int g = json.IndexOf("\"1k\":{\"gltf\":{");
        if (g < 0) { done(name + " has no 1k glTF on Poly Haven"); yield break; }
        string block = json.Substring(g);

        int inc = block.IndexOf("\"include\":{");
        var pairs = new List<string[]>();   // relative path, url
        string mainUrl = "";
        if (inc >= 0)
        {
            int end = block.IndexOf("},\"size\":", inc);
            string map = end > inc ? block.Substring(inc + 10, end - inc - 10) : block.Substring(inc + 10);
            foreach (Match m in Regex.Matches(map, "\"([^\"]+)\":\\{\"size\":\\d+,\"url\":\"([^\"]+)\""))
                pairs.Add(new[] { m.Groups[1].Value, m.Groups[2].Value });
            var mm = Regex.Match(block.Substring(end > inc ? end : 0), "\"url\":\"([^\"]+\\.gltf)\"");
            if (mm.Success) mainUrl = mm.Groups[1].Value;
        }
        if (mainUrl == "")
        {
            var mm2 = Regex.Match(block, "\"url\":\"([^\"]+\\.gltf)\"");
            if (mm2.Success) mainUrl = mm2.Groups[1].Value;
        }
        if (mainUrl == "") { done("Poly Haven did not list a glTF file for " + name); yield break; }

        string dir = Path.Combine(AssetCache.Sub("models"), id);
        Directory.CreateDirectory(dir);
        int total = pairs.Count + 1, n = 0;
        foreach (var p in pairs)
        {
            string dest = Path.Combine(dir, p[0].Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            if (!File.Exists(dest))
            {
                status("Downloading " + name + ": " + (++n) + " of " + total);
                using (var r = UnityWebRequest.Get(p[1]))
                {
                    yield return r.SendWebRequest();
                    if (r.result != UnityWebRequest.Result.Success) { done("Downloading " + p[0] + " failed (HTTP " + r.responseCode + ")"); yield break; }
                    File.WriteAllBytes(dest, r.downloadHandler.data);
                }
            }
            else n++;
        }
        string mainPath = Path.Combine(dir, Path.GetFileName(mainUrl));
        if (!File.Exists(mainPath))
        {
            status("Downloading " + name + ": the model file");
            using (var r = UnityWebRequest.Get(mainUrl))
            {
                yield return r.SendWebRequest();
                if (r.result != UnityWebRequest.Result.Success) { done("Downloading the model file failed (HTTP " + r.responseCode + ")"); yield break; }
                File.WriteAllBytes(mainPath, r.downloadHandler.data);
            }
        }
        done(mainPath);
    }
}
