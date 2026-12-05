#if UNITY_EDITOR || TIMEDESK_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// The Stargate dialer's ops for QA-RIG scenarios (docs/pending/SWITCHBOARD.md
/// "Stargate dialer"). Every turn, carry and pull is a real press and drag of
/// the rig's virtual mouse at the fixed 30 fps step; nothing is teleported.
/// <list type="bullet">
/// <item><c>boardOpen</c>: D, then waits for the board to be fully turned to.</item>
/// <item><c>boardCall</c> (text "ifNone": a call on today's first place only when none waits; "next": a call on today's next place at another nation; else "nation:era", the nation's id and the era's order): a call as an approval makes it (for a day whose decided traveller was denied).</item>
/// <item><c>boardDial</c> (n = the dial, 0 for 01; text = what to bring under its top mark, the one selector (Saleh 2026-12-02: "the top mark should be the one that selects"): "call" (the waiting call's nation), "callEra" (the era waiting at the dial's nation), "wrongEra" (an era nobody waits on there), "reset" (the origin), a nation id or an era id; prefix "refused:" (as "refused:callEra") for a lock the rules must refuse (another dial holds that route); prefix "other:" (as "other:call") brings the glyph under one of the other marks of the ring scale instead (one where the top shows a glyph of another kind when there is one) and asserts that glyph is not locked; f = seconds of the turn, default 0.9; name): presses on the ring and turns it along its arc to the glyph, lets go, waits for it to rest; asserts <c>dial.&lt;name&gt;</c> (the lock it should make, or for "refused:" the refusal: the period unchanged, the place kept, the top mark's lens lit red).</item>
/// <item><c>boardMarks</c> (n = the dial; name): asserts <c>marks.&lt;name&gt;.one</c> (exactly one mark of the ring is a selector, its colour at least MarkColourDistance from the ring's brass, and it is the top one) and <c>marks.&lt;name&gt;.size</c> (its area is at least MarkAreaRatio times every other mark's).</item>
/// <item><c>boardSelection</c> (n = the dial; name): holds the ring and steps it one glyph at a time through a full turn, then Esc (nothing changes); asserts <c>selection.&lt;name&gt;</c>: at every detent the dial's words name the glyph under the top mark.</item>
/// <item><c>boardHowTo</c> (name): asserts <c>howto.&lt;name&gt;</c>: the how-to card is up with its four numbered steps, exactly the step the guided dial needs next is marked ("&gt; N."), and while a call waits the card names its nation.</item>
/// <item><c>boardCells</c> (n = the dial; f = how many cells, 0 to its mark; name): carries rack cells into its cradle one by one; asserts <c>cells.&lt;name&gt;</c>.</item>
/// <item><c>boardCellOut</c> (n = the dial; name): carries one of its cells back to the rack; asserts <c>cellOut.&lt;name&gt;</c> (the dial falls short of its mark at once).</item>
/// <item><c>boardMaster</c> (f = how far the hand goes through MASTER's pull, default 1, its end; n = frames to wait after, default 30; text "through" or "short" with a name: the asserts): presses on MASTER's handle, drags it down the slot frame by frame and lets go. With text, every frame is measured: <c>lever.&lt;name&gt;.follow</c> (while the arm is free, the first half of the pull, the drawn handle is within FollowPx of the pointer), <c>lever.&lt;name&gt;.slot</c> (the drawn handle stays on the slot's centre line, rest to pivot, within SlotPx), <c>lever.&lt;name&gt;.panel</c> (the handle's box and the rods stay in the MASTER panel), <c>lever.&lt;name&gt;.rods</c> (pulled toward the viewer, the rods are shorter at mid pull than at rest), then for "through" <c>lever.&lt;name&gt;.swing</c> (the arm's angle never goes back from the press to home) and <c>lever.&lt;name&gt;.fires</c> (MASTER closed once), for "short" <c>lever.&lt;name&gt;.back</c> (MASTER never closed and the arm is back at rest).</item>
/// <item><c>boardCue</c> (n = the dial; key = the part asked for: "ring", "era", "cells", "master" or "none"; text = the display's words, empty for no check; target "wrong" for a wrong pull's cue, else the first call's guidance; name): reads 2.05 s of game time (one full pulse period at 0.5 Hz, so the frame rate cannot cut the pulse short); asserts <c>cue.&lt;name&gt;</c>: the view's cue on every frame, the words on every frame, and only the asked part pulsing (the top mark's lens for the ring and for the era, both read there since 2026-12-02; the cradle's bars for the cells: a range of 0.15 or more; every other part within 0.05).</item>
/// <item><c>boardHold</c> (n = the dial; key = Escape or RightClick; name): turns its ring half a turn of a slot, holding, then the key: asserts <c>hold.&lt;name&gt;</c> (the ring goes back, the locks unchanged, the board still turned to).</item>
/// <item><c>boardCheat</c>: the cheat "Switchboard: 3 test calls". <c>boardRightClick</c>: a right-click where the pointer is.</item>
/// <item><c>boardWait</c> (text = a condition; f = timeout, default 30 s) and <c>boardAssert</c> (name; text = a condition): conditions "paperNoEra" (no Destination field of the case at the desk prints an era), "open:N", "committed:N", "blown:N", "place:N", "period:N", "powered:N", "secret:N" (the dial holds an opened secret route and its memo flag is set), "unpowered:N", "sent&gt;=K", "calls&gt;=K", "calls==K", "inService==K", "cells==K", "rack==K", "turned", "closed", "hidden" (turned away and the turn done).</item>
/// <item><c>boardHud</c> (name, default "aspect.hudHidden"): at the frame's end, reads the screen in the desk HUD's probe rects (the tutorial card, the STAMPS tab) outside the board's plate, the letterbox bands; asserts <c>board.&lt;name&gt;</c> (the bands flat matte: no HUD through them, luma spread at most HudSpread).</item>
/// <item><c>boardCover</c> (name, default "aspect.wood"; text "turning" waits for the turn to be 35 to 85 % done): turned, at the frame's end, asserts <c>board.&lt;name&gt;</c> (no screen edge left without wood: the plate and its drawn pads leave a gap of at most 1 px, and any band beside the plate is wood, not a flat matte: luma spread over WoodSpread); "turning": the matte is opaque (no strip of the desk beside the plate) while the plate is still on its way.</item>
/// <item><c>boardLog</c> (n 1 starts, 0 stops; name): every frame, dial 01 to 03's state, ring turn, chevron lenses, bars and calibration into board_&lt;name&gt;.tsv (the frame strips' numbers: ring steps, the strobe's rate, the lens holding).</item>
/// </list>
/// </summary>
public static class SwitchboardRig
{
    private const string Owner = "SWITCHBOARD";

    private static Switchboard _counted;
    private static int _sent;
    private static StreamWriter _log;
    private static bool _logging;

