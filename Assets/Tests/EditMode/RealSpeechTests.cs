using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

/// <summary>
/// Real speech for a living tongue (Saleh 2026-12-05): a traveller's line in
/// its tongue is real language, found by a key made of its canonical text with
/// each English span and each non-English fill replaced by a placeholder. The
/// key, the fill-back, the fall back to the cipher, the typing-out map, right
/// to left and the flip's start are tested here; SpeechCoverageTests holds the
/// content to it.
/// </summary>
public class RealSpeechTests
{
    private const string Greek = "ολμναξπρηστφχψυςάέβγιδζθωκ";
    private const string Arabic = "عكسريقجحاشتنملوبطدفخهزغضءذ";
    private const string Line = "I come from Athens.";
    private static readonly (int start, int length)[] Athens = { (12, 6) };

    private static readonly FlipTiming Timing = new FlipTiming();

    private static IReadOnlyList<string> Cells(string glyphs) => Pseudoscript.ParseTable(glyphs, out _);

    private static Dictionary<string, string> Table(params (string key, string text)[] rows) => rows.ToDictionary(r => r.key, r => r.text);

    private static ForeignText Tongue(string glyphs, bool rtl, params (string key, string text)[] rows) => new ForeignText(Cells(glyphs), rtl, Table(rows));

    private static string For(string text, Reveal reveal, bool reduced = false) => DisplayText.For(text, reveal, Timing, reduced);

    /// <summary>The typed form with "[" and "]" around the characters not typed yet.</summary>
    private static string Typed(string text, Reveal reveal, int typed) => DisplayText.Typed(text, reveal, Timing, false, typed, "[", "]");

    /// <summary>How many characters of a typed form are not hidden.</summary>
    private static int Visible(string typed)
    {
        int count = 0;
        bool hidden = false;
        foreach (char c in typed)
        {
            if (c == '[') hidden = true;
            else if (c == ']') hidden = false;
            else if (!hidden) count++;
        }
        return count;
    }

    [Test]
    public void Key_ReplacesEachEnglishSpanByANumberedPlaceholder_InReadingOrder()
    {
        Assert.AreEqual("I come from {0}.", RealSpeech.Key(Line, Athens, null));
        Assert.AreEqual("{0}. Send me {1} to {2}.", RealSpeech.Key("Please. Send me home to Athens.", new[] { (0, 6), (16, 4), (24, 6) }, null));
        Assert.AreEqual(Line, RealSpeech.Key(Line, null, null), "no span, no placeholder");
        Assert.IsNull(RealSpeech.Key(null, Athens, null));
        Assert.IsNull(RealSpeech.Key("", Athens, null));
    }

    [Test]
    public void Key_NamesAFillThatDoesNotStayEnglish_AndDropsASpanInsideIt()
    {
        var value = new[] { (8, 5, "value") };
        Assert.AreEqual("It says {value}. Truly.", RealSpeech.Key("It says Deben. Truly.", null, value));
        Assert.AreEqual("It says {value}. Truly.", RealSpeech.Key("It says 1897 a. Truly.", new[] { (8, 4) }, new[] { (8, 6, "value") }), "the digits inside the value are not a key word");
        Assert.AreEqual("It says {value} in {0}.", RealSpeech.Key("It says Deben in Athens.", new[] { (17, 6) }, value), "a span outside it stays a numbered part");
    }

    [Test]
    public void Key_IgnoresASpanOrSlotOutsideTheText_AndNeverDependsOnTheFill()
    {
        Assert.AreEqual("I come from {0}.", RealSpeech.Key(Line, new[] { (-1, 3), (12, 6), (40, 2) }, null));
        Assert.AreEqual(RealSpeech.Key("I come from Athens.", new[] { (12, 6) }, null), RealSpeech.Key("I come from Thebes in Egypt.", new[] { (12, 15) }, null), "a place of any length is one placeholder");
        Assert.AreEqual(RealSpeech.Key("Ask 12 BCE", null, new[] { (4, 6, "value") }), RealSpeech.Key("Ask Deben", null, new[] { (4, 5, "value") }));
    }

