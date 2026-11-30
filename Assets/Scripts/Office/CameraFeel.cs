using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// The office cameras' feel through Cinemachine (Saleh 2026-10-07: the
/// camera through Cinemachine, built on the reading view's cameras, no second
/// camera system): DeskView.Bind attaches it with the art office's camera and
/// the reading camera. Both breathe at idle (a CinemachineBasicMultiChannelPerlin
/// with MotionTuningSO.breathingNoise, very subtle: breathingAmplitude /
/// breathingFrequency) only while the player turned the camera sway on, and
/// both listen for impulses (a CinemachineImpulseListener each).
/// <para>
/// A shake is a moment of the game feel's shake table (CameraShakeTable,
/// GAME_FEEL_BIBLE §1.3; CAM owns every shake cell), and nothing else shakes:
/// the row sets the size (its cap in pixels at 1080p less headroom, at the
/// depth of the nearest paper corner, so the papers never move more than the
/// cap), the length and the direction (a stamp bumps down, a breach
/// rumbles), on unscaled time so a hit-stop never freezes it; each shake is
/// tagged for the QA camera logger as an impulse with its cap. The calls
/// that predate the table are read by their knobs (CameraShakeTable.TryLegacy).
/// </para>
/// <para>
/// As the reading view comes in, its lens pushes in softly to the solved
/// reading pose (DeskView.ReadingFov: it starts readingPushIn wider and
/// narrows on the Heavy spring), tagged with the view's cause while it moves.
/// On top of it, DESK-HOMES' D6 framing focus (Focus: the removed FramingFocus picked the
/// machine; CAM.md's hand-off, one lens writer) narrows the reading view a
/// little more from that rest lens, push-in and focus together never past
/// their cap of the lens the view entered at, and turns it a little toward
/// the machine (a CinemachineRecomposer on the reading camera, applied after
/// its body so the impulses still add on top), on the same spring, each move
/// tagged SlideInFocus; it is refused out of the reading view and when
/// motion is still. Nothing calls Focus since V2 (2026-11-30: the desk
/// view's camera never moves for the pointer, overruling D6); the focus half
/// stays until the owner agrees to delete it.
/// The Motion intensity scales every amplitude, live; Reduced Motion and no
/// intensity (MotionAmount.Still) turn the breathing, the impulses, the
/// push-in and the focus off, live.
/// </para>
/// </summary>
public sealed class CameraFeel : MonoBehaviour, IMotionTick
{
    /// <summary>How long each re-tag of a moving push-in covers (unscaled seconds): it is renewed before it runs out while the spring moves.</summary>
    private const float PushTagSeconds = 0.25f;

    private static CameraFeel _current;

    private CinemachineCamera _office, _desk;
    private CinemachineImpulseSource _source;
    private CinemachineRecomposer _turn;
    private DeskView _view;
    private Spring _push, _focus, _pan, _tilt;
    private float _pushIn, _focusCap;
    private float _taggedUntil, _focusTaggedUntil;

    /// <summary>
    /// Gives the reading view's object the cameras' feel: the impulse source,
    /// a listener and the breathing noise on <paramref name="office"/> and
    /// <paramref name="desk"/>, and the push-in while <paramref name="view"/>
    /// is on. Idempotent: a rebind (the screen's aspect changed) re-reads the
    /// reading lens and keeps the push where it is.
    /// </summary>
    public static void Attach(DeskView view, CinemachineCamera office, CinemachineCamera desk)
    {
        if (view == null || desk == null)
            return;
        if (!view.TryGetComponent(out CameraFeel feel))
            feel = view.gameObject.AddComponent<CameraFeel>();
        feel.Bind(view, office, desk);
    }

    /// <summary>
    /// A shake asked for the way the callers that predate the shake table do
    /// (a force over seconds, a rumble when <paramref name="rumble"/>, built
    /// from MotionKnobs): the table moment its knobs name is drawn
    /// (CameraShakeTable.TryLegacy: the stamp, the DETAIN press, the CITED
    /// slam, the breach); any other call does not shake (§1.3's "Everything
    /// else: 0": the approval's hand-back, the chip reader, the citation's
    /// shake at the verdict).
    /// </summary>
    public static void Shake(float force, float seconds, bool rumble)
    {
        MotionKnobs k = UiMotion.Knobs;
        var knobs = new CameraShakeKnobs(k.shakeStamp, k.shakeStampSeconds, k.shakeBreach, k.shakeBreachSeconds, k.detainHit, k.citedHit);
        if (CameraShakeTable.TryLegacy(force, seconds, rumble, knobs, out CameraShakeMoment moment))
            Shake(moment);
    }

