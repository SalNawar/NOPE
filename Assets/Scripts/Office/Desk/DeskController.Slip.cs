using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The citation slip on the desk (D15; Saleh: "think of a traffic violation",
/// "no extra confirm steps"): a wrong call prints a slip from the counter's edge
/// (<see cref="PrintSlip"/>); it lies on the desk like any paper, is moved and
/// read like one, takes no button and holds nothing: the next traveller is called
/// at once. It stacks with the case papers (its own id), is rigid like them, and
/// leaves with the papers of the case after the one that earned it.
/// Part of <see cref="DeskController"/>.
/// </summary>
public sealed partial class DeskController
{
    /// <summary>The slip's id in the stack (the rulebook's is -1; no case paper has a negative one).</summary>
    private const int SlipId = -2;

    /// <summary>The slip on the desk, or null.</summary>
    private DeskDocument _slip;

    /// <summary>The slip takes input (BoothRules.PropsLive: in the reading or office view with the PC and the wheel shut), with or without a traveller: it outlasts the case that earned it.</summary>
    private bool _slipLive = true;

    /// <summary>Lets the slip take input or not (BoothCoordinator).</summary>
    public void SetSlipLive(bool live)
    {
        _slipLive = live;
        if (_slip != null)
            ApplyLive(_slip);
    }

    /// <summary>True while the slip is held by a drag (it lifts above the whole stack).</summary>
    private bool _slipHeld;

    /// <summary>How many cases began (BeginCase), and the count when the slip printed: the slip leaves at the end of a later case.</summary>
    private int _caseNo, _slipCaseNo;

    /// <summary>Prints the slip: a paper from the hand-over point slides onto the desk (the paper's own slide, eased) with the slip's print sound, and lands with its slap. A slip already on the desk is replaced. Nothing without a desk.</summary>
    public void PrintSlip(string title, string reason, string detail, string consequence)
    {
        if (!IsReachable || paperTemplate == null)
            return;
        RemoveSlip(false);
        Sounds.Play(SoundCues.CitationPrint);
        DeskDocument paper = TakeSpare();
        paper.transform.SetPositionAndRotation(handOverPoint.position, Upright);
        paper.gameObject.SetActive(true);
        FormSpec spec = CitationSlip.SpecOf(title, reason, detail, consequence);
        var doc = new CaseDocument { name = title, englishName = title, fields = new DocumentField[0], handOver = DocumentHandOver.OnArrival, formNumber = CitationSlip.Number };
        paper.Bind(SlipId, doc, new DocumentForm(spec, FormData.Page(spec, string.Empty, string.Empty)), config);
        paper.ShowPhoto(null, _art, config.travellerTint);
        paper.SetZone(DeskZone.Desk, true);
        paper.SetInspecting(false);

        DeskDraggable drag = paper.Drag;
        drag.Init(surface);
        drag.DragBegan += SlipDragBegan;
        drag.DragEnded += SlipDragEnded;
        drag.DragCancelled += SlipDragCancelled;
        drag.Bound = at => PaperBound(paper, at);
        paper.Clicked += SlipClicked;

        _slip = paper;
        _slipCaseNo = _caseNo;
        _stack.Add(SlipId);
        ApplyStack();

        // It lands on the desk beside the counter's last spot, then rests where the resolver lets it (off the machines and the props).
        Vector3 target = counter != null ? counter.Spot(config.counterSpots - 1) - RestForward * paper.ZoneSize.y * 0.75f : surface.transform.position;
        target = Rest(paper, target, false);
        Vector3 from = paper.CarriedFrom;
        paper.Carry(Way(from, target, Grow(paper)), paper.transform.rotation, config.handOverSeconds, () =>
        {
            ApplyLive(paper);
            paper.Land();
            Sounds.Play(SoundCues.CitationLand);
        });
        ApplyLive(paper);
    }

    /// <summary>The slip goes: slid back to the hand-over point and destroyed (<paramref name="slide"/>), or at once.</summary>
    private void RemoveSlip(bool slide)
    {
        DeskDocument leaving = _slip;
        if (leaving == null)
            return;
        _slip = null;
        _slipHeld = false;
        _stack.Remove(SlipId);
        _ranks.Remove(SlipId);
        leaving.Clicked -= SlipClicked;
        leaving.SetLive(false, false, false);
        if (slide)
            leaving.Carry(Way(leaving.CarriedFrom, handOverPoint.position, Grow(leaving)), leaving.transform.rotation, config.paperSlideSeconds, () => Destroy(leaving.gameObject));
        else
            Destroy(leaving.gameObject);
    }

    /// <summary>A case's papers go back (SendBack): the slip of an earlier case goes with them; the slip of this case stays (it is printed as the case ends or just after).</summary>
    private void SlipLeavesWithPapers()
    {
        if (_slip != null && _slipCaseNo < _caseNo)
            RemoveSlip(true);
    }

    /// <summary>The slip is picked up: it lifts above the stack and the folder, as a paper does.</summary>
    private void SlipDragBegan(DeskDraggable drag)
    {
        _slipHeld = true;
        _held.PickUp();
        _stack.BringToFront(SlipId);
        ApplyStack();
    }

    /// <summary>The slip is let go: it rests where it was let go (DropResolver moves it only off what it may not lie over) and takes the top of the stack. It is read in the desk view by the lift, as a paper is.</summary>
    private void SlipDragEnded(DeskDraggable drag, Vector3 released)
    {
        _slipHeld = false;
        _stack.BringToFront(SlipId);
        Vector3 at = _slip.SettledRoot;
        LayDown(_slip, Rest(_slip, at, false), at);
        ApplyStack(SlipId);
    }

    /// <summary>A right-click or Esc mid-drag: the slip slides back to where it was picked up.</summary>
    private void SlipDragCancelled(DeskDraggable drag)
    {
        _slipHeld = false;
        if (_slip == null)
            return;
        MoveTo(_slip, Rest(_slip, drag.PickUpPosition, false));
        ApplyStack(SlipId);
    }

    /// <summary>A click on the slip brings it to the top (D81: and takes the camera to the desk view where the lift reads it), as a click on a paper does.</summary>
    private void SlipClicked(DeskDocument paper, int slot)
    {
        _stack.BringToFront(SlipId);
        ApplyStack();
        if (deskView != null)
            deskView.ClickIn();
    }

    /// <summary>The slip's lift in the stack: over the whole stack while held, else its place in it (<paramref name="lifts"/>), instantly unless it was just let go (<paramref name="settling"/>).</summary>
    private void ApplySlipLift(float[] lifts, float top, int settling)
    {
        if (_slip == null)
            return;
        _slip.SetLift(_slipHeld ? top + _slip.Thickness + config.dragLift : LiftOf(SlipId, lifts), settling != SlipId);
        int rank = _stack.IndexOf(SlipId);
        if (!_ranks.TryGetValue(SlipId, out int was) || was != rank)
        {
            _ranks[SlipId] = rank;
            DeskEvents.RaiseStackChanged(_slip, rank);
        }
    }

    /// <summary>The slip's footprint joins the resting things (Resting): the desk's sliders stop short of it.</summary>
    private void SlipResting(List<DeskRect> into)
    {
        if (_slip == null || !_slip.isActiveAndEnabled || _slipHeld)
            return;
        DeskFrame frame = DeskLayout.Frame;
        _slip.RestCorners(_slip.transform.position, _restingCorners);
        into.Add(FrameRect(frame, _restingCorners, 4));
    }
}
