using System.Linq;
using NUnit.Framework;

/// <summary>
/// A traveller line is whole in the source and fits its speech bubble (sweep
/// 1129 fault 9: "Same time tomo" was a still taken while the bubble typed the
/// line out, not a cut line; this test holds the data side of that claim).
/// </summary>
public class TravellerLineFitTests
{
    /// <summary>The bubble's text area (OfficeSceneUIBuilder: a 420 x 110 plate, label 92 % x 84 %) at the autosize floor of 14: 5 lines of about 40 characters, after word-wrap loss.</summary>
    private const int BubbleCapacityChars = 200;

    [Test]
    public void EveryTravellerLineEndsWithPunctuationSoNoLineIsCutInTheSource()
    {
        var cut = ContentFixture.TravellerLines().Where(l => !".?!\"')…”’".Contains(l.text.Trim().Last())).Select(l => $"{l.where}: '{l.text}'").ToList();
        Assert.IsEmpty(cut, "lines that end mid-sentence:\n" + string.Join("\n", cut));
    }

    [Test]
    public void EveryTravellerLineFitsTheTranscriptAndTheBubble()
    {
        int limit = System.Math.Min(ContentFixture.MaxLineChars(), BubbleCapacityChars);
        var long_ = ContentFixture.TravellerLines().Where(l => l.text.Length > limit).Select(l => $"{l.where}: {l.text.Length} characters").ToList();
        Assert.IsEmpty(long_, $"lines longer than {limit} characters:\n" + string.Join("\n", long_));
    }

    [Test]
    public void EveryLineStillFitsWhenItsPlaceIsTheLongestNameWithItsEraInBrackets()
    {
        int limit = System.Math.Min(ContentFixture.MaxLineChars(), BubbleCapacityChars);
        string place = ContentFixture.LongestOriginLabel();
        StringAssert.EndsWith(")", place, "the longest label carries its era");
        var long_ = ContentFixture.TravellerLines().Where(l => l.text.Contains("{place}"))
            .Select(l => (l.where, length: Interview.WorstCaseLength(l.text, Interview.PlaceToken, place.Length)))
            .Where(l => l.length > limit).Select(l => $"{l.where}: {l.length} characters with '{place}'").ToList();
        Assert.IsEmpty(long_, $"lines longer than {limit} characters once {{place}} is '{place}':\n" + string.Join("\n", long_));
    }

    [Test]
    public void TheScanFindsTheLinesItShouldIncludingTheDenialAnswer()
    {
        var lines = ContentFixture.TravellerLines();
        Assert.Greater(lines.Count, 1000);
        Assert.IsTrue(lines.Any(l => l.text == "Same time tomorrow, then."));
    }
}