    [Test]
    public void Placeholders_ListsThemInOrder()
    {
        CollectionAssert.AreEqual(new[] { "{0}", "{value}", "{1}" }, RealSpeech.Placeholders("{0} says {value} to {1}."));
        Assert.IsEmpty(RealSpeech.Placeholders("No placeholder."));
    }

    [Test]
    public void Compose_FillsTheEnglishSpansAsTheyAre_AndTheNamedFillsInTheCipher()
    {
        var table = Table(("I come from {0}.", "Έρχομαι από {0}."), ("It says {value}. Truly.", "{value}, λέω αλήθεια."));
        Assert.AreEqual("Έρχομαι από Athens.", RealSpeech.Compose(Line, Athens, null, table, Cells(Greek)));
        string cipher = RealSpeech.Compose("It says Deben. Truly.", null, new[] { (8, 5, "value") }, table, Cells(Greek));
        Assert.AreEqual("Ναλαψ, λέω αλήθεια.", cipher, "the value shows in the tongue's cells, upper-cased as its letter is");
    }

    [Test]
    public void Compose_ANumberedPlaceholderMayMove_AndAnUnknownOneStaysAsWritten()
    {
        var table = Table(("{0} and {1}.", "{1} και {0}. {7}"));
        Assert.AreEqual("home και please. {7}", RealSpeech.Compose("please and home.", new[] { (0, 6), (11, 4) }, null, table, Cells(Greek)));
    }

    [Test]
    public void Compose_NoEntryABlankEntryOrNoTable_IsNull_SoTheCipherShows()
    {
        var table = Table(("I come from {0}.", "  "));
        Assert.IsNull(RealSpeech.Compose(Line, Athens, null, table, Cells(Greek)), "a blank text is a line not translated yet");
        Assert.IsNull(RealSpeech.Compose("Another line.", null, null, table, Cells(Greek)));
        Assert.IsNull(RealSpeech.Compose(Line, Athens, null, null, Cells(Greek)));
        Assert.IsNull(RealSpeech.Compose(null, Athens, null, table, Cells(Greek)));
    }

    [Test]
    public void ForeignText_Real_IsNullWithoutATable()
    {
        var cipherOnly = new ForeignText(Cells(Greek), false);
        Assert.IsNull(cipherOnly.Real(Line, Athens, null));
    }

    [Test]
    public void Untranslated_WithARealText_ShowsIt_AndWithout_ShowsTheCipherAsBefore()
    {
        ForeignText greek = Tongue(Greek, false, ("I come from {0}.", "Έρχομαι από {0}."));
        Reveal real = Reveal.Untranslated(greek, Athens, greek.Real(Line, Athens, null));
        Assert.AreEqual("Έρχομαι από Athens.", For(Line, real));
        Assert.IsTrue(DisplayText.ShowsForeign(Line, real, Timing, false), "the script's font is needed");
        Assert.AreEqual(float.PositiveInfinity, DisplayText.Remaining(Line, real, Timing, false));

        const string other = "I go home.";
        Reveal fallback = Reveal.Untranslated(greek, new[] { (5, 4) }, greek.Real(other, new[] { (5, 4) }, null));
        Assert.IsNull(fallback.Real);
        Assert.AreEqual(For(other, Reveal.Untranslated(new ForeignText(Cells(Greek), false), new[] { (5, 4) })), For(other, fallback), "a line with no entry shows the cipher, as before");
    }

    [Test]
    public void ALineWithNoLetterOutsideItsEnglishSpans_ShowsAsItIs_EvenWithARealText()
    {
        const string place = "Athens";
        var whole = new[] { (0, 6) };
        ForeignText tongue = Tongue(Greek, false, ("{0}", "{0}。"));
        Reveal reveal = Reveal.Untranslated(tongue, whole, tongue.Real(place, whole, null));
        Assert.AreEqual("Athens。", reveal.Real);
        Assert.IsFalse(DisplayText.ShowsForeign(place, reveal, Timing, false), "the own font and no foreign clip");
        Assert.AreEqual(place, For(place, reveal), "the text agrees with ShowsForeign: no real text in the own font");
        Assert.IsFalse(DisplayText.TypesByMarkup(place, reveal, Timing, false));
    }

