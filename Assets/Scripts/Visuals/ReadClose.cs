using System;

/// <summary>One real size in millimetres (width across, height down, as the table states it).</summary>
[Serializable]
public struct PaperMm
{
    /// <summary>The width in millimetres.</summary>
    public float width;

    /// <summary>The height in millimetres.</summary>
    public float height;

    /// <summary>A size <paramref name="width"/> by <paramref name="height"/> millimetres.</summary>
    public PaperMm(float width, float height)
    {
        this.width = width;
        this.height = height;
    }
}

/// <summary>
/// The real sizes of the papers and the read-close lift (doc-read-close,
/// Saleh 2026-11-11: "the documents sizes are unreadable documents are huge
/// folder is small", then "A: lift to read"). At rest on the desk every paper
/// takes its world width from this table at one common scale, so the
/// proportions hold and the folder is the largest thing. In inspect mode the
/// paper under the pointer lifts toward the camera until it fills the room
/// above the bottom band (read-lift-size, 2026-11-30: every kind by the same rule), and settles back when the pointer leaves it, or at once when a value on it is picked (it lifts again after the pointer leaves and returns). Held by
/// DeskConfigSO.readClose; the knobs are edited there.
/// </summary>
[Serializable]
public sealed class PaperRealSizes
{
    /// <summary>A passport, open (millimetres).</summary>
    public PaperMm passportOpen = new PaperMm(176f, 125f);

    /// <summary>A plastic card (millimetres).</summary>
    public PaperMm card = new PaperMm(86f, 54f);

    /// <summary>A ticket (millimetres).</summary>
    public PaperMm ticket = new PaperMm(190f, 82f);

    /// <summary>A form or a permit (millimetres).</summary>
    public PaperMm form = new PaperMm(148f, 210f);

    /// <summary>World metres per real metre on the desk (one scale for every paper): the folder's own scale, measured 0.92 (doc-legibility REPORT, 3.3), times 1.8 (D66, Saleh 2026-11-12: "Yes, grow 1.8x"; the builder grows the folder by the same 1.8, OfficeSceneUIBuilder.RulebookGrowth).</summary>
    public float realScale = 1.656f;

    /// <summary>How long the lift and the settle take (seconds; instant under Reduced Motion).</summary>
    public float seconds = 0.18f;

    /// <summary>How much taller than the room above the bottom band a lifted paper may grow (a share of that room): the top of the sheet is cropped, so a tall form still reaches the type bars (tc520-read-bar). 0.9 keeps the lower half in view: the open passport's data page (its smallest value is 0.0065 of its height and needs 0.73).</summary>
    public float topCrop = 0.9f;

    /// <summary>D74 (every paper kind since lift-whole-2): a lifted paper grows only as far as it lies whole on the screen: this margin under the top and at each side, never cropped. A share of the screen's height (lift-fit, the owner on 2026-12-03: "too zoomed in"; it was 16 px). 0 gives the old lift (top cropped) back.</summary>
    public float marginShare = 0.06f;

    /// <summary>lift-fit: the margin a lifted paper keeps at each side, a share of the screen's width (40 px at 1920, 32 px at 1280). Narrower than the top margin: a card held by the width at 5:4 then keeps its smallest value at 13 px.</summary>
    public float sideShare = 0.025f;

    /// <summary>lift-fit 2 (the owner: "too zoomed in"): the largest share of the screen a lifted paper or the folder fills, its height of the screen's height and its width of the screen's width, so the desk stays in view. A kind whose smallest print needs more takes its own cap below, raised only as far as its bar needs.</summary>
    public LiftCap cap = new LiftCap(0.72f, 0.72f);

    /// <summary>The open passport's page: 0.77 of the height keeps its smallest value at the 20 px bar at 1080 lines (19.1 px at 0.72).</summary>
    public LiftCap passportCap = new LiftCap(0.77f, 0.72f);

    /// <summary>The card: 0.81 of the height keeps its smallest value at 16 px at 1080 lines, 0.945 of the width at 13 px at 1280x1024 (10 px at 0.72).</summary>
    public LiftCap cardCap = new LiftCap(0.81f, 0.945f);

