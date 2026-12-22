using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

// remix 8.28: the screen dump. F8 writes the current screen's object tree to the BepInEx log, one "SCREEN_DUMP" line per
// object, so the next UI work can read how a live screen is built: path (indented by depth), active flag, layer, world
// position, lossy and local scale, component types, for renderers the material, shader and main texture, for UberText and
// TextMesh the text (first 40 chars), for colliders the bounds size. It reads the active objects of every loaded scene and
// of DontDestroyOnLoad, capped in depth and lines (the skipped ones are counted). Cheap when not pressed; never throws.
internal static class NativeScreenDump
{
    private const int MaxDepth = 12, MaxLines = 6000;
    private static ManualLogSource log;
    private static int presses, lines, skipped;

    internal static void Tick()
    {
        try
        {
            if (InputCollection.GetKeyDown(KeyCode.F8)) Dump();
        }
        catch (Exception error) { Warn(error); }
    }

    private static void Warn(Exception error)
    {
        try { (log ?? (log = BepInEx.Logging.Logger.CreateLogSource("SCREEN_DUMP"))).LogWarning("SCREEN_DUMP failed: " + error.Message); }
        catch (Exception) { }
    }

    private static void Dump()
    {
        log = log ?? BepInEx.Logging.Logger.CreateLogSource("SCREEN_DUMP");
        presses++;
        lines = 0; skipped = 0;
        string mode = "?";
        try { if (SceneMgr.IsInitialized()) mode = SceneMgr.Get().GetMode().ToString(); } catch (Exception) { }
        var roots = new List<GameObject>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene.isLoaded) roots.AddRange(scene.GetRootGameObjects());
        }
        try
        {
            var probe = new GameObject("SCREEN_DUMP_probe");
            UnityEngine.Object.DontDestroyOnLoad(probe);
            foreach (GameObject root in probe.scene.GetRootGameObjects())
                if (root != probe && !roots.Contains(root)) roots.Add(root);
            UnityEngine.Object.Destroy(probe);
        }
        catch (Exception error) { Warn(error); }
        log.LogInfo("SCREEN_DUMP begin scene=" + mode + " n=" + presses + " roots=" + roots.Count);
        foreach (GameObject root in roots)
        {
            try { if (root != null && root.activeInHierarchy) Walk(root.transform, 0, root.name); }
            catch (Exception error) { Warn(error); }
        }
        log.LogInfo("SCREEN_DUMP end lines=" + lines + " skipped=" + skipped + " n=" + presses);
    }

    private static void Walk(Transform t, int depth, string path)
    {
        if (lines >= MaxLines) { skipped++; return; }
        if (depth > MaxDepth) { skipped++; return; }
        GameObject go = t.gameObject;
        if (!go.activeInHierarchy) return;
        lines++;
        try { log.LogInfo("SCREEN_DUMP " + Describe(t, depth, path)); }
        catch (Exception error) { log.LogInfo("SCREEN_DUMP " + new string(' ', depth * 2) + path + " (unreadable: " + error.Message + ")"); }
        for (int i = 0; i < t.childCount; i++)
        {
            Transform c = t.GetChild(i);
            Walk(c, depth + 1, path + "/" + c.name);
        }
    }

    private static string F(float v) { return v.ToString("0.000", CultureInfo.InvariantCulture); }
    private static string V(Vector3 v) { return "(" + F(v.x) + "," + F(v.y) + "," + F(v.z) + ")"; }

    private static string Describe(Transform t, int depth, string path)
    {
        GameObject go = t.gameObject;
        var sb = new StringBuilder();
        sb.Append(new string(' ', depth * 2)).Append(path)
          .Append(" | active=").Append(go.activeSelf ? 1 : 0)
          .Append(" layer=").Append(go.layer)
          .Append(" pos=").Append(V(t.position))
          .Append(" lossy=").Append(V(t.lossyScale))
          .Append(" local=").Append(V(t.localScale))
          .Append(" |");
        foreach (Component comp in go.GetComponents<Component>())
        {
            if (comp == null) { sb.Append(" <missing>"); continue; }
            Type type = comp.GetType();
            if (type == typeof(Transform)) continue;
            sb.Append(' ').Append(type.Name);
            try
            {
                Renderer r = comp as Renderer;
                if (r != null)
                {
                    Material m = r.sharedMaterial;
                    string tex = "";
                    try { Texture mt = m != null ? m.mainTexture : null; tex = mt != null ? mt.name : ""; } catch (Exception) { }
                    sb.Append("[mat=").Append(m != null ? m.name : "-").Append(" shader=").Append(m != null && m.shader != null ? m.shader.name : "-")
                      .Append(" tex=").Append(tex).Append(']');
                }
                Collider c = comp as Collider;
                if (c != null) sb.Append("[size=").Append(V(c.bounds.size)).Append(']');
                string text = null;
                if (type.Name == "UberText" || type.Name == "TextMesh")
                {
                    var prop = type.GetProperty(type.Name == "TextMesh" ? "text" : "Text");
                    if (prop != null) text = prop.GetValue(comp, null) as string;
                }
                if (text != null)
                {
                    text = text.Replace("\n", "\\n").Replace("\r", "");
                    if (text.Length > 40) text = text.Substring(0, 40);
                    sb.Append("[text=\"").Append(text).Append("\"]");
                }
            }
            catch (Exception) { sb.Append("[?]"); }
        }
        return sb.ToString();
    }
}
