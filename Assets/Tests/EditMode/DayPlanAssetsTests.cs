using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

/// <summary>The shipped day plans: a planned liar must be provable (unproven-denial, D83).</summary>
public class DayPlanAssetsTests
{
    [TestCase("Assets/Data/Investigation/DayPlan_Inv_Day20.asset")]
    [TestCase("Assets/Data/Investigation/DayPlan_Inv_Day21.asset")]
    public void ADayPlan_NeverOffersTheAnswerChannelAlone(string path)
    {
        // Lies.Plan never leaves a spoken tell as the only tell while a paper or dress channel is open; that needs one such channel in the plan.
        // DayPlanSO lives in Assembly-CSharp, which the edit-mode assembly does not reference: read its tellChannels (4-byte ints in hex) from the YAML.
        Match m = Regex.Match(File.ReadAllText(path), @"tellChannels: ([0-9a-f]+)");
        Assert.IsTrue(m.Success, $"{path}: no tellChannels");
        bool other = false;
        for (int i = 0; i + 8 <= m.Groups[1].Length; i += 8)
            other |= m.Groups[1].Value.Substring(i, 8) != "01000000"; // 1 = TellChannel.Answer
        Assert.IsTrue(other, $"{path}: the Answer channel alone gives spoken-only liars");
    }
}
