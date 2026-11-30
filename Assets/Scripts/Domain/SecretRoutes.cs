using System;
using System.Collections.Generic;

/// <summary>One nation and era pair that no traveller calls (SwitchboardConfigSO.secretRoutes). Era is EraSO.order. Serialized.</summary>
[Serializable]
public struct SecretRoute
{
    /// <summary>The nation's id ("egypt").</summary>
    public string nation;

    /// <summary>The era's order (0 = Ancient).</summary>
    public int era;
}

/// <summary>
/// The dialer's hidden combinations (D54 c2, decided 2026-11-30): a secret
/// route opens like any other with the amber horizon and "+0 SENT". It pays
/// nothing and costs nothing; the Bureau notes it, and the next morning's
/// paper carries one desk line per dial that opened one.
/// </summary>
public static class SecretRoutes
{
    /// <summary>The world flag that says dial <paramref name="dial"/> (1 = 01) opened a secret route today.</summary>
    public static string Flag(int dial) => "secretRoute.dial" + dial;

    /// <summary>True when <paramref name="nation"/> on era <paramref name="era"/> is in <paramref name="list"/>.</summary>
    public static bool Is(IReadOnlyList<SecretRoute> list, string nation, int era)
    {
        if (list == null)
            return false;
        foreach (SecretRoute r in list)
            if (r.era == era && string.Equals(r.nation, nation, StringComparison.Ordinal))
                return true;
        return false;
    }

    /// <summary>One memo line for each dial (1 to <paramref name="dials"/>) whose flag is set, and the flag is cleared (the memo says it once).</summary>
    public static List<string> TakeLines(Func<string, bool> has, Action<string> clear, int dials)
    {
        var lines = new List<string>();
        for (int d = 1; d <= dials; d++)
        {
            if (!has(Flag(d)))
                continue;
            clear(Flag(d));
            lines.Add("An unregistered route opened on dial " + d + ". Noted.");
        }
        return lines;
    }
}
