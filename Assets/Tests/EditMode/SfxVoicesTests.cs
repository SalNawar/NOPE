using NUnit.Framework;
using System.IO;
using System.Text.RegularExpressions;

/// <summary>The one-shot play rules (SfxVoices): the per-cue gap, a free voice for every new cue, and the cap that drops a new cue instead of cutting a playing one.</summary>
public class SfxVoicesTests
{
    private static int Take(SfxVoices book, float now, int cap, float seconds, int rank = 0) => book.Take(now, cap, seconds, rank, out _);

    [Test]
    public void SameCueWithinItsGapIsRefusedAndAfterItIsAllowed()
    {
        var book = new SfxVoices(4);
        Assert.IsTrue(book.Allow("a", 1f, 0.08f));
        Assert.IsFalse(book.Allow("a", 1.05f, 0.08f));
        Assert.IsTrue(book.Allow("a", 1.09f, 0.08f));
        Assert.IsTrue(book.Allow("b", 1.09f, 0.08f), "another cue has its own gap");
    }

    [Test]
    public void ARefusedStartDoesNotMoveTheGap()
    {
        var book = new SfxVoices(4);
        book.Allow("a", 1f, 0.08f);
        book.Allow("a", 1.07f, 0.08f);
        Assert.IsTrue(book.Allow("a", 1.081f, 0.08f));
    }

    [Test]
    public void ANewCueNeverTakesAVoiceThatStillPlays()
    {
        var book = new SfxVoices(7);
        int a = Take(book, 0f, 4, 1f);
        int b = Take(book, 0.1f, 4, 1f);
        int c = Take(book, 0.2f, 4, 1f);
        Assert.That(new[] { a, b, c }, Is.Unique);
        Assert.That(new[] { a, b, c }, Has.All.GreaterThanOrEqualTo(0));
    }

    [Test]
    public void AtTheCapTheNewCueIsDroppedAndNothingIsCut()
    {
        var book = new SfxVoices(7);
        for (int i = 0; i < 4; i++)
            Assert.GreaterOrEqual(Take(book, 0.01f * i, 4, 1f), 0);
        Assert.AreEqual(-1, Take(book, 0.1f, 4, 1f), "a fifth sound is dropped");
    }

    [Test]
    public void AClipPastNinetyPercentNoLongerCountsButItsVoiceStaysTakenUntilItEnds()
    {
        var book = new SfxVoices(5);
        int first = Take(book, 0f, 1, 1f);
        Assert.AreEqual(-1, Take(book, 0.5f, 1, 1f), "at the cap while the clip sounds");
        int second = Take(book, 0.95f, 1, 1f);
        Assert.GreaterOrEqual(second, 0, "its tail does not count against the cap");
        Assert.AreNotEqual(first, second, "its voice still plays the tail");
        Assert.AreEqual(first, Take(book, 1.1f, 2, 1f), "the voice is free when the clip ends");
    }

    [Test]
    public void WithNoVoiceLeftTheSoundIsDropped()
    {
        var book = new SfxVoices(2);
        Take(book, 0f, 9, 5f);
        Take(book, 0f, 9, 5f);
        Assert.AreEqual(-1, Take(book, 0.1f, 9, 5f));
    }

    [Test]
    public void ThePlayersOwnCueIsNeverDroppedAtTheCapAndFadesAQuieterVoicePastSixtyPercent()
    {
        var book = new SfxVoices(7);
        for (int i = 0; i < 4; i++)
            Take(book, 0f, 4, 1f, -1);
        int voice = book.Take(0.7f, 4, 0.3f, SfxVoices.NeverDrop, out int fade);
        Assert.GreaterOrEqual(voice, 4, "it plays on a voice of its own");
        Assert.That(fade, Is.InRange(0, 3), "a quiet voice past 60 percent is faded to make room");
        Assert.AreNotEqual(fade, voice);
    }

    [Test]
    public void AtTheCapAQuieterVoiceBefore60PercentIsNotFadedAndALowCueIsRefused()
    {
        var book = new SfxVoices(7);
        for (int i = 0; i < 4; i++)
            Take(book, 0f, 4, 1f, -1);
        Assert.AreEqual(-1, book.Take(0.3f, 4, 0.3f, 0, out int fade), "a normal cue does not cut a voice before 60 percent");
        Assert.AreEqual(-1, fade);
        Assert.AreEqual(-1, book.Take(0.7f, 4, 0.3f, -1, out fade), "an equal rank never fades its own rank");
        Assert.AreEqual(-1, fade);
    }

    [Test]
    public void ThePlayersCueStillPlaysAboveTheCapWhenNoVoiceMayFade()
    {
        var book = new SfxVoices(7);
        for (int i = 0; i < 4; i++)
            Take(book, 0f, 4, 1f, SfxVoices.NeverDrop);
        int voice = book.Take(0.2f, 4, 0.3f, SfxVoices.NeverDrop, out int fade);
        Assert.GreaterOrEqual(voice, 0, "never dropped");
        Assert.AreEqual(-1, fade, "no voice of a lower rank to fade");
    }

    [Test]
    public void TheStampTraysClipsHaveABankRowOfRankOneAndPlayAboveAFullCap()
    {
        // the bank lives in Assembly-CSharp, which this assembly cannot see: read the row from the asset text
        string yaml = File.ReadAllText("Assets/Data/Config/SoundBank_Default.asset");
        Match row = Regex.Match(yaml, @"- id: stamp_thunk\s+bus: \d+\s+loop: \d+\s+priority: \d+\s+rank: (-?\d+)"); // DeskStampTray plays its press and release clips under this id (Sounds.PlayClip)
        Assert.IsTrue(row.Success, "the tray's id has a bank row");
        int rank = int.Parse(row.Groups[1].Value);
        Assert.AreEqual(SfxVoices.NeverDrop, rank);
        var book = new SfxVoices(7);
        for (int i = 0; i < 4; i++)
            Take(book, 0f, 4, 1f);
        Assert.AreEqual(-1, Take(book, 0.2f, 4, 0.3f), "a normal cue is dropped at a full cap");
        Assert.GreaterOrEqual(Take(book, 0.2f, 4, 0.3f, rank), 0, "the tray's cue still plays");
    }

    [Test]
    public void AFadedVoiceNoLongerCountsAndItsVoiceIsFreeAfterTheFade()
    {
        var book = new SfxVoices(7);
        Take(book, 0f, 1, 1f, -1);
        int voice = book.Take(0.7f, 1, 0.3f, 0, out int fade);
        Assert.AreEqual(0, fade);
        Assert.AreEqual(1, voice);
        Assert.AreEqual(-1, book.Take(0.71f, 1, 0.3f, 0, out _), "the new sound now fills the cap");
        Assert.AreEqual(0, book.Take(0.75f, 3, 0.3f, 0, out _), "the faded voice is free once its fade ends");
    }
}
