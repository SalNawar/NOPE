#if UNITY_EDITOR || TIMEDESK_QA
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// HALL-FX's ops for QA-RIG scenarios. BUG-26a ("the circular probe is replaced by the effect-on vs effect-off
/// diff"): <c>hallPortals</c> (n 0 hides every ring's vortex, 1 shows them again: their GameObjects, so nothing
/// the game drives is touched), and <c>hallPortalsShot</c> (name = the hour tag, e.g. "12"): a still with the
/// vortexes on and one with them off into shots/portals/h&lt;tag&gt;_&lt;width&gt;x&lt;height&gt;_on|off.png (the width
/// too: A1 and A3 are both 1080 tall), and each effect's screen quad appended to qa_report.txt in the run folder,
/// which tools/hall/portal_check.py reads (the painted hole registered on the off frame against the vortex, and
/// the effect's pixels outside the hole). BUG-13 on a running clock: <c>hallClock</c> (f = an hour of the day)
/// moves today's shift clock forward to that hour (ShiftClock.Spend: it never runs backwards, and closing time
/// still closes) and adds two columns to every captured frame from then on, hallHour (the hour the hall shows)
/// and cityLit (_HallCityLights.x, the city's lit share), so a dusk sequence shows its windows lighting while the
/// clock runs; it forces no hour (the scenario clears any with "hour" -1 first). BUG-71: <c>hallHitStop</c> is the game's
/// hit-stop alone (MotionKnobs.hitStopScale for hitStopSeconds of real time, as FeelDirector.HitStop does, then the
/// time scale back), without the citation punch's camera shake, which is FEEDBACK's and CAM's and would fail
/// hall_fx_crossfade's flicker check on their motion, not on the crossfade's. BUG-26a: <c>hallPortalsOpen</c> opens every
/// ring's event horizon (AnimeHallPortalLink.AllOpen, the cheat "Hall: portals open": the day's look of each ring, no
/// chevrons, as no module dials it) and waits for the irises, so the portal
/// shots measure all five rings: on a day's plan most rings are shut (day 1 opens one), and an effect's placement and
/// mask do not depend on which day opens it. Each portal shot also writes the hall drawing's own projection (its canvas
/// corners on screen), where tools/hall/portal_check.py lays the rings' masks; <c>hallDrawing</c> writes it alone (the
/// crossfade's both-faces mask, tools/hall/slot_mask.py). The two portal stills are taken with LIGHT's office finish
/// (HallLightingSO.finishProfile's Volume) at weight 0: its bloom glows round each ring by design, and the halo count
/// is taken before LIGHT's Volume (HALL-FX.md step 10); the weight is put back after the off still.
/// </summary>
public static class HallFxRig
{
    /// <summary>
    /// Registers the ops before the first scene of a play run (the editor and the QA player) and, in the editor,
    /// also at every domain load, so the edit-mode scenario check (QaEditorGateTests.EveryScenario_Reads_WithKnownOps)
    /// knows them without a play run. Registering twice just replaces the same bodies.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register()
    {
        QaRunner.RegisterOp("hallPortals", (runner, step) => Show(step.n != 0));
        QaRunner.RegisterOp("hallPortalsShot", Shot);
        QaRunner.RegisterOp("hallClock", Clock);
        QaRunner.RegisterOp("hallHitStop", (runner, step) => HitStop());
        QaRunner.RegisterOp("hallPortalsOpen", (runner, step) => OpenAll());
        QaRunner.RegisterOp("hallDrawing", Drawing);
        QaRunner.RegisterOp("hallCityCars", CityCars);
        QaRunner.RegisterOp("hallLampLuma", LampLuma);
    }

    /// <summary>Each gallery lamp's glass crop luma (0 to 255) at the noon call of <c>hallLampLuma</c>, by lamp name.</summary>
    private static readonly Dictionary<string, float> LampNoon = new Dictionary<string, float>();

