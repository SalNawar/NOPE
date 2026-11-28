using NUnit.Framework;

/// <summary>The one-shot play rules (SfxVoices): the per-cue gap, a free voice for every new cue, and the cap's fade of the oldest voice.</summary>
public class SfxVoicesTests
{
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
    public void ANewCueNeverTakesAVoiceThatStillSounds()
    {
        var book = new SfxVoices(5);
        int a = book.Take(0f, 4, 1f, 0.03f, out int s1);
        int b = book.Take(0.1f, 4, 1f, 0.03f, out int s2);
        int c = book.Take(0.2f, 4, 1f, 0.03f, out int s3);
        Assert.AreNotEqual(a, b);
        Assert.AreNotEqual(b, c);
        Assert.AreNotEqual(a, c);
        Assert.AreEqual(-1, s1 + s2 + s3 + 2, "no steal below the cap");
    }

    [Test]
    public void AVoiceIsFreeAgainWhenItsSoundEnds()
    {
        var book = new SfxVoices(2);
        int a = book.Take(0f, 2, 0.5f, 0.03f, out _);
        Assert.AreEqual(a, book.Take(0.6f, 2, 0.5f, 0.03f, out int stolen));
        Assert.AreEqual(-1, stolen);
    }

    [Test]
    public void AtTheCapTheOldestSoundFadesAndIsNotCutHard()
    {
        var book = new SfxVoices(5);
        int oldest = book.Take(0f, 3, 5f, 0.03f, out _);
        book.Take(0.1f, 3, 5f, 0.03f, out _);
        book.Take(0.2f, 3, 5f, 0.03f, out _);
        int fourth = book.Take(0.3f, 3, 5f, 0.03f, out int stolen);
        Assert.AreEqual(oldest, stolen);
        Assert.AreNotEqual(oldest, fourth, "the fading voice is not reused before its fade ends");
        Assert.AreEqual(oldest, book.Take(0.34f, 6, 1f, 0.03f, out _), "after the fade the voice is free");
    }

    [Test]
    public void AllVoicesBusyDropsTheSound()
    {
        var book = new SfxVoices(2);
        book.Take(0f, 9, 5f, 0.03f, out _);
        book.Take(0f, 9, 5f, 0.03f, out _);
        Assert.AreEqual(-1, book.Take(0.1f, 9, 5f, 0.03f, out _));
    }
}
