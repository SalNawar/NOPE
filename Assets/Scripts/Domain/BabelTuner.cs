using System;

/// <summary>
/// The BABEL rack's language tuner (desk-interaction-63, Saleh 2026-10-19:
/// "the BABEL rack becomes a switch-combination tuner for languages, with the
/// combos in a PC app"): four switches, each up or down. Each tongue (a bay of
/// the rack, in the packs' order) has one combination, different for every
/// tongue and fixed by the world seed. A combination is the four switches as
/// bits (bit 0 is the first switch; set is up). Pure.
/// </summary>
public static class BabelTuner
{
    /// <summary>The switches of the rack.</summary>
    public const int Switches = 4;

    /// <summary>The tongues of the rack (the four packs).</summary>
    public const int Tongues = 4;

    /// <summary>The combination of <paramref name="tongue"/> (0..3) in the world of <paramref name="seed"/>: a distinct value of 0..15 for each tongue; -1 for a tongue the rack lacks.</summary>
    public static int Combination(int seed, int tongue)
    {
        if (tongue < 0 || tongue >= Tongues)
            return -1;
        int all = 1 << Switches;
        var deck = new int[all];
        for (int i = 0; i < all; i++)
            deck[i] = i;
        var rng = new Random(seed);
        for (int i = all - 1; i > 0; i--) // Fisher-Yates: the first Tongues cards are distinct
        {
            int j = rng.Next(i + 1);
            (deck[i], deck[j]) = (deck[j], deck[i]);
        }
        return deck[tongue];
    }

    /// <summary>True when the switches as set (<paramref name="switchBits"/>) are the combination of <paramref name="tongue"/>.</summary>
    public static bool Matches(int seed, int tongue, int switchBits) =>
        Combination(seed, tongue) == (switchBits & ((1 << Switches) - 1));

    /// <summary>The tongue the switches as set tune in (-1: none, static).</summary>
    public static int Tuned(int seed, int switchBits)
    {
        for (int t = 0; t < Tongues; t++)
            if (Matches(seed, t, switchBits))
                return t;
        return -1;
    }
}
