using System;
using NUnit.Framework;

/// <summary>
/// The dressing traffic (city-22, city-38): the hall's front window must show a vehicle of at least 20 px, and the
/// layer must stay outside the golden sim.
/// </summary>
public class CityR17DressingTests
{
    // The config's defaults (CityR17ConfigSO): count, plate px a car is long, metres a second.
    private const int Count = 8;
    private const double LenPx = 100, Speed = 14, PxPerPlate = 0.7294766865079365;
    // The hall still shows the front windows' plate rect (1280, 60, 1000, 480) 0.2 screen px per plate px
    // (frontWindowsBox width 0.1156 of the hall image, measured in the hall still).
    private const double WindowPxPerPlate = 0.2, WinX = 1280, WinY = 60, WinW = 1000, WinH = 480;

    private static double Largest(CityR17Traffic sim, CityR17Dressing dress)
    {
        double best = 0;
        void Scan(System.Collections.Generic.IEnumerable<CityR17Traffic.Vehicle> vs)
        {
            foreach (CityR17Traffic.Vehicle q in vs)
                if (q.Vis && q.Px >= WinX && q.Px <= WinX + WinW && q.Py >= WinY && q.Py <= WinY + WinH)
                    best = Math.Max(best, q.LenPx * WindowPxPerPlate);
        }
        Scan(sim.Vehicles);
        if (dress != null)
            Scan(dress.Vehicles);
        return best;
    }

    private static CityR17Dressing Dress(CityR17Traffic sim, int count) =>
        new CityR17Dressing(sim, CityR17Fixture.Traffic, count, LenPx, Speed, CityR17Fixture.Scene.PlateW);

    [Test]
    public void TheHallsFrontWindow_ShowsAVehicleOf20PxOrMore_InEveryFrame()
    {
        CityR17Traffic sim = CityR17Fixture.NewSim();
        CityR17Dressing dress = Dress(sim, Count);
        double worst = double.MaxValue;
        for (int f = 0; f < 600; f++)
        {
            sim.Update(1.0 / 24, PxPerPlate);
            dress.Update(sim.SimT, PxPerPlate);
            worst = Math.Min(worst, Largest(sim, dress));
        }
        Assert.GreaterOrEqual(worst, 20, "the largest vehicle in the front window, worst frame of 600 (window px)");
    }

    [Test]
    public void WithoutTheDressing_TheLargestVehicleInTheFrontWindow_IsUnder20Px()
    {
        CityR17Traffic sim = CityR17Fixture.NewSim();
        double most = 0;
        for (int f = 0; f < 600; f++)
        {
            sim.Update(1.0 / 24, PxPerPlate);
            most = Math.Max(most, Largest(sim, null));
        }
        Assert.Less(most, 20, "the r17 lanes alone: the largest vehicle in the front window (window px)");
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
