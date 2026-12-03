using System;

/// <summary>
/// Where the office overlay's edge chrome lies: the view plates (the PC and
/// CITY pull tabs on the left edge, the STAMPS tab on the top edge) as Build
/// Office UI lays them, and the guide's plate, as the builder lays it and
/// where its quiet look docks under the painted desk (GuidePrompt.Quiet). One
/// source for the builder, the guide and the layout test. The overlay's
/// canvas scales from 1920x1080 with Expand (OfficeSceneUIBuilder.ConfigureScaler):
/// a screen wider than 16:9 gets more width, a narrower one (5:4) more height,
/// so the left and top edges keep their sizes in canvas units. A
/// <see cref="Box"/> is in canvas units from the top-left corner. Pure.
/// </summary>
public static class ChromeLayout
{
    /// <summary>The overlay canvas's reference size (CanvasScaler.referenceResolution).</summary>
    public const float ReferenceWidth = 1920f, ReferenceHeight = 1080f;

    /// <summary>The PC pull tab on the left edge: its centre at this share of the canvas's height from the bottom, its width and height.</summary>
    public const float PcTabHeight = 0.4f, PcTabWidth = 96f, PcTabTall = 96f;

    /// <summary>The CITY tab on the left edge (the city view's look control; its back control mirrors it on the right edge): its centre's share of the height from the bottom, its width, height and inset from the edge.</summary>
    public const float CityTabHeight = 0.74f, CityTabWidth = 170f, CityTabTall = 44f, CityTabInset = 12f;

    /// <summary>The STAMPS tab on the top edge: its left side at this share of the canvas's width, its width and height.</summary>
    public const float StampTabX = 0.66f, StampTabWidth = 236f, StampTabTall = 64f;

    /// <summary>The INSPECT plate in the bottom right corner (the mouse's way into inspect mode, over a SPACE keycap; it lies in the bottom band a lifted paper keeps clear): its width and height and its inset from the right and bottom edges.</summary>
    public const float InspectPlateWidth = 240f, InspectPlateTall = 64f, InspectPlateInset = 12f;

    /// <summary>The BACK plate in the top right corner, the same in every view that is not the office view (the desk view, the PC, the switchboard, the city view): its width, height and inset from the right and top edges.</summary>
    public const float BackPlateWidth = 236f, BackPlateTall = 64f, BackPlateInsetRight = 24f, BackPlateInsetTop = 16f;

    /// <summary>The guide's plate as the builder lays it: its width and height, and its margin from the top-left corner.</summary>
    public const float GuidePlateWidth = 720f, GuidePlateTall = 168f, GuidePlateMargin = 16f;

    /// <summary>The guide's quiet plate under the painted desk: its scale and its margin from the top-left corner (clear of the STAMPS tab on the top edge and the CITY tab on the left edge).</summary>
    public const float QuietPlateScale = 1f, QuietMargin = 16f;

    /// <summary>The guide's plate as a strip in the reading view: its height and its top margin (canvas units). Its bottom lies above a lifted paper's top margin (ReadClose.marginShare, 6 % of 1080) and above the framed work (DeskViewTuning.topBand, 96).</summary>
    public const float GuideStripTall = 56f, GuideStripTop = 4f;

    /// <summary>The wide strip's width on a canvas <paramref name="canvasWidth"/> wide: from the quiet margin to the BACK plate's left edge less a gap.</summary>
    public static float GuideStripWidth(float canvasWidth) => BackPlate(canvasWidth).Left - ClearGap - QuietMargin;

    /// <summary>A rectangle in canvas units from the top-left corner (x right, y down).</summary>
    public readonly struct Box
    {
        public readonly float Left, Top, Right, Bottom;

        public Box(float left, float top, float right, float bottom)
        {
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
        }

        /// <summary>True when the two rectangles share an area (touching edges do not count).</summary>
        public bool Overlaps(Box other) => Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;

        /// <summary>True when the rectangle lies wholly inside a canvas of <paramref name="width"/> by <paramref name="height"/>.</summary>
        public bool Inside(float width, float height) => Left >= 0f && Top >= 0f && Right <= width && Bottom <= height;

        /// <summary>"(left, top)-(right, bottom)" for test messages.</summary>
        public override string ToString() => $"({Left:0}, {Top:0})-({Right:0}, {Bottom:0})";
    }

    /// <summary>The overlay canvas's size on a <paramref name="screenWidth"/> by <paramref name="screenHeight"/> screen (Expand: the smaller of the two scales, so the canvas is never smaller than the reference).</summary>
    public static (float width, float height) Canvas(float screenWidth, float screenHeight)
    {
        if (!(screenWidth > 0f) || !(screenHeight > 0f))
            return (ReferenceWidth, ReferenceHeight);
        float scale = Math.Min(screenWidth / ReferenceWidth, screenHeight / ReferenceHeight);
        return (screenWidth / scale, screenHeight / scale);
    }

    /// <summary>The PC pull tab on a canvas <paramref name="canvasHeight"/> tall.</summary>
    public static Box PcTab(float canvasHeight) => LeftEdge(PcTabHeight, 0f, PcTabWidth, PcTabTall, canvasHeight);

    /// <summary>The CITY tab on a canvas <paramref name="canvasHeight"/> tall.</summary>
    public static Box CityTab(float canvasHeight) => LeftEdge(CityTabHeight, CityTabInset, CityTabWidth, CityTabTall, canvasHeight);