    /// <summary>The ticket: 0.82 of the height keeps its smallest value at 16 px at 1080 lines, 0.73 of the width at 13 px at 1280x1024.</summary>
    public LiftCap ticketCap = new LiftCap(0.82f, 0.73f);

    /// <summary>The rulebook folder: 0.84 of the width keeps its body text at the 11 px x-height bar at 1280x1024 (9.6 px at 0.72).</summary>
    public LiftCap folderCap = new LiftCap(0.72f, 0.84f);

    /// <summary>The cap of a paper drawn with <paramref name="frame"/>.</summary>
    public LiftCap CapOf(FormFrame frame) =>
        frame == FormFrame.Booklet ? passportCap : frame == FormFrame.Card ? cardCap : frame == FormFrame.Ticket ? ticketCap : cap;

    /// <summary>D81 part D (director's call, reversible): a lifted open passport grows until the page under the click fills the screen's height (ReadClose.PageFrame), not the whole booklet (D74). False gives the whole-booklet lift back.</summary>
    public bool bookletPage = true;

    /// <summary>The band at the screen's bottom (a share of its height) that a lifted paper never covers: the compare readout's place at the bottom centre.</summary>
    public float bottomMargin = 0.09f;

    /// <summary>The table's size for a paper drawn with <paramref name="frame"/>: a booklet is the open passport, a card the card, a ticket the ticket, any other a form.</summary>
    public PaperMm Of(FormFrame frame) =>
        frame == FormFrame.Booklet ? passportOpen : frame == FormFrame.Card ? card : frame == FormFrame.Ticket ? ticket : form;

    /// <summary>The world width (metres) at rest on the desk of a paper drawn with <paramref name="frame"/> whose art is <paramref name="aspect"/> wide per unit of height (ReadClose.RestWidth).</summary>
    public float RestWidth(FormFrame frame, float aspect) => ReadClose.RestWidth(aspect, Of(frame), realScale);
}

/// <summary>The largest share of the screen a lifted thing fills (PaperRealSizes.cap): its height of the screen's height, its width of the screen's width.</summary>
[Serializable]
public struct LiftCap
{
    /// <summary>The share of the screen's height.</summary>
    public float height;

    /// <summary>The share of the screen's width.</summary>
    public float width;

    /// <summary>A cap of <paramref name="height"/> of the screen's height and <paramref name="width"/> of its width.</summary>
    public LiftCap(float height, float width)
    {
        this.height = height;
        this.width = width;
    }
}

/// <summary>The read-close lift in numbers (PaperRealSizes; DeskDocument applies it). Pure, so it is tested headless.</summary>
public static class ReadClose
{
    /// <summary>The growth <paramref name="magnify"/> of a thing <paramref name="widthPx"/> by <paramref name="heightPx"/> at rest, held so it fills at most <paramref name="cap"/> of a screen <paramref name="screenW"/> by <paramref name="screenH"/> (lift-fit 2); never under 1.</summary>
    public static float Cap(float magnify, float widthPx, float heightPx, float screenW, float screenH, LiftCap cap) =>
        widthPx > 0f && heightPx > 0f ? Math.Max(1f, Math.Min(magnify, Math.Min(cap.height * screenH / heightPx, cap.width * screenW / widthPx))) : magnify;

    /// <summary>
    /// A paper's world width at rest (metres): the side of <paramref name="real"/>
    /// that lies across its art, times <paramref name="realScale"/>. A portrait
    /// art (aspect under 1) takes the shorter side, a landscape art the longer
    /// (the passport's art opens top to bottom: its width is 125 mm). The art
    /// keeps its own aspect: its height is this width over the aspect.
    /// </summary>
    public static float RestWidth(float aspect, PaperMm real, float realScale)
    {
        bool wide = aspect >= 1f, tableWide = real.width >= real.height;
        float across = wide == tableWide ? real.width : real.height;
        return across / 1000f * realScale;
    }

