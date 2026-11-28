using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// The facade UI code reads its strings through (piece 6 U7, R2): the culture
/// theme service's lookup when it runs, else a reading-only lookup built once
/// from RunConfig's content library (edit-mode tools get English), else the
/// key itself. A key no table has is logged once. Numbers are formatted by the
/// template's specifiers in the invariant culture; canonical values (names,
/// places, facts, dates) go in as string arguments, verbatim.
/// Surfaces (D7, Saleh 2026-10-20: "papers will change language and the pc
/// background ... its a pc you set the language"; BUG-3a): <see cref="Get(string)"/>
/// and <see cref="Format"/> are the chrome's (the report, Home, the citation,
/// the verdict, the wheel, the guide, the memo, the desk's controls) and
/// always read the player's language; <see cref="Pc"/> the PC's, likewise;
/// only a paper's printed words (<see cref="FormWords"/>,
/// <see cref="DocumentWord"/>, <see cref="InReadingLanguage"/>), the
/// newspaper's own words (CultureChoice.NewspaperKeys, whoever looks them up)
/// and a text asked for on the Paper or Sign surface
/// (<see cref="Get(string, TextSurface)"/>) take the world's language, by the
/// culture rule. A paper's word passed into a chrome or PC string (a
/// citation's "{0} on the {1}") prints in its English (UiStrings.English), so
/// a record built from these strings never holds the world's language
/// (CODE-45, CODE-79; tested: UiStringsTests).
/// </summary>
public static class UiText
{
    /// <summary>The three forms the wallet's word takes (R13).</summary>
    public enum WalletForm
    {
        /// <summary>The tray's label ("Credits: 0").</summary>
        Label,

        /// <summary>Inside a sentence ("+5 credits").</summary>
        Inline,

        /// <summary>Home's shop prices ("120 cr").</summary>
        Short
    }

    /// <summary>The reading-only lookup used when no theme service runs.</summary>
    private static UiStrings _readingOnly;

    /// <summary>The table entries <see cref="_readingOnly"/> was built from (rebuilt when Generate World replaces them).</summary>
    private static List<UiStringEntry> _readingEntries;

    /// <summary>The library RunConfig names (for the fallback lookup and FitLabel).</summary>
    private static ContentLibrarySO _configLibrary;

    /// <summary>Keys already reported missing.</summary>
    private static readonly HashSet<string> WarnedKeys = new HashSet<string>();

    /// <summary>The chrome's string for a key, in the player's language.</summary>
    public static string Get(string key) => Format(key);

    /// <summary>The chrome's string for a key with its placeholders filled (UiStrings.English), in the player's language whatever culture leads (BUG-3a); the newspaper's own words (CultureChoice.NewspaperKeys) on the Paper surface.</summary>
    public static string Format(string key, params object[] args) => KeepMoney(Lookup(TextSurface.Desk, key, args), args);

    /// <summary>A text with arguments, its numbers kept with the wallet's names (CultureChoice.KeepMoneyTogether); a text without arguments (the wallet's own strings) as it is.</summary>
    private static string KeepMoney(string text, object[] args) =>
        args == null || args.Length == 0 ? text
            : CultureChoice.KeepMoneyTogether(text, Currency(WalletForm.Short), Currency(WalletForm.Inline));

    /// <summary>A number with the wallet's short unit, never parted by a line ("30 cr").</summary>
    public static string Amount(object number) => number + CultureChoice.NoBreakSpace.ToString() + Currency(WalletForm.Short);

    /// <summary>The string for a key on a surface (UiStrings.ForSurface): a paper's or a sign's by the culture rule, the chrome's and the PC's in the player's language.</summary>
    public static string Get(string key, TextSurface surface) => Lookup(surface, key, null);

    /// <summary>The wallet's word in a form: the present culture's Future currency (a value of the world, as printed), else the neutral word (CultureChoice.Wallet).</summary>
    public static string Currency(WalletForm form)
    {
        CultureThemeService service = CultureThemeService.Instance;
        string fallback = Get(form == WalletForm.Label ? "wallet.credits" : form == WalletForm.Inline ? "wallet.creditsInline" : "wallet.creditsShort");
        if (service == null)
            return fallback;
        string word = CultureChoice.Wallet(service.ActiveCultureId, service.FutureCurrency, fallback);
        return form == WalletForm.Short ? CultureChoice.ShortWallet(word) : CultureChoice.LongWallet(word); // a plate holds the short word only; every other text the one long name
    }