    /// <summary>The STAMPS tab on a canvas <paramref name="canvasWidth"/> wide.</summary>
    public static Box StampTab(float canvasWidth) => new Box(StampTabX * canvasWidth, 0f, StampTabX * canvasWidth + StampTabWidth, StampTabTall);

    /// <summary>The INSPECT plate on a canvas <paramref name="canvasWidth"/> wide and <paramref name="canvasHeight"/> tall.</summary>
    public static Box InspectPlate(float canvasWidth, float canvasHeight) =>
        new Box(canvasWidth - InspectPlateInset - InspectPlateWidth, canvasHeight - InspectPlateInset - InspectPlateTall,
                canvasWidth - InspectPlateInset, canvasHeight - InspectPlateInset);

    /// <summary>The BACK plate on a canvas <paramref name="canvasWidth"/> wide.</summary>
    public static Box BackPlate(float canvasWidth) =>
        new Box(canvasWidth - BackPlateInsetRight - BackPlateWidth, BackPlateInsetTop, canvasWidth - BackPlateInsetRight, BackPlateInsetTop + BackPlateTall);

    /// <summary>The guide's quiet plate: docked in the top-left corner at <see cref="QuietMargin"/>, <see cref="QuietPlateScale"/> of the builder's plate.</summary>
    public static Box QuietPlate() =>
        new Box(QuietMargin, QuietMargin, QuietMargin + GuidePlateWidth * QuietPlateScale, QuietMargin + GuidePlateTall * QuietPlateScale);

    /// <summary>The gap the verdict ribbon keeps from the guide's plate and the STAMPS tab, and the guide's plate from the AVAILABLE sign (canvas units).</summary>
    public const float ClearGap = 8f;

    /// <summary>
    /// The verdict ribbon's box on a canvas <paramref name="canvasWidth"/> wide: <paramref name="width"/> wide at most, <paramref name="tall"/> high, from
    /// <paramref name="top"/>, centred on the canvas where it fits, else narrowed and moved to lie between the guide's quiet plate and the STAMPS tab
    /// (Saleh's sweep 1, line 1 and 8: the ribbon hid the word READING on the STAMPS tab).
    /// </summary>
    public static Box VerdictStrip(float canvasWidth, float width, float tall, float top)
    {
        float left = QuietPlate().Right + ClearGap, right = StampTab(canvasWidth).Left - ClearGap;
        float w = Math.Min(width, Math.Max(0f, right - left));
        float centre = Math.Max(left + w / 2f, Math.Min(right - w / 2f, canvasWidth / 2f));
        return new Box(centre - w / 2f, top, centre + w / 2f, top + tall);
    }

    /// <summary>
    /// The guide's plate's top (canvas units from the top edge): the quiet margin, or just under <paramref name="avoid"/> (the AVAILABLE sign's click box as it
    /// lies on the canvas) when the quiet plate would cover it, as in the reading view, where the sign lies in the top left corner (Saleh's sweep 1, lines 50 and
    /// qa_saves step 73: the plate's Got it button lay on the sign's press point). Under it the plate clears the verdict ribbon, which keeps the top band.
    /// </summary>
    public static float PlateTop(Box avoid, float canvasHeight)
    {
        if (!QuietPlate().Overlaps(avoid))
            return QuietMargin;
        float top = avoid.Bottom + ClearGap;
        return top + GuidePlateTall * QuietPlateScale <= canvasHeight - QuietMargin ? top : QuietMargin;
    }

    /// <summary>The least scale the guide's plate keeps beside a lifted paper; under it the plate hides (the arrow stays).</summary>
    public const float LiftedPlateLeast = 0.6f;

    /// <summary>
    /// The guide's plate beside a paper lifted to read, which spans <paramref name="paperLeft"/> to <paramref name="paperRight"/> on a canvas
    /// <paramref name="canvasWidth"/> wide: the plate stays at its quiet place when it clears the paper, else it moves to the paper's roomier side and shrinks
    /// to fit it (never under <see cref="LiftedPlateLeast"/>: scale 0 then, the plate hides). Returns its left edge and scale.
    /// </summary>
    public static (float left, float scale) PlateBesideLifted(float canvasWidth, float paperLeft, float paperRight)
    {
        float freeLeft = paperLeft - ClearGap - QuietMargin, freeRight = canvasWidth - paperRight - ClearGap - QuietMargin;
        if (freeLeft >= GuidePlateWidth * QuietPlateScale)
            return (QuietMargin, QuietPlateScale);
        bool right = freeRight > freeLeft;
        float scale = Math.Min(QuietPlateScale, (right ? freeRight : freeLeft) / GuidePlateWidth);
        return scale < LiftedPlateLeast ? (QuietMargin, 0f) : (right ? paperRight + ClearGap : QuietMargin, scale);
    }

    /// <summary>A tab on the left edge: its centre at <paramref name="share"/> of the height from the bottom, <paramref name="inset"/> from the edge.</summary>
    private static Box LeftEdge(float share, float inset, float width, float tall, float canvasHeight)
    {
        float centre = (1f - share) * canvasHeight;
        return new Box(inset, centre - tall / 2f, inset + width, centre + tall / 2f);
    }
}
