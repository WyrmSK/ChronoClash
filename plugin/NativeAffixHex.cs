using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// remix.8.4: the run affix plate's shape, drawn in code: a flat elongated hexagon as wide as its name (RunAffixPlates.Hexagon,
// Width; Stretch sets it) with a thin
// lighter border (RunAffixPlates.Inset), in the tier's colours (RunAffixPlates.TierFill, TierBorder). Our own mesh and a
// two-pixel texture made at run time; nothing is shipped.
//
// It dresses a copy of the client's minion-type plate (NativeRacePlate): the copy keeps its white outlined type text, and
// its banner's renderers are turned off. The hexagon is drawn in the banner's own place (its transform, its mesh's middle
// plane) with a copy of the banner's own material (the client's shader and render queue) carrying our texture instead of
// the banner's art. So it draws exactly where and when the banner did, over any card frame (Signature and Diamond ones
// included), and the copy's placement (NativeRunAffixPlates) is unchanged.
// remix 8.34: the run offers' archetype plates (NativeRunArchetypePlates) are the same hexagon in each archetype's colours
// (RunArchetypePlates.Table), under the offered card.
internal static class NativeAffixHex
{
    // The hexagon's height against the client banner's (its mesh's height as drawn).
    internal const float Height = 1f;
    // Where the two colours sit in the texture: the border's texel, the fill's.
    private static readonly Vector2 BorderUv = new Vector2(0.25f, 0.5f), FillUv = new Vector2(0.75f, 0.5f);

    private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
    private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
    private static int loggedVersion = -1;

    // Turns `copy` (a NativeRacePlate copy) into the tier's hexagon plate, `width` of its heights wide. Throws when the copy
    // has no banner mesh to stand in for.
    internal static void Dress(GameObject copy, string tier, float width) =>
        Dress(copy, "tier " + (tier ?? "common"), RunAffixPlates.TierFill(tier), RunAffixPlates.TierBorder(tier), width);

    // remix 8.34: the same plate in any two colours ("#RRGGBB"): the offers' archetype plates (NativeRunArchetypePlates).
    // `colours` names the pair (its material is kept per banner material and name).
    internal static void Dress(GameObject copy, string colours, string fill, string border, float width)
    {
        MeshFilter frame = Frame(copy) ?? throw new InvalidOperationException("the plate copy has no banner mesh");
        var banner = frame.GetComponent<Renderer>();
        Material source = banner.sharedMaterial ?? throw new InvalidOperationException("the plate's banner has no material");
        foreach (Renderer renderer in copy.GetComponentsInChildren<Renderer>(true))
            if (!ProfileFormKit.InText(renderer.transform)) renderer.enabled = false;

        var hex = new GameObject("SoloStoneAffixHex");
        hex.layer = frame.gameObject.layer;
        hex.transform.SetParent(frame.transform, false);
        hex.AddComponent<MeshFilter>().sharedMesh = MeshFor(copy.transform, frame, width);
        var drawn = hex.AddComponent<MeshRenderer>();
        drawn.sharedMaterial = MaterialFor(source, colours, fill, border);
        drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        drawn.receiveShadows = false;
        if (loggedVersion != NativeRacePlate.Version)
        {
            loggedVersion = NativeRacePlate.Version;
            NativeRacePlate.Log?.LogInfo("HEX_PLATE hexagon in place of " + frame.name + " (" + source.shader.name + ", queue " + drawn.sharedMaterial.renderQueue
                + ", textures " + string.Join("/", TextureNames(source)) + "): " + meshes.Count + " shape(s), " + materials.Count + " colour set(s)");
        }
    }

    // The plate `width` of its heights wide (RunAffixPlates.Width), its height and middle where they were.
    internal static void Stretch(GameObject copy, float width)
    {
        MeshFilter frame = Frame(copy);
        Transform hex = frame == null ? null : frame.transform.Find("SoloStoneAffixHex");
        var filter = hex == null ? null : hex.GetComponent<MeshFilter>();
        if (filter == null) throw new InvalidOperationException("the plate copy has no hexagon");
        filter.sharedMesh = MeshFor(copy.transform, frame, width);
    }

    // The banner: the copy's largest mesh outside its text.
    private static MeshFilter Frame(GameObject copy) => copy.GetComponentsInChildren<MeshFilter>(true)
        .Where(f => f.sharedMesh != null && !ProfileFormKit.InText(f.transform) && f.GetComponent<Renderer>() != null)
        .OrderByDescending(f => f.sharedMesh.bounds.size.sqrMagnitude).FirstOrDefault();

