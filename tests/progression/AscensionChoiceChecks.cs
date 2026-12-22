using System.Xml.Serialization;
using EngineCards = SabberStoneCore.Model.Cards;

// remix.8: the run screen's Ascension button on the save (LocalProfile.AscensionOf / ChooseAscension). Only an unlocked level
// can be chosen; the highest is stored as -1 so a later unlock moves the next run up with it; the choice survives a reload
// and the next run starts at it.
internal static class AscensionChoiceChecks
{
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); Console.WriteLine("PASS " + message); }

    static void Reject(Action action, string message)
    {
        try { action(); }
        catch (Exception) { Console.WriteLine("PASS " + message); return; }
        throw new Exception(message + ": not refused");
    }

    static bool Playable(string id) { try { return EngineCards.FromId(id).Implemented; } catch (KeyNotFoundException) { return false; } }
    static bool Labelled(string id) { try { return EngineCards.FromId(id) != null; } catch (KeyNotFoundException) { return false; } }

    internal static void Run(string dir)
    {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "runs", "complete-run.json"));
        const string block = "\"ascension\": [{ \"level\": 1, \"playerHealthBase\": -5 }, { \"level\": 2, \"lootOptions\": 2 }, { \"level\": 3, \"treasureOptions\": 2 }],";
        RunDefinition definition = RunDefinition.Parse(text.Replace("\"version\": 1,", "\"version\": 1, " + block));
        var engine = new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled, null, RunAffixCards.Engine));
        string path = Path.Combine(dir, "ascension-choice.xml");
        using (var profile = new LocalProfile(path))
        {
            profile.CommitChange(next => 0);
            Check(profile.AscensionOf(definition) == (0, 0), "ascension button: a fresh save has nothing unlocked and starts at 0");
            Reject(() => profile.ChooseAscension(definition, 1), "ascension button: a level not unlocked is refused");
            Check(profile.ChooseAscension(definition, 0) == 0, "ascension button: level 0 can always be chosen");
        }
        var serializer = new XmlSerializer(typeof(LocalProfileData));
        LocalProfileData data;
        using (var stream = File.OpenRead(path)) data = (LocalProfileData)serializer.Deserialize(stream);
        LocalRunSlot slot = data.Runs.Single(s => s.Definition == definition.Id);
        Check(slot.AscensionChoice == -1, "ascension button: choosing the highest unlocked stores -1");
        slot.AscensionUnlocked = 3;
        using (var stream = File.Create(path)) serializer.Serialize(stream, data);
        using (var profile = new LocalProfile(path))
        {
            Check(profile.AscensionOf(definition) == (3, 3), "ascension button: by default the next run starts at the highest unlocked");
            Check(profile.ChooseAscension(definition, 1) == 1 && profile.AscensionOf(definition) == (3, 1), "ascension button: a lower level is kept");
        }
        using (var profile = new LocalProfile(path))
        {
            Check(profile.AscensionOf(definition) == (3, 1), "ascension button: the choice survives a reload");
            Reject(() => profile.ChooseAscension(definition, 4), "ascension button: a level above the unlocked ones is refused");
            RunState state = profile.StartRun(engine, "MAGE", "HERO_08", 11);
            Check(state.Remix.Ascension == 1, "ascension button: the next run starts at the chosen level");
            Check(profile.ChooseAscension(definition, 3) == 3, "ascension button: choosing again during a run sets the next run's level");
            Check(profile.RunOf(definition).Remix.Ascension == 1, "ascension button: the run under way keeps the level it started at");
        }

        // remix.8.3: a number affix stacks ("reinforced" twice is +4 Health), so the save keeps the same name twice. It refused
        // such a run ("run affixes") and a pick that stacked one was never saved.
        using (var stream = File.OpenRead(path)) data = (LocalProfileData)serializer.Deserialize(stream);
        string card = data.Runs.Single(s => s.Definition == definition.Id).Run.Deck.First();
        data.Runs.Single(s => s.Definition == definition.Id).Run.Affixes =
            new List<LocalRunAffix> { new LocalRunAffix { Card = card, Affixes = new List<string> { "empowered", "reinforced", "reinforced" } } };
        // As a save from before remix 8.15 wrote it: by card id, no copies.
        data.Runs.Single(s => s.Definition == definition.Id).Run.Copies.Clear();
        data.Runs.Single(s => s.Definition == definition.Id).Run.CopyModel = 0;
        using (var stream = File.Create(path)) serializer.Serialize(stream, data);
        using (var profile = new LocalProfile(path))
            Check(RunCopies.Of(profile.RunOf(definition), card).Count(c => c.Affixes.SequenceEqual(new[] { "empowered", "reinforced", "reinforced" })) == 1
                && RunCopies.Of(profile.RunOf(definition), card).Count(c => c.Affixes.Count > 0) == 1,
                "run save: a stacked number affix (the same name twice) of an old save loads as it was, on one copy (remix 8.15)");
    }
}
