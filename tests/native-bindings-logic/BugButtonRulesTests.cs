// remix 9.9: the bug button's address, picture file and drawing (plugin/BugButtonRules.cs). Client-free.
internal static class BugButtonRulesTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("bug button: " + name);
        Console.WriteLine("PASS bug button: " + name);
    }

    private static bool Refuses(Action action)
    {
        try { action(); return false; } catch (Exception error) when (error is FormatException || error is ArgumentException) { return true; }
    }

    private static byte[] Tga(int width, int height, byte blue, byte green, byte red, byte alpha)
    {
        var file = new byte[18 + width * height * 4];
        file[2] = 2; file[12] = (byte)width; file[13] = (byte)(width >> 8); file[14] = (byte)height; file[16] = 32; file[17] = 8;
        for (int i = 18; i < file.Length; i += 4) { file[i] = blue; file[i + 1] = green; file[i + 2] = red; file[i + 3] = alpha; }
        return file;
    }

    internal static void Run()
    {
        Check(BugButtonRules.Form(" https://forms.example/abc ", "") == "https://forms.example/abc", "the config's address, trimmed");
        Check(BugButtonRules.Form("", "https://forms.example/built-in") == "https://forms.example/built-in", "the game's own when the config has none");
        Check(BugButtonRules.Form("") == null, "with no address in the config the button opens the Report Issue window");
        Check(new[] { "http://forms.example/a", "file:///C:/a.exe", "javascript:alert(1)", "forms.example", "C:\\a.exe", null, " " }.All(bad => BugButtonRules.Form(bad, "") == null),
            "anything but an https address is no form");

        string told = BugButtonRules.Filled(BugButtonRules.ReportForm, "0.5 9.23", "MAGE", "King & Co, round 3", new[] { "First Aid Kit", "50% + more" });
        Check(told.EndsWith("=0.5%209.23&entry.886385218=MAGE&entry.1678101168=King%20%26%20Co%2C%20round%203&entry.544583690=First%20Aid%20Kit%2C%2050%25%20%2B%20more"), "the form is filled with the run");
        Check(new[] { "VERSION", "CLASS", "BOSS", "RELICS" }.All(mark => !BugButtonRules.Filled(BugButtonRules.ReportForm, null, null, null, null).Contains(mark)), "with no run its fields are empty");
        string many = BugButtonRules.Filled(BugButtonRules.ReportForm, "9.23", "MAGE", "X", Enumerable.Repeat("A relic with quite a long name", 90).ToList());
        Check(many.Length <= BugButtonRules.LongestForm && many.EndsWith("%20more"), "many relics keep the address short enough");
        Check(BugButtonRules.Filled("https://forms.example/a", "1", "2", "3", null) == "https://forms.example/a", "another form is opened as it is");

        string post = BugButtonRules.Report("0.1.3", "Balance", "MAGE", "Azari, round 8", new[] { "First Aid Kit", "Battle Totem" });
        Check(post.StartsWith("**What happened:**\n") && post.Contains("**ChronoClash version:** 0.1.3\n**Mode:** Balance\n**Class:** MAGE\n**Boss:** Azari, round 8\n**Relics:** First Aid Kit, Battle Totem\n"),
            "the post for Discord tells the run");
        Check(BugButtonRules.Report(null, "Madness", null, null, null).Contains("**Class:** -\n**Boss:** -\n**Relics:** -\n"), "with no run it says so");
        string longPost = BugButtonRules.Report("0.1.3", "Madness", "MAGE", "X", Enumerable.Repeat("A relic with quite a long name", 90).ToList());
        Check(longPost.Length <= BugButtonRules.LongestReport && longPost.Contains(" more\n"), "many relics leave the player room to write");

        BugButtonRules.Picture bug = BugButtonRules.ReadTga(Tga(20, 10, 1, 2, 3, 255));
        Check(bug.Width == 20 && bug.Height == 10 && bug.Rgba[0] == 3 && bug.Rgba[1] == 2 && bug.Rgba[2] == 1 && bug.Rgba[3] == 255, "a picture is read as RGBA");
        byte[] cut = Tga(20, 10, 0, 0, 0, 0); Array.Resize(ref cut, 100);
        byte[] packed = Tga(20, 10, 0, 0, 0, 0); packed[2] = 10;
        Check(Refuses(() => BugButtonRules.ReadTga(cut)) && Refuses(() => BugButtonRules.ReadTga(packed)) && Refuses(() => BugButtonRules.ReadTga(Tga(400, 10, 0, 0, 0, 0))),
            "a cut, packed or oversized picture is refused");

        var button = new byte[BugButtonRules.PixelsWide * BugButtonRules.PixelsHigh * 4];
        for (int i = 0; i < button.Length; i++) button[i] = 200;
        BugButtonRules.Compose(button, bug);
        int At(int sheetX, int sheetY) => ((sheetY - BugButtonRules.Bottom) * BugButtonRules.Scale * BugButtonRules.PixelsWide + (sheetX - BugButtonRules.Left) * BugButtonRules.Scale) * 4;
        Check(button[At(174, 34)] == 3 && button[At(174, 34) + 2] == 1, "the bug stands where the gear's middle was");
        Check(button[At(174, 46)] == 25 && button[At(160, 34)] == 25, "the rest of the gear is the hole's dark");
        Check(button[At(174, 55)] == 200 && button[At(174, 12)] == 200 && button[At(140, 34)] == 200 && button[At(206, 34)] == 200, "the frame is the client's own");
        Check(button[At(174, 34) + 3] == 200 && Refuses(() => BugButtonRules.Compose(new byte[4], bug)), "the transparency stays, and a wrong size is refused");
    }
}
