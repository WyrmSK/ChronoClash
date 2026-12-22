using System;
using HarmonyLib;
using UnityEngine;

// The crown over a hero in the run's hero picker: its material says how many runs that class has won (RunCrowns) and the number is
// written on its band, white with a black outline. The crown is the client's own (a flat mesh over the "Victory" texture): only its
// colours change. The number is a copy of the button's class name text. A crown that cannot be dressed stays as the client draws it.
internal sealed class NativeHeroCrown : MonoBehaviour
{
    // The crown's mesh: x runs to the left of the crown as drawn (its u falls as x grows), z down the picture; the middle of its band.
    private static readonly Vector3 Band = new Vector3(0f, 0f, 0.0235f);
    // DigitWidth is of the mesh. Lift: how far below the middle of the text's box the digits are drawn, in digit widths (measured on a
    // 9.10 screen). Stroke: the outline the client gives its own texts of this font size (the class name has none).
    private const float DigitWidth = 0.101f, Lift = 0.425f, Stroke = 3f;
    private const string Sample = "88";
    // Where the crown lies in its texture: left, bottom, width and height.
    private static readonly Rect Part = new Rect(0.59f, 0.043f, 0.37f, 0.202f);

    private MeshRenderer crown;
    private Material native;
    private Component number;
    private float scale;
    private int wins, tries;

    internal static void Dress(HeroPickerButton button, int wins)
    {
        Transform mesh = button?.m_crown == null ? null : button.m_crown.transform.Find("Victory_Crown");
        var renderer = mesh == null ? null : mesh.GetComponent<MeshRenderer>();
        if (renderer == null) return;
        var dress = mesh.GetComponent<NativeHeroCrown>();
        if (dress == null)
        {
            if (wins < 1) return;
            dress = mesh.gameObject.AddComponent<NativeHeroCrown>();
            dress.crown = renderer;
            dress.native = renderer.sharedMaterial;
        }
        dress.Show(button, wins);
    }

    private void Show(HeroPickerButton button, int won)
    {
        wins = won;
        RunCrown tier = RunCrowns.Of(wins);
        crown.sharedMaterial = RunCrowns.Repaints(tier) ? NativeButtonTint.Repainted(native, "Crown" + tier, (pixel, u, v) => Paint(tier, pixel, u, v)) : native;
        if (number == null && wins > 0) number = Number(button);
        if (number == null) return;
        number.gameObject.SetActive(wins > 0);
        ProfileFormKit.SetText(number, Sample);
        number.transform.localScale = Vector3.one * scale;
        tries = 0;
        enabled = true;
    }

    private static Color32 Paint(RunCrown tier, Color32 p, float u, float v)
    {
        if (p.a == 0 || !Part.Contains(new Vector2(u, v))) return p;
        int[] c = RunCrowns.Paint(tier, (0.299 * p.r + 0.587 * p.g + 0.114 * p.b) / 255, (u - Part.xMin) * 1024, (Part.yMax - v) * 1024);
        return new Color32((byte)c[0], (byte)c[1], (byte)c[2], p.a);
    }

    private Component Number(HeroPickerButton button)
    {
        Component label = AccessTools.Field(typeof(HeroPickerButton), "m_classLabel").GetValue(button) as Component;
        if (label == null || ProfileFormKit.TextType == null) return null;
        GameObject copy = Instantiate(label.gameObject, transform);
        copy.name = "SoloStoneCrownNumber";
        foreach (Transform node in copy.GetComponentsInChildren<Transform>(true))
            if (node != null && node.gameObject != copy && node.name.StartsWith("UberText_RenderObject", StringComparison.Ordinal)) DestroyImmediate(node.gameObject);
        Component text = copy.GetComponent(ProfileFormKit.TextType);
        copy.layer = gameObject.layer;
        copy.transform.rotation = label.transform.rotation; // It reads as the class name does.
        scale = 1f / transform.localScale.x;
        Set(text, "GameStringLookup", false); Set(text, "UseEditorText", false); Set(text, "RichText", false);
        Set(text, "WordWrap", false); Set(text, "ResizeToFit", false);
        Set(text, "Alignment", "Center"); Set(text, "Anchor", "Middle");
        Set(text, "Outline", true); Set(text, "OutlineSize", Stroke); Set(text, "OutlineColor", Color.black); Set(text, "TextColor", Color.white);
        Set(text, "RenderQueue", Math.Max(0, native.renderQueue - 3000) + 1); // Over the crown.
        Place(copy.transform, transform.TransformPoint(Band));
        AccessTools.Method(ProfileFormKit.TextType, "Show")?.Invoke(text, null);
        return text;
    }

    // A little toward the viewer (text is seen from its back), so the band never cuts it.
    private void Place(Transform text, Vector3 at) => text.position = at - text.forward * (0.02f * Unit);

    private float Unit => transform.TransformVector(Vector3.right).magnitude;

    private static void Set(Component text, string property, object value)
    {
        var p = AccessTools.Property(ProfileFormKit.TextType, property);
        if (p != null && p.CanWrite) p.SetValue(text, value is string s && p.PropertyType.IsEnum ? Enum.Parse(p.PropertyType, s) : value, null);
    }

    // The client builds the text a frame or more after it is set: once the sample has a width, that gives the size of a digit; then the
    // number itself is written and centred on the band. One that never gets a width is taken away.
    private void LateUpdate()
    {
        if (number == null) { enabled = false; return; }
        try
        {
            if (++tries > 600) throw new InvalidOperationException("the client never drew it");
            Transform text = number.transform;
            float wide = Width(text.right);
            if (wide <= 0) return;
            text.localScale *= Sample.Length * DigitWidth * Unit / wide;
            Place(text, transform.TransformPoint(Band));
            ProfileFormKit.SetText(number, wins.ToString());
            Bounds? drawn = ProfileFormKit.RenderedBounds(number, true);
            if (drawn.HasValue)
            {
                Vector3 off = transform.TransformPoint(Band) - drawn.Value.center;
                text.position += text.right * Vector3.Dot(off, text.right) + text.up * (Vector3.Dot(off, text.up) + Lift * DigitWidth * Unit);
            }
            NativeButtonTint.Log?.LogInfo("HERO_CROWN wins=" + wins + " crown=" + RunCrowns.Of(wins) + " drawn=" + (drawn.HasValue ? (drawn.Value.size / Unit).ToString() : "none"));
        }
        catch (Exception error)
        {
            number.gameObject.SetActive(false);
            NativeButtonTint.Log?.LogWarning("HERO_CROWN number left out: " + error.Message);
        }
        enabled = false;
    }

    private float Width(Vector3 right)
    {
        Bounds? drawn = ProfileFormKit.RenderedBounds(number, true);
        return drawn.HasValue ? Along(drawn.Value, right) : 0f;
    }

    private static float Along(Bounds box, Vector3 axis) => Math.Abs(box.size.x * axis.x) + Math.Abs(box.size.y * axis.y) + Math.Abs(box.size.z * axis.z);
}
