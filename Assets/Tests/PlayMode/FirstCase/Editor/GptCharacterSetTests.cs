using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// characters-05 (Saleh: "characters use only the new ChatGPT assets"): the travellers the real CaseFactory
/// generates over days 1 to 21 at three run seeds are drawn from the 80s (ChatGPT) set only. It lives in
/// Assembly-CSharp-Editor because the EditMode assembly cannot see CaseFactory.
/// </summary>
public class GptCharacterSetTests
{
    private static readonly int[] Seeds3 = { 12345, 777, 4242 };
    private const int Days = 21;

    private static string RetroFolder => Path.Combine(Application.dataPath, "Art/Characters/Resources/Characters", LookArtSets.Retro);

    private static bool Has80s(string name) => File.Exists(Path.Combine(RetroFolder, name + ".png"));

    /// <summary>A layer the look can lose without a hole: the rest of the figure is whole without it.</summary>
    private static bool Optional(LookLayer layer) =>
        layer == LookLayer.Accessory || layer == LookLayer.Headwear || layer == LookLayer.FacialHair || layer == LookLayer.HairBack;

    [Test]
    public void GptNations_AreDrawnInTheFolder()
    {
        foreach (string nation in LookArtSets.GptNations)
            Assert.IsTrue(Directory.GetFiles(RetroFolder, $"outfit_?_{nation}_*.png").Length > 0, $"{nation} has no 80s outfit");
    }

