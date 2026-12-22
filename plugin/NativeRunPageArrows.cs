using System;
using System.Collections.Generic;
using UnityEngine;
using Kit = NativeRunVisitKit;
using L = RunVisitLayout;

// Remix 13/12: the page arrows of the visit screens, one helper for every screen that had "More" (RunPageArrows says what
// they are and why; user: «en vez de MORE hay que añadir flechas para atrás y para adelante»):
// - 8.14 screens (NativeRunClassicShop, NativeRunClassicLab, the 8.14 event): two Back clones made with the store's other
//   buttons (ShowClassic) and the count plate (CountPlate); NativeRunScreenFrame puts the three in the actions row's middle,
//   where "More" sat. The 8.14 event has no frame: its arrows and count stay on one line of the old stack above Back.
// - v2 screens (NativeRunShopScreen, NativeRunEventScreen): the kit's buttons on RunVisitLayout's PageBefore, PageCount and
//   PageAfter, inside the box "More" had (ShowVisit).
// remix 8.37: the arrows wrap around (RunPageArrows.Target), so neither is ever grey once a tab has two pages. A press turns the page through
// the run's own change (NativeRunShop.Press, RunEngine.ShopTurnPage): saved, served again, the new page comes in.
internal static class NativeRunPageArrows
{
    // The plate's luminance times these (NativeButtonTint): the blue "More" had, and the grey of a used action.
    private static readonly Color On = NativeRunScreenFrame.Secondary, Off = NativeRunScreenFrame.Used;
    private const string CountKey = "PageCount";

    private static UIBButton before, after;

    // The 8.14 arrows on screen (null when hidden).
    internal static UIBButton Before => Shown(before);
    internal static UIBButton After => Shown(after);
    internal static IEnumerable<UIBButton> Arrows => new[] { Before, After };

    // A press: the page before (-1) or after (+1) the one on screen.
    internal static void Turn(int step) => NativeRunShop.Press(RunPageArrows.Press(step), () => NativeRunShop.Actions?.Turn?.Invoke(step) == true);

    // ---- 8.14.

    // The two arrows above Back on `slot` (the frame moves them into the actions row once the cards have landed). stack: the
    // screen has no frame (the 8.14 event), so the arrows and the count stay on that slot's line, around Back's centre.
    internal static void ShowClassic(UIBButton back, RunEngine engine, RunState run, int slot, bool stack)
    {
        int page = run.Remix.Shop.Page, pages = engine.ShopPages(run);
        if (back == null || !RunPageArrows.Shown(pages)) { HideClassic(); return; }
        before = Arrow(before, back, RunPageArrows.Before, page, pages, slot);
        after = Arrow(after, back, RunPageArrows.After, page, pages, slot);
        if (!stack) { NativeRunClassicKit.HidePlate(CountKey); return; }
        UIBButton count = CountPlate(back, engine, run);
        Camera camera = NativeRunClassicKit.CameraOf(back);
        RunScreenLayout.Box backBox = NativeRunClassicKit.Measure(back);
        if (camera == null || backBox.Empty) return;
        float gap = NativeRunScreenFrame.Apart(back, backBox.H), arrow = Math.Max(Width(before), Width(after)), wide = Width(count);
        float[] xs = RunPageArrows.StackCentres(backBox.CenterX, arrow, wide, gap);
        float y = backBox.CenterY + NativeRunOfferButtons.Step(back, backBox.H) * slot;
        var line = new[] { before, count, after };
        for (int i = 0; i < 3; i++)
            if (line[i] != null) NativeRunClassicKit.PlaceAt(line[i], RunScreenLayout.Box.FromCenter(xs[i], y, i == 1 ? wide : arrow, backBox.H));
    }

    // The count between the arrows: a plate that shows a value (the native brown plate, disabled), as the 8.14 counters.
    internal static UIBButton CountPlate(UIBButton back, RunEngine engine, RunState run)
    {
        int pages = engine.ShopPages(run);
        if (back == null || !RunPageArrows.Shown(pages)) { NativeRunClassicKit.HidePlate(CountKey); return null; }
        return NativeRunClassicKit.Plate(back, CountKey, RunPageArrows.Count(run.Remix.Shop.Page, pages), null, Color.white, RunPageArrows.CountFit);
    }

    // A frame's actions row: the arrows on screen and, with them, the count plate.
    internal static void Fill(RunScreenSpec spec, UIBButton back, RunEngine engine, RunState run)
    {
        spec.PageBefore = Before;
        spec.PageAfter = After;
        if (spec.PageBefore != null && spec.PageAfter != null) spec.PageCount = CountPlate(back, engine, run);
        else NativeRunClassicKit.HidePlate(CountKey);
    }

    internal static void HideClassic()
    {
        if (before != null) before.gameObject.SetActive(false);
        if (after != null) after.gameObject.SetActive(false);
        NativeRunClassicKit.HidePlate(CountKey);
    }

    private static UIBButton Arrow(UIBButton button, UIBButton back, int step, int page, int pages, int slot)
    {
        if (button == null || button.transform.parent != back.transform.parent)
        {
            if (button != null) UnityEngine.Object.Destroy(button.gameObject);
            button = NativeRunOfferButtons.Create(back, step < 0 ? "SoloStoneRunPageBefore" : "SoloStoneRunPageAfter", () => Turn(step));
            NativeRunClassicKit.Remember(button);
        }
        bool can = RunPageArrows.CanTurn(page, pages, step);
        NativeRunClassicKit.Label(button, RunPageArrows.Glyph(step), RunPageArrows.ArrowFit);
        NativeRunOfferButtons.Place(button, back, slot);
        NativeRunClassicKit.Tint(button, can ? "RunSecondary" : "RunUsed", can ? On : Off);
        button.gameObject.SetActive(true);
        button.SetEnabled(can);
        return button;
    }

    private static float Width(UIBButton button) => button == null ? 0f : NativeRunClassicKit.Measure(button).W;

    private static UIBButton Shown(UIBButton button) => button != null && button.gameObject.activeSelf ? button : null;

    // ---- v2.

    // The arrows and the count on the v2 grid's bottom row, centred on 640 where "More" was.
    internal static void ShowVisit(RunEngine engine, RunState run)
    {
        int page = run.Remix.Shop.Page, pages = engine.ShopPages(run);
        if (!RunPageArrows.Shown(pages)) return;
        VisitArrow(RunPageArrows.Before, L.PageBefore, page, pages);
        Kit.Button("PageCount", RunPageArrows.Count(page, pages), L.PageCount, null, Kit.Brown, null);
        VisitArrow(RunPageArrows.After, L.PageAfter, page, pages);
        Kit.Note("arrows " + RunPageArrows.Describe(page, pages));
    }

    private static void VisitArrow(int step, RunVisitLayout.Box box, int page, int pages)
    {
        bool can = RunPageArrows.CanTurn(page, pages, step);
        Kit.Button(step < 0 ? "PageBefore" : "PageAfter", RunPageArrows.Glyph(step), box, can ? "Secondary" : "Locked", can ? Kit.Blue : Kit.Grey,
            can ? () => Turn(step) : (Action)null);
    }
}
