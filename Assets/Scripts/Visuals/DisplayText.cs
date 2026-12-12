using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// Breaks a right-to-left line into lines of a text box (<see cref="Width"/>, as
/// <see cref="Measure"/> measures a visual line) before DisplayText shapes it,
/// and remembers the last result: the same text at the same width is broken
/// once, however often a typed line is rebuilt. The owner calls
/// <see cref="Reset"/> when what Measure reads (font, size) changes.
/// </summary>
public sealed class LineWrap
{
    /// <summary>A visual line's width in the box's style now.</summary>
    public readonly Func<string, float> Measure;

    /// <summary>The box's text width in the same units; 0 or less: no break.</summary>
    public float Width;

    private string _logical;
    private float _width;
    private string _broken;
    private readonly List<int> _sources = new List<int>();

    public LineWrap(Func<string, float> measure) => Measure = measure;

    /// <summary>Forgets the last result (the font or the size changed).</summary>
    public void Reset() => _logical = null;

    /// <summary>
    /// <paramref name="logical"/> with a line break where it wraps
    /// (ArabicShaper.WrapLogical); <paramref name="sources"/> (null skips it)
    /// receives, per character of the result, its index in <paramref name="logical"/>.
    /// With no width, no measure or no logical text it is returned as it is.
    /// </summary>
    public string Break(string logical, List<int> sources)
    {
        if (Width <= 0f || Measure == null || string.IsNullOrEmpty(logical))
        {
            for (int i = 0; sources != null && i < (logical?.Length ?? 0); i++)
                sources.Add(i);
            return logical;
        }
        if (_logical == null || Width != _width || _logical != logical)
        {
            _broken = ArabicShaper.WrapLogical(logical, Width, Measure, _sources);
            _logical = logical;
            _width = Width;
        }
        sources?.AddRange(_sources);
        return _broken;
    }
}

/// <summary>One tongue's look: its parsed glyph table (Pseudoscript), its direction and, for a living tongue, its real speech.</summary>
public sealed class ForeignText
{
    /// <summary>A tongue's look from its 26-cell table, whether its script reads right to left and its real speech (RealSpeech's table: key to text; null: the cipher only).</summary>
    public ForeignText(IReadOnlyList<string> table, bool rightToLeft, IReadOnlyDictionary<string, string> speech = null)
    {
        Table = table;
        RightToLeft = rightToLeft;
        Speech = speech;
    }

    /// <summary>The tongue's real speech table (RealSpeech), or null for a tongue that shows the cipher.</summary>
    public IReadOnlyDictionary<string, string> Speech { get; }

    /// <summary>The real text of a line in this tongue (RealSpeech.Compose), or null when it has none: the cipher shows then.</summary>
    public string Real(string text, IReadOnlyList<(int start, int length)> english, IReadOnlyList<(int start, int length, string name)> slots) =>
        Speech == null ? null : RealSpeech.Compose(text, english, slots, Speech, Table);

    /// <summary>The 26 cells for a..z.</summary>
    public IReadOnlyList<string> Table { get; }

    /// <summary>True for a right-to-left script (shaped through ArabicShaper).</summary>
    public bool RightToLeft { get; }
}

/// <summary>How a text is revealed.</summary>
public enum RevealKind
{
    /// <summary>As it is (canonical).</summary>
    Plain,

    /// <summary>In its tongue's glyphs.</summary>
    Untranslated,

    /// <summary>Flipping from its tongue's glyphs into English.</summary>
    Flipping
}

