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
    }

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