    /// <summary>Registers the ops before the first scene of a play run and, in the editor, at every domain load (so QaEditorGateTests sees them).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void Register()
    {
        QaRunner.RegisterOp("boardOpen", (runner, step) => Open());
        QaRunner.RegisterOp("boardCall", Call);
        QaRunner.RegisterOp("boardDial", Dial);
        QaRunner.RegisterOp("boardCells", Cells);
        QaRunner.RegisterOp("boardCellOut", CellOut);
        QaRunner.RegisterOp("boardMaster", Master);
        QaRunner.RegisterOp("boardCue", Cue);
        QaRunner.RegisterOp("boardHold", Hold);
        QaRunner.RegisterOp("boardCheat", Cheat);
        QaRunner.RegisterOp("boardRightClick", (runner, step) => RightClick(runner));
        QaRunner.RegisterOp("boardWait", Wait);
        QaRunner.RegisterOp("boardAssert", AssertOp);
        QaRunner.RegisterOp("boardLog", Log);
        QaRunner.RegisterOp("boardHud", Hud);
        QaRunner.RegisterOp("boardCover", Cover);
        QaRunner.RegisterOp("boardMarks", Marks);
        QaRunner.RegisterOp("boardSelection", Selection);
        QaRunner.RegisterOp("boardHowTo", HowTo);
    }

    private static SwitchboardView View() =>
        SwitchboardView.Current ?? throw new InvalidOperationException("No switchboard in this scene (open the office).");

    private static Switchboard Board()
    {
        Switchboard board = View().Board ?? throw new InvalidOperationException("The switchboard has no day yet (start the shift first).");
        if (board != _counted)
        {
            _counted = board;
            _sent = 0;
            board.RouteSending += (m, r, k) => _sent += k;
        }
        return board;
    }

    private static IEnumerator Open()
    {
        SwitchboardView view = View();
        if (!view.IsOpen)
        {
            yield return QaGame.Until(() => view.Hidden, 3f, "the board to finish turning away");
            yield return QaGame.Frames(3);
            yield return QaRunner.Active.Input.Tap(Key.D);
        }
        yield return QaGame.Until(() => view.Turned, 5f, "the board to be turned to");
        yield return QaGame.Frames(5);
        Board();
    }

    private static IEnumerator Call(QaRunner runner, QaStep step)
    {
        Switchboard board = Board();
        string text = (step.text ?? string.Empty).Trim();
        SwitchRoute route;
        if (string.Equals(text, "ifNone", StringComparison.OrdinalIgnoreCase))
        {
            if (board.WaitingTotal > 0)
            {
                runner.Assert("call." + Name(step, "ifNone"), Owner, true, $"{board.WaitingTotal} waiting", "a call already waits (the decided traveller was approved)");
                yield break;
            }
            route = Place(0);
        }
        else if (string.Equals(text, "next", StringComparison.OrdinalIgnoreCase))
        {
            route = Place(1);
            for (int i = 1; i < View().TodaysRoutes.Count + 1; i++)
                if (Place(i).Destination != Place(0).Destination)
                {
                    route = Place(i);
                    break;
                }
        }
        else
        {
            string[] parts = text.Split(':');
            route = new SwitchRoute(View().NationSlot(parts[0]), int.Parse(parts[1], CultureInfo.InvariantCulture));
        }
        board.AddCall(route);
        runner.Assert("call." + Name(step, text), Owner, board.Waiting(route) > 0, $"a call on {route}", "the board's call (as an approval makes it)");
        yield return QaGame.Frames(5);
    }

    /// <summary>Today's place <paramref name="i"/> on the dials (its nation's slot and its era), else a made-up one (nation i, Modern).</summary>
    private static SwitchRoute Place(int i)
    {
        IReadOnlyList<SwitchRoute> today = View().TodaysRoutes;
        return i < today.Count ? today[i] : new SwitchRoute(i, 4);
    }

    // ------------------------------------------------------------------ the ring

