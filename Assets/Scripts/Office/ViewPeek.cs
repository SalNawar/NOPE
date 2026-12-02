using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The view peek (Saleh 2026-12-03: "moving between views still annoying I should be able to move the mouse to peak to
/// a view &gt; if in inspect mode I can imediatly inspect , if in normal mode I can clic to switch to that view"). The
/// pointer rests at the desk view's top edge: the camera leans up toward the office view (the traveller's face); at the
/// office view's bottom edge: it leans down toward the desk view. ViewPeekRules holds the rule (the edge map, the dwell,
/// the hold line, the blockers); this applies it each frame. The lean is a ViewPeekLean on the home camera, eased with
/// no overshoot (a cut when motion is still) and tagged as a view key for the QA camera logger. In inspect mode a click
/// acts where it lands: the face picks from the desk view, and a peek down from the office view opens the papers for a
/// pick (DeskView.PapersOpen). In normal mode a click (a press and release in place, not on the overlay's UI) commits the
/// view change, as the Back control or a click on the desk does. Every other way to change view stays. DeskView.Bind
/// attaches it.
/// </summary>
public sealed class ViewPeek : MonoBehaviour
{
    /// <summary>A press that moves farther than this (px) before its release is a drag, not a click.</summary>
    private const float ClickSlop = 10f;

    /// <summary>How long each tag of a moving lean covers (real seconds); it is renewed each frame the lean moves.</summary>
    private const float TagSeconds = 0.25f;

    private DeskView _view;
    private CinemachineCamera _office, _desk;
    private ViewPeekLean _officeLean, _deskLean;
    private OfficeControls _controls;
    private DeskController _papers;
    private PeekState _state;
    private ViewPeekLean _home;
    private float _from, _to, _t;
    private bool _pressed;
    private Vector2 _pressAt;
    private readonly List<RaycastResult> _hits = new List<RaycastResult>();

    /// <summary>True while a peek down from the office view in inspect mode shows the papers: they open for a pick (DeskView.PapersOpen).</summary>
    public static bool PapersShown { get; private set; }

    /// <summary>The view the camera leans toward now (None: it rests).</summary>
    public PeekTo Target => _state.Target;

    /// <summary>The home camera's lean now (0 at rest, ViewPeekRules.Depth at a full peek).</summary>
    public float Weight => _home != null ? _home.Weight : 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => PapersShown = false;

    /// <summary>Gives the reading view's object the peek over <paramref name="office"/> and <paramref name="desk"/> (idempotent: a rebind keeps the state).</summary>
    public static void Attach(DeskView view, CinemachineCamera office, CinemachineCamera desk)
    {
        if (view == null || office == null || desk == null)
            return;
        if (!view.TryGetComponent(out ViewPeek peek))
            peek = view.gameObject.AddComponent<ViewPeek>();
        peek._view = view;
        peek._office = office;
        peek._desk = desk;
        peek._officeLean = LeanOn(office, desk);
        peek._deskLean = LeanOn(desk, office);
    }

    private static ViewPeekLean LeanOn(CinemachineCamera cam, CinemachineCamera toward)
    {
        if (!cam.TryGetComponent(out ViewPeekLean lean))
            lean = cam.gameObject.AddComponent<ViewPeekLean>();
        lean.Toward = toward;
        return lean;
    }

    private void OnDestroy() => SetPapersShown(false, false);

    private void Update()
    {
        if (_view == null || _officeLean == null || _deskLean == null)
            return;
        if (_controls == null)
            _controls = FindAnyObjectByType<OfficeControls>();
        Mouse mouse = Mouse.current;
        if (_controls == null || mouse == null || Screen.height <= 0)
            return;

        ControlState s = _controls.State();
        Vector2 pointer = mouse.position.ReadValue();
        float dt = UiMotion.Delta(Time.unscaledDeltaTime);
        PeekTo was = _state.Target;
        _state = ViewPeekRules.Step(_state, s, InputGate.Blocked, _view.ToggleLive, DeskView.MoveSecondsLeft > 0f, pointer.y / Screen.height, dt);
        Click(mouse, pointer, s);
        Lean(was, dt);
        SetPapersShown(_state.Target == PeekTo.Desk && s.Inspecting, s.Inspecting);
    }

    /// <summary>In normal mode a click during a peek (pressed and released in place, not on the overlay's UI) commits the view: up to the office view, or down to the desk view.</summary>
    private void Click(Mouse mouse, Vector2 pointer, ControlState s)
    {
        if (mouse.leftButton.wasPressedThisFrame)
        {
            _pressed = ViewPeekRules.Commits(_state.Target, s) && !OverUi(pointer);
            _pressAt = pointer;
        }
        if (!mouse.leftButton.wasReleasedThisFrame || !_pressed)
            return;
        _pressed = false;
        if (!ViewPeekRules.Commits(_state.Target, s) || s.Dragging || (pointer - _pressAt).magnitude > ClickSlop)
            return;
        if (_state.Target == PeekTo.Office)
            _view.Return();
        else
            _view.ClickIn();
    }

    /// <summary>Eases the home camera's lean toward the target; the other camera keeps its lean while the brain still blends out of it (the view change starts where the peek was), then lets it go.</summary>
    private void Lean(PeekTo was, float dt)
    {
        ViewPeekLean home = _view.IsOn ? _deskLean : _officeLean;
        ViewPeekLean other = home == _deskLean ? _officeLean : _deskLean;
        if (other.Weight > 0f && !CinemachineCore.IsLive(other == _deskLean ? _desk : _office))
            other.Weight = 0f;
        float to = ViewPeekRules.Depth(_state.Target);
        if (home != _home || _state.Target != was || !Mathf.Approximately(to, _to))
        {
            _home = home;
            _from = home.Weight;
            _to = to;
            _t = 0f;
        }
        _t += dt;
        float weight = ViewPeekRules.Ease(_from, _to, _t, UiMotion.Amount.Still ? 0f : ViewPeekRules.EaseSeconds);
        if (weight != home.Weight)
            QaSignals.TagCamera(CameraMoveCause.ViewKey, TagSeconds); // renewed each moving frame: the logger counts real seconds, the ease the game's
        home.Weight = weight;
    }

    /// <summary>Opens the papers for a pick while a peek down in inspect mode shows them, and tells the desk (its tint and its pick follow DeskView.PapersOpen).</summary>
    private void SetPapersShown(bool shown, bool inspecting)
    {
        if (shown == PapersShown)
            return;
        PapersShown = shown;
        if (_papers == null)
            _papers = FindAnyObjectByType<DeskController>();
        if (_papers != null)
            _papers.SetInspecting(inspecting && DeskView.PapersOpen);
    }

    /// <summary>True when the first thing under the pointer is on the overlay's UI (its own click acts there).</summary>
    private bool OverUi(Vector2 pointer)
    {
        EventSystem events = EventSystem.current;
        if (events == null)
            return false;
        _hits.Clear();
        events.RaycastAll(new PointerEventData(events) { position = pointer }, _hits);
        return _hits.Count > 0 && _hits[0].module is GraphicRaycaster;
    }
}