    [Test]
    public void ANullTongue_ShowsNoRealText_AndAPlainRevealShowsTheCanonicalText()
    {
        Assert.AreEqual(Line, For(Line, Reveal.Untranslated(null, Athens, "Έρχομαι από Athens.")));
        Assert.AreEqual(Line, For(Line, Reveal.Plain));
    }

    [Test]
    public void Typing_ARealText_RevealsItsCharactersInOrder_FromNothingToTheWhole()
    {
        ForeignText greek = Tongue(Greek, false, ("I come from {0}.", "Έρχομαι από {0}, φίλε μου."));
        string shown = greek.Real(Line, Athens, null);
        Reveal reveal = Reveal.Untranslated(greek, Athens, shown);
        Assert.AreEqual(shown, For(Line, reveal));
        Assert.AreEqual(0, Visible(Typed(Line, reveal, 0)), "nothing typed: all hidden");
        int previous = -1;
        for (int typed = 0; typed <= Line.Length; typed++)
        {
            string text = Typed(Line, reveal, typed);
            int visible = Visible(text);
            Assert.GreaterOrEqual(visible, previous, $"typed {typed}: the visible count never goes back");
            Assert.AreEqual(shown, text.Replace("[", "").Replace("]", ""), "the characters keep their place");
            Assert.IsTrue(shown.StartsWith(text.Substring(0, text.Contains('[') ? text.IndexOf('[') : text.Length)), "the visible part is the start of the text");
            previous = visible;
        }
        Assert.AreEqual(shown, Typed(Line, reveal, Line.Length), "typed to the end: the whole real text");
        Assert.AreEqual(shown, Typed(Line, reveal, Line.Length + 9));
        Assert.IsTrue(DisplayText.TypesByMarkup(Line, reveal, Timing, false), "the real text has its own length: the caller types it by markup");
        Assert.IsFalse(DisplayText.TypesByMarkup(Line, Reveal.Untranslated(new ForeignText(Cells(Greek), false), Athens), Timing, false), "the cipher keeps one cell per character");
    }

    [Test]
    public void Typing_AShorterUntranslatedRealText_StretchesItOverTheWholeLine()
    {
        ForeignText greek = Tongue(Greek, false, ("I come from {0}.", "Έρχομαι {0}."));
        string shown = greek.Real(Line, Athens, null);
        Assert.Less(shown.Length, Line.Length);
        Reveal reveal = Reveal.Untranslated(greek, Athens, shown);
        Assert.Less(Visible(Typed(Line, reveal, shown.Length)), shown.Length, "the real text is not typed out before the line's count ends");
        Assert.AreEqual(shown, Typed(Line, reveal, Line.Length));
    }

    [Test]
    public void ARealRightToLeftText_GoesThroughTheShaper_AndTypesInReadingOrder()
    {
        ForeignText arabic = Tongue(Arabic, true, ("I come from {0}.", "أنا من {0}."));
        string logical = arabic.Real(Line, Athens, null);
        Assert.AreEqual("أنا من Athens.", logical);
        Reveal reveal = Reveal.Untranslated(arabic, Athens, logical);
        Assert.AreEqual(ArabicShaper.ToVisual(logical), For(Line, reveal));
        Assert.AreNotEqual(logical, For(Line, reveal), "shaped and put in visual order");
        Assert.IsTrue(DisplayText.ReadsRightToLeft(Line, reveal, Timing, false));
        Assert.IsTrue(DisplayText.TypesByMarkup(Line, reveal, Timing, false));
        Assert.AreEqual(For(Line, reveal), Typed(Line, reveal, Line.Length));
        int previous = -1;
        for (int typed = 0; typed <= Line.Length; typed++)
        {
            int visible = Visible(Typed(Line, reveal, typed));
            Assert.GreaterOrEqual(visible, previous);
            previous = visible;
        }
        Assert.AreEqual(0, Visible(Typed(Line, reveal, 0)));
    }

    private const string Long = "Home إلى Kingdom of Iraq (Modern), please. أريد أن أسمع المطر.";

    private static Reveal LongReveal() => Reveal.Untranslated(Tongue(Arabic, true), Athens, Long);