    [Test]
    public void GeneratedTravellers_DrawOnlyTheGptSet_Days1To21_ThreeSeeds()
    {
        var lib = AssetDatabase.LoadAssetAtPath<ContentLibrarySO>("Assets/Data/Content Library/ContentLibrary_Main.asset");
        var run = Resources.Load<RunConfigSO>("RunConfig");
        Assert.IsNotNull(lib);
        Assert.IsNotNull(run);

        int travellers = 0, nativeClassic = 0, premades = 0;
        var holes = new List<string>();
        var dropped = new SortedDictionary<string, int>();
        var perNation = new SortedDictionary<string, int[]>();   // "nation/sex" -> {travellers, classic under the old rule}
        var standIn = new SortedDictionary<string, SortedSet<string>>();
        var egyptParts = new SortedDictionary<string, int>();      // nation -> parts drawn from another nation's files (the StandInNation), per layer-less count
        var egyptTravellers = new SortedDictionary<string, int>(); // nation -> travellers with at least one such part
        var ownStandIn = new SortedDictionary<string, int>();      // nation -> parts drawn from the same nation's other era
        foreach (int seed in Seeds3)
        {
            WorldState world = DayCycle.NewWorld(run, lib, seed);
            for (int day = 1; day <= Days; day++)
            {
                world.day = day;
                DayPlanSO plan = lib.GetDayPlan(day);
                if (plan == null)
                    continue;
                InterviewDay interview = TimelineService.BuildInterviewDay(lib, world, new ShiftLedger());
                TodaysWorld today = lib.BuildToday(plan, world);
                List<CaseInstance> cases = new CaseFactory(lib, today, true).GenerateDayCases(plan, world, Seeds.Day(world.runSeed, world.day), interview, true);
                foreach (CaseInstance inst in cases)
                    foreach (TravellerLook look in new[] { inst.look, inst.PhotoLook })
                    {
                        if (look == null || look.Parts.Count == 0)
                            continue;
                        bool photo = look != inst.look;
                        if (look.PremadeId != null)
                        {
                            if (!photo) premades++;
                            // A premade drawn whole needs its 80s picture: a classic-only one draws no portrait (sayyab, 2026-12-12).
                            foreach (LookPart whole in look.Parts)
                                if (LookArtSets.RetroName(whole.Key.Name, Has80s) == null)
                                    holes.Add($"seed {seed} day {day} {whole.Key.Name}");
                            continue;
                        }
                        string who = look.Parts.Where(p => p.Layer == LookLayer.Outfit).Select(p => p.Key.NationId).FirstOrDefault() ?? "none";
                        string row = $"{who}/{look.Gender}";
                        if (!photo)
                        {
                            travellers++;
                            bool old = look.Parts.All(p => Has80s(p.Key.Name));
                            if (!old) nativeClassic++;
                            if (!perNation.TryGetValue(row, out int[] c)) perNation[row] = c = new int[2];
                            c[0]++; c[1] += old ? 0 : 1;
                        }
                        bool wearsOther = false;
                        foreach (LookPart part in look.Parts)
                        {
                            string drawn = LookArtSets.RetroName(part.Key.Name, Has80s);
                            if (!photo && drawn != null && drawn != part.Key.Name)
                            {
                                string nation = part.Key.NationId ?? "none";
                                if (drawn.Split('_').ElementAtOrDefault(2) != nation)
                                {
                                    wearsOther = true;
                                    egyptParts[nation] = (egyptParts.TryGetValue(nation, out int e) ? e : 0) + 1;
                                }
                                else
                                    ownStandIn[nation] = (ownStandIn.TryGetValue(nation, out int o) ? o : 0) + 1;
                            }
                            if (drawn == null && Optional(part.Layer)) { dropped[part.Layer.ToString()] = (dropped.TryGetValue(part.Layer.ToString(), out int n) ? n : 0) + 1; continue; }
                            if (drawn == null) { holes.Add($"seed {seed} day {day} {part.Key.Name}"); continue; }
                            if (drawn != part.Key.Name && !photo)
                            {
                                if (!standIn.TryGetValue(row, out var set)) standIn[row] = set = new SortedSet<string>();
                                set.Add($"{part.Key.Name} -> {drawn}");
                            }
                        }
                        if (wearsOther && !photo)
                            egyptTravellers[who] = (egyptTravellers.TryGetValue(who, out int w) ? w : 0) + 1;
                    }
            }
        }

        var sb = new StringBuilder();
        sb.AppendLine($"[GPT-SET] travellers {travellers} premades {premades}; generated travellers with a classic part under the old rule: {nativeClassic}; holes {holes.Count}");
        foreach (var kv in perNation) sb.AppendLine($"[GPT-SET] {kv.Key}: {kv.Value[0]} travellers, {kv.Value[1]} drew classic under the old rule");
        foreach (var kv in dropped) sb.AppendLine($"[GPT-SET] optional {kv.Key} not drawn (no GPT stand-in): {kv.Value}");
        foreach (var kv in standIn) sb.AppendLine($"[GPT-SET] stand-ins {kv.Key}: {kv.Value.Count} (e.g. {string.Join("; ", kv.Value.Take(3))})");
        foreach (string n in perNation.Keys.Select(k => k.Split('/')[0]).Distinct())
            sb.AppendLine($"[GPT-SET] egypt stand-ins {n}: {(egyptParts.TryGetValue(n, out int ep) ? ep : 0)} parts on {(egyptTravellers.TryGetValue(n, out int et) ? et : 0)} travellers; same-nation other-era stand-ins {(ownStandIn.TryGetValue(n, out int os) ? os : 0)}{(LookArtSets.GptNations.Contains(n) ? " (complete set)" : string.Empty)}");
        foreach (string h in holes.Distinct().Take(40)) sb.AppendLine("[GPT-SET] HOLE " + h);
        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(Application.dataPath, "../Library/QA/gpt_set_report.txt"), sb.ToString());