    // The hexagon in the banner's own space: in its mesh's middle plane, centred on it, as tall as it is drawn, `width`
    // times as wide as drawn (the banner's scale on a card need not be even, so each axis is measured as drawn).
    private static Mesh MeshFor(Transform root, MeshFilter frame, float width)
    {
        // Widths a hundredth of a height apart share a mesh (a few hundred at most, each a few dozen vertices; kept, since
        // live plates use them).
        width = Mathf.Max(RunAffixPlates.Width(0), Mathf.Round(width * 100f) / 100f);
        Bounds bounds = frame.sharedMesh.bounds;
        // How long one unit of each of the banner's axes is on a card, against the others.
        var unit = new float[3];
        for (int a = 0; a < 3; a++)
        {
            Vector3 axis = Vector3.zero;
            axis[a] = 1;
            Vector3 v = root.InverseTransformVector(frame.transform.TransformVector(axis));
            unit[a] = Vector3.Scale(v, NativeRacePlate.Scale).magnitude;
        }
        var extent = new float[3];
        for (int a = 0; a < 3; a++) extent[a] = bounds.size[a] * unit[a];
        int[] order = Enumerable.Range(0, 3).OrderBy(a => extent[a]).ToArray();
        int normal = order[0], up = order[1], across = order[2];
        if (unit[across] <= 0 || unit[up] <= 0 || extent[up] <= 0) throw new InvalidOperationException("the plate's banner has no size");

        string key = frame.sharedMesh.GetInstanceID() + "/" + NativeRacePlate.Version + "/" + across + up + normal + "/" + extent[up].ToString("R") + "/"
            + unit[across].ToString("R") + "/" + unit[up].ToString("R") + "/" + width.ToString("0.00");
        if (meshes.TryGetValue(key, out Mesh made) && made != null) return made;

        float height = extent[up] * NativeAffixHex.Height;
        float[] outer = RunAffixPlates.Hexagon(height, width), inner = RunAffixPlates.Inset(outer, height * RunAffixPlates.BorderShare);
        Vector3 Local(float x, float y)
        {
            Vector3 at = bounds.center;
            at[across] += x / unit[across];
            at[up] += y / unit[up];
            return at;
        }

        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        int n = outer.Length / 2;
        // The fill: a fan from the middle over the inner hexagon.
        int middle = vertices.Count;
        vertices.Add(Local(0, 0));
        uvs.Add(FillUv);
        for (int i = 0; i < n; i++) { vertices.Add(Local(inner[2 * i], inner[2 * i + 1])); uvs.Add(FillUv); }
        for (int i = 0; i < n; i++) triangles.AddRange(new[] { middle, middle + 1 + i, middle + 1 + (i + 1) % n });
        // The border: a band between the outer and the inner hexagon.
        int ring = vertices.Count;
        for (int i = 0; i < n; i++)
        {
            vertices.Add(Local(outer[2 * i], outer[2 * i + 1]));
            vertices.Add(Local(inner[2 * i], inner[2 * i + 1]));
            uvs.Add(BorderUv);
            uvs.Add(BorderUv);
        }
        for (int i = 0; i < n; i++)
        {
            int o = ring + 2 * i, k = ring + 2 * ((i + 1) % n);
            triangles.AddRange(new[] { o, k, o + 1, o + 1, k, k + 1 });
        }
        // Both faces: whichever way the banner faces the camera, and whatever the shader culls.
        int front = triangles.Count;
        for (int t = 0; t < front; t += 3) triangles.AddRange(new[] { triangles[t], triangles[t + 2], triangles[t + 1] });

        var mesh = new Mesh { name = "SoloStoneAffixHex" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(Enumerable.Repeat((Color32)Color.white, vertices.Count).ToList());
        Vector3 facing = Vector3.zero;
        facing[normal] = 1;
        mesh.SetNormals(Enumerable.Repeat(facing, vertices.Count).ToList());
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        meshes[key] = mesh;
        return mesh;
    }

    // The banner's material (the client's shader, render queue and settings) with the two colours in place of its art: a
    // two-texel texture, read at the texels' centres without blending.
    private static Material MaterialFor(Material source, string colours, string fill, string border)
    {
        string key = source.GetInstanceID() + "/" + colours + "/" + fill + "/" + border;
        if (materials.TryGetValue(key, out Material made) && made != null) return made;
        var texture = new Texture2D(2, 1, TextureFormat.RGBA32, false)
        {
            name = "SoloStoneAffixHex " + colours,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
        };
        texture.SetPixels(new[] { Colour(border), Colour(fill) });
        texture.Apply(false, true);
        var material = new Material(source) { name = "SoloStoneAffixHex " + colours, renderQueue = source.renderQueue };
        // The shader's main texture: _MainTex, or else its first texture.
        string slot = material.HasProperty("_MainTex") ? "_MainTex" : TextureNames(source).FirstOrDefault(n => n != "?")
            ?? throw new InvalidOperationException("the plate's shader " + source.shader.name + " takes no texture");
        material.SetTexture(slot, texture);
        material.SetTextureScale(slot, Vector2.one);
        material.SetTextureOffset(slot, Vector2.zero);
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
        materials[key] = material;
        return material;
    }

    private static Color Colour(string hex)
    {
        float[] rgb = RunAffixPlates.Rgb(hex);
        return new Color(rgb[0], rgb[1], rgb[2], 1f);
    }

    private static IEnumerable<string> TextureNames(Material material)
    {
        try { return material.GetTexturePropertyNames(); }
        catch (Exception) { return new[] { "?" }; }
    }
}