    /// <summary>
    /// How much larger the lifted paper shows than at rest (read-lift-size,
    /// 2026-11-30: every paper kind by one rule, so its print is as large as the
    /// screen allows): the paper (<paramref name="widthPx"/> by
    /// <paramref name="heightPx"/> at rest) grows until it fills a screen
    /// <paramref name="screenW"/> by <paramref name="screenH"/> above its bottom
    /// band <paramref name="bottomPx"/> on the axis that limits first (its
    /// height may pass that room by the share <paramref name="topCrop"/>; Clamp
    /// then crops its top); never under 1.
    /// </summary>
    public static float Fill(float widthPx, float heightPx, float screenW, float screenH, float bottomPx, float topCrop = 0f) =>
        widthPx > 0f && heightPx > 0f ? Math.Max(1f, Math.Min(screenW / widthPx, (screenH - bottomPx) * (1f + topCrop) / heightPx)) : 1f;

    /// <summary>
    /// The open passport's lift (D81, desk-top-view part D): the page under the click fills the screen's height. The booklet is two pages
    /// one above the other (<paramref name="heightPx"/> in all, <paramref name="widthPx"/> wide at rest); the page, half the height, is
    /// grown to fill the room from the bottom band <paramref name="bottomPx"/> up to <paramref name="marginPx"/> under the screen's top,
    /// or less when the booklet's width would pass the screen's less <paramref name="sidePx"/> at each side. Returns that growth (never under 1) and where the booklet's centre goes on
    /// the screen (pixels, y up): so the page under the click, the upper one (<paramref name="upperPage"/>) or the lower, is centred in the
    /// room; the other page lies beyond the page's edge (cut away: PageCut).
    /// </summary>
    public static (float magnify, float x, float y) PageFrame(float widthPx, float heightPx, bool upperPage, float screenW, float screenH, float bottomPx, float marginPx, float sidePx, LiftCap cap)
    {
        float room = screenH - bottomPx - marginPx;
        float pageH = heightPx / 2f;
        float magnify = widthPx > 0f && pageH > 0f ? Math.Max(1f, Math.Min(room / pageH, (screenW - 2f * sidePx) / widthPx)) : 1f;
        magnify = Cap(magnify, widthPx, pageH, screenW, screenH, cap); // lift-fit 2: the page fills at most the cap, centred in the room
        float offset = heightPx * magnify / 4f;
        float pageCentre = bottomPx + room / 2f;
        return (magnify, screenW / 2f, upperPage ? pageCentre - offset : pageCentre + offset);
    }

    /// <summary>The share of the lift clock by which the other half of a page lift is cut away completely (PageCut).</summary>
    public const float CutLead = 0.6f;

    /// <summary>
    /// How much of the other half of an open booklet is cut away at the lift clock <paramref name="readNow"/> (G7-lift-cut; 0 none,
    /// 1 all: the framed page shows alone). Only for an open booklet (not <paramref name="shut"/>) with the page frame on
    /// (<paramref name="pageFrame"/>, PaperRealSizes.bookletPage). The cut grows with the lift and is complete at CutLead of the
    /// clock (lift-fit): the other half wipes off from its free edge while the paper rises, so no sliver of it is left in the
    /// margin to vanish in the last frame.
    /// </summary>
    public static float PageCut(float readNow, bool booklet, bool pageFrame, bool shut) =>
        booklet && pageFrame && !shut ? DeskZones.Ease(readNow / CutLead) : 0f;

    /// <summary>
    /// The lift's ratio toward the eye kept so the sheet lies nearer than the
    /// desk front's top edge: <paramref name="frontDepth"/> is that edge's
    /// distance ahead of the eye along its axis, <paramref name="restDepth"/> the
    /// sheet's at rest, <paramref name="share"/> the part of the edge's depth
    /// the sheet keeps. A lifted paper faces the eye, so a deeper sheet is
    /// covered by the front where a 5:4 frame sees it. No limit when the edge is
    /// not ahead of the eye.
    /// </summary>
    public static float KeepFront(float ratio, float frontDepth, float restDepth, float share) =>
        frontDepth > 0f && restDepth > 0f ? Math.Min(ratio, frontDepth * share / restDepth) : ratio;