        Assert.Greater(travellers, 100, "the sweep generated travellers");
        foreach (string nation in LookArtSets.GptNations)
            Assert.AreEqual(0, egyptParts.TryGetValue(nation, out int left) ? left : 0, $"{nation} is a complete set: no part of its travellers is drawn from another nation's files");
        Assert.IsEmpty(holes, "a required layer (body, head, outfit, hair) with no GPT drawing:\n" + string.Join("\n", holes.Distinct().Take(40)));
    }

    private static string KeyOn(TravellerLook look, LookLayer layer) => look.PartOn(layer)?.Key.Name;

    /// <summary>
    /// The repeat issue of 2026-12-01 ("the traveller is not the person in the passport"): for every generated
    /// traveller of every nation and sex, an honest photo draws the same head, hair and hair back as the traveller
    /// at the window (the civil 2150 hair only when headwear hides the hair), and a forged photo (Looks.Stranger)
    /// draws another head and, for a hair that takes a colour, another hair.
    /// </summary>
    [Test]
    public void AnHonestPhoto_IsThePersonAtTheWindow_AForgedPhotoIsNot_EveryNationAndSex()
    {
        var lib = AssetDatabase.LoadAssetAtPath<ContentLibrarySO>("Assets/Data/Content Library/ContentLibrary_Main.asset");
        var run = Resources.Load<RunConfigSO>("RunConfig");
        Assert.IsNotNull(lib);
        Assert.IsNotNull(run);

        var seen = new SortedDictionary<string, int>();
        var faults = new List<string>();
        var rng = new SeededRandom(7);
        foreach (int seed in Seeds3)
        {
            WorldState world = DayCycle.NewWorld(run, lib, seed);
            for (int day = 1; day <= Days; day++)
            {
                world.day = day;
                DayPlanSO plan = lib.GetDayPlan(day);
                if (plan == null)
                    continue;
                InterviewDay interview = TimelineService.BuildInterviewDay(lib, world, new ShiftLedger());
                TodaysWorld today = lib.BuildToday(plan, world);
                foreach (CaseInstance inst in new CaseFactory(lib, today, true).GenerateDayCases(plan, world, Seeds.Day(world.runSeed, world.day), interview, true))
                {
                    TravellerLook look = inst.look;
                    if (look == null || look.Parts.Count == 0 || look.PremadeId != null)
                        continue;
                    string row = $"{KeyOn(look, LookLayer.Outfit)?.Split('_').ElementAtOrDefault(2) ?? "none"}/{look.Gender}";
                    seen[row] = (seen.TryGetValue(row, out int n) ? n : 0) + 1;
                    string at = $"seed {seed} day {day} {row}";

                    TravellerLook own = Looks.PhotoLook(look, Looks.CivilVariant(inst.kind));
                    if (KeyOn(own, LookLayer.Head) != KeyOn(look, LookLayer.Head)) faults.Add($"{at}: honest photo head {KeyOn(own, LookLayer.Head)} vs {KeyOn(look, LookLayer.Head)}");
                    if (KeyOn(look, LookLayer.Hair) != null && KeyOn(own, LookLayer.Hair) != KeyOn(look, LookLayer.Hair)) faults.Add($"{at}: honest photo hair {KeyOn(own, LookLayer.Hair)} vs {KeyOn(look, LookLayer.Hair)}");
                    if (KeyOn(own, LookLayer.HairBack) != KeyOn(look, LookLayer.HairBack)) faults.Add($"{at}: honest photo hair back {KeyOn(own, LookLayer.HairBack)} vs {KeyOn(look, LookLayer.HairBack)}");
                    if (Looks.IdentityKey(own) != Looks.IdentityKey(look)) faults.Add($"{at}: honest photo identity differs");

                    TravellerLook forged = Looks.PhotoLook(inst.strangerPhoto ?? Looks.Stranger(look, rng), Looks.CivilVariant(inst.kind));
                    if (KeyOn(forged, LookLayer.Head) == KeyOn(look, LookLayer.Head)) faults.Add($"{at}: forged photo has the traveller's head {KeyOn(look, LookLayer.Head)}");
                    // A colourless hair (an Egyptian wig) is a garment: the stranger wears the same one (Looks.Stranger); the head differs.
                    if (own.PartOn(LookLayer.Hair)?.Key.HairColour != null && KeyOn(forged, LookLayer.Hair) == KeyOn(own, LookLayer.Hair)) faults.Add($"{at}: forged photo has the traveller's hair {KeyOn(own, LookLayer.Hair)}");
                    if (Looks.IdentityKey(forged) == Looks.IdentityKey(look)) faults.Add($"{at}: forged photo identity is the traveller's");
                }
            }
        }

        Debug.Log("[PHOTO-PERSON] " + string.Join("; ", seen.Select(kv => $"{kv.Key} {kv.Value}")) + $"; faults {faults.Count}");
        Assert.IsEmpty(faults, string.Join("\n", faults.Distinct().Take(40)));
        foreach (string nation in LookArtSets.GptNations)
            Assert.IsTrue(seen.Keys.Any(k => k.StartsWith(nation + "/")), $"no generated traveller of {nation}: the sweep proves nothing for it");
    }
}