    /// <summary>
    /// <c>hallLampLuma</c> (hall-art-05; name "noon" or "night"): the mean luma of each gallery lamp's diffuser glass in a
    /// screenshot taken now (the glass is the housing drawing's inner box, as its shader's glass is). "noon" keeps them; "night"
    /// asserts <c>lamps.lit</c>: every lamp's glass is at least 20 grey levels brighter than at noon (lit at night, dark at noon).
    /// </summary>
    private static IEnumerator LampLuma(QaRunner runner, QaStep step)
    {
        yield return new WaitForEndOfFrame();
        Camera camera = Camera.main;
        Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
        var report = new StringBuilder();
        bool ok = true;
        int count = 0;
        try
        {
            foreach (HallMountedFixture lamp in Object.FindObjectsByType<HallMountedFixture>())
            {
                if (lamp.drawing == null)
                    continue;
                Bounds b = lamp.drawing.bounds;
                Vector3 lo = camera.WorldToScreenPoint(new Vector3(Mathf.Lerp(b.min.x, b.max.x, .39f), Mathf.Lerp(b.min.y, b.max.y, .12f), b.center.z));
                Vector3 hi = camera.WorldToScreenPoint(new Vector3(Mathf.Lerp(b.min.x, b.max.x, .61f), Mathf.Lerp(b.min.y, b.max.y, .64f), b.center.z));
                int x0 = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(lo.x, hi.x)), 0, shot.width - 1), x1 = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(lo.x, hi.x)), 0, shot.width - 1);
                int y0 = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(lo.y, hi.y)), 0, shot.height - 1), y1 = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(lo.y, hi.y)), 0, shot.height - 1);
                Color[] px = shot.GetPixels(x0, y0, Mathf.Max(1, x1 - x0), Mathf.Max(1, y1 - y0));
                float sum = 0f;
                foreach (Color c in px)
                    sum += (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) * 255f;
                float luma = sum / px.Length;
                count++;
                if (step.name == "noon")
                {
                    LampNoon[lamp.name] = luma;
                    continue;
                }
                float noon = LampNoon.TryGetValue(lamp.name, out float n) ? n : float.MaxValue;
                ok &= luma - noon >= 20f;
                report.Append(string.Format(CultureInfo.InvariantCulture, "{0} noon {1:0.0} night {2:0.0}; ", lamp.name, noon, luma));
            }
        }
        finally
        {
            Object.Destroy(shot);
        }
        if (step.name != "noon")
            runner.Assert("lamps.lit", "hall-art-05", ok && count > 0, count + " lamps: " + report, "each gallery lamp's glass is 20 grey levels brighter at 22:00 than at 12:00 at 1920x1080");
    }

    /// <summary>
    /// <c>hallCityCars</c> (n = the flyers, 8 by default): tracks the old
    /// city's flyers ("Traffic Exterior flying vehicle i", CityView.
    /// BuildTraffic) as city_car&lt;i&gt; for the sequences, and asserts
    /// <c>city.cars</c>. Under the r17 city (CityR17 live on the city view)
    /// the flyers are r17's lanes, drawn instanced into the city's texture
    /// (CityR17TrafficDraw): no object to track, so the line passes as "the
    /// flyers are r17's lanes (CITY-R17)" and nothing is tracked (the night
    /// of 2026-10-28, seam M: hall_fx_city stopped at the first track).
    /// </summary>
    private static IEnumerator CityCars(QaRunner runner, QaStep step)
    {
        int n = step.n > 0 ? step.n : 8;
        CityView view = QaGame.Find<CityView>();
        CityR17 r17 = view != null ? view.GetComponent<CityR17>() : null;
        if (r17 != null && r17.Ready)
        {
            runner.Assert("city.cars", "HALL-FX", true, "not tracked: the r17 city",
                $"the flyers are r17's lanes (CITY-R17): CityR17TrafficDraw draws them instanced into the city's texture, so there is no 'Traffic Exterior flying vehicle' object to track; the {n} city_car tracks are left out");
            yield break;
        }
        int tracked = 0;
        for (int i = 0; i < n; i++)
        {
            GameObject go = QaGame.GameObjectAt($"Traffic Exterior flying vehicle {i}");
            runner.Recorder.Track($"city_car{i}", () => go != null ? QaGame.ScreenRect(go) : null);
            tracked++;
        }
        runner.Assert("city.cars", "HALL-FX", tracked == n, $"{tracked} flyers tracked", "the old city's flyers (CityView.BuildTraffic), tracked as city_car<i>");
    }

    /// <summary>
    /// <c>hallDrawing</c>: appends the hall drawing's projection to qa_report.txt (<see cref="DrawingLine"/>), so an
    /// offline tool can lay canvas-space art (a slot's faces: tools/hall/slot_mask.py) on the frames of the screen
    /// size it was taken at.
    /// </summary>
    private static IEnumerator Drawing(QaRunner runner, QaStep step)
    {
        File.AppendAllText(Path.Combine(runner.OutDir, "qa_report.txt"),
                           $"== drawing at {Screen.width}x{Screen.height}\n" + DrawingLine());
        yield return null;
    }

    /// <summary>
    /// The hall drawing's own projection (the painting the rings and slots are drawn on, HallPortalsSO.drawing):
    /// its canvas corners top-left, top-right, bottom-left and bottom-right as the office camera projects its sprite
    /// (screen px, y up; HallBackdrop's camera copies that camera's pose, lens and screen). The sprite is flat, so the
    /// four corners give the exact canvas-to-screen map (a homography) the GPU draws the painting with, independent of
    /// how PortalEffect or HallSlotsLink place their own quads. Empty when the hall or the drawing is missing.
    /// </summary>
    private static string DrawingLine()
    {
        Camera camera = Camera.main;
        AnimeHallPresentation hall = Object.FindAnyObjectByType<AnimeHallPresentation>();
        HallPortalsSO portals = null;
        foreach (PortalEffect e in Object.FindObjectsByType<PortalEffect>(FindObjectsInactive.Include))
            if (e.Portals != null)
            {
                portals = e.Portals;
                break;
            }
        SpriteRenderer drawing = hall != null && portals != null ? hall.FindLayer(portals.drawing) : null;
        if (camera == null || drawing == null || drawing.sprite == null)
            return "   drawing missing\n";
        Sprite s = drawing.sprite;
        float ppu = s.pixelsPerUnit, w = s.rect.width, h = s.rect.height;
        Vector2 pivot = s.pivot;
        var line = new StringBuilder($"   drawing canvas {portals.canvas.x:0}x{portals.canvas.y:0} corners");
        foreach (Vector2 corner in new[] { new Vector2(0f, h), new Vector2(w, h), new Vector2(0f, 0f), new Vector2(w, 0f) })
        {
            Vector3 world = drawing.transform.TransformPoint(new Vector3((corner.x - pivot.x) / ppu, (corner.y - pivot.y) / ppu, 0f));
            Vector3 p = camera.WorldToScreenPoint(world);
            line.AppendFormat(CultureInfo.InvariantCulture, " ({0:0.000},{1:0.000})", p.x, p.y);
        }
        return line.Append('\n').ToString();
    }

    private static IEnumerator Clock(QaRunner runner, QaStep step)
    {
        ShiftClockDriver driver = Object.FindAnyObjectByType<ShiftClockDriver>();
        if (driver == null || driver.Clock == null || !driver.Clock.IsStarted)
            throw new System.InvalidOperationException("hallClock: no running shift clock (press the AVAILABLE sign first).");
        float minutes = step.f * 60f - driver.MinuteOfDay;
        if (minutes > 0f)
            driver.Spend(minutes);
        HallLightingRig lights = Object.FindAnyObjectByType<HallLightingRig>();
        runner.Recorder.Column("hallHour", () => lights != null ? lights.Hour.ToString("0.000", CultureInfo.InvariantCulture) : "-");
        runner.Recorder.Column("cityLit", () => Shader.GetGlobalVector("_HallCityLights").x.ToString("0.0000", CultureInfo.InvariantCulture));
        yield return QaGame.Frames(5);
    }

    private static IEnumerator OpenAll()
    {
        AnimeHallPortalLink.AllOpen = true;
        yield return new WaitForSecondsRealtime(2f);
    }

    private static IEnumerator HitStop()
    {
        MotionKnobs knobs = UiMotion.Knobs;
        float scale = Time.timeScale;
        Time.timeScale = Mathf.Clamp(knobs.hitStopScale, 0f, 1f);
        float until = Time.unscaledTime + knobs.hitStopSeconds;
        while (Time.unscaledTime < until)
            yield return null;
        Time.timeScale = scale;
    }

    private static IEnumerator Show(bool on)
    {
        foreach (PortalEffect e in Object.FindObjectsByType<PortalEffect>(FindObjectsInactive.Include))
            e.gameObject.SetActive(on);
        yield return QaGame.Frames(3);
    }

    private static IEnumerator Shot(QaRunner runner, QaStep step)
    {
        string dir = Path.Combine(runner.OutDir, "shots", "portals");
        Directory.CreateDirectory(dir);
        string tag = string.IsNullOrEmpty(step.name) ? "12" : step.name;
        int hour = Mathf.RoundToInt(float.Parse(tag, CultureInfo.InvariantCulture));
        var report = new StringBuilder($"== portals at {hour} {Screen.width}x{Screen.height}\n");
        Camera camera = Camera.main;
        foreach (PortalEffect e in Object.FindObjectsByType<PortalEffect>(FindObjectsInactive.Include))
        {
            Transform t = e.transform;
            Vector3 a = camera.WorldToScreenPoint(t.TransformPoint(new Vector3(-0.5f, -0.5f, 0f)));
            Vector3 b = camera.WorldToScreenPoint(t.TransformPoint(new Vector3(0.5f, 0.5f, 0f)));
            Vector3 c = camera.WorldToScreenPoint(t.position);
            report.AppendFormat(CultureInfo.InvariantCulture, "   {0} showing {1} night {2:0.00} centre ({3:0.0},{4:0.0}) quad ({5:0.0},{6:0.0})-({7:0.0},{8:0.0})\n",
                                e.name, e.Showing, e.Night, c.x, c.y, Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }
        report.Append(DrawingLine());
        List<(Volume volume, float weight)> finish = FinishOff();
        report.AppendFormat(CultureInfo.InvariantCulture, "   office finish off for the stills: {0} volume(s)\n", finish.Count);
        File.AppendAllText(Path.Combine(runner.OutDir, "qa_report.txt"), report.ToString());
        yield return QaGame.Frames(2);
        runner.Recorder.Still(Path.Combine(dir, $"h{hour:00}_{Screen.width}x{Screen.height}_on.png"));
        yield return QaGame.Until(() => !runner.Recorder.StillPending, 10f, "the on still");
        yield return Show(false);
        runner.Recorder.Still(Path.Combine(dir, $"h{hour:00}_{Screen.width}x{Screen.height}_off.png"));
        yield return QaGame.Until(() => !runner.Recorder.StillPending, 10f, "the off still");
        foreach ((Volume volume, float weight) in finish)
            if (volume != null)
                volume.weight = weight;
        yield return Show(true);
    }

    /// <summary>Sets LIGHT's office finish Volume(s) (the profile HallLightingRig puts on a global Volume at play) to weight 0; returns each with its weight, to put back.</summary>
    private static List<(Volume volume, float weight)> FinishOff()
    {
        var off = new List<(Volume volume, float weight)>();
        var profiles = new HashSet<VolumeProfile>();
        foreach (HallLightingRig rig in Object.FindObjectsByType<HallLightingRig>(FindObjectsInactive.Include))
            if (rig.Settings != null && rig.Settings.finishProfile != null)
                profiles.Add(rig.Settings.finishProfile);
        if (profiles.Count == 0)
            return off;
        // The rig's Volume sits on a runtime object (HideFlags.DontSave), so it is looked up where URP keeps every live Volume.
        foreach (Volume volume in VolumeManager.instance.GetVolumes(~0))
            if (volume != null && volume.sharedProfile != null && profiles.Contains(volume.sharedProfile))
            {
                off.Add((volume, volume.weight));
                volume.weight = 0f;
            }
        return off;
    }
}
#endif
