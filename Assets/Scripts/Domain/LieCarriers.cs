using System;
using System.Collections.Generic;

/// <summary>
/// The sure carrier of a new lie (progression review F, proposal 5; Saleh's director call, reversible): on the day a lie
/// first stands in the day plans' lies list, one slot of that day's queue holds a traveller who surely tells it, so the
/// day cannot pass without the thing it teaches, as a new rule already has one sure breaker. Pure and seeded.
/// </summary>
public static class LieCarriers
{
    /// <summary>
    /// The lies of <paramref name="today"/> that no list of <paramref name="earlier"/> (the lies of the days before) holds,
    /// in today's order, once each; a dormant lie (LieKinds.IsDormant) is never drawn, so it is left out.
    /// </summary>
    public static List<LieKind> NewLies(IReadOnlyList<LieKind> today, IEnumerable<IReadOnlyList<LieKind>> earlier)
    {
        var seen = new HashSet<LieKind>();
        foreach (IReadOnlyList<LieKind> day in earlier ?? new IReadOnlyList<LieKind>[0])
            foreach (LieKind lie in day ?? new LieKind[0])
                seen.Add(lie);

        var fresh = new List<LieKind>();
        foreach (LieKind lie in today ?? new LieKind[0])
            if (!seen.Contains(lie) && !LieKinds.IsDormant(lie) && !fresh.Contains(lie))
                fresh.Add(lie);
        return fresh;
    }

    /// <summary>
    /// One slot (1-based) per new lie that <paramref name="canCarry"/> accepts (the day has a kind that can carry it), in the
    /// order of <paramref name="newLies"/>: a slot of the queue's first half when one is free (ViolatorSlots, as the rule
    /// breakers), else any free slot. Never a slot of <paramref name="taken"/> (a story, famous or premade slot, or one
    /// another planned faulty traveller holds), nor slot 1 when <paramref name="slotOneClean"/> (the first traveller of day 1
    /// stays honest). A lie with no free slot is dropped.
    /// </summary>
    public static Dictionary<int, LieKind> Plan(IReadOnlyList<LieKind> newLies, Func<LieKind, bool> canCarry, int queueSize, bool slotOneClean,
                                                ICollection<int> taken, IRandomSource rng)
    {
        var plan = new Dictionary<int, LieKind>();
        var carried = new List<LieKind>();
        foreach (LieKind lie in newLies ?? new LieKind[0])
            if (canCarry == null || canCarry(lie))
                carried.Add(lie);
        if (carried.Count == 0 || queueSize <= 0 || rng == null)
            return plan;

        var blocked = new HashSet<int>(taken ?? new int[0]);
        if (slotOneClean)
            blocked.Add(1);

        int[] first = ViolatorSlots.Pick(queueSize, carried.Count, rng, blocked);
        for (int i = 0; i < first.Length; i++)
        {
            plan[first[i]] = carried[i];
            blocked.Add(first[i]);
        }

        for (int i = first.Length; i < carried.Count; i++)
        {
            var open = new List<int>();
            for (int slot = 1; slot <= queueSize; slot++)
                if (!blocked.Contains(slot))
                    open.Add(slot);
            if (open.Count == 0)
                break;
            int pick = open[rng.Range(0, open.Count)];
            plan[pick] = carried[i];
            blocked.Add(pick);
        }

        return plan;
    }
}