    private static IEnumerator Dial(QaRunner runner, QaStep step)
    {
        SwitchboardView view = View();
        Switchboard board = Board();
        int m = step.n;
        GateBoardLayout layout = view.GateLayout ?? throw new InvalidOperationException("boardDial: the board is not the dialer.");
        GateGlyph[] ring = view.GateRing;
        int slots = ring.Length;
        SwitchModule module = board.Modules[m];
        string what = (step.text ?? string.Empty).Trim();
        const string RefusedPrefix = "refused:", OtherPrefix = "other:";
        bool refusal = what.StartsWith(RefusedPrefix, StringComparison.OrdinalIgnoreCase);
        if (refusal)
            what = what.Substring(RefusedPrefix.Length).Trim();
        bool other = what.StartsWith(OtherPrefix, StringComparison.OrdinalIgnoreCase);
        if (other)
            what = what.Substring(OtherPrefix.Length).Trim();
        GateGlyph glyph = Target(view, board, m, what, refusal);
        int slot = GateDial.SlotOf(ring, glyph.Kind, glyph.Index);
        if (slot < 0)
            throw new InvalidOperationException($"boardDial: no slot carries {glyph}.");
        int chevron = GateDial.PlaceChevron;
        if (other)
        {
            // Another mark of the scale, one where the top shows a glyph of another kind when the ring has one (a nation never has: the nations sit a mark apart), else the next mark.
            chevron = 1;
            for (int k = GateDial.Chevrons - 1; k >= 1; k--)
                if (ring[GateDial.SlotUnderChevron(GateDial.RotationFor(slot, k, slots), GateDial.PlaceChevron, slots)].Kind != glyph.Kind)
                    chevron = k;
        }
        float now = view.DialTurn(m, out _);
        float delta = GateDial.Delta(GateDial.Wrap360(now), GateDial.RotationFor(slot, chevron, slots));
        if (Mathf.Abs(delta) < 1f && what == "reset")
            delta = 360f; // already there: a full turn moves it on
        bool placeBefore = module.PlaceJack >= 0;
        int placeJackBefore = module.PlaceJack;
        bool periodBefore = module.HasPeriod;
        SwitchRoute periodJackBefore = module.PeriodJack;

        BoardPoint c = layout.DialCentre(m);
        float a0 = 250f;
        Vector2 At(float a)
        {
            float r = a * Mathf.Deg2Rad;
            return view.ScreenOf(new BoardPoint(c.X + GateBoardLayout.GlyphRadius * Mathf.Sin(r), c.Y - GateBoardLayout.GlyphRadius * Mathf.Cos(r)));
        }
        int frames = Mathf.Max(8, Mathf.RoundToInt((step.f > 0f ? step.f : 0.9f) * QaPaths.Fps));
        var samples = new List<QaPathSample>();
        for (int i = 0; i < QaPaths.HoverFrames; i++)
            samples.Add(new QaPathSample(At(a0), false));
        for (int i = 0; i <= QaPaths.GrabHoldFrames; i++)
            samples.Add(new QaPathSample(At(a0), true));
        for (int i = 1; i <= frames; i++)
        {
            float t = i / (float)frames;
            samples.Add(new QaPathSample(At(a0 + delta * t * t * (3f - 2f * t)), true));
        }
        for (int i = 0; i < QaPaths.EndHoldFrames + 3; i++)
            samples.Add(new QaPathSample(At(a0 + delta), true));
        for (int i = 0; i <= QaPaths.SettleFrames; i++)
            samples.Add(new QaPathSample(At(a0 + delta), false));
        // The refused chevron's red lasts 0.45 s from the detent: its lens is read on every frame of the turn, to the rest and 3 frames after.
        float lensPeak = 0f;
        void PeakLens() => lensPeak = Mathf.Max(lensPeak, view.DialLenses(m)[chevron]);
        IEnumerator turn = Fixed(runner.Input.Play(new QaPath(QaPathKind.Plain, samples)));
        while (turn.MoveNext())
        {
            yield return turn.Current;
            PeakLens();
        }
        yield return QaGame.Until(() =>
        {
            PeakLens();
            view.DialTurn(m, out bool resting);
            return resting;
        }, 3f, "the ring to rest in its detent");
        for (int i = 0; i < 3; i++)
        {
            yield return QaGame.Frames(1);
            PeakLens();
        }

        float rest = view.DialTurn(m, out _);
        int top = GateDial.SlotUnderChevron(rest, GateDial.PlaceChevron, slots), under = GateDial.SlotUnderChevron(rest, chevron, slots);
        bool pass;
        string expect;
        switch (refusal ? RefusedPrefix : other ? OtherPrefix : what)
        {
            case OtherPrefix:
                pass = glyph.Kind == GateGlyphKind.Nation ? module.PlaceJack != glyph.Index : !(module.HasPeriod && module.PeriodJack.Period == glyph.Index);
                expect = $"{glyph} under mark {chevron + 1}, not the top: it is not locked";
                break;
            case RefusedPrefix:
                pass = module.PlaceJack == placeJackBefore && module.HasPeriod == periodBefore && (!periodBefore || module.PeriodJack == periodJackBefore) && lensPeak >= 0.5f;
                expect = $"the lock refused at the top mark: place kept, period unchanged, its lens lit (peak {lensPeak:0.00})";
                break;
            case "reset":
                pass = module.PlaceJack < 0 && !module.HasPeriod;
                expect = "both locks open";
                break;
            default:
                if (glyph.Kind == GateGlyphKind.Nation)
                {
                    pass = module.PlaceJack == glyph.Index;
                    expect = "PLACE locked on nation " + glyph.Index;
                }
                else
                {
                    pass = module.HasPeriod && module.PeriodJack.Period == glyph.Index && module.PlaceJack >= 0 == placeBefore;
                    expect = "PERIOD locked on era " + glyph.Index;
                }
                break;
        }
        runner.Assert("dial." + Name(step, (refusal ? "refused_" : other ? "other_" : string.Empty) + what), Owner, pass,
            $"turned {delta:0.#} deg in {frames} frames; rests at {rest:0.##} ({ring[top]} under the top mark{(chevron != GateDial.PlaceChevron ? $", {ring[under]} under mark {chevron + 1}" : string.Empty)}); place {module.PlaceJack}, period {(module.HasPeriod ? module.PeriodJack.ToString() : "-")}, state {module.State}",
            expect);
    }

    /// <summary>The first (lowest nation, then lowest era) waiting route that no dial's PERIOD cord holds: a held route is sent by its dial once it opens, and a period jack takes one dial.</summary>
    internal static bool NextCall(Switchboard board, out SwitchRoute route)
    {
        for (int d = 0; d < board.Destinations; d++)
            for (int e = 0; e < board.Periods; e++)
            {
                route = new SwitchRoute(d, e);
                if (board.Waiting(route) > 0 && board.PeriodJackHolder(route) < 0)
                    return true;
            }
        route = default;
        return false;
    }

    /// <summary>The glyph <paramref name="what"/> brings under dial <paramref name="m"/>'s top mark (with <paramref name="refusal"/>, a "callEra" is the waiting era another dial already holds, the one the lock must refuse).</summary>
    private static GateGlyph Target(SwitchboardView view, Switchboard board, int m, string what, bool refusal = false)
    {
        SwitchModule module = board.Modules[m];
        switch (what)
        {
            case "call":
                if (NextCall(board, out SwitchRoute next))
                    return new GateGlyph(GateGlyphKind.Nation, next.Destination);
                throw new InvalidOperationException("boardDial call: no call waits that no dial holds.");
            case "heldCall": // the nation of a call another dial holds: the set-up of a refusal
                for (int j = 0; j < board.Modules.Count; j++)
                    if (j != m && board.Modules[j].HasPeriod && board.Modules[j].PlaceJack >= 0)
                        return new GateGlyph(GateGlyphKind.Nation, board.Modules[j].PlaceJack);
                throw new InvalidOperationException("boardDial heldCall: no other dial holds a call.");
            case "callEra":
            case "wrongEra":
                int at = module.PlaceJack;
                if (at < 0)
                    throw new InvalidOperationException($"boardDial {what}: dial {m} has no PLACE lock.");
                for (int e = 0; e < board.Periods; e++)
                    if (board.Waiting(new SwitchRoute(at, e)) > 0 == (what == "callEra") && (what == "wrongEra" || (refusal ? board.PeriodJackHolder(new SwitchRoute(at, e)) >= 0 : board.PeriodJackHolder(new SwitchRoute(at, e)) < 0)))
                        return new GateGlyph(GateGlyphKind.Era, e);
                throw new InvalidOperationException($"boardDial {what}: no such era at nation {at}.");
            case "reset":
                return new GateGlyph(GateGlyphKind.Origin, 0);
        }
        int nation = view.NationSlot(what);
        if (nation >= 0)
            return new GateGlyph(GateGlyphKind.Nation, nation);
        string[] eras = { "ancient", "medieval", "earlymodern", "industrial", "modern" };
        int era = Array.IndexOf(eras, what.ToLowerInvariant());
        if (era < 0)
            throw new ArgumentException($"boardDial: unknown target '{what}'.");
        return new GateGlyph(GateGlyphKind.Era, era);
    }

    // ------------------------------------------------------------------ the cells

