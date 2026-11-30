using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;

/// <summary>The AVAILABLE caption reads on the art's pale green sign plate in both states (ui-text-04); the inks are read from DeskConfigSO's defaults.</summary>
public class AvailableSignInkTests
{
    private static readonly Rgba Plate = new Rgba(184f / 255f, 198f / 255f, 127f / 255f);

    private static string Here([CallerFilePath] string here = "") => here;

    private static double Against(string field)
    {
        string src = File.ReadAllText(Path.Combine(Path.GetDirectoryName(Here()), "..", "..", "Scripts", "Office", "DeskConfigSO.cs"));
        Match m = Regex.Match(src, field + @" = new Color\(([\d.]+)f, ([\d.]+)f, ([\d.]+)f");
        Assert.IsTrue(m.Success, field);
        float F(int i) => float.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture);
        return Contrast.Ratio(new Rgba(F(1), F(2), F(3)), Plate);
    }

    [Test]
    public void LitAndPausedInk_ReadOnThePlate_AndDiffer()
    {
        Assert.GreaterOrEqual(Against("readyLitInk"), 7.0);
        Assert.GreaterOrEqual(Against("readyPausedInk"), 4.5);
        Assert.Greater(Against("readyLitInk"), Against("readyPausedInk"));
    }
}
