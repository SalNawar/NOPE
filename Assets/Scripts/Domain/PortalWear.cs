/// <summary>
/// A portal's wear (gameplay-progression-23, Saleh 2026-10-20: "a worn portal
/// makes more mistakes; maintenance costs money and time"). Each use of a
/// repaired portal adds one point of wear; above the limit a use may go wrong
/// (a stability loss); one paid service in Orders clears the wear and puts the
/// portal under maintenance for the next day. The numbers are GameConfigSO's
/// (Saleh tunes them); the wear and the service day live in WorldState's
/// counters, so a save keeps them and an old save reads 0. Pure.
/// </summary>
public static class PortalWear
{
    /// <summary>The counter that holds a portal's wear (0 when absent: an old save, or a portal never used).</summary>
    public static string Key(int portal) => "portal.wear." + portal;

    /// <summary>The counter that holds the day a portal is under its paid maintenance (0 when none).</summary>
    public static string ServiceKey(int portal) => "portal.service." + portal;

    /// <summary>The chance, in percent, that a use goes wrong at <paramref name="wear"/>: nothing up to <paramref name="limit"/>, then <paramref name="percentPerUse"/> for each use above it, at most <paramref name="cap"/>.</summary>
    public static int MistakePercent(int wear, int limit, int percentPerUse, int cap)
    {
        int over = wear - limit;
        if (over <= 0 || percentPerUse <= 0 || cap <= 0)
            return 0;
        long percent = (long)over * percentPerUse;
        return (int)(percent > cap ? cap : percent);
    }

    /// <summary>True when this use goes wrong: one draw of <paramref name="rng"/> against <see cref="MistakePercent"/> (no draw below the limit, so a healthy portal never moves the stream).</summary>
    public static bool Mistake(int wear, int limit, int percentPerUse, int cap, IRandomSource rng)
    {
        int percent = MistakePercent(wear, limit, percentPerUse, cap);
        return percent > 0 && rng != null && rng.Range(0, 100) < percent;
    }

    /// <summary>True when the service can be ordered: there is wear to clear, none is booked for tomorrow yet, orders are open today and the wallet covers the cost.</summary>
    public static bool CanService(int wear, bool booked, bool ordersOpen, int money, int cost) =>
        wear > 0 && !booked && ordersOpen && money >= cost;

    /// <summary>True when <paramref name="portal"/> is under its paid maintenance on <paramref name="day"/>.</summary>
    public static bool Servicing(int serviceDay, int day) => serviceDay > 0 && serviceDay == day;
}