    /// <summary>A box that wraps the shaped text puts the end of the sentence on line 1; the wrap breaks the logical text first.</summary>
    [Test]
    public void ARealRightToLeftText_Wrapped_HasTheFirstWordsOnTheFirstLine()
    {
        Reveal reveal = LongReveal();
        var wrap = new LineWrap(s => s.Length) { Width = 24f };
        string[] lines = DisplayText.For(Line, reveal, Timing, false, wrap).Split('\n');
        Assert.Greater(lines.Length, 1);
        Assert.IsTrue(ArabicShaper.ToLogical(lines[0]).StartsWith("Home"), lines[0]);
        Assert.IsTrue(ArabicShaper.ToLogical(lines[lines.Length - 1]).EndsWith("المطر."), "the end is on the last line");
        Assert.AreEqual(ArabicShaper.ToVisual(Long), DisplayText.For(Line, reveal, Timing, false, new LineWrap(s => s.Length)), "no width, no break");
        Assert.AreEqual(ArabicShaper.ToVisual(Long), DisplayText.For(Line, reveal, Timing, false), "no wrap object, as before");
    }

    /// <summary>The same wrapped line typed out: the characters keep their place, and the ones hidden are the last read, not the first.</summary>
    [Test]
    public void ARealRightToLeftText_Wrapped_TypesOutItsEndLast()
    {
        Reveal reveal = LongReveal();
        var wrap = new LineWrap(s => s.Length) { Width = 24f };
        string whole = DisplayText.For(Line, reveal, Timing, false, wrap);
        Assert.AreEqual(whole, DisplayText.Typed(Line, reveal, Timing, false, Line.Length, "[", "]", wrap));
        string typed = DisplayText.Typed(Line, reveal, Timing, false, 3, "[", "]", wrap);
        Assert.AreEqual(whole, typed.Replace("[", "").Replace("]", ""), "the characters keep their place, breaks included");
        int[] shown = VisiblePerLine(typed);
        Assert.Greater(shown[0], 0, "the first words show");
        Assert.AreEqual(0, shown[shown.Length - 1], "the last line is not typed yet");
        StringAssert.Contains("Home", typed, "the first word is whole and shown");
        Assert.AreEqual(0, Visible(DisplayText.Typed(Line, reveal, Timing, false, 0, "[", "]", wrap)));
    }

    /// <summary>The characters not hidden on each line of a typed form (a hidden run may cross a line break).</summary>
    private static int[] VisiblePerLine(string typed)
    {
        var counts = new List<int> { 0 };
        bool hidden = false;
        foreach (char c in typed)
        {
            if (c == '[') hidden = true;
            else if (c == ']') hidden = false;
            else if (c == '\n') counts.Add(0);
            else if (!hidden) counts[counts.Count - 1]++;
        }
        return counts.ToArray();
    }

    /// <summary>English (the translator owned) is left to right: the wrap is not used.</summary>
    [Test]
    public void APlainText_IsNeverWrappedByTheRightToLeftPath()
    {
        var wrap = new LineWrap(s => 1000f) { Width = 5f };
        Assert.AreEqual(Line, DisplayText.For(Line, Reveal.Plain, Timing, false, wrap));
        Assert.AreEqual(Line, DisplayText.For(Line, Reveal.Flipping(Tongue(Arabic, true, ("I come from {0}.", "أنا من {0}.")), 99f, Athens), Timing, false, wrap), "settled into English");
    }

