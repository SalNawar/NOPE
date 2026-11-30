using System;
using System.Collections.Generic;

/// <summary>
/// The city's dressing traffic (city-22, city-38): a few extra cars and trucks on two near lanes, outside the r17 sim and its
/// golden record. Each car crosses the whole plate at a fixed depth on a fixed plate row (the lanes run east on the
/// upper row and west, faster, on the lower), so its length on the plate is the same everywhere and it never pops (it wraps
/// off the plate). Type and livery come from a seeded stream of its own. The cars are <see cref="CityR17Traffic.Vehicle"/>s
/// the traffic draw takes as extras.
/// </summary>
public sealed class CityR17Dressing
{
    // shortcut: the two rows sit inside the hall's left window slot (plate x 1743 to 1800, y 172 to 277); move them if that slot moves.
    private static readonly double[] RowsY = { 190, 270 };
    private static readonly string[] Fleet = { "taxi", "compact", "coupe", "van", "panel", "hauler", "flatbed", "tanker" };
    private const int Liveries = 10;
    private const double RefLen = 4.5;   // m: a car of this length sets the plate speed of every dressing vehicle, so a deep truck keeps the window slot full

    private readonly CityR17Traffic _sim;
    private readonly CityR17TrafficData _d;
    private readonly double _speed, _pad, _span;
    private readonly double[] _x0;
    private readonly double[] _z;
    private readonly double _zRef;

    /// <summary>The dressing cars, in a fixed order.</summary>
    public readonly List<CityR17Traffic.Vehicle> Vehicles = new List<CityR17Traffic.Vehicle>();

    /// <summary>
    /// Count cars (half on each lane, evenly spaced), each lenPx plate px long, moving speed metres a second (the west lane 1.5 times that, so the lanes never stay in step). Count 0: none.
    /// </summary>
    public CityR17Dressing(CityR17Traffic sim, CityR17TrafficData data, int count, double lenPx, double speed, double plateW)
    {
        _sim = sim;
        _d = data;
        _speed = speed;
        _pad = lenPx * 1.5 + 40;
        _span = plateW + 2 * _pad;
        _zRef = RefLen * data.CamF / lenPx;
        var rnd = new CityR17Rng(data.Seed ^ 0xD2E55u);
        _x0 = new double[Math.Max(0, count)];
        _z = new double[_x0.Length];
        for (int i = 0; i < _x0.Length; i++)
        {
            CityR17Traffic.Vehicle q = sim.MakeDressing(Fleet[(int)(rnd.Next() * Fleet.Length)], (int)(rnd.Next() * Liveries));
            int lane = i % 2, slotOnLane = i / 2, perLane = (_x0.Length + 1 - lane) / 2;
            _x0[i] = (slotOnLane + 0.5 * lane) * _span / perLane;
            _z[i] = q.Len * data.CamF / lenPx;
            Vehicles.Add(q);
        }
    }

    /// <summary>Places every car for the sim clock (s) and the output's screen px per plate px (for the ink weight).</summary>
    public void Update(double simT, double pxPerPlate)
    {
        double cx = _d.CamCx, cy = _d.CamCy, f = _d.CamF;
        for (int i = 0; i < Vehicles.Count; i++)
        {
            CityR17Traffic.Vehicle q = Vehicles[i];
            int lane = i % 2, dir = lane == 0 ? 1 : -1;
            double z = _z[i];
            double xp = (_x0[i] + dir * _speed * (1 + 0.5 * lane) * f / _zRef * simT) % _span;
            if (xp < 0)
                xp += _span;
            xp -= _pad;
            double yp = RowsY[lane];
            q.X = (xp - cx) * z / f;
            q.Y = (cy - yp) * z / f;
            q.Z = z;
            q.Px = xp;
            q.Py = yp;
            q.LenPx = q.Len * f / z;
            q.Vis = xp > -q.LenPx && xp < _sim.PlateW + q.LenPx;
            q.F = _sim.ParOf(z);
            q.Slot = _sim.SlotOf(z);
            q.Haze = CityR17Json.Clamp(0.5 * (z - 220) / 2400, 0, 0.5);
            q.Ink = CityR17Traffic.InkFor(q.LenPx * pxPerPlate);
            q.Brake = 0;
            q.Blink = 0;
            // the frame of a car heading along x (dir), level: right = (0, 0, -dir), up = y, fwd = (dir, 0, 0)
            q.R0 = 0; q.R1 = 0; q.R2 = -dir;
            q.U0 = 0; q.U1 = 1; q.U2 = 0;
            q.F0 = dir; q.F1 = 0; q.F2 = 0;
        }
    }
}