    private static IEnumerator Cells(QaRunner runner, QaStep step)
    {
        SwitchboardView view = View();
        Switchboard board = Board();
        int m = step.n;
        SwitchModule module = board.Modules[m];
        int want = step.f > 0f ? Mathf.RoundToInt(step.f) : Mathf.Max(0, module.Need - module.Cells);
        int carried = 0;
        for (int k = 0; k < want; k++)
        {
            int cell = -1;
            for (int c = 0; c < board.PowerCords && cell < 0; c++)
                if (board.PowerCordModule(c) < 0)
                    cell = c;
            if (cell < 0)
                break;
            BoardPoint from = view.CellPoint(cell, out _);
            BoardRect slot = view.GateLayout.CradleSlot(m, Mathf.Min(module.Cells, view.GateLayout.CradleSlots - 1));
            yield return Carry(runner, view.ScreenOf(from), view.ScreenOf(slot.Centre));
            carried++;
        }
        yield return QaGame.Frames(10);
        runner.Assert("cells." + Name(step, "dial" + m), Owner, carried == want && (step.f > 0f || module.Powered),
            $"{carried} cell(s) carried; dial {m}: {module.Cells} bar(s) of {module.Need}; powered {module.Powered}; rack {view.CellsInRack()}",
            step.f > 0f ? $"{want} cell(s) into the cradle" : "the bars reach the era's mark");
    }

    private static IEnumerator CellOut(QaRunner runner, QaStep step)
    {
        SwitchboardView view = View();
        Switchboard board = Board();
        int m = step.n;
        SwitchModule module = board.Modules[m];
        int cell = -1;
        for (int c = 0; c < board.PowerCords && cell < 0; c++)
            if (board.PowerCordModule(c) == m)
                cell = c;
        if (cell < 0)
            throw new InvalidOperationException($"boardCellOut: dial {m} holds no cell.");
        bool before = module.Powered;
        BoardPoint from = view.CellPoint(cell, out _);
        BoardRect rack = view.GateLayout.Rack;
        yield return Carry(runner, view.ScreenOf(from), view.ScreenOf(new BoardPoint(rack.X + rack.W - 30f, rack.Y - 40f)));
        yield return QaGame.Frames(10);
        runner.Assert("cellOut." + Name(step, "dial" + m), Owner, board.PowerCordModule(cell) < 0 && (!before || module.Cells < module.Need ? !module.Powered : module.Powered),
            $"cell {cell + 1} out; dial {m}: {module.Cells} bar(s) of {module.Need}; powered {before} -> {module.Powered}", "the cell goes home and the dial darkens at once when short of its mark");
    }

    private static IEnumerator Carry(QaRunner runner, Vector2 from, Vector2 to)
    {
        QaPath path = QaPaths.Drag(QaPathKind.Plain, from, to, new Vector2(Screen.width, Screen.height));
        yield return Fixed(runner.Input.Play(path));
        yield return QaGame.Frames(12);
    }

    // ------------------------------------------------------------------ MASTER

    /// <summary>How near the pointer MASTER's drawn handle must be while its arm is free (screen pixels).</summary>
    private const float FollowPx = 4f;

    /// <summary>How far MASTER's drawn handle may leave the slot's centre line (screen pixels).</summary>
    private const float SlotPx = 2f;

    /// <summary>A rod's half width on the plate (the sprite is 34 px wide, its axis 22 px from its left edge).</summary>
    private const float RodHalfPx = 22f;

    /// <summary>The frames of MASTER's drag (30 fps: 0.8 s).</summary>
    private const int LeverFrames = 24;

    private static IEnumerator Master(QaRunner runner, QaStep step)
    {
        SwitchboardView view = View();
        Switchboard board = Board();
        float f = step.f > 0f ? step.f : 1f;
        Vector2 At(float u) => view.ScreenOf(view.MasterAt(u));
        Vector2 pivot = view.ScreenOf(view.MasterPivot);
        Vector2 rest = At(0f), slot = (pivot - rest).normalized;
        float restLen = Vector2.Distance(rest, pivot), midLen = restLen, midGap = float.MaxValue;
        BoardRect panel = view.MasterPanel;
        bool closed = board.BreakerClosed, inPanel = true;
        string outWhere = string.Empty;
        int fires = 0, frames = 0, freeFrames = 0;
        float worstFollow = 0f, worstSlot = 0f, maxSwing = 0f, lastSwing = view.MasterSwing, worstBack = 0f;
        bool home = false;
        void Sample(bool free)
        {
            frames++;
            Vector2 drawn = view.MasterOnScreen;
            if (free)
            {
                freeFrames++;
                worstFollow = Mathf.Max(worstFollow, Vector2.Distance(drawn, runner.Input.Position));
            }
            Vector2 off = drawn - rest;
            worstSlot = Mathf.Max(worstSlot, Mathf.Abs(off.x * slot.y - off.y * slot.x));
            var (box, tops) = view.MasterParts();
            bool ok = panel.Contains(new BoardPoint(box.X, box.Y)) && panel.Contains(new BoardPoint(box.X + box.W, box.Y + box.H));
            foreach (BoardPoint top in tops)
                ok &= panel.Contains(top.Plus(-RodHalfPx, 0f)) && panel.Contains(top.Plus(RodHalfPx, 0f));
            if (!ok && inPanel)
                outWhere = $"frame {frames}: handle box ({box.X:0},{box.Y:0},{box.W:0},{box.H:0})";
            inPanel &= ok;
            float swing = view.MasterSwing;
            if (Mathf.Abs(swing - 0.5f) < midGap)
            {
                midGap = Mathf.Abs(swing - 0.5f);
                midLen = Vector2.Distance(drawn, pivot);
            }
            if (!home)
                worstBack = Mathf.Max(worstBack, lastSwing - swing);
            home |= swing >= 0.97f;
            lastSwing = swing;
            maxSwing = Mathf.Max(maxSwing, swing);
            if (!closed && board.BreakerClosed)
                fires++;
            closed = board.BreakerClosed;
        }
        yield return Fixed(Drag());
        IEnumerator Drag()
        {
            runner.Input.Set(At(0f), false);
            yield return QaGame.Frames(2);
            runner.Input.Set(At(0f), true);
            yield return null;
            for (int i = 1; i <= LeverFrames; i++)
            {
                float u = f * i / LeverFrames;
                runner.Input.Set(At(u), true);
                yield return null;
                Sample(u <= 0.5f && view.IsDragging);
            }
            runner.Input.Set(runner.Input.Position, false);
            // The board runs on real time (unscaledDeltaTime ignores captureFramerate): a fast player gives n frames in less than n / Fps s, and a thrown arm needs about 0.16 s to land.
            int settle = step.n > 0 ? step.n : 30;
            float until = Time.realtimeSinceStartup + (float)settle / SeqRecorder.Fps;
            for (int i = settle; i > 0 || Time.realtimeSinceStartup < until; i--)
            {
                yield return null;
                Sample(false);
            }
        }
        if (f >= 1f) // a full pull lands home within the op (a refused pull lands too, then springs back)
            runner.Assert("lever." + Name(step, "pull") + ".lands", Owner, home,
                $"home {home}; arm at most {maxSwing:0.00}, at the end {view.MasterSwing:0.00}; MASTER closed {fires} time(s); {frames} frame(s)", "a full pull lands MASTER home before the op ends");
        string text = step.text ?? string.Empty;
        if (string.IsNullOrEmpty(step.name) || string.IsNullOrEmpty(text))
            yield break;
        string id = "lever." + step.name;
        runner.Assert(id + ".follow", Owner, freeFrames >= LeverFrames / 3 && worstFollow <= FollowPx,
            $"{freeFrames} free frame(s), the drawn handle at most {worstFollow:0.0} px from the pointer", $"the handle under the hand within {FollowPx} px on every free frame");
        runner.Assert(id + ".slot", Owner, worstSlot <= SlotPx,
            $"{frames} frame(s), off the line ({rest.x:0},{rest.y:0}) to ({pivot.x:0},{pivot.y:0}) at most {worstSlot:0.0} px", $"the handle comes down the slot's centre line within {SlotPx} px");
        runner.Assert(id + ".panel", Owner, inPanel,
            inPanel ? $"{frames} frame(s) in ({panel.X:0},{panel.Y:0},{panel.W:0},{panel.H:0})" : outWhere + $" leaves ({panel.X:0},{panel.Y:0},{panel.W:0},{panel.H:0})", "the handle and the rods stay in the MASTER panel on every frame");
        runner.Assert(id + ".rods", Owner, midGap <= 0.1f && midLen < 0.85f * restLen,
            $"handle to pivot {restLen:0.0} px at rest, {midLen:0.0} px at mid pull (arm {0.5f - midGap:0.00} or {0.5f + midGap:0.00})", "pulled toward the viewer: the rods are shorter at mid pull than at rest");
        if (text == "through")
        {
            runner.Assert(id + ".swing", Owner, home && worstBack <= 1e-4f,
                $"home {home}, the arm's angle went back at most {worstBack:0.0000} of the arc before home", "the angle grows on every frame from the press to home");
            runner.Assert(id + ".fires", Owner, fires == 1 && board.BreakerClosed,
                $"MASTER closed {fires} time(s); breaker closed {board.BreakerClosed}; arm {view.MasterSwing:0.00}", "MASTER fires once");
        }
        else
            runner.Assert(id + ".back", Owner, fires == 0 && !board.BreakerClosed && maxSwing >= 0.4f && Mathf.Abs(view.MasterSwing) <= 0.02f,
                $"MASTER closed {fires} time(s); arm at most {maxSwing:0.00}, at the end {view.MasterSwing:0.000}", "pulled part way and let go: the arm springs back, MASTER does not fire");
    }