    /// <summary>
    /// The shake table's <paramref name="moment"/>: its row's length,
    /// direction and size (its cap less headroom, at the live camera's lens
    /// and the depth of the nearest paper corner), scaled by the Motion
    /// intensity and tagged as an impulse with its cap for the QA camera
    /// logger; none when motion is still (Reduced Motion or no intensity) or
    /// without the office's cameras.
    /// </summary>
    public static void Shake(CameraShakeMoment moment)
    {
        MotionAmount amount = UiMotion.Amount;
        if (_current == null || _current._source == null || amount.Still)
            return;
        CameraShakeRow row = CameraShakeTable.Row(moment);
        Camera live = Camera.main;
        float fov = live != null ? live.fieldOfView : _current._office != null ? _current._office.Lens.FieldOfView : 60f;
        float velocity = CameraShakeTable.Velocity(row, amount.Share, fov, WorkDepth(live));
        CinemachineImpulseDefinition definition = _current._source.ImpulseDefinition;
        definition.ImpulseShape = row.Rumble ? CinemachineImpulseDefinition.ImpulseShapes.Rumble : CinemachineImpulseDefinition.ImpulseShapes.Bump;
        definition.ImpulseDuration = Mathf.Max(0.01f, row.Seconds);
        CinemachineImpulseManager.Instance.IgnoreTimeScale = true;
        QaSignals.TagCamera(CameraMoveCause.Impulse, row.Seconds, row.CapPx);
        _current._source.GenerateImpulseWithVelocity(new Vector3(row.X, row.Y, 0f) * velocity);
    }

    /// <summary>
    /// DESK-HOMES' D6 framing focus (DESK-HOMES P3; CAM.md's hand-off: a
    /// second push target next to the reading push-in, one lens writer): the
    /// reading view narrows from its rest lens (DeskView.ReadingFov) by
    /// <paramref name="share"/> of the lens it entered at (the rest lens plus
    /// the push-in), push-in and focus together never past
    /// <paramref name="cap"/> of it (SlideFocus.Narrowing, SlideFocus.Total),
    /// and turns toward <paramref name="aim"/> (shares of the frame from its
    /// centre, x right, y up: SlideFocus.Turn), on the push-in's spring, each
    /// move tagged SlideInFocus for the QA camera logger. Refused (let go) out
    /// of the reading view and when motion is still; the removed FramingFocus also
    /// refuses it while anything is held and while a blend runs. The caller
    /// scales the share by the Motion intensity. Nothing without the office's
    /// cameras.
    /// </summary>
    public static void Focus(float share, Vector2 aim, float cap)
    {
        if (_current != null)
            _current.SetFocus(share, aim, cap);
    }

    /// <summary>The D6 framing focus lets go: the narrowing and the turn ease back out (tagged SlideInFocus while they move).</summary>
    public static void ReleaseFocus()
    {
        if (_current != null)
            _current.SetFocus(0f, Vector2.zero, _current._focusCap);
    }

    /// <summary>How far ahead of <paramref name="live"/> the nearest corner of the paper mat lies (where the eye is: the papers), at most the QA logger's reference depth; the reference depth without a bound desk or camera.</summary>
    private static float WorkDepth(Camera live)
    {
        if (live == null || !DeskLayout.Bound)
            return CameraShakeTable.ReferenceDepth;
        DeskFrame frame = DeskLayout.Frame;
        DeskRect mat = DeskLayout.Mat.Rect;
        Transform t = live.transform;
        float nearest = CameraShakeTable.ReferenceDepth;
        for (int corner = 0; corner < 4; corner++)
        {
            (float x, float y) = mat.PointAt(corner % 2, corner / 2);
            float depth = Vector3.Dot(frame.Point(new Vector2(x, y)) - t.position, t.forward);
            if (depth > 0.01f)
                nearest = Mathf.Min(nearest, depth);
        }
        return nearest;
    }