/// <summary>How a text shows: plain (canonical), untranslated (the foreign form), or flipping from the foreign form to canonical; its English spans (key words) always as they are.</summary>
public readonly struct Reveal
{
    private Reveal(RevealKind kind, ForeignText foreign, float elapsed, IReadOnlyList<(int start, int length)> english, string real)
    {
        Kind = kind;
        Foreign = foreign;
        Elapsed = elapsed;
        English = english;
        Real = real;
    }

    /// <summary>The canonical text as it is.</summary>
    public static Reveal Plain => default;

    /// <summary>The text in a tongue's glyphs, but for its English spans (null: none); <paramref name="real"/> (null: none) is its real text, shown in place of the glyphs.</summary>
    public static Reveal Untranslated(ForeignText foreign, IReadOnlyList<(int start, int length)> english = null, string real = null) =>
        new Reveal(RevealKind.Untranslated, foreign, 0f, english, real);

    /// <summary>The text <paramref name="elapsed"/> seconds into its flip; its English spans (null: none) never flip; <paramref name="real"/> (null: none) is the text it flips from, in place of the glyphs.</summary>
    public static Reveal Flipping(ForeignText foreign, float elapsed, IReadOnlyList<(int start, int length)> english = null, string real = null) =>
        new Reveal(RevealKind.Flipping, foreign, elapsed, english, real);

    /// <summary>Plain, untranslated or flipping.</summary>
    public RevealKind Kind { get; }

    /// <summary>The tongue's look (null reads as plain).</summary>
    public ForeignText Foreign { get; }

    /// <summary>Seconds since the reveal (flipping only).</summary>
    public float Elapsed { get; }

    /// <summary>The text's spans that stay English (start, length: its key words, DialogLine.English), or null for none.</summary>
    public IReadOnlyList<(int start, int length)> English { get; }

    /// <summary>The line's real text in its tongue (ForeignText.Real; English spans filled in), or null: the glyphs show.</summary>
    public string Real { get; }
}

/// <summary>
/// The one place displayed text may differ from its canonical value (piece 9
/// T3, T8; speech only since the redesign's phase 1, papers being always
/// English): the transcript's sentences and the traveller's line in the
/// speech bubble go through it. Plain text
/// shows as it is; untranslated text shows each letter as its tongue's cell
/// (Pseudoscript), but for its English spans (the key words, as they are); a
/// flipping text turns into English letter by letter (FlipSequence), each
/// glyph passing through scramble glyphs of its tongue while the English
/// spans never change; reduced motion shows the English from the reveal. A
/// line with a real text (Reveal.Real: a living tongue's table, RealSpeech)
/// shows that text where it would show glyphs, and its flip runs from that
/// text to the English, never through the cipher (RealLogical). Right-to-left text is
/// composed in logical order and shaped by ArabicShaper; a line typing out
/// shows its characters in reading order (Typed). Never pass its
/// result to CompareController or CompareEvidence: evidence stays canonical.
/// </summary>
public static class DisplayText
{
    /// <summary>The default knobs (FlipTiming's field defaults), used when a caller passes none.</summary>
    private static readonly FlipTiming DefaultTiming = new FlipTiming();

    /// <summary>
    /// The text to show ("" for null). Plain, or a null Foreign: the canonical
    /// text. Untranslated: every letter's cell. Flipping: per FlipSequence
    /// (reduced motion: the canonical text once elapsed is at least 0, the
    /// foreign form before). Right to left: the composed logical string
    /// through ArabicShaper.ToVisual.
    /// </summary>
    public static string For(string canonical, Reveal reveal, FlipTiming timing, bool reducedMotion, LineWrap wrap = null) =>
        Compose(canonical, reveal, timing, reducedMotion, null, wrap);

    /// <summary>
    /// True when For's text reads right to left: a right-to-left tongue's text
    /// that still shows a foreign or scramble cell. It is then in visual order
    /// (ArabicShaper), so typing it out cannot show its first characters by a
    /// count from the left: Typed shows them in reading order.
    /// </summary>
    public static bool ReadsRightToLeft(string canonical, Reveal reveal, FlipTiming timing, bool reducedMotion) =>
        ShowsForeign(canonical, reveal, timing, reducedMotion) && reveal.Foreign.RightToLeft;

    /// <summary>
    /// True when typing the line out must go through <see cref="Typed"/> (the
    /// caller's invisible markup) and not a count of visible characters: the
    /// text reads right to left, or shows a real text, which has its own length
    /// (a count of the canonical characters would cut it short or run past it).
    /// </summary>
    public static bool TypesByMarkup(string canonical, Reveal reveal, FlipTiming timing, bool reducedMotion) =>
        ReadsRightToLeft(canonical, reveal, timing, reducedMotion) || (ShowsForeign(canonical, reveal, timing, reducedMotion) && ShowsReal(canonical, reveal));

