using System;
using System.Linq;
using UnityEngine;

// remix 9.19: a round coin on the board, made from the client's own weapon circle. The client's weapon on the board is a ring with its
// picture, the numbers, the glow, a dragon and the doors that close over it: only the ring and the picture stay. The reinforcements'
// empty weapon place is one (a grey disc, NativeReinforcements), a fight's relics are others (each relic's art, and a golden one
// behind it as its halo, NativeRunRelicStrips). Nothing is shipped or drawn by the plugin but the plain discs' colours.
internal static class NativeBoardCoin
{
    internal const string WeaponCircle = "Card_Play_Weapon.prefab:71f767d4f10681a45ac853936d1db800";
    private static Texture2D gold;

    // The ring with `picture` in it, inactive parts off and no collider; null when the client's loader is not up yet.
    internal static GameObject Make(Texture picture, string name)
    {
        GameObject made = NativeCardHistory.Load(WeaponCircle);
        if (made == null) return null;
        try
        {
            Actor actor = made.GetComponent<Actor>();
            if (actor == null || actor.m_portraitMesh == null) throw new MissingMemberException("the weapon's ring");
            Transform ring = actor.m_portraitMesh.transform;
            actor.SetPortraitTexture(picture);
            actor.enabled = false;
            foreach (Transform part in made.GetComponentsInChildren<Transform>(true))
                if (part != ring && !ring.IsChildOf(part)) part.gameObject.SetActive(false);
            foreach (Collider collider in made.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            made.name = name;
            return made;
        }
        catch { UnityEngine.Object.Destroy(made); throw; }
    }

    // The coin's picture zoomed so its disc shows the texture's square (left, bottom, side, in texture space): the disc's own texture
    // coordinates are read from its mesh when the client lets them be read, else taken as the whole texture. Returns what was found.
    internal static string Frame(GameObject coin, float left, float bottom, float side)
    {
        Actor actor = coin.GetComponent<Actor>();
        Material picture = actor == null ? null : actor.GetPortraitMaterial();
        if (picture == null) return "no picture material";
        float u0 = 0, v0 = 0, u1 = 1, v1 = 1;
        string seen = "mesh texture coordinates not readable, the whole texture assumed";
        try
        {
            Mesh mesh = actor.m_portraitMesh.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh != null && mesh.isReadable && mesh.uv.Length > 0)
            {
                Vector2[] uv = mesh.uv;
                u0 = uv.Min(p => p.x); u1 = uv.Max(p => p.x); v0 = uv.Min(p => p.y); v1 = uv.Max(p => p.y);
                seen = "mesh texture coordinates (" + u0.ToString("0.00") + "," + v0.ToString("0.00") + ")-(" + u1.ToString("0.00") + "," + v1.ToString("0.00") + ")";
            }
        }
        catch (Exception error) { seen = "mesh texture coordinates unread (" + error.Message + ")"; }
        if (u1 - u0 < 1e-3f || v1 - v0 < 1e-3f) { u0 = v0 = 0; u1 = v1 = 1; }
        float sx = side / (u1 - u0), sy = side / (v1 - v0);
        picture.mainTextureScale = new Vector2(sx, sy);
        picture.mainTextureOffset = new Vector2(left - u0 * sx, bottom - v0 * sy);
        return seen;
    }

    // The coin turned so its disc faces the camera (round on screen, not flattened by the board's tilt), about its own place.
    internal static void Face(GameObject coin, Camera view)
    {
        Transform disc = coin.GetComponent<Actor>()?.m_portraitMesh?.transform;
        MeshFilter filter = disc == null ? null : disc.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null || view == null) return;
        Bounds local = filter.sharedMesh.bounds;
        int thin = local.size.x <= local.size.y && local.size.x <= local.size.z ? 0 : local.size.y <= local.size.z ? 1 : 2;
        Vector3 axis = Vector3.zero;
        axis[thin] = 1;
        Vector3 normal = disc.TransformDirection(axis).normalized, middle = disc.TransformPoint(local.center);
        Vector3 toCamera = view.orthographic ? -view.transform.forward : view.transform.position - middle;
        if (normal.sqrMagnitude < 1e-8f || toCamera.sqrMagnitude < 1e-8f) return;
        toCamera.Normalize();
        if (Vector3.Dot(normal, toCamera) < 0) normal = -normal;
        coin.transform.rotation = Quaternion.FromToRotation(normal, toCamera) * coin.transform.rotation;
    }

    // A disc from `middle` at its centre to `rim` at its edge.
    internal static Texture2D Disc(string name, Color32 middle, Color32 rim, float spread = 1.4f)
    {
        const int size = 128;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float across = (x + .5f) / size * 2f - 1f, up = (y + .5f) / size * 2f - 1f;
                float t = Mathf.Clamp01((across * across + up * up) * spread);
                byte Mix(byte a, byte b) => (byte)Mathf.RoundToInt(Mathf.Lerp(a, b, t));
                pixels[y * size + x] = new Color32(Mix(middle.r, rim.r), Mix(middle.g, rim.g), Mix(middle.b, rim.b), 255);
            }
        var made = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp };
        made.SetPixels32(pixels);
        made.Apply(true);
        UnityEngine.Object.DontDestroyOnLoad(made);
        return made;
    }

    // Bright gold at the middle, deep gold at the edge: a relic's halo.
    internal static Texture2D Gold() => gold != null ? gold : gold = Disc("SoloStone relic halo", new Color32(255, 244, 190, 255), new Color32(222, 150, 34, 255), 1.1f);
}