    /// <summary>
    /// The lift's ratio toward the eye kept so the sheet lies at least
    /// <paramref name="margin"/> times the camera's near clip plane
    /// <paramref name="near"/> ahead of the eye (its rest depth
    /// <paramref name="restDepth"/>): in the desk view the booth bars' top
    /// lies a few centimetres under the camera, KeepFront pulled the lifted
    /// sheet inside the near plane and the settled lift drew nothing (the
    /// owner's video of 2026-12-02: the passport gone). The screen size does
    /// not change with the ratio (the sheet grows with it). At most 1.
    /// </summary>
    /// <summary>
    /// The sheet's scale at the lift's eased share <paramref name="e"/>: from
    /// <paramref name="rest"/> (its held ratio at rest, 1 lying) to
    /// <paramref name="ratio"/> times <paramref name="magnify"/>. Its depth
    /// goes from rest to ratio in step, so its size on the screen
    /// (scale over depth) grows evenly from 1 to magnify. A plain lerp of the
    /// scale grew the screen size almost all in the last frame (209, 214, 257,
    /// then 1928 px: a pop at the end of every click lift).
    /// </summary>
    public static float LiftScale(float rest, float ratio, float magnify, float e) =>
        (rest + (ratio - rest) * e) * (1f + (magnify - 1f) * e);

    public static float KeepPastNear(float ratio, float near, float restDepth, float margin) =>
        restDepth > 0f && near > 0f ? Math.Min(1f, Math.Max(ratio, near * margin / restDepth)) : ratio;

    /// <summary>
    /// Where the lifted paper's centre goes on the screen (pixels, y up from
    /// the bottom): the point (<paramref name="x"/>, <paramref name="y"/>)
    /// moved just enough that a paper <paramref name="halfW"/> by
    /// <paramref name="halfH"/> (half sizes) round it stays inside a screen
    /// <paramref name="screenW"/> by <paramref name="screenH"/> and above its
    /// bottom band <paramref name="bottomPx"/>; centred in an axis it does not fit.
    /// </summary>
    public static (float x, float y) Clamp(float x, float y, float halfW, float halfH, float screenW, float screenH, float bottomPx)
    {
        x = 2f * halfW >= screenW ? screenW / 2f : Math.Min(Math.Max(x, halfW), screenW - halfW);
        // a paper taller than the room sits on the bottom band and loses its top
        y = 2f * halfH >= screenH - bottomPx ? bottomPx + halfH : Math.Min(Math.Max(y, bottomPx + halfH), screenH - halfH);
        return (x, y);
    }
}

/// <summary>Which one paper is lifted to read (at most one at a time): a paper that asks for the lift takes it from the one before; a paper that lets go gives it up only if it held it. Pure; DeskDocument keeps one for the desk.</summary>
public sealed class ReadTurn
{
    /// <summary>The desk's one turn: the papers and the rulebook folder (DeskRulebook.Read.cs) share it, so one thing at a time is lifted to read.</summary>
    public static readonly ReadTurn Desk = new ReadTurn();

    /// <summary>Whatever is lifted gives up the lift (a right-click or Esc: ControlRules.BackOut's DropRead).</summary>
    public void Drop() => Lifted = -1;

    /// <summary>The lifted paper's id, or -1 for none.</summary>
    public int Lifted { get; private set; } = -1;

    /// <summary>The id of the paper that settled after a pick and waits for the pointer to leave it, or -1.</summary>
    public int Settled { get; private set; } = -1;

    /// <summary>A value on the lifted paper <paramref name="id"/> was picked: it gives up the lift and does not take it again until <see cref="Leave"/>.</summary>
    public void Settle(int id)
    {
        // a pick on a paper at rest changes nothing: that paper may still lift when the pointer comes up onto it
        if (Lifted != id)
            return;
        Settled = id;
        Lifted = -1;
    }

    /// <summary>The pointer left paper <paramref name="id"/> (or went to the bottom band): it may lift again.</summary>
    public void Leave(int id)
    {
        if (Settled == id)
            Settled = -1;
    }

    /// <summary>Paper <paramref name="id"/> asks for the lift (<paramref name="wanted"/>) or lets it go; true while it holds the lift. A settled paper never takes it.</summary>
    public bool Want(int id, bool wanted)
    {
        if (wanted && Settled != id)
            Lifted = id;
        else if (Lifted == id)
            Lifted = -1;
        return Lifted == id;
    }
}