    [Test]
    public void Flipping_ShowsTheRealTextUntilTheFirstLetterFlips_ThenTheFlipRunsOverTheRealText()
    {
        ForeignText greek = Tongue(Greek, false, ("I come from {0}.", "Έρχομαι από {0}."));
        string real = greek.Real(Line, Athens, null);
        Assert.AreEqual(real, For(Line, Reveal.Flipping(greek, 0f, Athens, real)), "the translator's reveal: the real text first");
        Assert.AreEqual(real, For(Line, Reveal.Flipping(greek, Timing.startDelay - 0.01f, Athens, real)));
        Assert.AreEqual(real, For(Line, Reveal.Flipping(greek, float.NaN, Athens, real)), "not revealed yet");

        string flipping = For(Line, Reveal.Flipping(greek, Timing.startDelay + 0.01f, Athens, real));
        Assert.AreNotEqual(real, flipping, "the first letter flips");
        Assert.AreNotEqual(For(Line, Reveal.Flipping(new ForeignText(Cells(Greek), false), Timing.startDelay + 0.01f, Athens)), flipping, "no longer over the cipher");
        Assert.AreEqual(Line, For(Line, Reveal.Flipping(greek, 5f, Athens, real)), "settled: English");
        Assert.AreEqual(Line, For(Line, Reveal.Flipping(greek, 0f, Athens, real), true), "reduced motion: English at the reveal");
        Assert.AreEqual(0, DisplayText.Progress(Line, Reveal.Flipping(greek, 0.1f, Athens, real), Timing, false), "the text stays while the progress is 0");
    }

    /// <summary>A table whose 26 cells appear in no real text and no English: a cell on screen is a cipher cell.</summary>
    private static string CipherOnly()
    {
        var cells = new char[26];
        for (int i = 0; i < 26; i++)
            cells[i] = (char)(0x24B6 + i);
        return new string(cells);
    }

    /// <summary>The frames of a flip from the reveal to a little after its end, every 5 ms.</summary>
    private static IEnumerable<(float elapsed, string text)> Frames(ForeignText tongue, string real, bool reduced = false)
    {
        float end = FlipSequence.Duration(FlipSequence.Letters(Line, Athens), Timing) + 0.1f;
        for (float e = 0f; e <= end; e += 0.005f)
            yield return (e, DisplayText.For(Line, Reveal.Flipping(tongue, e, Athens, real), Timing, reduced));
    }

    [TestCase("Έρχομαι από {0}, φίλε μου.", Description = "the real text is longer than the English")]
    [TestCase("Έρχομαι {0}.", Description = "the real text is shorter than the English")]
    [TestCase("Έρχομαι από {0}.", Description = "about as long")]
    public void AFlipOfARealLine_StartsAsTheRealText_NeverShowsTheCipher_AndEndsAsTheCanonicalText(string tableText)
    {
        ForeignText greek = Tongue(CipherOnly(), false, ("I come from {0}.", tableText));
        string real = greek.Real(Line, Athens, null);
        string allowed = real + Line;
        string previousText = null;
        int previousProgress = -1;
        foreach ((float elapsed, string text) in Frames(greek, real))
        {
            foreach (char c in text)
            {
                Assert.IsTrue(c < 0x24B6 || c > 0x24CF, $"{elapsed:F3} s: a cipher cell in '{text}'");
                Assert.GreaterOrEqual(allowed.IndexOf(c), 0, $"{elapsed:F3} s: '{c}' is neither real nor English");
            }
            Assert.LessOrEqual(text.Length, System.Math.Max(real.Length, Line.Length));
            int progress = DisplayText.Progress(Line, Reveal.Flipping(greek, elapsed, Athens, real), Timing, false);
            Assert.GreaterOrEqual(progress, previousProgress);
            if (previousText != null && text != previousText)
                Assert.AreNotEqual(previousProgress, progress, $"{elapsed:F3} s: the text changed with no new progress, the owner would not redraw it");
            previousText = text;
            previousProgress = progress;
        }
        Assert.AreEqual(real, For(Line, Reveal.Flipping(greek, 0f, Athens, real)), "the first frame is the real text");
        Assert.AreEqual(Line, previousText, "the last frame is the canonical text");
        Assert.AreEqual(Line, For(Line, Reveal.Flipping(greek, 0.5f, Athens, real), true), "reduced motion: English at once");
    }

