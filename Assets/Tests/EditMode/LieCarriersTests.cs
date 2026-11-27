using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

/// <summary>
/// The sure carrier of a new lie (LieCarriers; progression review F): over the published days, on each lie's first day
/// exactly one sure carrier stands, never in a slot a story, famous, premade or other planned faulty traveller holds, nor in
/// slot 1 of day 1; and the day's expected deny share stays between 25 and 45 percent.
/// </summary>
public class LieCarriersTests
{
    private const int Seeds200 = 200;

    /// <summary>Per-slot lie chance of a kind (the blueprints' contradictionChance, as the progression review read them).</summary>
    private static float Chance(TravellerKind kind) =>
        kind == TravellerKind.RichTourist ? 0.35f : kind == TravellerKind.PoorTourist ? 0.20f : kind == TravellerKind.Labourer ? 0.25f : 0.30f;

    /// <summary>The lies each day lists before day <paramref name="day"/>.</summary>
    private static List<IReadOnlyList<LieKind>> Earlier(List<ContentFixture.DayRow> days, int day) =>
        days.Where(d => d.day < day).Select(d => (IReadOnlyList<LieKind>)d.lies).ToList();

    /// <summary>True when one of the day's weighted, non-honest kinds can carry <paramref name="lie"/> (as CaseFactory asks).</summary>
    private static bool CanCarry(ContentFixture.DayRow day, LieKind lie) =>
        day.kinds.Any(k => k.weight > 0f && !k.honest && LieKinds.AppliesTo(lie, k.kind));

    [Test]
    public void NewLies_AreTheOnesNoEarlierDayListsAndNeverTheDormantOne()
    {
        var earlier = new List<IReadOnlyList<LieKind>> { new[] { LieKind.SwappedPhoto }, new[] { LieKind.SwappedPhoto, LieKind.ForgedSeal } };
        List<LieKind> fresh = LieCarriers.NewLies(new[] { LieKind.ForgedSeal, LieKind.WashedPaper, LieKind.ReprintedPaper, LieKind.WashedPaper }, earlier);
        CollectionAssert.AreEqual(new[] { LieKind.WashedPaper }, fresh);
    }

    [Test]
    public void Plan_PlacesEachCarrierOnceAwayFromTakenSlotsAndTheCleanFirstSlot()
    {
        for (int seed = 0; seed < Seeds200; seed++)
        {
            var taken = new HashSet<int> { 2, 3 };
            Dictionary<int, LieKind> plan = LieCarriers.Plan(new[] { LieKind.FalseOrigin, LieKind.FakeDisplaced }, null, 8, true, taken, new SeededRandom(seed));
            Assert.AreEqual(2, plan.Count, $"seed {seed}");
            CollectionAssert.AreEquivalent(new[] { LieKind.FalseOrigin, LieKind.FakeDisplaced }, plan.Values.ToList(), $"seed {seed}");
            foreach (int slot in plan.Keys)
                Assert.That(slot >= 2 && slot <= 8 && !taken.Contains(slot), $"seed {seed}: slot {slot}");
        }
    }

    [Test]
    public void Plan_FallsBackPastTheFirstHalfAndDropsALieWithNoFreeSlot()
    {
        Dictionary<int, LieKind> late = LieCarriers.Plan(new[] { LieKind.ForgedSeal }, null, 8, false, new[] { 1, 2, 3, 4 }, new SeededRandom(1));
        Assert.That(late.Keys.Single() >= 5);
        Assert.AreEqual(0, LieCarriers.Plan(new[] { LieKind.ForgedSeal }, null, 2, true, new[] { 2 }, new SeededRandom(1)).Count);
        Assert.AreEqual(0, LieCarriers.Plan(new[] { LieKind.ForgedSeal }, l => false, 8, false, null, new SeededRandom(1)).Count);
    }

    [Test]
    public void PublishedDays_HoldExactlyOneSureCarrierOnEachLiesFirstDay()
    {
        List<ContentFixture.DayRow> days = ContentFixture.Days();
        int checkedDays = 0;
        foreach (ContentFixture.DayRow day in days)
        {
            List<LieKind> fresh = LieCarriers.NewLies(day.lies, Earlier(days, day.day));
            foreach (LieKind lie in fresh)
                Assert.IsTrue(CanCarry(day, lie), $"day {day.day}: no non-honest kind can carry the new lie {lie}");
            if (fresh.Count == 0)
                continue;

            checkedDays++;
            for (int seed = 0; seed < Seeds200; seed++)
            {
                var rng = new SeededRandom(seed * 7919 + day.day);
                var taken = new HashSet<int>(day.forcedSlots);
                taken.UnionWith(ViolatorSlots.Pick(day.queue, 2, rng, day.forcedSlots)); // the day's own guaranteed faulty travellers, as a stand-in
                Dictionary<int, LieKind> plan = LieCarriers.Plan(fresh, l => CanCarry(day, l), day.queue, day.day == 1, taken, new SeededRandom(seed));
                foreach (LieKind lie in fresh)
                    Assert.AreEqual(1, plan.Values.Count(v => v == lie), $"day {day.day} seed {seed}: carriers of {lie}");
                Assert.AreEqual(fresh.Count, plan.Count, $"day {day.day} seed {seed}");
                foreach (int slot in plan.Keys)
                    Assert.That(slot >= 1 && slot <= day.queue && !taken.Contains(slot) && !(day.day == 1 && slot == 1), $"day {day.day} seed {seed}: slot {slot}");
            }
        }
        Assert.Greater(checkedDays, 0);
    }

    [Test]
    public void PublishedDays_KeepTheExpectedDenyShareBetween25And45Percent()
    {
        List<ContentFixture.DayRow> days = ContentFixture.Days();
        var table = new List<string> { "day  queue  new  guaranteed  deny%" };
        foreach (ContentFixture.DayRow day in days)
        {
            int first = day.rules.Count(r => Directives.Guarantees(r.type, day.day, days.First(d => d.rules.Any(x => x.asset == r.asset)).day));
            int carriers = 0;
            for (int seed = 0; seed < Seeds200; seed++)
                carriers += LieCarriers.Plan(LieCarriers.NewLies(day.lies, Earlier(days, day.day)), l => CanCarry(day, l), day.queue, day.day == 1, day.forcedSlots, new SeededRandom(seed)).Count;
            float meanCarriers = carriers / (float)Seeds200;

            float weights = day.kinds.Where(k => !k.honest).Sum(k => k.weight);
            float all = day.kinds.Sum(k => k.weight);
            float chance = all <= 0f ? 0f : day.kinds.Where(k => !k.honest).Sum(k => k.weight * Chance(k.kind)) / all;
            float random = Math.Max(0f, day.queue - first - meanCarriers - day.forcedSlots.Count);
            float share = (first + meanCarriers + random * chance) / day.queue * 100f;
            table.Add($"{day.day,3}  {day.queue,5}  {meanCarriers,3:0.0}  {first,10}  {share,5:0.0}");
            Assert.That(share, Is.InRange(25f, 45f), $"day {day.day} deny share {share:0.0}");
        }

        Console.WriteLine(string.Join("\n", table));
    }
}
