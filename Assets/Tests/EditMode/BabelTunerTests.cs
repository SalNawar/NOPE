using System.Collections.Generic;
using NUnit.Framework;

/// <summary>The BABEL tuner's combinations (desk-interaction-63): one per tongue, all different, fixed by the seed.</summary>
public class BabelTunerTests
{
    [Test]
    public void EveryTongueHasItsOwnCombination()
    {
        foreach (int seed in new int[] { 0, 1, 7, 12345, -9 })
        {
            var seen = new HashSet<int>();
            for (int t = 0; t < BabelTuner.Tongues; t++)
            {
                int c = BabelTuner.Combination(seed, t);
                Assert.That(c, Is.InRange(0, 15));
                Assert.That(seen.Add(c), Is.True, "seed " + seed + " tongue " + t + " repeats a combination");
            }
        }
    }

    [Test]
    public void TheSeedFixesTheCombinations()
    {
        for (int t = 0; t < BabelTuner.Tongues; t++)
            Assert.That(BabelTuner.Combination(42, t), Is.EqualTo(BabelTuner.Combination(42, t)));
    }

    [Test]
    public void TheMatchingSwitchesTuneTheTongueAndOthersGiveStatic()
    {
        const int seed = 5;
        for (int t = 0; t < BabelTuner.Tongues; t++)
            Assert.That(BabelTuner.Tuned(seed, BabelTuner.Combination(seed, t)), Is.EqualTo(t));
        var used = new HashSet<int>();
        for (int t = 0; t < BabelTuner.Tongues; t++)
            used.Add(BabelTuner.Combination(seed, t));
        for (int bits = 0; bits < 16; bits++)
            if (!used.Contains(bits))
                Assert.That(BabelTuner.Tuned(seed, bits), Is.EqualTo(-1));
    }

    [Test]
    public void ATongueTheRackLacksHasNoCombination()
    {
        Assert.That(BabelTuner.Combination(1, -1), Is.EqualTo(-1));
        Assert.That(BabelTuner.Combination(1, BabelTuner.Tongues), Is.EqualTo(-1));
    }
}