    [Test]
    public void AFlipOfARealLine_KeepsItsTimingAndTypesOutByMarkup()
    {
        ForeignText greek = Tongue(CipherOnly(), false, ("I come from {0}.", "Έρχομαι {0}."));
        string real = greek.Real(Line, Athens, null);
        Reveal cipherOnly = Reveal.Flipping(new ForeignText(Cells(CipherOnly()), false), 0.4f, Athens);
        Reveal now = Reveal.Flipping(greek, 0.4f, Athens, real);
        Assert.AreEqual(DisplayText.Remaining(Line, cipherOnly, Timing, false), DisplayText.Remaining(Line, now, Timing, false), "the flip takes as long as before");
        Assert.AreEqual(DisplayText.Progress(Line, cipherOnly, Timing, false), DisplayText.Progress(Line, now, Timing, false));
        Assert.IsTrue(DisplayText.TypesByMarkup(Line, now, Timing, false), "a flipping real line has its own length at every step");
        Assert.IsFalse(DisplayText.TypesByMarkup(Line, Reveal.Flipping(greek, 5f, Athens, real), Timing, false), "settled: the canonical text");

        foreach ((float elapsed, string text) in Frames(greek, real))
        {
            Reveal frame = Reveal.Flipping(greek, elapsed, Athens, real);
            Assert.AreEqual(text, Typed(Line, frame, Line.Length).Replace("[", "").Replace("]", ""));
            Assert.AreEqual(text, Typed(Line, frame, Line.Length + 5));
            Assert.AreEqual(0, Visible(Typed(Line, frame, 0)));
            int previous = -1;
            for (int typed = 0; typed <= Line.Length; typed++)
            {
                int visible = Visible(Typed(Line, frame, typed));
                Assert.GreaterOrEqual(visible, previous, $"{elapsed:F3} s, typed {typed}");
                previous = visible;
            }
        }
    }

    [Test]
    public void AFlipOfARealRightToLeftLine_StartsShapedAsTheRealText_NeverShowsTheCipher_AndEndsAsTheCanonicalText()
    {
        ForeignText arabic = Tongue(CipherOnly(), true, ("I come from {0}.", "أنا من {0}."));
        string real = arabic.Real(Line, Athens, null);
        var wrap = new LineWrap(s => s.Length) { Width = 9f };
        string previous = null;
        foreach ((float elapsed, string text) in Frames(arabic, real))
        {
            Assert.IsFalse(text.Any(c => c >= 0x24B6 && c <= 0x24CF), $"{elapsed:F3} s: a cipher cell in '{text}'");
            string wrapped = DisplayText.For(Line, Reveal.Flipping(arabic, elapsed, Athens, real), Timing, false, wrap);
            Assert.IsFalse(wrapped.Any(c => c >= 0x24B6 && c <= 0x24CF), $"{elapsed:F3} s: a cipher cell in the wrapped '{wrapped}'");
            previous = text;
        }
        Assert.AreEqual(ArabicShaper.ToVisual(real), For(Line, Reveal.Flipping(arabic, 0f, Athens, real)), "the first frame is the shaped real text");
        Assert.AreEqual(Line, previous, "the last frame is the canonical text");
        Assert.AreEqual(Line, For(Line, Reveal.Flipping(arabic, 0.5f, Athens, real), true), "reduced motion: English at once");
    }

    [Test]
    public void ASpeechTranslation_GivesTheRealTextToAnUntranslatedLine_AndToABubbleThatFlips()
    {
        ForeignText greek = Tongue(Greek, false, ("I come from {0}.", "Έρχομαι από {0}."));
        var untranslated = new SpeechTranslation(greek, false, null, false, "?");
        Assert.AreEqual("Έρχομαι από Athens.", untranslated.Line(true, Athens, Line, null).Real);
        Assert.AreEqual("Έρχομαι από Athens.", untranslated.Bubble(0f, Athens, Line, null).Real);
        Assert.IsNull(untranslated.Line(true, Athens).Real, "no text given, no real text (the callers before this change)");
        Assert.AreEqual(Reveal.Plain.Kind, untranslated.Line(false, Athens, Line, null).Kind, "the desk's line is plain");

        var translated = new SpeechTranslation(greek, true, null, false, "?");
        Reveal bubble = translated.Bubble(0f, Athens, Line, null);
        Assert.AreEqual(RevealKind.Flipping, bubble.Kind);
        Assert.AreEqual("Έρχομαι από Athens.", bubble.Real);
        Assert.AreEqual(RevealKind.Plain, SpeechTranslation.None.Bubble(0f, Athens, Line, null).Kind);
    }

