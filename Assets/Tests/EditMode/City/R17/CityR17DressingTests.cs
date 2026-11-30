using System;
using NUnit.Framework;

/// <summary>
/// The dressing traffic (city-22, city-38): the hall's left window slot (85 x 156 px at 1080p, the audit's measure)
/// must hold a vehicle of at least 20 px most of the time, and the layer must stay outside the golden sim.
/// </summary>
public class CityR17DressingTests
{
    // The config's defaults (CityR17ConfigSO): count, plate px a car is long, metres a second.
    private const int Count = 40;
    private const double LenPx = 55, Speed = 8, PxPerPlate = 0.7294766865079365;
    // The slot: the part of the left window's plate rect (1360, 0, 440 x 319) the office view shows, 85 x 156 px at 1080p.
    // The hall canvas maps 440 plate px to 0.3131 of its width and 319 to 0.6809 of its height, so a plate px is about
    // 1.49 screen px (a K lane taxi of about 25 plate px is 37 px in the hall still of 2026-11-29).
    private const double SlotX0 = 1743, SlotX1 = 1800, SlotY0 = 172, SlotY1 = 277, ScreenPxPerPlate = 1.49, MinPx = 20;

    /// <summary>True when a vehicle of MinPx or more screen px stands at least MinPx px inside the slot.</summary>
    private static bool Present(CityR17Traffic sim, CityR17Dressing dress)
    {
        bool Any(System.Collections.Generic.IEnumerable<CityR17Traffic.Vehicle> vs)
        {
            foreach (CityR17Traffic.Vehicle q in vs)
            {
                if (!q.Vis || q.LenPx * ScreenPxPerPlate < MinPx || q.Py < SlotY0 || q.Py > SlotY1)
                    continue;
                double inside = Math.Min(q.Px + q.LenPx / 2, SlotX1) - Math.Max(q.Px - q.LenPx / 2, SlotX0);
                if (inside * ScreenPxPerPlate >= MinPx)
                    return true;
            }
            return false;
        }
        return Any(sim.Vehicles) || (dress != null && Any(dress.Vehicles));
    }

    private static double PresentShare(int count)
    {
        CityR17Traffic sim = CityR17Fixture.NewSim();
        CityR17Dressing dress = count > 0 ? Dress(sim, count) : null;
        int yes = 0, frames = 1200;
        for (int f = 0; f < frames; f++)
        {
            sim.Update(1.0 / 24, PxPerPlate);
            dress?.Update(sim.SimT, PxPerPlate);
            if (Present(sim, dress))
                yes++;
        }
        return yes / (double)frames;
    }

    /// <summary>The longest run of frames (24 a second) with no vehicle of 20 px or more in the slot, in seconds, over 50 s.</summary>
    private static double LongestEmptyRun(int count)
    {
        CityR17Traffic sim = CityR17Fixture.NewSim();
        CityR17Dressing dress = Dress(sim, count);
        int run = 0, worst = 0;
        for (int f = 0; f < 1200; f++)
        {
            sim.Update(1.0 / 24, PxPerPlate);
            dress.Update(sim.SimT, PxPerPlate);
            run = Present(sim, dress) ? 0 : run + 1;
            worst = Math.Max(worst, run);
        }
        return worst / 24.0;
    }

    [Test]
    public void AHallPlayer_NeverWaitsMoreThan5Seconds_ForAVehicleInTheWindow()
    {
        Assert.LessOrEqual(LongestEmptyRun(Count), 5.0, "longest stretch in seconds with no vehicle of 20 px or more in the slot");
    }

    private static CityR17Dressing Dress(CityR17Traffic sim, int count) =>
        new CityR17Dressing(sim, CityR17Fixture.Traffic, count, LenPx, Speed, CityR17Fixture.Scene.PlateW);

    [Test]
    public void TheHallsWindowSlot_HoldsAVehicleOf20PxOrMore_AtLeast80PercentOfTheTime()
    {
        Assert.GreaterOrEqual(PresentShare(Count), 0.8, "share of 1200 frames (50 s) with a vehicle of 20 px or more in the slot");
    }

    [Test]
    public void TheDressing_RaisesTheShareOfFramesWithAVehicleInTheSlot()
    {
        double alone = PresentShare(0), dressed = PresentShare(Count);
        Assert.Less(alone, dressed - 0.3, $"the r17 lanes alone {alone:0.000}, with the dressing {dressed:0.000}");
    }

    [Test]
    public void TheDressing_IsDeterministic_AndLeavesTheSimAlone()
    {
        CityR17Traffic a = CityR17Fixture.NewSim(), b = CityR17Fixture.NewSim();
        int before = a.Count;
        CityR17Dressing da = Dress(a, Count), db = Dress(b, Count);
        da.Update(700, PxPerPlate);
        db.Update(700, PxPerPlate);
        Assert.AreEqual(before, a.Count, "the sim's live vehicles");
        for (int i = 0; i < Count; i++)
        {
            Assert.AreEqual(da.Vehicles[i].Px, db.Vehicles[i].Px, 0, "x of car " + i);
            Assert.AreEqual(da.Vehicles[i].Ar, db.Vehicles[i].Ar, 0, "livery of car " + i);
        }
    }

    [Test]
    public void TheDressing_HoldsFiveOrMoreBodyColours_AndThreeOrMoreHeavyTypes()
    {
        CityR17Dressing dress = Dress(CityR17Fixture.NewSim(), Count);
        var colours = new System.Collections.Generic.HashSet<string>();
        var heavy = new System.Collections.Generic.HashSet<int>();
        foreach (CityR17Traffic.Vehicle q in dress.Vehicles)
        {
            colours.Add($"{q.Ar:0.00},{q.Ag:0.00},{q.Ab:0.00}");
            if (q.Heavy)
                heavy.Add(q.Type);
        }
        Assert.GreaterOrEqual(colours.Count, 5, "distinct body colours of the dressing cars");
        Assert.GreaterOrEqual(heavy.Count, 3, "distinct heavy vehicle types of the dressing cars");
    }

    [Test]
    public void ACarWrapsOffThePlate_NeverInsideIt()
    {
        CityR17Traffic sim = CityR17Fixture.NewSim();
        CityR17Dressing dress = Dress(sim, Count);
        double plateW = CityR17Fixture.Scene.PlateW;
        for (double t = 0; t < 60; t += 1.0 / 30)
        {
            dress.Update(t, PxPerPlate);
            foreach (CityR17Traffic.Vehicle q in dress.Vehicles)
                if (!q.Vis)
                    Assert.IsTrue(q.Px < 0 || q.Px > plateW, "a hidden car stands off the plate at t=" + t);
        }
    }
}
