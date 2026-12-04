#if UNITY_EDITOR || TIMEDESK_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// DOC-HANDLE's rig op <c>restTrace</c> (FOLD-01, Saleh's playtest of
/// 2026-10-28, point 4: "You move the folder and it snaps somewhere else"):
/// it reads the desk's rest trace (DropTrace), never a shipped log. A step
/// with text "on" starts the trace (and forgets older entries), "off" stops
/// it. Any other step writes every rest recorded since the last write to the
/// run's rests.tsv under the step's name: per rest the footprint at the
/// release, the area it must lie in, the rest, the move, and every keep-out
/// with its source, whether it moved the rest, and its overlap with the
/// footprint at the release and at the rest. Each rectangle is given in the
/// view's frame (metres) and on the screen (pixels, origin TOP-left, as the
/// stills; the pointer camera of the moment of the write). With
/// <c>f</c> over 0 the step asserts <c>restTrace.&lt;name&gt;</c>: at least
/// one rest was recorded, none let go on a legal place (wholly in its area,
/// over no keep-out) moved more than <c>f</c> pixels at 1080p from its release
/// (DOC-HANDLE D1's 8 px; desk-drag-feel R2), a let-go elsewhere may glide (R4),
/// and each rest lies wholly in its area and over no keep-out. <c>slideClear</c> asserts that no track slider of the
/// desk's slide-in lies over a resting thing (SlideClearOp). <c>covered</c>
/// asserts that nothing drawn hides a resting thing (CoveredOp).
/// </summary>
public static class RestTraceOps
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register()
    {
        QaRunner.RegisterOp("restTrace", RestTraceOp);
        QaRunner.RegisterOp("slideClear", SlideClearOp);
        QaRunner.RegisterOp("covered", CoveredOp);
    }

    /// <summary>
    /// <c>covered</c> (FOLD-01 round 2, the verifier's F1: a folder rested
    /// under a tray's rim, and the rest's trace could not see it): asserts
    /// <c>covered.&lt;name&gt;</c>, at most <c>f</c> percent (default 0.5) of
    /// the face of <c>target</c> (a paper or the folder lying on the desk) is
    /// hidden by anything else drawn opaque (DropPicture.Covered: rays from
    /// the camera against the meshes as drawn, not the keep-outs). The drop op
    /// asserts the same after each drop; this op serves a drag step.
    /// </summary>
    private static IEnumerator CoveredOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string name = QaRunner.Safe(string.IsNullOrEmpty(step.name) ? "thing" : step.name);
        GameObject go = string.IsNullOrEmpty(step.target) ? null : QaGame.GameObjectAt(step.target);
        runner.AssertCovered("covered." + name, go, (step.f > 0f ? step.f : 0.5f) / 100f);
    }

    /// <summary>
    /// <c>slideClear</c> (FOLD-01: a slider stops short of a thing resting in
    /// its strip; MachineSlideIn.Room): for <c>n</c> frames (default 45) it
    /// reads every track slider's footprint as its slide has it now (its home
    /// moved by MachineSlideIn.Slid) and every thing resting on the desk
    /// (DeskController.Resting), and asserts <c>slideClear.&lt;name&gt;</c>:
    /// no slider ever lies over a resting thing (1 mm of grace). The measured
    /// text gives each slider's farthest slide in the window, so a slider that
    /// stopped short (or never moved) shows.
    /// </summary>
    private static IEnumerator SlideClearOp(QaRunner runner, QaStep step)
    {
        string name = QaRunner.Safe(string.IsNullOrEmpty(step.name) ? "slides" : step.name);
        DeskController desk = UnityEngine.Object.FindAnyObjectByType<DeskController>(FindObjectsInactive.Exclude);
        MachineSlideIn[] sliders = UnityEngine.Object.FindObjectsByType<MachineSlideIn>(FindObjectsInactive.Exclude);
        var resting = new List<DeskRect>();
        var farthest = new Dictionary<string, float>();
        var homes = new Dictionary<string, string>();
        float worst = 0f;
        string worstWhat = string.Empty;
        int frames = step.n > 0 ? step.n : 45;
        for (int f = 0; f < frames; f++)
        {
            yield return null;
            if (desk == null)
                break;
            desk.Resting(resting);
            foreach (MachineSlideIn slider in sliders)
            {
                if (slider == null || !slider.TryTrack(out DeskRect rest, out _, out _))
                    continue;
                var now = new DeskRect(rest.CentreX + slider.Slid, rest.CentreY, rest.Width, rest.Height);
                string id = slider.Id ?? slider.name;
                if (!farthest.ContainsKey(id))
                    homes[id] = FormattableString.Invariant($"{id} x {rest.CentreX - rest.Width / 2f:0.000}..{rest.CentreX + rest.Width / 2f:0.000} room {slider.Room:0.000}");
                farthest[id] = Mathf.Max(farthest.TryGetValue(id, out float far) ? far : 0f, Mathf.Abs(slider.Slid));
                foreach (DeskRect r in resting)
                {
                    float x = Mathf.Min(now.CentreX + now.Width / 2f, r.CentreX + r.Width / 2f) - Mathf.Max(now.CentreX - now.Width / 2f, r.CentreX - r.Width / 2f);
                    float y = Mathf.Min(now.CentreY + now.Height / 2f, r.CentreY + r.Height / 2f) - Mathf.Max(now.CentreY - now.Height / 2f, r.CentreY - r.Height / 2f);
                    // Only a thing in its strip counts (beside its home toward the mat); a thing over its home is in it (a docked paper).
                    bool overHome = Mathf.Min(rest.CentreX + rest.Width / 2f, r.CentreX + r.Width / 2f) - Mathf.Max(rest.CentreX - rest.Width / 2f, r.CentreX - r.Width / 2f) > 1e-4f;
                    if (overHome || y <= 0f || x <= worst)
                        continue;
                    worst = x;
                    worstWhat = $"{id} {x * 1000f:0.0} mm over a resting thing at frame {f}";
                }
            }
        }
        string slid = string.Join(", ", farthest.Select(kv => FormattableString.Invariant($"{kv.Key} {kv.Value * 1000f:0.0} mm")));
        runner.Assert("slideClear." + name, "DOC-HANDLE", desk != null && worst <= 0.001f,
                      desk == null ? "no desk" : FormattableString.Invariant($"{resting.Count} resting, deepest {worst * 1000f:0.0} mm; farthest slides: {slid}"),
                      (desk == null ? "No DeskController in the scene." : worst > 0.001f ? worstWhat : "no track slider lay over a resting paper or the folder")
                      + "; resting " + string.Join(" ", resting.Select(r => FormattableString.Invariant($"x {r.CentreX - r.Width / 2f:0.000}..{r.CentreX + r.Width / 2f:0.000}")))
                      + "; tracks " + string.Join("; ", homes.Values));
    }

    private static IEnumerator RestTraceOp(QaRunner runner, QaStep step)
    {
        yield return null;
        string text = (step.text ?? string.Empty).Trim().ToLowerInvariant();
        if (text == "on")
        {
            DropTrace.Entries.Clear();
            DropTrace.On = true;
            yield break;
        }
        if (text == "off")
        {
            DropTrace.On = false;
            yield break;
        }
        string name = QaRunner.Safe(string.IsNullOrEmpty(step.name) ? "rests" : step.name);
        Camera camera = QaGame.PointerCamera();
        string path = Path.Combine(runner.OutDir, "rests.tsv");
        bool header = !File.Exists(path);
        var sb = new StringBuilder();
        if (header)
            sb.AppendLine("step\twhat\tframe\trow\tsource\tblocks\tcx_m\tcy_m\tw_m\th_m\tx0_px\ty0_px\tx1_px\ty1_px\tatRelease_m2\tatRest_m2\tnote");
        float worst = 0f;
        int count = DropTrace.Entries.Count, glides = 0;
        var wrong = new List<string>();
        foreach (DropTrace e in DropTrace.Entries)
        {
            var rest = new DeskRect(e.RestX, e.RestY, e.Footprint.Width, e.Footprint.Height);
            float px = MovePx(e, camera);
            // desk-drag-feel (2026-12-02): a let-go on a legal place rests as let go (R2, the f limit); one past the mat or over a keep-out glides to a legal rest (R4, judged below).
            if (e.ReleaseLegal)
                worst = Mathf.Max(worst, px);
            else
                glides++;
            float over = 0f;
            foreach ((string source, DeskRect rect, bool blocks) in e.KeepOut)
                if (blocks && Shared(rest, rect) > 1e-6f)
                {
                    over += Shared(rest, rect);
                    wrong.Add($"{e.What} rests over {source}");
                }
            if (!Within(rest, e.Area))
                wrong.Add($"{e.What} rests partly outside the rest area");
            Row(sb, name, e, "release", "footprint", true, e.Footprint, camera, 0f, 0f, string.Empty);
            Row(sb, name, e, "area", "restArea", true, e.Area, camera, 0f, 0f,
                FormattableString.Invariant($"surfaceY {e.SurfaceY:0.000}, rootY {e.Origin.y:0.000}; view NL {e.View[0].x:0.000},{e.View[0].y:0.000} NR {e.View[1].x:0.000},{e.View[1].y:0.000} FL {e.View[2].x:0.000},{e.View[2].y:0.000} FR {e.View[3].x:0.000},{e.View[3].y:0.000}"));
            Row(sb, name, e, "clamp", "surfaceClamp", true, e.Clamp, camera, 0f, 0f, string.Empty);
            Row(sb, name, e, "rest", "footprint", true, rest, camera, 0f, 0f, $"move {e.Move:0.0000} m, {px:0.0} px at 1080p");
            foreach ((string source, DeskRect rect, bool blocks) in e.KeepOut)
                Row(sb, name, e, "keepOut", source, blocks, rect, camera, Shared(e.Footprint, rect), Shared(rest, rect), string.Empty);
        }
        File.AppendAllText(path, sb.ToString());
        DropTrace.Entries.Clear();
        if (step.f > 0f)
            runner.Assert("restTrace." + name, "DOC-HANDLE", count > 0 && worst <= step.f && wrong.Count == 0,
                          count > 0 ? $"{count} rest(s), the largest move after a legal let-go {worst:0.0} px at 1080p (max {step.f:0.#}), {glides} glide(s) from a forbidden let-go, {wrong.Count} over a keep-out or out of the area" : "no rest recorded",
                          count == 0 ? "Nothing was let go on the desk since the last write (or the trace is off)."
                                     : wrong.Count > 0 ? string.Join("; ", wrong) : "rests.tsv lists each rest's keep-outs (DropTrace)");
    }

    /// <summary>True when <paramref name="inner"/> lies wholly inside <paramref name="outer"/> (0.1 mm of grace).</summary>
    private static bool Within(DeskRect inner, DeskRect outer) =>
        inner.CentreX - inner.Width / 2f >= outer.CentreX - outer.Width / 2f - 1e-4f && inner.CentreX + inner.Width / 2f <= outer.CentreX + outer.Width / 2f + 1e-4f &&
        inner.CentreY - inner.Height / 2f >= outer.CentreY - outer.Height / 2f - 1e-4f && inner.CentreY + inner.Height / 2f <= outer.CentreY + outer.Height / 2f + 1e-4f;

    /// <summary>How far the rest's centre lies from the release's on the screen, in pixels at 1080p (0 without a camera).</summary>
    private static float MovePx(DropTrace e, Camera camera)
    {
        if (camera == null)
            return 0f;
        Vector3 a = camera.WorldToScreenPoint(e.World(e.Footprint.CentreX, e.Footprint.CentreY));
        Vector3 b = camera.WorldToScreenPoint(e.World(e.RestX, e.RestY));
        return QaCameraMoves.To1080(new Vector2(b.x - a.x, b.y - a.y).magnitude, Screen.height);
    }

    private static void Row(StringBuilder sb, string step, DropTrace e, string row, string source, bool blocks, DeskRect r, Camera camera, float atRelease, float atRest, string note)
    {
        float x0 = float.NaN, y0 = float.NaN, x1 = float.NaN, y1 = float.NaN;
        if (camera != null && r.Width < 50f)
        {
            x0 = y0 = float.MaxValue;
            x1 = y1 = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector3 s = camera.WorldToScreenPoint(e.World(r.CentreX + ((i & 1) == 0 ? -1f : 1f) * r.Width / 2f, r.CentreY + ((i & 2) == 0 ? -1f : 1f) * r.Height / 2f));
                float top = Screen.height - s.y; // origin top-left, as the stills
                x0 = Mathf.Min(x0, s.x);
                x1 = Mathf.Max(x1, s.x);
                y0 = Mathf.Min(y0, top);
                y1 = Mathf.Max(y1, top);
            }
        }
        sb.Append(step).Append('\t').Append(e.What).Append('\t').Append(e.Frame).Append('\t').Append(row).Append('\t').Append(source).Append('\t').Append(blocks ? "1" : "0")
          .Append('\t').Append(F(r.CentreX)).Append('\t').Append(F(r.CentreY)).Append('\t').Append(F(r.Width)).Append('\t').Append(F(r.Height))
          .Append('\t').Append(P(x0)).Append('\t').Append(P(y0)).Append('\t').Append(P(x1)).Append('\t').Append(P(y1))
          .Append('\t').Append(F(atRelease)).Append('\t').Append(F(atRest)).Append('\t').Append(note).AppendLine();
    }

    /// <summary>The area two rectangles share (square metres).</summary>
    private static float Shared(DeskRect a, DeskRect b)
    {
        float x = Mathf.Min(a.CentreX + a.Width / 2f, b.CentreX + b.Width / 2f) - Mathf.Max(a.CentreX - a.Width / 2f, b.CentreX - b.Width / 2f);
        float y = Mathf.Min(a.CentreY + a.Height / 2f, b.CentreY + b.Height / 2f) - Mathf.Max(a.CentreY - a.Height / 2f, b.CentreY - b.Height / 2f);
        return x > 0f && y > 0f ? x * y : 0f;
    }

    private static string F(float v) => v.ToString("0.0000", CultureInfo.InvariantCulture);

    private static string P(float v) => float.IsNaN(v) ? "-" : v.ToString("0", CultureInfo.InvariantCulture);
}
#endif
