#if UNITY_EDITOR || TIMEDESK_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

/// <summary>
/// <c>stampPlateWatch</c> (text = the dater, default Approved; V4 of Saleh's recording of 2026-11-30, "the stamps go
/// into each other and they have this terrible ui on them"): every frame of five phases, (a) rest 20 frames, (b) the
/// pointer on the dater 60 frames (its hover lift and tip), (c) a drag onto the other dater, held there, then onto the
/// passport, (d) Esc with the button down (the way back) until it seats, (e) SPACE and the pointer on the passport
/// (the lift to read) for readClose plus 30 frames. Asserts <c>stampPlate.rides.&lt;name&gt;</c> (a to d: the word
/// keeps its place on the painted look within 0.2 mm), <c>stampPlate.seen.&lt;name&gt;</c> (a to c: the word lies in
/// front of the look's own box along the camera's ray), <c>stampDaters.apart.&lt;name&gt;</c> (c and d: where the
/// carried dater's footprint meets the other dater's, its foot is over that dater's top; while carried, over the
/// rack's box too) and <c>stampPlate.besideLift.&lt;name&gt;</c> (e: every word the lifted paper does not cover keeps
/// alpha 0.99 or more; each it covers reaches 0).
/// </summary>
public static partial class StampRig
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void RegisterPlate() => QaRunner.RegisterOp("stampPlateWatch", PlateWatch);

    private static IEnumerator PlateWatch(QaRunner runner, QaStep step)
    {
        DeskStampTray tray = Tray();
        string which = Which(step.text);
        string other = IsDenied(which) ? "Approved" : "Denied";
        string name = QaRunner.Safe(string.IsNullOrEmpty(step.name) ? which : step.name);
        Clickable dater = Dater(tray, which), rival = Dater(tray, other);
        DeskDraggable drag = dater.GetComponent<DeskDraggable>();
        yield return QaGame.Until(() => drag.enabled && !tray.IsMoving && !tray.IsCarrying, 10f, $"the {which} dater to take input");
        TextMeshPro word = dater.GetComponentsInChildren<TextMeshPro>(true).FirstOrDefault(w => w.name == "Word");
        Transform look = dater.Outline.Count > 0 && dater.Outline[0] != null ? dater.Outline[0].transform : null;
        if (word == null || look == null)
        {
            runner.Assert("stampPlate.rides." + name, Owner, false, $"word {word != null}, look {look != null}", "the dater wears its word on its painted look");
            yield break;
        }
        Camera cam = Cam();
        object handle = Handle(tray, which), rivalHandle = Handle(tray, other);
        var box = (BoxCollider)QaGame.Field(handle, "Box");
        var rivalBox = (BoxCollider)QaGame.Field(rivalHandle, "Box");
        Vector3 wordOnLook = look.InverseTransformPoint(word.transform.position);
        float worstRide = 0f, worstSeen = float.MinValue, worstApart = float.MinValue;
        string rideAt = "-", seenAt = "-", apartAt = "-";
        int frame = 0;

        void Sample(string phase, bool seen, bool apart)
        {
            frame++;
            float ride = (look.TransformPoint(wordOnLook) - word.transform.position).magnitude;
            if (ride > worstRide)
            {
                worstRide = ride;
                rideAt = $"{phase} f{frame}";
            }
            if (seen)
            {
                float behind = Behind(cam, word, look);
                if (behind > worstSeen)
                {
                    worstSeen = behind;
                    seenAt = $"{phase} f{frame}";
                }
            }
            if (apart)
            {
                float into = Into(tray, box, rivalBox, tray.IsCarrying);
                if (into > worstApart)
                {
                    worstApart = into;
                    apartAt = $"{phase} f{frame}";
                }
            }
        }

        Vector2 away = new Vector2(Screen.width * 0.5f, Screen.height * 0.03f);
        Vector2 on = QaGame.ScreenPoint(dater.gameObject) ?? throw new InvalidOperationException($"the {which} dater is off the screen.");
        Vector2 over = QaGame.ScreenPoint(rival.gameObject) ?? throw new InvalidOperationException($"the {other} dater is off the screen.");
        Vector2 paper = GrabPoint(tray, Paper(tray, -1), cam);
        var view = QaGame.Field(tray, "deskView") as DeskView;
        bool readingBefore = view != null && view.IsOn;
        yield return FixedStep(Watch());
        IEnumerator Watch()
        {
            runner.Input.Set(away, false);
            for (int i = 0; i < 20; i++)
            {
                yield return null;
                Sample("rest", true, false);
            }
            for (int i = 0; i < 60; i++)
            {
                runner.Input.Set(Vector2.Lerp(away, on, Mathf.Clamp01((i + 1) / 10f)), false);
                yield return null;
                Sample("hover", true, false);
            }
            foreach ((Vector2 from, Vector2 to, int moves, int holds) leg in new[] { (on, over, 30, 20), (over, paper, 30, 10) })
                for (int i = 0; i < leg.moves + leg.holds; i++)
                {
                    runner.Input.Set(Vector2.Lerp(leg.from, leg.to, Mathf.Clamp01((i + 1f) / leg.moves)), true);
                    yield return null;
                    Sample("carry", true, tray.IsCarrying);
                }
            yield return runner.Input.Tap(Key.Escape);
            runner.Input.Set(paper, false);
            for (int i = 0; i < 150 && (tray.IsMoving || i < 5); i++)
            {
                yield return null;
                Sample("back", false, true);
            }
        }
        runner.Assert("stampPlate.rides." + name, Owner, worstRide <= 0.0002f, $"worst {Mm(worstRide)} at {rideAt} over {frame} frames",
            "the word keeps its place on the painted look within 0.2 mm at rest, in the hover lift, in the hand and on the way back");
        runner.Assert("stampPlate.seen." + name, Owner, worstSeen <= 0f, $"worst {Mm(worstSeen)} behind the look's face at {seenAt}",
            "the word lies in front of the look's own box along the camera's ray on every frame at rest, in the hover and in the hand");
        runner.Assert("stampDaters.apart." + name, Owner, worstApart <= 0.0005f, $"worst {Mm(worstApart)} into the {other} dater or the rack at {apartAt}",
            $"the carried and returning {which} dater keeps its foot over the {other} dater (and, carried, over the rack) wherever their footprints meet, within 0.5 mm");

        if (view != null && view.IsOn != readingBefore)
            yield return View(runner, new QaStep { n = readingBefore ? 1 : 0 });

        // (e) The lift to read: words beside the lifted paper stay, the words it covers fade (documents-27).
        DeskDocument passport = Paper(tray, -1);
        Vector2? onPassport = QaGame.ScreenPoint(passport.gameObject);
        yield return runner.Input.Tap(Key.Space);
        if (onPassport != null)
            yield return runner.Input.MoveTo(onPassport.Value, 1);
        var config = QaGame.Field(tray, "config") as DeskConfigSO;
        int hold = Mathf.CeilToInt((config != null ? config.readClose.seconds : 0.3f) * 30f) + 30;
        float lowestBeside = 1f, highestCovered = 0f;
        int beside = 0, covered = 0;
        bool lifted = false;
        var words = Object.FindObjectsByType<DeskStampTray>(FindObjectsInactive.Exclude).SelectMany(t => t.GetComponentsInChildren<TextMeshPro>(false)).Where(w => w.name == "Word").ToList();
        for (int i = 0; i < hold; i++)
        {
            yield return null;
            if (!DeskDocument.TryReadBox(out Rect read))
                continue;
            lifted = true;
            bool last = i == hold - 1;
            foreach (TextMeshPro w in words)
            {
                if (!read.Overlaps(ScreenBox(Camera.main, w)))
                {
                    beside++;
                    lowestBeside = Mathf.Min(lowestBeside, w.alpha);
                }
                else if (last)
                {
                    covered++;
                    highestCovered = Mathf.Max(highestCovered, w.alpha);
                }
            }
        }
        runner.Assert("stampPlate.besideLift." + name, Owner, lifted && beside > 0 && lowestBeside >= 0.99f && highestCovered <= 0f,
            $"lifted {lifted}; beside {beside} samples, lowest alpha {lowestBeside:0.00}; covered {covered} at the end, highest alpha {highestCovered:0.00}",
            "a word the lifted paper does not cover keeps alpha 0.99 or more on every frame; a word it covers reaches 0");
        yield return runner.Input.Tap(Key.Space);
        yield return runner.Input.MoveTo(away, 1);
        yield return QaGame.Frames(30);
    }

    /// <summary>How far (metres) the word's centre lies behind where the camera's ray to it enters the look's own box (its mesh bounds, in its own space); negative when the word is in front.</summary>
    private static float Behind(Camera cam, TextMeshPro word, Transform look)
    {
        Renderer r = look.GetComponent<Renderer>();
        if (cam == null || r == null)
            return float.MinValue;
        Vector3 eye = cam.transform.position, at = word.GetComponent<MeshRenderer>().bounds.center;
        var ray = new Ray(look.InverseTransformPoint(eye), look.InverseTransformDirection(at - eye));
        if (!r.localBounds.IntersectRay(ray, out float enter))
            return -1f;
        return (at - eye).magnitude - (look.TransformPoint(ray.GetPoint(enter)) - eye).magnitude;
    }

    /// <summary>How far (metres) the dater <paramref name="mine"/>'s foot lies below the top of the <paramref name="theirs"/> dater (and, with <paramref name="rackToo"/>, the rack's box) where their footprints on the desk meet; float.MinValue where they meet nowhere.</summary>
    private static float Into(DeskStampTray tray, BoxCollider mine, BoxCollider theirs, bool rackToo)
    {
        (Rect plan, float low, float top) me = Footing(tray, mine.transform, new Bounds(mine.center, mine.size));
        float worst = float.MinValue;
        var others = new List<(Rect plan, float low, float top)> { Footing(tray, theirs.transform, new Bounds(theirs.center, theirs.size)) };
        var args = new object[] { null, true }; // the rack's box as the game takes it for a let-go over the rack (DeskStampTray.BoxBounds, the daters left out)
        if (rackToo && tray.Rack != null && (bool)typeof(DeskStampTray).GetMethod("BoxBounds", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(tray, args))
            others.Add(Footing(tray, tray.Rack, (Bounds)args[0]));
        foreach ((Rect plan, float low, float top) o in others)
            if (o.plan.Overlaps(me.plan))
                worst = Mathf.Max(worst, o.top - me.low);
        return worst;
    }

    /// <summary>The box <paramref name="b"/> of <paramref name="space"/> on the desk: its footprint in the desk's plan, its lowest and its highest point over the desk (metres).</summary>
    private static (Rect plan, float low, float top) Footing(DeskStampTray tray, Transform space, Bounds b)
    {
        Transform s = Surface(tray);
        Rect plan = Rect.MinMaxRect(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
        float low = float.MaxValue, top = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 c = space.TransformPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
            Vector3 d = s != null ? c - s.position : c;
            Vector2 p = s != null ? new Vector2(Vector3.Dot(d, s.right), Vector3.Dot(d, s.forward)) : new Vector2(c.x, c.z);
            plan = Rect.MinMaxRect(Mathf.Min(plan.xMin, p.x), Mathf.Min(plan.yMin, p.y), Mathf.Max(plan.xMax, p.x), Mathf.Max(plan.yMax, p.y));
            float h = Height(tray, c);
            low = Mathf.Min(low, h);
            top = Mathf.Max(top, h);
        }
        return (plan, low, top);
    }

    /// <summary>The word's screen box (pixels, y up) through <paramref name="cam"/>, as DeskStampTray's lift rule takes it.</summary>
    private static Rect ScreenBox(Camera cam, TextMeshPro word)
    {
        Bounds wb = word.GetComponent<MeshRenderer>().bounds;
        Rect on = Rect.MinMaxRect(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = cam.WorldToScreenPoint(wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1)));
            on = Rect.MinMaxRect(Mathf.Min(on.xMin, p.x), Mathf.Min(on.yMin, p.y), Mathf.Max(on.xMax, p.x), Mathf.Max(on.yMax, p.y));
        }
        return on;
    }
}
#endif
