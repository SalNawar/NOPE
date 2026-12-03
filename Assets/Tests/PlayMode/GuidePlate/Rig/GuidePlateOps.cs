#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.IO;
using UnityEngine;

/// <summary>
/// The rig ops of guide_plate_views (night 2026-12-01, G8-tutorial-plate: the tutorial plate stayed over the black fade between views, the city and the PC):
/// <list type="bullet">
/// <item><c>guidePlateWatch</c> (f = seconds, n = the least frames the plate must show at the desk, name): every frame for f seconds, the plate is judged against the
/// views read straight from the city's veil, the PC frame and the switchboard: it must show on no frame while one of them is up or turning, it must lie inside the screen
/// and clear of its own arrow, and (n) it must show at the desk. Asserts <c>guideplate.view.&lt;name&gt;</c>.</item>
/// <item><c>guidePlateGone</c> (f = the longest wait, name): waits for the plate to go, then watches that it stays gone for a second. Asserts <c>guideplate.gone.&lt;name&gt;</c>:
/// after the tutorial's last line nothing of it stays on screen.</item>
/// </list>
/// </summary>
public static class GuidePlateOps
{
    private const string Owner = "G8-TUTORIAL-PLATE";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register()
    {
        QaRunner.RegisterOp("guidePlateWatch", WatchOp);
        QaRunner.RegisterOp("guidePlateGone", GoneOp);
        QaRunner.RegisterOp("guideArrowMeasure", ArrowMeasureOp);
        QaRunner.RegisterOp("guideArrowCover", ArrowCoverOp);
        QaRunner.RegisterOp("guideArrowBack", ArrowBackOp);
    }

    // ---- The tutorial arrow (night 2026-12-03, ftue-arrow): size, colour and "never over a cover" ----

    /// <summary>The arrow's fill and rim colours (GuidePrompt.QuietArrowInk, QuietArrowRim): a pixel within 40 of either is an arrow pixel.</summary>
    private static readonly Color32 Fill = new Color32(224, 36, 26, 255), Rim = new Color32(250, 238, 205, 255);

    private static Rect _arrowBefore, _paperCover;

    private static bool Near(Color32 c, Color32 k) => Mathf.Abs(c.r - k.r) < 40 && Mathf.Abs(c.g - k.g) < 40 && Mathf.Abs(c.b - k.b) < 40;

    private static float Luma(Color32 c) => 0.2126f * Mathf.Pow(c.r / 255f, 2.2f) + 0.7152f * Mathf.Pow(c.g / 255f, 2.2f) + 0.0722f * Mathf.Pow(c.b / 255f, 2.2f);

    /// <summary>Takes the screen; the caller destroys it.</summary>
    private static IEnumerator Shot(System.Action<Texture2D> done)
    {
        yield return new WaitForEndOfFrame();
        done(ScreenCapture.CaptureScreenshotAsTexture());
    }

    private static Rect? ArrowRect(GuidePrompt prompt)
    {
        Component arrow = prompt != null ? QaGame.Field(prompt, "arrow") as Component : null;
        return prompt != null && prompt.ArrowShown && arrow != null ? QaGame.ScreenRect(arrow.gameObject) : null;
    }

    /// <summary>The pixels inside <paramref name="area"/> that differ between two captures of the same frame.</summary>
    private static int Differing(Texture2D a, Texture2D b, Rect area)
    {
        Color32[] pa = a.GetPixels32(), pb = b.GetPixels32();
        int n = 0;
        for (int y = (int)area.yMin; y < (int)area.yMax && y < a.height; y++)
            for (int x = (int)area.xMin; x < (int)area.xMax && x < a.width; x++)
            {
                Color32 c = pa[y * a.width + x], d = pb[y * b.width + x];
                if (Mathf.Abs(c.r - d.r) + Mathf.Abs(c.g - d.g) + Mathf.Abs(c.b - d.b) > 12)
                    n++;
            }
        return n;
    }

