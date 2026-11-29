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
                        if (look.PremadeId != null) { if (!photo) premades++; continue; }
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
}
