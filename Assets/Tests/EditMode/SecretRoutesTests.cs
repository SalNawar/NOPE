using System.Collections.Generic;
using NUnit.Framework;

public class SecretRoutesTests
{
    [Test]
    public void Is_MatchesNationAndEra_OthersNot()
    {
        var list = new[] { new SecretRoute { nation = "egypt", era = 4 } };
        Assert.IsTrue(SecretRoutes.Is(list, "egypt", 4));
        Assert.IsFalse(SecretRoutes.Is(list, "egypt", 3));
        Assert.IsFalse(SecretRoutes.Is(list, "greece", 4));
        Assert.IsFalse(SecretRoutes.Is(null, "egypt", 4));
    }

    [Test]
    public void TakeLines_OneLinePerFlaggedDial_AndClearsTheFlag()
    {
        var flags = new HashSet<string> { SecretRoutes.Flag(2), SecretRoutes.Flag(3) };
        List<string> lines = SecretRoutes.TakeLines(flags.Contains, f => flags.Remove(f), 5);
        Assert.AreEqual(new[] { "An unregistered route opened on dial 2. Noted.", "An unregistered route opened on dial 3. Noted." }, lines);
        Assert.AreEqual(0, flags.Count);
        Assert.AreEqual(0, SecretRoutes.TakeLines(flags.Contains, f => flags.Remove(f), 5).Count);
    }
}