    /// <summary>
    /// For's text <paramref name="typed"/> characters into typing the line out,
    /// in reading order (audit R2-001: an untranslated right-to-left line typed
    /// out from its end): every character keeps its place, and those whose
    /// source is not among the first <paramref name="typed"/> characters of
    /// <paramref name="canonical"/> are wrapped in <paramref name="hideOpen"/>
    /// and <paramref name="hideClose"/> (the caller's invisible markup). A
    /// right-to-left text's first letter is its rightmost (digits and English
    /// inside it keep their own order); a left-to-right text shows its first
    /// characters. Typed to the end (or past it), it is For's text.
    /// </summary>
    public static string Typed(string canonical, Reveal reveal, FlipTiming timing, bool reducedMotion, int typed, string hideOpen, string hideClose, LineWrap wrap = null)
    {
        var sources = new List<int>();
        string shown = Compose(canonical, reveal, timing, reducedMotion, sources, wrap);
        if (canonical == null || typed >= canonical.Length)
            return shown;

        var sb = new StringBuilder(shown.Length + 2 * ((hideOpen?.Length ?? 0) + (hideClose?.Length ?? 0)));
        bool hidden = false;
        for (int i = 0; i < shown.Length; i++)
        {
            bool hide = sources[i] >= typed;
            if (hide != hidden)
            {
                sb.Append(hide ? hideOpen : hideClose);
                hidden = hide;
            }
            sb.Append(shown[i]);
        }
        if (hidden)
            sb.Append(hideClose);
        return sb.ToString();
    }

    /// <summary>For's text; <paramref name="sources"/> (null skips it) receives, per character of it, the index in <paramref name="canonical"/> of the character it shows.</summary>
    private static string Compose(string canonical, Reveal reveal, FlipTiming timing, bool reducedMotion, List<int> sources, LineWrap wrap)
    {
        if (canonical == null)
            return string.Empty;
        if (IsPlain(reveal) || IsSettled(canonical, reveal, timing, reducedMotion))
        {
            for (int k = 0; sources != null && k < canonical.Length; k++)
                sources.Add(k);
            return canonical;
        }

        List<int> logicalSources = sources != null ? new List<int>(canonical.Length * 2) : null;
        string logical = ShowsReal(canonical, reveal) ? RealLogical(canonical, reveal, timing, reducedMotion, logicalSources) : Logical(canonical, reveal, timing, reducedMotion, logicalSources);
        if (!reveal.Foreign.RightToLeft)
        {
            sources?.AddRange(logicalSources);
            return logical;
        }
        // A box that wraps a visual string puts the end of the sentence on line 1: break the logical text first, then shape each line.
        List<int> brokenSources = wrap != null && sources != null ? new List<int>() : null;
        if (wrap != null)
            logical = wrap.Break(logical, brokenSources);
        if (sources == null)
            return ArabicShaper.ToVisual(logical);

        var visualSources = new List<int>(logical.Length);
        string visual = ArabicShaper.ToVisual(logical, visualSources);
        foreach (int i in visualSources)
            sources.Add(i < 0 ? -1 : logicalSources[brokenSources != null ? brokenSources[i] : i]); // a tag written again around a styled run comes from no letter (ArabicShaper)
        return visual;
    }

    /// <summary>
    /// True when the real text shows: the reveal has one and the line has a
    /// letter that is not English (else ShowsForeign is false and the line
    /// shows as it is, in its own font). Callers have already ruled out a
    /// plain or a settled reveal. A flip of such a line runs over the real
    /// text (RealLogical), never over the cipher.
    /// </summary>
    private static bool ShowsReal(string canonical, Reveal reveal) =>
        !string.IsNullOrEmpty(reveal.Real) && FlipSequence.Letters(canonical, reveal.English) > 0;