    [Test]
    public void SpeechTable_ReadsRowsWithATextAndSkipsTheBlankOnes()
    {
        const string json = "[{\"key\":\"A {0}.\",\"en\":\"A [0:x].\",\"text\":\"Ένα {0}.\"},{\"key\":\"B\",\"en\":\"B\",\"text\":\"\"},{\"key\":\"C\",\"text\":\"\\u03a3\"}]";
        Dictionary<string, string> table = SpeechTable.Parse(json);
        Assert.AreEqual(2, table.Count);
        Assert.AreEqual("Ένα {0}.", table["A {0}."]);
        Assert.AreEqual("Σ", table["C"], "an escape reads as its character");
        Assert.AreEqual(3, SpeechTable.Rows(json).Count);
        Assert.Throws<System.FormatException>(() => SpeechTable.Rows("{}"));
    }

    [Test]
    public void OpenSlots_NamesTheFillsThatDoNotStayEnglish()
    {
        var rule = new KeyWordRule { slots = { "place" } };
        var fills = new Dictionary<string, string> { { "value", "Deben" }, { "place", "Thebes" } };
        const string template = "In {place} we pay {value}.";
        var open = KeyWords.OpenSlots(template, fills, rule);
        Assert.AreEqual(1, open.Count);
        Assert.AreEqual((17, 5, "value"), open[0], "the range is in the filled text, where the place fill is longer than its token");
        string text = "In Thebes we pay Deben.";
        Assert.AreEqual("Deben", text.Substring(open[0].start, open[0].length));
        Assert.AreEqual("value", KeyWords.OpenSlots(template, fills, rule, "value")[0].name);
        Assert.AreEqual(2, KeyWords.OpenSlots(template, fills, null).Count, "no rule: no slot stays English");
        Assert.IsEmpty(KeyWords.OpenSlots(null, fills, rule));
        Assert.IsEmpty(KeyWords.OpenSlots(template, null, rule));
    }

    private static KeyWordRule Rule() => new KeyWordRule { slots = { "place", "name", "document" }, words = { "home", "please" }, digits = true };

    [Test]
    public void AClaimLine_CarriesItsSpans_SoItsKeyIsTheTemplatesAndNeverThePlaces()
    {
        var lines = new InterviewLines
        {
            claims = { new KindLine { kind = TravellerKind.Displaced, line = new LineText("c", "Please. Send me home to {place}.") } }
        };
        string KeyFor(string place)
        {
            var c = new InterviewCase { kind = TravellerKind.Displaced, claimPlace = place, keyWords = Rule() };
            DialogLine claim = InterviewScript.Opening(lines, c).Last();
            Assert.IsEmpty(claim.Slots);
            return RealSpeech.Key(claim.Text, claim.English, claim.Slots);
        }

        Assert.AreEqual("{0}. Send me {1} to {2}.", KeyFor("Athens (Ancient)"));
        Assert.AreEqual("{0}. Send me {1} to {2}.", KeyFor("Late Edo"));
    }

    [Test]
    public void AnAnswerLine_CarriesItsValueAsASlot_SoItsKeyNeverHoldsTheValue()
    {
        var question = new InterviewQuestion
        {
            id = "q_currency", category = ClueCategory.Currency, label = "Currency",
            prompt = new LineText("p", "What will you pay with in {place}?"), answer = new LineText("a", "In {place} we pay 3 coins of {value}. No more.")
        };
        string KeyFor(string value, string place)
        {
            var c = new InterviewCase { kind = TravellerKind.Displaced, claimPlace = place, keyWords = Rule() };
            DialogLine answer = InterviewScript.AnswerLine(new InterviewLines(), question, c, new InterviewAnswer { category = ClueCategory.Currency, value = value });
            Assert.AreEqual(value, answer.Text.Substring(answer.Slots[0].start, answer.Slots[0].length));
            return RealSpeech.Key(answer.Text, answer.English, answer.Slots);
        }

        Assert.AreEqual("In {0} we pay {1} coins of {value}. No more.", KeyFor("Deben (copper, by weight)", "Thebes"));
        Assert.AreEqual("In {0} we pay {1} coins of {value}. No more.", KeyFor("Home 12 Silver", "Late Edo"), "a listed word or digits inside the value are part of it");
    }
}