    private void Bind(DeskView view, CinemachineCamera office, CinemachineCamera desk)
    {
        _current = this;
        bool rebind = _view == view && _desk == desk;
        if (_view != view)
        {
            if (_view != null)
                _view.Changed -= HandleViewChanged;
            _view = view;
            _view.Changed += HandleViewChanged;
        }
        _office = office;
        _desk = desk;
        if (!rebind)
        {
            _push = Spring.At(0f);
            _pushIn = 0f;
            _focus = Spring.At(0f);
            _pan = Spring.At(0f);
            _tilt = Spring.At(0f);
        }
        if (!desk.TryGetComponent(out _turn))
        {
            // Set up as its Reset would (a runtime add skips Reset: a zoom scale of 0 would collapse the lens), applied after the body so the impulses compose on top.
            _turn = desk.gameObject.AddComponent<CinemachineRecomposer>();
            _turn.ApplyAfter = CinemachineCore.Stage.Body;
            _turn.ZoomScale = 1f;
            _turn.FollowAttachment = 1f;
            _turn.LookAtAttachment = 1f;
        }
        if (_source == null && !TryGetComponent(out _source))
        {
            _source = gameObject.AddComponent<CinemachineImpulseSource>();
            _source.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            _source.ImpulseDefinition.ImpulseChannel = 1;
        }
        Listen(office);
        Listen(desk);
        Breathe();
        Apply();
    }

    private void OnEnable() => MotionPreference.Changed += HandleMotionChanged;

    private void OnDisable() => MotionPreference.Changed -= HandleMotionChanged;

    private void OnDestroy()
    {
        if (_view != null)
            _view.Changed -= HandleViewChanged;
        if (_current == this)
            _current = null;
    }

    /// <summary>A listener on <paramref name="cam"/> (added once; set up as its Reset would: channel 1, gain 1, camera space).</summary>
    private static void Listen(CinemachineCamera cam)
    {
        if (cam == null || cam.TryGetComponent(out CinemachineImpulseListener _))
            return;
        CinemachineImpulseListener listener = cam.gameObject.AddComponent<CinemachineImpulseListener>();
        listener.ChannelMask = 1;
        listener.Gain = 1f;
        listener.UseCameraSpace = true;
        listener.ReactionSettings = new CinemachineImpulseListener.ImpulseReaction { AmplitudeGain = 1f, FrequencyGain = 1f, Duration = 1f };
    }

    /// <summary>The motion settings changed: the breathing follows, and under Reduced Motion (or no intensity) the push-in settles at once (BUG-64b: every camera motion follows the settings live).</summary>
    private void HandleMotionChanged()
    {
        Breathe();
        if (_view == null || !UiMotion.Amount.Still)
            return;
        _pushIn = 0f;
        _push.Snap(0f);
        SnapFocus();
        Apply();
    }

    /// <summary>The idle breathing on both cameras at the Motion intensity: only while the player turned the camera sway on in Settings (MotionPreference.CameraSway, off by default: it made Saleh motion sick), never under Reduced Motion or without a noise profile.</summary>
    private void Breathe()
    {
        MotionTuningSO tuning = UiMotion.Tuning;
        MotionKnobs knobs = UiMotion.Knobs;
        float share = MotionPreference.CameraSway && !MotionPreference.Reduced ? UiMotion.Amount.Share : 0f;
        foreach (CinemachineCamera cam in new[] { _office, _desk })
        {
            if (cam == null)
                continue;
            if (!cam.TryGetComponent(out CinemachineBasicMultiChannelPerlin noise))
            {
                if (tuning == null || tuning.breathingNoise == null)
                    continue;
                noise = cam.gameObject.AddComponent<CinemachineBasicMultiChannelPerlin>();
            }
            if (tuning != null && tuning.breathingNoise != null)
                noise.NoiseProfile = tuning.breathingNoise;
            noise.AmplitudeGain = knobs.breathingAmplitude * share;
            noise.FrequencyGain = knobs.breathingFrequency;
            noise.enabled = share > 0f;
        }
    }

    /// <summary>The reading view turned on (a paper dropped, a view key) or off: the push-in springs in to the reading pose, or back out, tagged with the view's cause while it moves (a move whose cause the view does not know stays untagged, so the logger shows it).</summary>
    private void HandleViewChanged()
    {
        MotionKnobs knobs = UiMotion.Knobs;
        MotionAmount amount = UiMotion.Amount;
        if (_view.IsOn)
            _pushIn = amount.Still ? 0f : knobs.readingPushIn * amount.Share;
        float target = _view.IsOn ? _pushIn : 0f;
        if (amount.Still)
            _push.Snap(target);
        else
            _push.Target = target;
        _taggedUntil = 0f;
        if (!_view.IsOn)
            SetFocusTargets(0f, Vector2.zero);
        Apply();
        UiMotion.Run(this);
    }