    /// <summary>
    /// The real text, or its flip into the canonical text, in logical order.
    /// The line has max(real length, canonical length) positions in reading
    /// order. Position i shows real[i] before its flip, one of the real
    /// text's own letters while it flips (real[i] itself when canonical[i] is
    /// the same character), canonical[i] after it; a position past the end of
    /// a string shows nothing there. Position i flips with the glyph letter of
    /// rank i * letters / positions, so the knobs, Remaining and Progress are
    /// those of the canonical line, and the last frame is the canonical text.
    /// A character of the cipher never shows. Untranslated, or flipping with
    /// no letter started: the real text as it is.
    /// Shortcut: the two texts are laid over each other by position, not by
    /// word, so an English key word keeps its place only where it has the
    /// same index in both texts; upgrade when the flip must keep each key word
    /// still (the key word's index in the real text is then needed).
    /// Shortcut: a right-to-left line flips the same way. ArabicShaper puts
    /// the mixed Arabic and English frame in order, as it did the cipher's
    /// mixed frame; upgrade to a line-wise flip when a frame reads wrong.
    /// <paramref name="sources"/> (null skips it) receives, per character, the
    /// canonical index i * canonical length / positions (a monotonic map: the
    /// typing-out count reaches the end of the line with the canonical text).
    /// A real text that does not flip (untranslated, or reduced motion) is
    /// stretched over the whole line: i * canonical length / real length.
    /// </summary>
    private static string RealLogical(string canonical, Reveal reveal, FlipTiming timing, bool reducedMotion, List<int> sources)
    {
        string real = reveal.Real;
        bool flipping = reveal.Kind == RevealKind.Flipping && !reducedMotion;
        int letters = FlipSequence.Letters(canonical, reveal.English);
        int positions = Math.Max(real.Length, canonical.Length);
        var sb = new StringBuilder(positions);
        for (int i = 0; i < positions; i++)
        {
            int step = 0;
            CellState state = flipping ? FlipSequence.StateAt((int)((long)i * letters / positions), timing ?? DefaultTiming, reveal.Elapsed, out step) : CellState.Foreign;
            int c = state == CellState.English ? CharAt(canonical, i) : CharAt(real, i);
            if (state == CellState.Flipping && c != CharAt(canonical, i) && (IsLetterOrDigit(c) || IsLetterOrDigit(CharAt(canonical, i))))
                c = Scramble(real, i, step, c);
            if (c < 0)
                continue;
            sb.Append((char)c);
            sources?.Add((int)((long)i * canonical.Length / (flipping ? positions : real.Length)));
        }
        return sb.ToString();
    }

    /// <summary>The character at <paramref name="i"/>, or -1 past the end.</summary>
    private static int CharAt(string text, int i) => i < text.Length ? text[i] : -1;

    private static bool IsLetterOrDigit(int c) => c >= 0 && char.IsLetterOrDigit((char)c);

    /// <summary>A letter of the real text for position <paramref name="i"/> at a scramble step (the same every time): <paramref name="fallback"/> when the real text has no letter.</summary>
    private static int Scramble(string real, int i, int step, int fallback)
    {
        int at = (int)((i + 7L * (step + 1)) % real.Length);
        for (int tried = 0; tried < real.Length; tried++, at = (at + 1) % real.Length)
            if (char.IsLetter(real[at]))
                return real[at];
        return fallback;
    }

    /// <summary>
    /// The composed text in logical order: each glyph letter as its tongue's
    /// cell, its scramble glyph while flipping, or English once landed;
    /// everything else (the English spans included) as it is.
    /// <paramref name="sources"/> (null skips it) receives each character's
    /// index in <paramref name="canonical"/>.
    /// </summary>
    private static string Logical(string canonical, Reveal reveal, FlipTiming timing, bool reducedMotion, List<int> sources)
    {
        IReadOnlyList<string> table = reveal.Foreign.Table;
        bool flipping = reveal.Kind == RevealKind.Flipping && !reducedMotion;
        var sb = new StringBuilder(canonical.Length * 2);
        int rank = 0;
        for (int k = 0; k < canonical.Length; k++)
        {
            char c = canonical[k];
            int letter = Pseudoscript.GlyphIndex(c);
            if (!Pseudoscript.IsGlyph(canonical, k, reveal.English))
            {
                sb.Append(c);
            }
            else
            {
                int step = 0;
                CellState state = flipping ? FlipSequence.StateAt(rank, timing ?? DefaultTiming, reveal.Elapsed, out step) : CellState.Foreign;
                AppendLetter(sb, c, letter, table, state, step);
                rank++;
            }

            while (sources != null && sources.Count < sb.Length)
                sources.Add(k);
        }
        return sb.ToString();
    }

