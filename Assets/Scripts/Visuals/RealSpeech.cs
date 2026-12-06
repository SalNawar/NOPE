using System.Collections.Generic;
using System.Text;

/// <summary>
/// Real speech for a living tongue (Saleh 2026-12-05: untranslated speech is
/// real language, not a letter cipher). A traveller's line has a lookup key:
/// its canonical text with every part that is not translated cut out and
/// replaced by a placeholder. A part that stays English (an English span: a
/// listed slot's fill, a listed word, a digit run) is "{0}", "{1}" and so on,
/// in reading order. A part that does not stay English (a slot's fill: the
/// value of an answer; DialogLine.Slots) is "{value}", "{other}" and so on,
/// named as its slot. "I come from Athens." with the span "Athens" has the key
/// "I come from {0}.". A table of the tongue maps the key to the translated
/// text with the same placeholders. The shown text is the translated text with
/// each "{n}" filled by the English span as it is, and each named placeholder
/// by the cipher of its fill (the value stays unreadable, as the game rule is).
/// A line with no table entry has no real text: the caller shows the cipher.
/// Pure.
/// </summary>
public static class RealSpeech
{
    /// <summary>
    /// The lookup key of a line (see the class). <paramref name="english"/> are
    /// the spans that stay English, <paramref name="slots"/> the fills that do
    /// not (both null: none); an English span that touches a slot's range is
    /// dropped (the slot's whole fill is one part). Null for a blank text.
    /// </summary>
    public static string Key(string text, IReadOnlyList<(int start, int length)> english, IReadOnlyList<(int start, int length, string name)> slots) =>
        Split(text, english, slots, null);

    /// <summary>
    /// The real text of a line: the table's text for its key with the
    /// placeholders filled; null (show the cipher) when <paramref name="table"/>
    /// is null, has no non-blank entry for the key, or the text is blank.
    /// <paramref name="cipher"/> is the tongue's 26 cells (Pseudoscript), for
    /// the fills that do not stay English.
    /// </summary>
    public static string Compose(string text, IReadOnlyList<(int start, int length)> english, IReadOnlyList<(int start, int length, string name)> slots,
                                 IReadOnlyDictionary<string, string> table, IReadOnlyList<string> cipher)
    {
        if (table == null || string.IsNullOrEmpty(text))
            return null;
        var fills = new Dictionary<string, string>();
        string key = Split(text, english, slots, fills);
        if (!table.TryGetValue(key, out string real) || string.IsNullOrWhiteSpace(real))
            return null;

        var sb = new StringBuilder(real.Length + 16);
        for (int i = 0; i < real.Length; i++)
        {
            int close = real[i] == '{' ? real.IndexOf('}', i + 1) : -1;
            if (close > i && fills.TryGetValue(real.Substring(i + 1, close - i - 1), out string fill))
            {
                sb.Append(IsNumber(real, i + 1) ? fill : Cipher(fill, cipher));
                i = close;
            }
            else
            {
                sb.Append(real[i]);
            }
        }
        return sb.ToString();
    }

    /// <summary>The placeholders a key holds, in order ("{0}", "{value}"); a table text must hold each of them (checked by the tests).</summary>
    public static List<string> Placeholders(string key)
    {
        var found = new List<string>();
        for (int i = 0; key != null && i < key.Length; i++)
        {
            int close = key[i] == '{' ? key.IndexOf('}', i + 1) : -1;
            if (close > i)
            {
                found.Add(key.Substring(i, close - i + 1));
                i = close;
            }
        }
        return found;
    }

    /// <summary>The key of the text; <paramref name="fills"/> (null skips it) receives each placeholder's name and the text it stands for.</summary>
    private static string Split(string text, IReadOnlyList<(int start, int length)> english, IReadOnlyList<(int start, int length, string name)> slots,
                                Dictionary<string, string> fills)
    {
        if (string.IsNullOrEmpty(text))
            return null;

        var parts = new List<(int start, int length, string name)>();
        foreach ((int start, int length, string name) slot in slots ?? new (int, int, string)[0])
            if (slot.start >= 0 && slot.length > 0 && slot.start + slot.length <= text.Length)
                parts.Add(slot);
        int slotCount = parts.Count;
        foreach ((int start, int length) span in english ?? new (int, int)[0])
        {
            if (span.start < 0 || span.length <= 0 || span.start + span.length > text.Length)
                continue;
            bool touches = false;
            for (int i = 0; i < slotCount; i++)
                touches |= span.start < parts[i].start + parts[i].length && parts[i].start < span.start + span.length;
            if (!touches)
                parts.Add((span.start, span.length, null));
        }
        parts.Sort((a, b) => a.start.CompareTo(b.start));

        var key = new StringBuilder(text.Length + 8);
        int at = 0, number = 0;
        foreach ((int start, int length, string name) part in parts)
        {
            if (part.start < at)
                continue; // overlaps the part before it
            string placeholder = part.name ?? (number++).ToString();
            key.Append(text, at, part.start - at).Append('{').Append(placeholder).Append('}');
            if (fills != null)
                fills[placeholder] = text.Substring(part.start, part.length);
            at = part.start + part.length;
        }
        key.Append(text, at, text.Length - at);
        return key.ToString();
    }

    /// <summary>True when the placeholder that starts at <paramref name="at"/> is a number (a part that stays English).</summary>
    private static bool IsNumber(string text, int at) => at < text.Length && text[at] >= '0' && text[at] <= '9';

    /// <summary>The fill in the tongue's cipher: each letter and digit as its cell (Pseudoscript.Cell), the rest as it is.</summary>
    private static string Cipher(string fill, IReadOnlyList<string> cipher)
    {
        var sb = new StringBuilder(fill.Length * 2);
        foreach (char c in fill)
            sb.Append(Pseudoscript.Cell(c, cipher));
        return sb.ToString();
    }
}