    /// <summary>Counts the arrow's pixels (fill and rim) in <paramref name="area"/>, and the rows they span.</summary>
    private static int ArrowPixels(Texture2D shot, Rect area, out int rows)
    {
        int x0 = Mathf.Max(0, (int)area.xMin), x1 = Mathf.Min(shot.width, (int)area.xMax), y0 = Mathf.Max(0, (int)area.yMin), y1 = Mathf.Min(shot.height, (int)area.yMax), n = 0, lo = int.MaxValue, hi = -1;
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                Color32 c = shot.GetPixel(x, y);
                if (!Near(c, Fill) && !Near(c, Rim))
                    continue;
                n++;
                lo = Mathf.Min(lo, y);
                hi = Mathf.Max(hi, y);
            }
        rows = hi < lo ? 0 : hi - lo + 1;
        return n;
    }

    /// <summary>guideArrowMeasure (name): the arrow shows, is at least 48 px tall at 1080 lines (scaled with the screen) and its rim stands out (contrast 2.5 or more) from the pixels round it. Keeps its box for guideArrowCover.</summary>
    private static IEnumerator ArrowMeasureOp(QaRunner r, QaStep s)
    {
        GuidePrompt prompt = QaGame.Find<GuidePrompt>();
        yield return QaGame.Frames(10);
        Rect? box = ArrowRect(prompt);
        Texture2D shot = null;
        yield return Shot(t => shot = t);
        string id = "guidearrow.measure." + Name(s);
        if (box == null || shot == null)
        {
            r.Assert(id, Owner, false, "the arrow is not shown", "the tutorial's arrow shows at this step");
            yield break;
        }
        _arrowBefore = box.Value;
        int count = ArrowPixels(shot, box.Value, out int rows);
        // the ring: 12 px round the box
        Rect big = Rect.MinMaxRect(box.Value.xMin - 12f, box.Value.yMin - 12f, box.Value.xMax + 12f, box.Value.yMax + 12f);
        float sum = 0f;
        int ring = 0;
        for (int y = Mathf.Max(0, (int)big.yMin); y < Mathf.Min(shot.height, (int)big.yMax); y++)
            for (int x = Mathf.Max(0, (int)big.xMin); x < Mathf.Min(shot.width, (int)big.xMax); x++)
            {
                if (box.Value.Contains(new Vector2(x, y)))
                    continue;
                sum += Luma(shot.GetPixel(x, y));
                ring++;
            }
        Object.Destroy(shot);
        float round = ring > 0 ? sum / ring : 0f, rim = Luma(Rim), fill = Luma(Fill);
        float contrast = Mathf.Max((Mathf.Max(rim, round) + 0.05f) / (Mathf.Min(rim, round) + 0.05f), (Mathf.Max(fill, round) + 0.05f) / (Mathf.Min(fill, round) + 0.05f));
        float need = 48f * Mathf.Min(Screen.width / 1920f, Screen.height / 1080f); // the overlay scales with the smaller side
        string measured = $"{Screen.width}x{Screen.height}: arrow {rows} px tall ({count} px drawn), need {need:0}; contrast to the pixels round it {contrast:0.0} (need 2.5)";
        Rep(r, $"== guide arrow measure {Name(s)}: {measured}");
        r.Assert(id, Owner, rows >= need && contrast >= 2.5f, measured, "the arrow is clear at a glance: 48 px at 1080 lines, a colour that stands out");
    }

    /// <summary>guideArrowCover (name): a paper is lifted to read; no arrow pixel is drawn over it. Keeps the paper's box for guideArrowBack.</summary>
    private static IEnumerator ArrowCoverOp(QaRunner r, QaStep s)
    {
        GuidePrompt prompt = QaGame.Find<GuidePrompt>();
        yield return QaGame.Frames(10);
        string id = "guidearrow.cover." + Name(s);
        bool lifted = DeskDocument.TryReadBox(out Rect paper);
        Texture2D shot = null;
        yield return Shot(t => shot = t);
        if (!lifted || shot == null)
        {
            r.Assert(id, Owner, false, "no paper is lifted", "a paper is lifted to read");
            yield break;
        }
        // The page as seen: the lifted box clipped to the screen (an open passport's box reaches past it).
        Rect seen = Rect.MinMaxRect(Mathf.Max(0f, paper.xMin), Mathf.Max(0f, paper.yMin), Mathf.Min(Screen.width, paper.xMax), Mathf.Min(Screen.height, paper.yMax));
        _paperCover = paper;
        // The arrow's pixels are the ones that change when its object goes off, never a colour match (the page's own ink and cream matched it: 2026-12-03).
        // A hidden arrow is inactive, so none of its pixels can be drawn: its state is the proof.
        int over = 0;
        GameObject arrowObject = QaGame.Field(prompt, "arrow") is Component arrowPart ? arrowPart.gameObject : null;
        Rect? arrowBox = ArrowRect(prompt);
        if (prompt != null && prompt.ArrowShown && arrowObject != null)
        {
            Texture2D without = null;
            arrowObject.SetActive(false);
            yield return Shot(t => without = t);
            arrowObject.SetActive(true);
            over = Differing(shot, without, seen);
            Object.Destroy(without);
        }
        Object.Destroy(shot);
        string measured = $"page box {Px(seen)} (lifted box {Px(paper)}), arrow {(arrowBox == null ? "hidden (object inactive)" : "shown at " + Px(arrowBox.Value))}, {over} pixels differ over the page with the arrow off";
        Rep(r, $"== guide arrow cover {Name(s)}: {measured}");
        r.Assert(id, Owner, over == 0, measured, "no arrow pixel over a lifted paper");
    }

    /// <summary>guideArrowBack (name): the paper is down again; the arrow shows, and its box lies where the paper was (so the cover check was a real one).</summary>
    private static IEnumerator ArrowBackOp(QaRunner r, QaStep s)
    {
        GuidePrompt prompt = QaGame.Find<GuidePrompt>();
        yield return QaGame.Frames(10);
        Rect? box = ArrowRect(prompt);
        bool under = box != null && _paperCover.Overlaps(box.Value);
        string measured = $"arrow {(box == null ? "hidden" : "at " + Px(box.Value))}, the lifted paper was at {Px(_paperCover)}, overlap {under}";
        Rep(r, $"== guide arrow back {Name(s)}: {measured}");
        r.Assert("guidearrow.back." + Name(s), Owner, under, measured, "the arrow shows again once the cover is gone, and it lay under the cover before");
    }

    private static string Px(Rect b) => $"({b.xMin:0},{b.yMin:0},{b.xMax:0},{b.yMax:0})";

    private static string Name(QaStep s) => QaRunner.Safe(string.IsNullOrEmpty(s.name) ? "plate" : s.name);

    private static void Rep(QaRunner r, string line) => File.AppendAllText(Path.Combine(r.OutDir, "person_report.txt"), line + "\n");

    /// <summary>True while the player is not at the desk: the city's veil is up or turning, the PC frame is open or moving, or the switchboard is open.</summary>
    private static bool Away(CityView city, CanvasGroup veil, PcFrame pc)
    {
        bool cityAway = city != null && (city.IsOn || !city.Landed || (veil != null && veil.alpha > 0f));
        bool pcAway = pc != null && (pc.IsOpen || PcFrame.PictureMoving);
        return cityAway || pcAway || (SwitchboardView.Current != null && SwitchboardView.Current.IsOpen);
    }

    private static IEnumerator WatchOp(QaRunner r, QaStep s)
    {
        GuidePrompt prompt = QaGame.Find<GuidePrompt>();
        CityView city = QaGame.Find<CityView>();
        PcFrame pc = QaGame.Find<PcFrame>();
        CanvasGroup veil = city != null ? QaGame.Field(city, "screen") as CanvasGroup : null;
        Component plate = prompt != null ? QaGame.Field(prompt, "plate") as Component : null;
        Component arrow = prompt != null ? QaGame.Field(prompt, "arrow") as Component : null;
        var screen = new Rect(0f, 0f, Screen.width, Screen.height);
        int frames = 0, away = 0, awayShown = 0, desk = 0, deskShown = 0, outside = 0, covered = 0;
        for (float end = Time.unscaledTime + Mathf.Max(s.f, 0.1f); Time.unscaledTime < end;)
        {
            bool shown = prompt != null && prompt.IsShown;
            bool isAway = Away(city, veil, pc);
            frames++;
            if (isAway)
                away++;
            else
                desk++;
            if (shown && isAway)
                awayShown++;
            if (shown && !isAway)
                deskShown++;
            Rect? box = shown && plate != null ? QaGame.ScreenRect(plate.gameObject) : null;
            if (box is Rect b)
            {
                // a box inside the screen (1 px for the edge's rounding), and clear of its own arrow
                if (b.xMin < -1f || b.yMin < -1f || b.xMax > screen.xMax + 1f || b.yMax > screen.yMax + 1f)
                    outside++;
                Rect? point = prompt.ArrowShown && arrow != null ? QaGame.ScreenRect(arrow.gameObject) : null;
                if (point is Rect a && a.Overlaps(b))
                    covered++;
            }
            yield return null;
        }
        string measured = $"{Screen.width}x{Screen.height}: {frames} frames, plate shown on {awayShown} of {away} frames away from the desk and on {deskShown} of {desk} at the desk, outside the screen on {outside}, over its own arrow on {covered}";
        Rep(r, $"== guide plate watch {Name(s)}: {measured}");
        bool ok = frames > 0 && awayShown == 0 && outside == 0 && covered == 0 && (s.n <= 0 || deskShown >= s.n);
        r.Assert("guideplate.view." + Name(s), Owner, ok, measured, "the plate shows at the desk only (not over the fade between views, the city, the PC or the switchboard), inside the screen, clear of its arrow");
    }

    private static IEnumerator GoneOp(QaRunner r, QaStep s)
    {
        GuidePrompt prompt = QaGame.Find<GuidePrompt>();
        GuideDirector guide = QaGame.Find<GuideDirector>();
        float start = Time.unscaledTime, limit = start + Mathf.Max(s.f, 1f);
        while (prompt != null && prompt.IsShown && Time.unscaledTime < limit)
            yield return null;
        float wentAt = Time.unscaledTime - start;
        bool gone = prompt == null || !prompt.IsShown;
        bool stayed = true;
        for (float end = Time.unscaledTime + 1f; Time.unscaledTime < end;)
        {
            stayed &= prompt == null || !prompt.IsShown;
            yield return null;
        }
        string showing = guide != null ? guide.ShowingNow : "(no guide)";
        string measured = $"the plate went after {wentAt:0.0} s (wait up to {s.f:0.#} s) and {(stayed ? "stayed" : "did NOT stay")} gone for 1 s; the guide shows '{showing}'";
        Rep(r, $"== guide plate gone {Name(s)}: {measured}");
        r.Assert("guideplate.gone." + Name(s), Owner, gone && stayed && showing.Length == 0, measured, "after the tutorial's last line nothing of it stays on screen");
    }
}
#endif