    /// <summary>
    /// A paper's words in the world's language (the Paper surface; Saleh
    /// 2026-10-07: "I want the language to change on all documents", D7:
    /// "papers will change language"): each fixed English word's doc.* string
    /// (DocumentWords.Key) in the culture's language (in capitals,
    /// ArtLayout.Capitals, where the English is), a word with no string as it
    /// is; null while the papers read English (no theme service, "Always
    /// English", no choice before the culture day, or no installed font draws
    /// the culture's labels), so the papers keep their own printed English.
    /// </summary>
    public static System.Func<string, string> FormWords()
    {
        CultureThemeService service = CultureThemeService.Instance;
        if (service == null || !CultureChoice.ShowsCulture(CultureChoice.Surface(TextSurface.Paper, service.Language)) || service.Strings == null)
            return null;
        UiStrings strings = service.Strings;
        return english => strings.PaperWord(DocumentWords.Key(english), english);
    }

    /// <summary>One fixed English word a document prints (a scan strip, a stamp's word) in the world's language (<see cref="FormWords"/>), else as it is.</summary>
    public static string DocumentWord(string english)
    {
        System.Func<string, string> words = FormWords();
        return words == null || string.IsNullOrEmpty(english) ? english : words(english);
    }

    /// <summary>The face a paper's printed word takes: the culture's own font while the papers read its language (a kit face's fallback table would draw those letters in LiberationSans), else <paramref name="own"/>.</summary>
    public static TMPro.TMP_FontAsset PaperFace(TMPro.TMP_FontAsset own)
    {
        CultureThemeService service = CultureThemeService.Instance;
        TMPro.TMP_FontAsset culture = service != null && FormWords() != null ? service.CultureFont : null;
        return culture != null ? culture : own;
    }

    /// <summary><paramref name="data"/> to print on a paper: a copy with <see cref="FormWords"/> when the papers read a culture's language, else itself.</summary>
    public static FormData InReadingLanguage(FormData data)
    {
        System.Func<string, string> words = FormWords();
        if (data == null || words == null)
            return data;
        FormData shown = data.Copy();
        shown.Words = words;
        return shown;
    }

    /// <summary>
    /// The PC's words (Saleh 2026-10-18: "language in the pc shouldn't change
    /// this will give scaning a porpose once the documents start chanign
    /// languages"; D7: "its a pc you set the language"): every app, window,
    /// the taskbar, the Start menu, the icons, Settings and the clock print in
    /// the player's language whatever culture leads and from any day
    /// (CultureChoice.Surface), so a scanned paper's copy reads in English on
    /// the PC while the papers on the desk follow the culture. A themed text
    /// keeps its kit face, or the font it was built with (BUG-38a: a culture
    /// font is the papers' only); colours and the wallpaper still follow
    /// history (CultureThemeService; the PC's look is PC-LANG-FX's).
    /// </summary>
    public static class Pc
    {
        /// <summary>The PC's string for a key.</summary>
        public static string Get(string key) => Format(key);

        /// <summary>The PC's string for a key with its placeholders filled (UiStrings.English).</summary>
        public static string Format(string key, params object[] args) => Lookup(TextSurface.Pc, key, args);

        /// <summary>A category's report word (ClueLabels.Key).</summary>
        public static string Category(ClueCategory category) => Get(ClueLabels.Key(category));

        /// <summary>A garment slot's word (Looks.SlotKey).</summary>
        public static string Slot(LookSlot slot) => Get(Looks.SlotKey(slot));

        /// <summary>A deviation's report line.</summary>
        public static string Deviation(Discrepancy d) =>
            d == null ? string.Empty : Format(d.ReportKey, Category(d.category), d.documentValue, d.ReportOther);

        /// <summary>The wallet's word: the present culture's Future currency (a value of the world, as printed), else the neutral word.</summary>
        public static string Currency(WalletForm form) => UiText.Currency(form);

        /// <summary>A document's fixed English word as the PC prints it: as it is (the papers' own English; a scanned copy reads in English).</summary>
        public static string DocumentWord(string english) => english;
    }

    /// <summary>Where a text is printed: the PC for one on the desktop's layer (the desktop canvas and everything under it), else the chrome at the desk (a paper's words are printed through <see cref="FormWords"/>, never through a theme tag; the newspaper's keyed words, its masthead, edition line and price tags included, move to the Paper surface by key in the lookup, CultureChoice.SurfaceOfKey).</summary>
    public static TextSurface SurfaceOf(Component text) =>
        text != null && OfficeLayers.PcDesktopLayer >= 0 && text.gameObject.layer == OfficeLayers.PcDesktopLayer ? TextSurface.Pc : TextSurface.Desk;