    /// <summary>The focus's targets (Focus), refused out of the reading view and when motion is still; a snap when motion is still.</summary>
    private void SetFocus(float share, Vector2 aim, float cap)
    {
        if (_desk == null || _view == null)
            return;
        _focusCap = cap;
        bool still = UiMotion.Amount.Still;
        SetFocusTargets(_view.IsOn && !still ? share : 0f, aim);
        if (still)
            SnapFocus();
        Apply();
        UiMotion.Run(this);
    }

    /// <summary>The narrowing's target (SlideFocus.Narrowing, from the lens the reading view entered at, against the push-in's target) and the turn's (SlideFocus.Turn at the reading camera's aspect).</summary>
    private void SetFocusTargets(float share, Vector2 aim)
    {
        _focus.Target = share > 0f ? SlideFocus.Narrowing(_view.ReadingFov + _pushIn, _push.Target, share, _focusCap) : 0f;
        (float pan, float tilt) turn = share > 0f ? SlideFocus.Turn((aim.x, aim.y), _view.ReadingFov, _desk.Lens.Aspect) : (0f, 0f);
        _pan.Target = turn.pan;
        _tilt.Target = turn.tilt;
        _focusTaggedUntil = 0f;
    }

    /// <summary>The focus cut to its targets (motion is still): a one-frame move, tagged SlideInFocus when it moves the lens at all.</summary>
    private void SnapFocus()
    {
        if (Mathf.Abs(_focus.Value - _focus.Target) + Mathf.Abs(_pan.Value - _pan.Target) + Mathf.Abs(_tilt.Value - _tilt.Target) > 1e-4f)
            QaSignals.TagCamera(CameraMoveCause.SlideInFocus, PushTagSeconds);
        _focus.Snap(_focus.Target);
        _pan.Snap(_pan.Target);
        _tilt.Snap(_tilt.Target);
    }

    /// <summary>Steps the push-in (tagging it with the view's cause while it moves) and the focus (tagging it SlideInFocus while it moves); false once both settled.</summary>
    public bool TickMotion(float dt)
    {
        if (this == null || _desk == null)
            return false;
        MotionKnobs knobs = UiMotion.Knobs;
        SpringTuning feel = knobs.Get(knobs.cameraFeel);
        bool moving = _push.Step(dt, feel, 1e-3f, 1e-2f);
        CameraMoveCause cause = _view != null ? _view.LastCause : CameraMoveCause.ViewKey;
        if (moving && cause != CameraMoveCause.Untagged && Time.unscaledTime >= _taggedUntil - 0.05f)
        {
            QaSignals.TagCamera(cause, PushTagSeconds);
            _taggedUntil = Time.unscaledTime + PushTagSeconds;
        }
        bool focusing = _focus.Step(dt, feel, 1e-3f, 1e-2f);
        focusing |= _pan.Step(dt, feel, 1e-3f, 1e-2f);
        focusing |= _tilt.Step(dt, feel, 1e-3f, 1e-2f);
        if (focusing && Time.unscaledTime >= _focusTaggedUntil - 0.05f)
        {
            QaSignals.TagCamera(CameraMoveCause.SlideInFocus, PushTagSeconds);
            _focusTaggedUntil = Time.unscaledTime + PushTagSeconds;
        }
        Apply();
        return moving || focusing;
    }

    /// <summary>The reading camera's field of view: the solved reading lens, wider by what is left of the push-in, narrowed by the focus (SlideFocus.Total: the two never past the focus's cap of the lens the view entered at); its turn toward the focused machine.</summary>
    private void Apply()
    {
        if (_desk == null || _view == null)
            return;
        LensSettings lens = _desk.Lens;
        float entered = _view.ReadingFov + _pushIn;
        lens.FieldOfView = entered - SlideFocus.Total(entered, _push.Value, _focus.Value, _focusCap);
        _desk.Lens = lens;
        if (_turn != null)
        {
            _turn.Pan = _pan.Value;
            _turn.Tilt = _tilt.Value;
        }
    }
}