    /// <summary>Appends one letter as its state shows it: English, a scramble glyph at <paramref name="step"/>, or its tongue's cell.</summary>
    private static void AppendLetter(StringBuilder sb, char c, int letter, IReadOnlyList<string> table, CellState state, int step)
    {
        if (state == CellState.English)
            sb.Append(c);
        else if (state == CellState.Flipping)
            sb.Append(Pseudoscript.Cell(c, table, FlipSequence.ScrambleIndex(letter, step)));
        else
            sb.Append(Pseudoscript.Cell(c, table));
    }

    /// <summary>Seconds until the text settles: 0 when plain or settled, +infinity when untranslated (an unrevealed NaN time counts as not started).</summary>
    public static float Remaining(string canonical, Reveal reveal, FlipTiming timing, bool reducedMotion)
    {
        int letters = FlipSequence.Letters(canonical, reveal.English);
        if (IsPlain(reveal) || letters == 0)
            return 0f;
        if (reveal.Kind == RevealKind.Untranslated)
            return float.PositiveInfinity;

        float end = reducedMotion ? 0f : FlipSequence.Duration(letters, timing ?? DefaultTiming);
        if (float.IsNaN(reveal.Elapsed))
            return end;
        return reveal.Elapsed >= end ? 0f : end - reveal.Elapsed;
    }

    /// <summary>FlipSequence.Progress for this text (0 for plain and untranslated; reduced motion: 1 once revealed): recompose only when it changes.</summary>
    public static int Progress(string canonical, Reveal reveal, FlipTiming timing, bool reducedMotion)
    {
        if (IsPlain(reveal) || reveal.Kind != RevealKind.Flipping)
            return 0;
        if (reducedMotion)
            return reveal.Elapsed >= 0f ? 1 : 0;
        return FlipSequence.Progress(FlipSequence.Letters(canonical, reveal.English), timing ?? DefaultTiming, reveal.Elapsed);
    }

    /// <summary>True while any foreign or scramble cell shows (the text then needs its script's font); never for a line that is all English spans.</summary>
    public static bool ShowsForeign(string canonical, Reveal reveal, FlipTiming timing, bool reducedMotion) =>
        !IsPlain(reveal) && FlipSequence.Letters(canonical, reveal.English) > 0 && !IsSettled(canonical, reveal, timing, reducedMotion);

    /// <summary>
    /// The font a text is written in: <paramref name="script"/> (the script's
    /// font, when it has one) while the text shows a foreign or scramble cell,
    /// else <paramref name="own"/>. It depends only on what the text shows now,
    /// never on the font it had, so a pooled text that held a foreign line gets
    /// its own font back (audit R4-024; TextFlip writes every text through it).
    /// </summary>
    public static TFont FontFor<TFont>(string canonical, Reveal reveal, FlipTiming timing, bool reducedMotion, TFont script, TFont own) where TFont : class =>
        script != null && ShowsForeign(canonical, reveal, timing, reducedMotion) ? script : own;

    /// <summary>Plain, or no tongue to show.</summary>
    private static bool IsPlain(Reveal reveal) => reveal.Kind == RevealKind.Plain || reveal.Foreign?.Table == null;

    /// <summary>A flipping text, revealed, whose every letter has landed.</summary>
    private static bool IsSettled(string canonical, Reveal reveal, FlipTiming timing, bool reducedMotion) =>
        reveal.Kind == RevealKind.Flipping && !float.IsNaN(reveal.Elapsed) && Remaining(canonical, reveal, timing, reducedMotion) <= 0f;
}