    // ------------------------------------------------------------------ the guidance and a wrong pull

    private static IEnumerator Cue(QaRunner runner, QaStep step)
    {
        SwitchboardView view = View();
        Board();
        int m = step.n;
        string part = (step.key ?? string.Empty).ToLowerInvariant();
        SwitchNeed expect = part switch
        {
            "ring" => SwitchNeed.Place,
            "era" => SwitchNeed.Period,
            "cells" => SwitchNeed.Cells,
            "master" => SwitchNeed.Master,
            "none" => SwitchNeed.None,
            _ => throw new ArgumentException($"boardCue: unknown part '{step.key}'."),
        };
        bool wantWrong = step.target == "wrong";
        string want = step.text ?? string.Empty;
        const float window = 2.05f; // the guidance pulses at blinkHz 0.5 (2 s a period): a window in time sees a whole period at any frame rate
        const int maxFrames = 1200;
        int frames = 0;
        float t0 = Time.unscaledTime;
        var min = new[] { 9f, 9f };
        var max = new[] { -9f, -9f };
        int textOk = 0, cueOk = 0;
        var seen = new HashSet<string>();
        while (Time.unscaledTime - t0 < window && frames < maxFrames)
        {
            yield return null;
            frames++;
            float[] lenses = view.DialLenses(m);
            float bars = 0f;
            foreach (float a in view.DialBars(m))
                bars += a;
            float[] now = { lenses[GateDial.PlaceChevron], bars };
            for (int p = 0; p < 2; p++)
            {
                min[p] = Mathf.Min(min[p], now[p]);
                max[p] = Mathf.Max(max[p], now[p]);
            }
            string text = view.DisplayText(m);
            seen.Add(text);
            if (want.Length == 0 || text == want)
                textOk++;
            if (view.Cue(m, out bool wrong) == expect && (expect == SwitchNeed.None || wrong == wantWrong))
                cueOk++;
        }
        // The ring and the era are both asked at the top mark (one selector, 2026-12-02); the display's words tell them apart.
        int asked = expect == SwitchNeed.Place || expect == SwitchNeed.Period ? 0 : expect == SwitchNeed.Cells ? 1 : -1;
        bool parts = true;
        for (int p = 0; p < 2; p++)
            parts &= p == asked ? max[p] - min[p] >= 0.15f : max[p] - min[p] <= 0.05f;
        runner.Assert("cue." + Name(step, part), Owner, textOk == frames && cueOk == frames && parts,
            $"words {textOk}/{frames} ({string.Join(" | ", seen)}); cue {cueOk}/{frames}; ranges top mark {max[0] - min[0]:0.00}, cells {max[1] - min[1]:0.00}",
            $"the display reads '{want}', the cue is {expect}{(wantWrong ? " (wrong pull)" : string.Empty)} and only the {part} part pulses");
    }

    // ------------------------------------------------------------------ the safe dial (Saleh 2026-12-02: "like a safe")

    /// <summary>The least colour distance (RGB, 0 to 1 a channel) of the selector from the ring's brass.</summary>
    private const float MarkColourDistance = 0.3f;

    /// <summary>How many times the area of every other mark the selector has at least.</summary>
    private const float MarkAreaRatio = 2f;

    private static IEnumerator Marks(QaRunner runner, QaStep step)
    {
        SwitchboardView view = View();
        Board();
        var brass = new Color(GatePaint.Brass.R, GatePaint.Brass.G, GatePaint.Brass.B);
        (float angle, float area, Color colour)[] marks = view.DialMarks(step.n);
        var selectors = new List<int>();
        var seen = new List<string>();
        for (int k = 0; k < marks.Length; k++)
        {
            Color c = marks[k].colour;
            float d = Mathf.Sqrt((c.r - brass.r) * (c.r - brass.r) + (c.g - brass.g) * (c.g - brass.g) + (c.b - brass.b) * (c.b - brass.b));
            if (d >= MarkColourDistance)
                selectors.Add(k);
            seen.Add($"{marks[k].angle:0}deg {marks[k].area:0}px2 d{d:0.00}");
        }
        bool one = selectors.Count == 1 && Mathf.Abs(GateDial.Delta(0f, marks[selectors[0]].angle)) < 0.5f;
        float ratio = float.MaxValue;
        if (selectors.Count == 1)
            for (int k = 0; k < marks.Length; k++)
                if (k != selectors[0])
                    ratio = Mathf.Min(ratio, marks[selectors[0]].area / Mathf.Max(1f, marks[k].area));
        string id = "marks." + Name(step, "dial" + step.n);
        runner.Assert(id + ".one", Owner, one, $"{selectors.Count} selector(s) of {marks.Length} marks: {string.Join("; ", seen)}",
            $"exactly one mark at least {MarkColourDistance} from the brass, at the top");
        runner.Assert(id + ".size", Owner, selectors.Count == 1 && ratio >= MarkAreaRatio, selectors.Count == 1 ? $"the selector is {ratio:0.0} times the next mark's area" : "no single selector",
            $"the selector at least {MarkAreaRatio} times every other mark's area");
        yield return null;
    }