    /// <summary>A category's report word (ClueLabels.Key), in the player's language.</summary>
    public static string Category(ClueCategory category) => Get(ClueLabels.Key(category));

    /// <summary>A garment slot's word (Looks.SlotKey), in the player's language.</summary>
    public static string Slot(LookSlot slot) => Get(Looks.SlotKey(slot));

    /// <summary>A deviation's report line: the template Domain chose, with the category word, the stated value and ReportOther, in the player's language.</summary>
    public static string Deviation(Discrepancy d) =>
        d == null ? string.Empty : Format(d.ReportKey, Category(d.category), d.documentValue, d.ReportOther);

    /// <summary>
    /// Lets a text built outside the office builder (Home), or a text showing
    /// wide foreign glyphs (piece 9), shrink instead of spilling: auto-size
    /// from CultureUiSettings.labelMinScale of its size to its size (R21), with
    /// no wrapping unless <paramref name="keepWrapping"/>. Without a content
    /// library it is left as it is.
    /// </summary>
    public static void FitLabel(TMP_Text text, bool keepWrapping = false)
    {
        ContentLibrarySO library = Library();
        if (text == null || library == null)
            return;

        float size = text.enableAutoSizing ? text.fontSizeMax : text.fontSize;
        if (!keepWrapping)
            text.textWrappingMode = TextWrappingModes.NoWrap;
        text.enableAutoSizing = true;
        text.fontSizeMax = size;
        text.fontSizeMin = size * library.CultureUi.labelMinScale;
    }

    /// <summary>
    /// Sizes a one-line text that its plate grows around (a content size
    /// fitter: auto-sizing never shrinks it) so it is at most
    /// <paramref name="width"/> wide: <paramref name="size"/> when it fits,
    /// else just small enough, never under CultureUiSettings.labelMinScale of
    /// it (the 1018 language pass: a long desktop icon name reached past the
    /// screen's edge). Without a content library it keeps <paramref name="size"/>.
    /// </summary>
    public static void FitWidth(TMP_Text text, float width, float size)
    {
        if (text == null || size <= 0f)
            return;
        text.enableAutoSizing = false;
        text.fontSize = size;
        ContentLibrarySO library = Library();
        float needed = text.GetPreferredValues(text.text, float.PositiveInfinity, float.PositiveInfinity).x;
        if (library == null || width <= 0f || needed <= width)
            return;
        text.fontSize = Mathf.Max(size * library.CultureUi.labelMinScale, size * width / needed);
    }

    /// <summary>A key's string on a surface (UiStrings.ForSurface; the newspaper's words on the Paper surface, CultureChoice.SurfaceOfKey), the key itself without a lookup; a key no table has is reported once.</summary>
    private static string Lookup(TextSurface surface, string key, object[] args)
    {
        UiStrings strings = Strings();
        if (strings == null)
            return key;

        string text = strings.ForSurface(CultureChoice.SurfaceOfKey(key, surface), key, args);
        if (text == key && !string.IsNullOrEmpty(key) && System.Linq.Enumerable.Contains(strings.MissingKeys, key) && WarnedKeys.Add(key))
            Debug.LogWarning($"[UiText] No UI string '{key}'; add it to world_source.json ui.strings and run Tools > TimeDesk > Generate World.");
        return text;
    }

    /// <summary>The lookup in use (null when no content library is reachable).</summary>
    private static UiStrings Strings()
    {
        CultureThemeService service = CultureThemeService.Instance;
        if (service != null && service.Strings != null)
            return service.Strings;

        ContentLibrarySO library = Library();
        UiStringTableSO table = library != null ? library.GetStringTable(library.CultureUi.readingLanguage) : null;
        if (table != null && (_readingOnly == null || !ReferenceEquals(table.entries, _readingEntries)))
        {
            _readingEntries = table.entries;
            _readingOnly = new UiStrings(table.entries, null, false, library.CultureUi.glossPercent);
        }
        return _readingOnly;
    }

    /// <summary>The theme service's library, else RunConfig's.</summary>
    private static ContentLibrarySO Library()
    {
        CultureThemeService service = CultureThemeService.Instance;
        if (service != null && service.Library != null)
            return service.Library;
        if (_configLibrary == null)
        {
            var config = Resources.Load<RunConfigSO>(RunManager.ConfigResourcePath);
            _configLibrary = config != null ? config.contentLibrary : null;
        }
        return _configLibrary;
    }
}