    private static IEnumerator Selection(QaRunner runner, QaStep step)
    {
        SwitchboardView view = View();
        Switchboard board = Board();
        int m = step.n;
        SwitchModule module = board.Modules[m];
        GateGlyph[] ring = view.GateRing;
        int slots = ring.Length, place = module.PlaceJack;
        bool period = module.HasPeriod;
        float step0 = GateDial.SlotDegrees(slots), a0 = 250f;
        BoardPoint c = view.GateLayout.DialCentre(m);
        Vector2 At(float a)
        {
            float r = a * Mathf.Deg2Rad;
            return view.ScreenOf(new BoardPoint(c.X + GateBoardLayout.GlyphRadius * Mathf.Sin(r), c.Y - GateBoardLayout.GlyphRadius * Mathf.Cos(r)));
        }
        int good = 0;
        var wrong = new List<string>();
        IEnumerator Sweep()
        {
            runner.Input.Set(At(a0), false);
            yield return QaGame.Frames(2);
            runner.Input.Set(At(a0), true);
            yield return QaGame.Frames(3);
            for (int i = 1; i <= slots; i++)
            {
                for (int f = 1; f <= 6; f++)
                {
                    runner.Input.Set(At(a0 + (i - 1 + f / 6f) * step0), true);
                    yield return null;
                }
                yield return QaGame.Frames(8);
                int top = GateDial.SlotUnderChevron(view.DialTurn(m, out _), GateDial.PlaceChevron, slots);
                string want = view.GlyphName(ring[top]), shown = view.DialSelection(m);
                if (shown == want)
                    good++;
                else
                    wrong.Add($"{ring[top]}: '{shown}' for '{want}'");
            }
        }
        yield return Fixed(Sweep());
        yield return runner.Input.Tap(Key.Escape);
        yield return QaGame.Frames(3);
        runner.Input.Set(runner.Input.Position, false);
        yield return QaGame.Until(() =>
        {
            view.DialTurn(m, out bool rest);
            return rest;
        }, 3f, "the ring to rest after the sweep");
        runner.Assert("selection." + Name(step, "dial" + m), Owner, good == slots && module.PlaceJack == place && module.HasPeriod == period,
            $"{good}/{slots} detents named right{(wrong.Count > 0 ? ": " + string.Join("; ", wrong.GetRange(0, Mathf.Min(4, wrong.Count))) : string.Empty)}; place {place} -> {module.PlaceJack}, period {period} -> {module.HasPeriod}",
            "at every detent the dial names the glyph under the top mark; Esc lets go with nothing changed");
    }

    private static IEnumerator HowTo(QaRunner runner, QaStep step)
    {
        SwitchboardView view = View();
        Switchboard board = Board();
        yield return QaGame.Frames(3);
        string text = System.Text.RegularExpressions.Regex.Replace(view.HowToText, "<[^>]+>", string.Empty);
        int guided = board.GuidedModule();
        SwitchNeed need = guided >= 0 ? board.Need(guided) : SwitchNeed.None;
        int want = need == SwitchNeed.Place ? 1 : need == SwitchNeed.Period ? 2 : need == SwitchNeed.Cells ? 3 : need == SwitchNeed.Master ? 4 : 0;
        var steps = new List<int>();
        int marked = 0, markedCount = 0;
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            bool mark = line.StartsWith(">", StringComparison.Ordinal);
            if (mark)
                line = line.Substring(1).Trim();
            if (line.Length >= 2 && char.IsDigit(line[0]) && line[1] == '.')
            {
                steps.Add(line[0] - '0');
                if (mark)
                {
                    marked = line[0] - '0';
                    markedCount++;
                }
            }
        }
        string calling = NextCall(board, out SwitchRoute call) ? view.GlyphName(new GateGlyph(GateGlyphKind.Nation, call.Destination)) : string.Empty;
        bool pass = steps.Count == 4 && steps.TrueForAll(n => n >= 1 && n <= 4) && markedCount == (want > 0 ? 1 : 0) && marked == want
                    && (calling.Length == 0 || text.Contains(calling));
        runner.Assert("howto." + Name(step, "card"), Owner, pass,
            $"steps [{string.Join(",", steps)}], marked {marked} ({markedCount} mark(s)); calling '{calling}'; card: '{text.Replace("\n", " / ")}'",
            $"the card up with steps 1 to 4, step {want} marked (the guided dial needs {need}), the calling nation named");
    }

    // ------------------------------------------------------------------ Esc and right-click

    private static IEnumerator Hold(QaRunner runner, QaStep step)
    {
        SwitchboardView view = View();
        Switchboard board = Board();
        int m = step.n;
        SwitchModule module = board.Modules[m];
        GateBoardLayout layout = view.GateLayout;
        float before = view.DialTurn(m, out _);
        int place = module.PlaceJack;
        bool period = module.HasPeriod;
        BoardPoint c = layout.DialCentre(m);
        Vector2 At(float a)
        {
            float r = a * Mathf.Deg2Rad;
            return view.ScreenOf(new BoardPoint(c.X + GateBoardLayout.GlyphRadius * Mathf.Sin(r), c.Y - GateBoardLayout.GlyphRadius * Mathf.Cos(r)));
        }
        runner.Input.Set(At(250f), false);
        yield return QaGame.Frames(2);
        runner.Input.Set(At(250f), true);
        yield return QaGame.Frames(3);
        for (int i = 1; i <= 10; i++)
        {
            runner.Input.Set(At(250f + 40f * i / 10f), true);
            yield return null;
        }
        yield return QaGame.Frames(3);
        bool held = view.IsDragging;
        string key = step.key ?? "Escape";
        if (string.Equals(key, "RightClick", StringComparison.OrdinalIgnoreCase))
        {
            Vector2 at = At(290f);
            InputSystem.QueueStateEvent(runner.Input.Mouse, new MouseState { position = at }.WithButton(MouseButton.Left).WithButton(MouseButton.Right));
            yield return QaGame.Frames(2);
            runner.Input.Set(at, true);
            yield return null;
        }
        else
            yield return runner.Input.Tap((Key)Enum.Parse(typeof(Key), key, true));
        yield return QaGame.Frames(3);
        runner.Input.Set(At(290f), false);
        yield return QaGame.Until(() =>
        {
            view.DialTurn(m, out bool rest);
            return rest;
        }, 3f, "the ring to rest after the let-go");
        yield return QaGame.Frames(3);
        float after = view.DialTurn(m, out bool resting);
        bool pass = held && resting && Mathf.Abs(GateDial.Delta(GateDial.Wrap360(before), GateDial.Wrap360(after))) < 0.5f
                    && module.PlaceJack == place && module.HasPeriod == period && view.Turned;
        runner.Assert("hold." + Name(step, key), Owner, pass,
            $"held {held}; ring {before:0.##} -> {after:0.##} (resting {resting}); place {place} -> {module.PlaceJack}; period {period} -> {module.HasPeriod}; turned {view.Turned}",
            "the key lets go of the ring with nothing changed; the board stays turned to");
    }

    /// <summary>A right-click where the pointer is (a press and a release of the right button).</summary>
    private static IEnumerator RightClick(QaRunner runner)
    {
        Vector2 at = runner.Input.Position;
        InputSystem.QueueStateEvent(runner.Input.Mouse, new MouseState { position = at }.WithButton(MouseButton.Right));
        yield return QaGame.Frames(2);
        runner.Input.Set(at, false);
        yield return QaGame.Frames(20);
    }

    private static IEnumerator Cheat(QaRunner runner, QaStep step)
    {
        string line = View().AddTestCalls();
        runner.Assert("cheat." + Name(step, "calls"), Owner, line.StartsWith("Switchboard: 3 test calls", StringComparison.Ordinal), line, "the cheat's three calls");
        yield return QaGame.Frames(5);
    }

    // ------------------------------------------------------------------ conditions

    private static IEnumerator Wait(QaRunner runner, QaStep step)
    {
        string text = step.text ?? string.Empty;
        yield return QaGame.Until(() => Holds(text, out _), step.f > 0f ? step.f : 30f, "the board: " + text);
    }

    private static IEnumerator AssertOp(QaRunner runner, QaStep step)
    {
        bool pass = Holds(step.text ?? string.Empty, out string measured);
        runner.Assert("board." + Name(step, step.text), Owner, pass, measured, step.text);
        yield return null;
    }

    /// <summary>True when no Destination field of the traveller at the desk prints an era ("Place (Era)"); progression-29: the player finds the era.</summary>
    private static bool PaperNoEra(out string measured)
    {
        CaseInstance inst = GameManager.Current != null ? GameManager.Current.ActiveCase : null;
        var values = new List<string>();
        if (inst != null)
            foreach (DocumentInstance d in inst.documents)
                foreach (DocumentField f in d.fields)
                    if (f.category == ClueCategory.Destination)
                        values.Add(f.value);
        measured = values.Count == 0 ? "no Destination field" : string.Join(" | ", values);
        return values.Count > 0 && values.TrueForAll(v => v != null && !v.EndsWith(")", StringComparison.Ordinal));
    }

    /// <summary>True when <paramref name="text"/> holds on the board now (the conditions of boardWait and boardAssert).</summary>
    private static bool Holds(string text, out string measured)
    {
        SwitchboardView view = View();
        Switchboard board = Board();
        string t = text.Trim();
        int colon = t.IndexOf(':');
        if (colon > 0)
        {
            string what = t.Substring(0, colon);
            SwitchModule m = board.Modules[int.Parse(t.Substring(colon + 1), CultureInfo.InvariantCulture)];
            measured = $"dial {m.Index}: {m.State}, place {m.PlaceJack}, period {(m.HasPeriod ? m.PeriodJack.ToString() : "-")}, bars {m.Cells}/{m.Need}, calibration left {m.CalibrationLeft:0.0}, sent {m.Sent}";
            switch (what)
            {
                case "open": return m.State == SwitchModuleState.Open;
                case "secretroute": return view.IsSecret(m.Index);
                case "committed": return m.State == SwitchModuleState.Committed;
                case "blown": return m.State == SwitchModuleState.Blown;
                case "place": return m.PlaceJack >= 0;
                case "period": return m.HasPeriod;
                case "powered": return m.Powered;
                case "unpowered": return !m.Powered;
                case "secret": return m.State == SwitchModuleState.Open && view.SecretNoted(m.Index);
                default: throw new ArgumentException($"Unknown board condition '{text}'.");
            }
        }
        int inService = 0;
        foreach (SwitchModule m in board.Modules)
            if (m.State != SwitchModuleState.Closed)
                inService++;
        measured = $"sent {_sent}, waiting {board.WaitingTotal}, in service {inService}, cells {board.PowerCords}, rack {view.CellsInRack()}, turned {view.Turned}, open {view.IsOpen}";
        switch (t)
        {
            case "turned": return view.Turned;
            case "closed": return !view.IsOpen;
            case "hidden": return view.Hidden;
            case "paperNoEra": return PaperNoEra(out measured);
        }
        foreach (string op in new[] { ">=", "==" })
        {
            int at = t.IndexOf(op, StringComparison.Ordinal);
            if (at <= 0)
                continue;
            string name = t.Substring(0, at);
            int k = int.Parse(t.Substring(at + 2), CultureInfo.InvariantCulture);
            int v = name switch
            {
                "sent" => _sent,
                "calls" => board.WaitingTotal,
                "inService" => inService,
                "cells" => board.PowerCords,
                "rack" => view.CellsInRack(),
                _ => throw new ArgumentException($"Unknown board count '{name}'."),
            };
            return op == ">=" ? v >= k : v == k;
        }
        throw new ArgumentException($"Unknown board condition '{text}'.");
    }

    /// <summary>The desk HUD's parts boardHud probes (the tutorial card, the STAMPS tab): their scene paths.</summary>
    private static readonly string[] HudProbes = { "OfficeOverlayCanvas/GuidePrompt/Plate", "OfficeOverlayCanvas/StampBar/Tab" };

    /// <summary>The most a band's luma (0 to 255) may vary over the probes and still be the flat matte (a HUD card or tab through it varied about 40).</summary>
    private const float HudSpread = 10f;

    private static IEnumerator Hud(QaRunner runner, QaStep step)
    {
        yield return new WaitForEndOfFrame();
        Rect plate = View().PlateOnScreen();
        Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
        int seen = 0, probes = 0;
        float lo = float.MaxValue, hi = float.MinValue;
        try
        {
            foreach (string path in HudProbes)
            {
                Rect? r = QaGame.ScreenRect(Find(path));
                if (r == null)
                    continue; // not shown at all: nothing of it can show through
                probes++;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(r.Value.xMin)), x1 = Mathf.Min(shot.width, Mathf.CeilToInt(r.Value.xMax));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(r.Value.yMin)), y1 = Mathf.Min(shot.height, Mathf.CeilToInt(r.Value.yMax));
                for (int y = y0; y < y1; y += 2)
                    for (int x = x0; x < x1; x += 2)
                    {
                        if (plate.Contains(new Vector2(x + 0.5f, y + 0.5f)))
                            continue;
                        Color c = shot.GetPixel(x, y);
                        float luma = 255f * (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b);
                        lo = Mathf.Min(lo, luma);
                        hi = Mathf.Max(hi, luma);
                        seen++;
                    }
            }
        }
        finally
        {
            UnityEngine.Object.Destroy(shot);
        }
        float spread = seen > 0 ? hi - lo : 0f;
        string measured = seen > 0
            ? $"{probes} HUD probes, {seen} band pixels at {Screen.width}x{Screen.height}, luma {lo:0.0} to {hi:0.0} (spread {spread:0.0}); plate {plate.xMin:0},{plate.yMin:0} to {plate.xMax:0},{plate.yMax:0}"
            : $"{probes} HUD probes shown, no band pixel under them at {Screen.width}x{Screen.height}";
        // The sweep 2 pads (2026-11-28) paint the plate's own wood over the 5:4 bars, so there the bands are not flat: the opaque matte under the drawn pads is the proof.
        bool closed = View().BandsClosed;
        runner.Assert("board." + Name(step, "aspect.hudHidden"), Owner, spread <= HudSpread || closed, measured + (closed ? "; matte opaque, pads drawn" : string.Empty), $"luma spread <= {HudSpread:0} (flat matte), or the pads drawn over an opaque matte");
    }

    /// <summary>The least a band's luma (0 to 255) must vary to be wood and not the flat matte (the wood's grain varies about 30; the matte under 10).</summary>
    private const float WoodSpread = 20f;

    private static IEnumerator Cover(QaRunner runner, QaStep step)
    {
        SwitchboardView view = View();
        if (step.text == "turning")
        {
            for (int i = 0; i < 120 && !(view.TurnT >= 0.35f && view.TurnT <= 0.85f); i++)
                yield return null;
            float t = view.TurnT, alpha = view.CoverAlpha;
            runner.Assert("board." + Name(step, "aspect.turning"), Owner, t >= 0.35f && t <= 0.85f && alpha >= 0.99f,
                          $"turn {t:0.00} done, matte cover {alpha:0.00} at {Screen.width}x{Screen.height}", "turn 0.35 to 0.85 done with the matte cover at least 0.99 (no desk beside the plate)");
            yield break;
        }
        yield return new WaitForEndOfFrame();
        float gap = view.WoodGap();
        Rect plate = view.PlateOnScreen();
        Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
        float lo = float.MaxValue, hi = float.MinValue;
        int seen = 0;
        try
        {
            for (int y = 0; y < shot.height; y += 4)
                for (int x = 0; x < shot.width; x += 4)
                {
                    if (plate.Contains(new Vector2(x + 0.5f, y + 0.5f)))
                        continue;
                    Color c = shot.GetPixel(x, y);
                    float luma = 255f * (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b);
                    lo = Mathf.Min(lo, luma);
                    hi = Mathf.Max(hi, luma);
                    seen++;
                }
        }
        finally
        {
            UnityEngine.Object.Destroy(shot);
        }
        float spread = seen >= 200 ? hi - lo : float.MaxValue; // under 200 pixels is a rounding sliver, not a band
        runner.Assert("board." + Name(step, "aspect.wood"), Owner, gap <= 1f && spread >= WoodSpread,
                      $"gap {gap:0.0} px at {Screen.width}x{Screen.height}; {seen} band pixels, luma spread {(seen >= 200 ? spread.ToString("0.0") : "no band")}; plate {plate.xMin:0},{plate.yMin:0} to {plate.xMax:0},{plate.yMax:0}",
                      $"gap at most 1 px and band luma spread at least {WoodSpread:0} (wood, not flat matte)");
    }

    /// <summary>The loaded object at <paramref name="path"/>, or null when the scene has none (an office without that HUD part).</summary>
    private static GameObject Find(string path)
    {
        try
        {
            return QaGame.GameObjectAt(path);
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    // ------------------------------------------------------------------ the frame log

    private static IEnumerator Log(QaRunner runner, QaStep step)
    {
        if (step.n == 0)
        {
            _logging = false;
            yield return null;
            _log?.Dispose();
            _log = null;
            yield break;
        }
        _log?.Dispose();
        _log = new StreamWriter(Path.Combine(runner.OutDir, "board_" + Name(step, "dial") + ".tsv"));
        _log.WriteLine("frame\ttime\tdial\tstate\tturn\tlenses\tbars\tneed\tleft\tsent");
        _logging = true;
        runner.StartCoroutine(Sample());
        yield return null;
    }

    private static IEnumerator Sample()
    {
        while (_logging && _log != null)
        {
            yield return new WaitForEndOfFrame();
            SwitchboardView view = SwitchboardView.Current;
            Switchboard board = view != null ? view.Board : null;
            if (board == null || _log == null)
                continue;
            for (int m = 0; m < Math.Min(GateBoardLayout.BigDials, board.Modules.Count); m++)
            {
                SwitchModule module = board.Modules[m];
                if (module.State == SwitchModuleState.Closed)
                    continue;
                float turn = view.DialTurn(m, out _);
                var lenses = new StringBuilder();
                foreach (float a in view.DialLenses(m))
                    lenses.Append(a.ToString("0.00", CultureInfo.InvariantCulture)).Append(',');
                _log.WriteLine(string.Join("\t", Time.frameCount, Time.unscaledTime.ToString("0.000", CultureInfo.InvariantCulture), m, module.State,
                    turn.ToString("0.000", CultureInfo.InvariantCulture), lenses.ToString().TrimEnd(','), module.Cells, module.Need,
                    module.CalibrationLeft.ToString("0.000", CultureInfo.InvariantCulture), _sent));
            }
        }
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>Plays <paramref name="body"/> at the fixed 30 fps game step (as the rig's drags do), the capture rate put back after.</summary>
    private static IEnumerator Fixed(IEnumerator body)
    {
        int was = Time.captureFramerate;
        bool set = was != SeqRecorder.Fps;
        if (set)
            Time.captureFramerate = SeqRecorder.Fps;
        try
        {
            while (body.MoveNext())
                yield return body.Current;
        }
        finally
        {
            if (set)
                Time.captureFramerate = was;
        }
    }

    private static string Name(QaStep step, string fallback) => string.IsNullOrEmpty(step.name) ? (fallback ?? "step").Replace(' ', '_') : step.name;
}
#endif
