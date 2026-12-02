using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Looking left at the city (the desk-first redesign, Saleh 2026-10-05, item
/// 6: "player can look left for a view at the city"; 2026-10-07: "hook the
/// city background to transition smoothly when the player presses left, you
/// should be able to see the FULL picture" and "there should be a fade away
/// maybe, because the city is not actually visible from the hall"): A or the
/// left arrow (OfficeControls: Look), or the "◀ City" button at the office's
/// left edge, turns the hall toward its window wall (the art's own left pan,
/// AnimeHallPresentation.SetPan, over DeskConfigSO.citySeconds, eased) and,
/// from DeskConfigSO.cityFadeFrom of that turn, fades (cityFadeSeconds)
/// through the matte to the whole city panorama (the matte first hides the
/// hall, whose windows show the same city elsewhere, then the city comes up
/// over it: never both at once; Saleh 2026-10-08: "it shows everything
/// doubled"): the art's living city (the hall
/// windows' "NOPE/Hall Living City" material, its eight time and weather
/// paintings, depth map and moving atmosphere) drawn unmasked over the
/// cityMatte colour, at the hall's hour
/// (HallBakedCycle, the lights' clock) and its rain. The city lives (Saleh
/// 2026-10-07: "why is the city not animated and no parallax when you switch
/// to it? GPT made the assets for it"): it comes into view with a gentle
/// pan of the whole painting (its uvRect, from DeskConfigSO.cityParallax to
/// 0 over citySettleSeconds; the painting cropped by as much each side), then
/// follows the pointer a little (cityLookParallax, kept to what eases within
/// the speed limit: CityParallax.LookShare), the flying traffic in
/// front panning further (TrafficDepth): one painting and one layer of
/// flyers, never the shader's depth reprojection, whose coarse depth map
/// smeared and doubled the painted edges full screen; its sky, airship, bus
/// and headlights move at a pace that reads full screen (cityAtmospherePace,
/// cityHeadlightSize; the shader's _CityView: one cloud, the flyers wrap off
/// the frame, the headlights keep to the painted roads) and the hall
/// window's flying traffic (HallCityExterior.lanes, the same vehicles at the
/// same heights, speeds and directions) flies over it whole, entering and
/// leaving off the frame (CityLookTimeline.Flight; cityTrafficPace,
/// cityTrafficScale), the farther (smaller) behind, lit by the hour. The
/// panorama fills the whole screen (BUG-42: no letterbox; it is cropped to
/// the screen's shape, never shown with bars: Saleh's call, CAM.md), and its
/// parallax (the sweep and the pointer's look) eases on a spring that never
/// moves its nearest layer more than one pixel at 1080p a frame of a 30 fps
/// capture, the same seconds at any frame rate (BUG-69; CityParallax).
/// Its clock (the turn, the fade and the parallax) is the game feel's
/// (UiMotion.Delta): real time, or a capture's fixed step while frames are
/// captured at a fixed rate (Unity's unscaled time ignores a capture), so
/// a recording and the QA rig's 30 fps step see the city's own seconds
/// at any display rate (CAM round 9). A
/// click on the city, Q (OfficeViewController: Q leaves the city as it
/// leaves the PC), D, the right arrow, a right-click, Esc (ControlRules) or
/// the "Desk ▶" button at the right edge runs the same timeline back
/// (CityLookTimeline: the fade first, then the turn). While it looks at the city only the DESK tab shows: the
/// desk's own controls (the PC and STAMPS pull tabs) and the props'
/// tooltips and the case HUD's strip (deskControls) go at once and take no
/// clicks, and fade back in over the last third of the turn back (BUG-32b;
/// the traveller's speech bubble and the board's tooltip fade with
/// OfficeCallouts); the "Desk ▶" button fades in over the last third of the
/// turn to the city. The pull tabs (chrome) also go while the reading view
/// is on and while the player holds something (BUG-59: no tab over the
/// papers or the work), and fade back in over the last third of the move
/// back. Nothing turns the view while something is held (BUG-55c), and each
/// turn is tagged as a view key for the QA camera logger. When motion is
/// still (Reduced Motion or no intensity: BUG-64b) it cuts both ways and
/// holds the city still.
/// BoothCoordinator says when it may turn (BoothRules.NormalViewLive: the
/// normal view, no newsletter, wheel or PC) and returns it when the next
/// traveller steps up or the PC, the wheel or the reading view take over.
/// OfficeSceneBinder binds it to the hall; an art office without the hall's
/// living city leaves it off (its buttons hidden).
/// With the r17 city live (CITY-R17, CityR17's Resources config), the
/// panorama is that city instead: the r17 look-dev ported whole (planes,
/// clouds, 3D traffic, train, ads, fire and smoke), drawn into a render
/// texture shown letterboxed on the matte, with its own pointer parallax,
/// and the hall's windows look out on the same city. The timeline, the matte,
/// the fade and the controls are unchanged.
/// </summary>
public sealed class CityView : MonoBehaviour
{
    /// <summary>The desk tuning (the city view's timeline and matte).</summary>
    [SerializeField] private DeskConfigSO config;

    /// <summary>The full-screen city layer (the matte and the panorama; its alpha is the fade; takes the clicks while the city shows).</summary>
    [SerializeField] private CanvasGroup screen;

    /// <summary>The full-screen matte behind the panorama (DeskConfigSO.cityMatte).</summary>
    [SerializeField] private Image matte;

    /// <summary>The panorama, filling the screen (its fitter takes the paintings' aspect at bind; its alpha is the city's reveal over the matte).</summary>
    [SerializeField] private RawImage panorama;

    /// <summary>Keeps the panorama's aspect, covering the whole screen (cropped, never letterboxed: BUG-42).</summary>
    [SerializeField] private AspectRatioFitter fitter;

    /// <summary>"◀ City" at the office's left edge (shown while the view may turn).</summary>
    [SerializeField] private Button lookButton;

    /// <summary>"Desk ▶" at the office's right edge (shown while looking at the city).</summary>
    [SerializeField] private Button backButton;

    /// <summary>The desk's own controls hidden while the city shows (the PC and STAMPS pull tabs; the props' tooltips, the case HUD's strip, which drew over the city): their CanvasGroups go and take no clicks, and fade back in over the last third of the turn back; whether each is on stays its owner's.</summary>
    [SerializeField] private CanvasGroup[] deskControls = Array.Empty<CanvasGroup>();

    /// <summary>The screen-edge pull tabs (the PC tab, the STAMPS tab: BUG-59's chrome): hidden as the desk controls are, and also while the reading view is on and while the player holds something; they fade back in over the last third of the move back.</summary>
    [SerializeField] private CanvasGroup[] chrome = Array.Empty<CanvasGroup>();

    /// <summary>The reading view (optional): the pull tabs hide while it is on.</summary>
    [SerializeField] private DeskView deskView;

    private const string LivingCityShader = "NOPE/Hall Living City";
    private static readonly int MasksId = Shader.PropertyToID("_Masks");
    private static readonly int RegionId = Shader.PropertyToID("_Region");
    private static readonly int PanId = Shader.PropertyToID("_CityPan");
    private static readonly int RainId = Shader.PropertyToID("_CityRain");
    private static readonly int SecondsId = Shader.PropertyToID("_CitySeconds");
    private static readonly int MotionId = Shader.PropertyToID("_CityMotion");
    private static readonly int WeightsId = Shader.PropertyToID("_StateWeights");
    private static readonly int MorningId = Shader.PropertyToID("_MorningClear");
    private static readonly int ViewId = Shader.PropertyToID("_CityView");
    private static readonly int PaceId = Shader.PropertyToID("_AtmospherePace");
    private static readonly int HeadlightId = Shader.PropertyToID("_HeadlightSize");

    /// <summary>The flying traffic flies in front of the painting: it pans this many times the painting's pan.</summary>
    private const float TrafficDepth = 1.25f;

    /// <summary>One vehicle of the hall window's traffic drawn over the panorama.</summary>
    private struct Vehicle
    {
        public RectTransform Rect;
        public Image Image;
        public HallCityExterior.Lane Lane;
    }

    private readonly List<Vehicle> _traffic = new List<Vehicle>();
    private float _crop;
    private float _reach;
    private float _shown;
    private float _panVelocity;
    private Vector2 _canvas;

    private AnimeHallPresentation _hall;
    private HallCityExterior _exterior;
    private HallLightingRig _lights;
    private Material _material;
    private bool _live;
    private CityR17 _r17;
    private float _shownReveal = -1f;
    private float _clock;
    private float _pan = -1f;
    private float _cityPan;
    private bool _revealed;

    /// <summary>The faded controls, each once (deskControls and chrome), whether it is a pull tab (chrome), and the opacity last written.</summary>
    private readonly List<CanvasGroup> _controls = new List<CanvasGroup>();
    private readonly List<bool> _isChrome = new List<bool>();
    private readonly List<float> _alpha = new List<float>();
    private CanvasGroup _lookGroup, _backGroup;

    /// <summary>True while the view turns (or has turned) toward the city.</summary>
    public bool IsOn { get; private set; }

    /// <summary>True once the turn has run its whole timeline on its clock: at its end looking at the city, at 0 back at the desk (always, without a config). The QA rig's cam_gc cycle refuses a city move that did not land with its settle to spare (CamOps).</summary>
    public bool Landed => config == null || (IsOn ? _clock >= Total : _clock <= 0f);

    /// <summary>Raised after the view turns to the city or back.</summary>
    public event Action Changed;

    private void Awake()
    {
        if (lookButton != null)
        {
            lookButton.onClick.AddListener(Look);
            _lookGroup = GroupOf(lookButton.gameObject);
            lookButton.gameObject.SetActive(false);
        }
        if (backButton != null)
        {
            backButton.onClick.AddListener(Return);
            _backGroup = GroupOf(backButton.gameObject);
            backButton.gameObject.SetActive(false);
        }
        if (screen != null)
        {
            // A left click on the city turns back to the desk (FIX_PLAN_v2's city exits: "Q or a click on the city, the same as the PC").
            if (!screen.TryGetComponent(out Button click))
                click = screen.gameObject.AddComponent<Button>();
            click.transition = Selectable.Transition.None;
            // The click is a full-screen click area, not a control, so its target graphic is a clear, empty one (the hover
            // highlight gives a transparent graphic no outline). With the matte as its target (the Button's Awake takes the
            // Image beside it when it has none), the fade's first frame made the matte the pointer's hit, HoverHighlighter
            // gave it a UI outline (the theme's two rings, at full alpha), and the rings' copies of the full-screen quad
            // washed the office cream under the rising matte (the director's "cream flash", night build 2026-10-28).
            click.targetGraphic = ClickArea(screen.transform);
            click.navigation = new Navigation { mode = Navigation.Mode.None };
            click.onClick.AddListener(Return);
        }
        foreach (CanvasGroup group in deskControls ?? Array.Empty<CanvasGroup>())
            Track(group, false);
        foreach (CanvasGroup group in chrome ?? Array.Empty<CanvasGroup>())
            Track(group, true);
        Draw(0f, 0f);
    }

    /// <summary>The CanvasGroup on <paramref name="go"/> (added when it has none).</summary>
    /// <summary>Replaces the "Desk" back button with <paramref name="plate"/>, the BACK plate of every view (OfficeControls): this view keeps showing and fading it as before.</summary>
    public void AdoptBack(Button plate)
    {
        if (plate == null)
            return;
        if (backButton != null)
        {
            backButton.gameObject.SetActive(false);
            Destroy(backButton.gameObject);
        }
        backButton = plate;
        _backGroup = GroupOf(plate.gameObject);
        plate.gameObject.SetActive(false);
    }

    private static CanvasGroup GroupOf(GameObject go) => go.TryGetComponent(out CanvasGroup group) ? group : go.AddComponent<CanvasGroup>();

    /// <summary>Takes <paramref name="group"/> into the faded controls (once; a pull tab when <paramref name="isChrome"/>).</summary>
    private void Track(CanvasGroup group, bool isChrome)
    {
        if (group == null)
            return;
        int i = _controls.IndexOf(group);
        if (i >= 0)
        {
            _isChrome[i] |= isChrome;
            return;
        }
        _controls.Add(group);
        _isChrome.Add(isChrome);
        _alpha.Add(group.alpha);
    }

    private void OnDestroy()
    {
        if (_material != null)
            Destroy(_material);
    }

    /// <summary>
    /// Binds the view to the anime hall (the office binder, once the art
    /// office is bound): its presentation (the left pan), its exterior (the
    /// living city's material, rain and animation switch) and its lights (the
    /// hour; null: noon). The panorama draws a copy of the windows' material
    /// with no aperture mask. Without a living city the view stays off.
    /// </summary>
    public void Bind(AnimeHallPresentation hall, HallCityExterior exterior, HallLightingRig lights)
    {
        _hall = hall;
        _exterior = exterior;
        _lights = lights;
        if (panorama != null && (_r17 = CityR17.Attach(gameObject)) != null)
        {
            BindR17(exterior, hall);
            return;
        }
        Material living = LivingMaterial(exterior);
        if (living == null || panorama == null)
            return;
        _material = new Material(living) { name = "CityView panorama (runtime)", hideFlags = HideFlags.DontSave };
        _material.SetTexture(MasksId, Texture2D.whiteTexture);
        _material.SetFloat(RegionId, 1f);
        _material.SetFloat(PanId, 0f); // the painting pans whole (uvRect), never by its depth map
        _material.SetFloat(ViewId, 1f);
        if (config != null)
        {
            _material.SetFloat(PaceId, config.cityAtmospherePace);
            _material.SetFloat(HeadlightId, config.cityHeadlightSize);
            _crop = Mathf.Clamp(config.cityParallax + config.cityLookParallax, 0f, 0.45f);
        }
        _reach = CityLookTimeline.Reach(_crop, TrafficDepth);
        panorama.material = _material;
        panorama.texture = Texture2D.whiteTexture;
        panorama.uvRect = new Rect(_crop, 0f, 1f - 2f * _crop, 1f);
        Texture painting = _material.GetTexture(MorningId);
        if (fitter != null)
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; // BUG-42: the city fills the screen, never letterboxed
        if (fitter != null && painting != null && painting.height > 0)
            fitter.aspectRatio = painting.width * (1f - 2f * _crop) / painting.height;
        if (matte != null && config != null)
            matte.color = config.cityMatte;
        BuildTraffic(exterior);
    }

    /// <summary>
    /// The r17 city (CITY-R17: CityR17, switched by its Resources config) instead of the living-city painting: the
    /// panorama shows its render texture whole on the matte (decoded by its own UI material), the hall's windows look
    /// out on the same city, and the painting's flyers are not built. With the switch off this is never called.
    /// </summary>
    private void BindR17(HallCityExterior exterior, AnimeHallPresentation hall)
    {
        _r17.SetHall(exterior, hall);
        panorama.material = _r17.PresentMaterial;
        panorama.texture = _r17.Output;
        panorama.uvRect = new Rect(0f, 0f, 1f, 1f);
        if (fitter != null)
            fitter.aspectRatio = _r17.Aspect;
        if (matte != null && config != null)
            matte.color = config.cityMatte;
    }

    /// <summary>The hall window's flying traffic over the panorama: one image per lane's vehicle (its sprite, untinted but by the hour), the smaller (farther) drawn first, placed each frame (DrawTraffic).</summary>
    private void BuildTraffic(HallCityExterior exterior)
    {
        foreach (Vehicle v in _traffic)
            if (v.Rect != null)
                Destroy(v.Rect.gameObject);
        _traffic.Clear();
        Sprite canvas = exterior.window != null ? exterior.window.sprite : null;
        if (canvas == null || exterior.lanes == null)
            return;
        _canvas = canvas.rect.size;
        var lanes = new List<HallCityExterior.Lane>(exterior.lanes);
        lanes.Sort((a, b) => a == null || b == null ? 0 : a.widthPixels.CompareTo(b.widthPixels));
        foreach (HallCityExterior.Lane lane in lanes)
        {
            if (lane == null || lane.vehicle == null || lane.vehicle.sprite == null)
                continue;
            var go = new GameObject("Traffic " + lane.vehicle.name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(panorama.transform, false);
            go.layer = panorama.gameObject.layer;
            var image = go.GetComponent<Image>();
            image.sprite = lane.vehicle.sprite;
            image.raycastTarget = false;
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            _traffic.Add(new Vehicle { Rect = rect, Image = image, Lane = lane });
        }
    }

    /// <summary>Lets the view turn to the city (BoothCoordinator: BoothRules.NormalViewLive); false returns it.</summary>
    public void SetLive(bool live)
    {
        live &= _material != null || _r17 != null;
        _live = live;
        if (!live)
            Return();
        Show();
    }

    /// <summary>Turns to the city (no-op while it may not turn or looks there already): A, the left arrow, "◀ City"; while something is held on the desk it ends the hold and turns nothing (BUG-55c; STAMP R5: a held dater seats home, nothing stamped, as on Q and Esc).</summary>
    public void Look()
    {
        if (HoldRegistry.Desk.IsHolding)
        {
            HoldRegistry.Desk.Cancel();
            return;
        }
        Set(true);
    }

    /// <summary>Turns back to the desk (no-op when not looking at the city): a click on the city, D, the right arrow, a right-click, Esc, "Desk ▶".</summary>
    public void Return() => Set(false);

    /// <summary>Turns the view (never while something is held: BUG-55c), tagging the turn's remaining length as a view key for the QA camera logger (0 when motion is still: a cut).</summary>
    private void Set(bool on)
    {
        if (on == IsOn || (on && ((_material == null && _r17 == null) || !_live)) || HoldRegistry.Desk.IsHolding)
            return;
        IsOn = on;
        float total = Total;
        QaSignals.TagCamera(CameraMoveCause.ViewKey, UiMotion.Amount.Still ? 0f : on ? total - _clock : _clock);
        Show();
        Changed?.Invoke();
    }

    /// <summary>The timeline's length in seconds (0 without a config).</summary>
    private float Total => config != null ? CityLookTimeline.Total(config.citySeconds, config.cityFadeFrom, config.cityFadeSeconds) : 0f;

    /// <summary>Advances the timeline on the game feel's clock (UiMotion.Delta: real time, or a fixed-rate capture's step) and draws it: the hall's pan, the panorama's fade, and the living city's hour, rain and motion while it shows; then the controls' opacity.</summary>
    private void Update()
    {
        if (config == null)
            return;
        float total = Total;
        float dt = UiMotion.Delta(Time.unscaledDeltaTime);
        _clock = CityLookTimeline.Step(_clock, IsOn, dt, total, UiMotion.Amount.Still);
        Draw(_clock, dt);
        ShowControls(total);
    }

    /// <summary>
    /// The controls' opacity (BUG-32b, BUG-59): the desk's controls and the
    /// "◀ City" tab go at once as the view turns to the city and fade in over
    /// the last third of the turn back; the "Desk ▶" tab fades in over the
    /// last third of the turn to the city; the pull tabs also go while the
    /// reading view is on (back over the last third of its return) and while
    /// something is held. A cut when motion is still. Each takes clicks while
    /// it shows; whether each is on stays its owner's.
    /// </summary>
    private void ShowControls(float total)
    {
        bool held = HoldRegistry.Desk.IsHolding;
        float seconds = UiMotion.Amount.Still ? 0f : total;
        float atDesk = IsOn ? 0f : DeskViewPose.ControlAlpha(total - _clock, seconds);
        float atCity = IsOn ? DeskViewPose.ControlAlpha(_clock, seconds) : 0f;
        float office = deskView != null ? deskView.OfficeControlsAlpha : 1f;
        float tabs = held || DeskDocument.ReadLifted ? 0f : Mathf.Min(atDesk, office); // a paper lifted to read keeps the top tab off its print
        for (int i = 0; i < _controls.Count; i++)
            Write(i, _isChrome[i] ? tabs : atDesk);
        Apply(_lookGroup, held || DeskDocument.ReadLifted ? 0f : atDesk); // the left City tab hides too: it lay over a lifted card
        Apply(_backGroup, held ? 0f : atCity);
    }

    private void Write(int i, float alpha)
    {
        if (_alpha[i] == alpha || _controls[i] == null)
            return;
        _alpha[i] = alpha;
        Apply(_controls[i], alpha);
    }

    private static void Apply(CanvasGroup group, float alpha)
    {
        if (group == null || group.alpha == alpha)
            return;
        group.alpha = alpha;
        group.blocksRaycasts = group.interactable = alpha > 0f;
    }

    /// <summary>
    /// The hour on the city view (D9, CITY-03): the painted plate stays one daytime painting and the hall's hour
    /// tints it, with the same blend as the hall windows (CityR17Window.shader's _StateWeights colours, through
    /// <see cref="CityR17ConfigSO.HourColour"/>), scaled by <see cref="CityR17ConfigSO.viewHourTint"/> (0: the day city).
    /// White without the r17 city or the hall's rig.
    /// </summary>
    private Color HourTint()
    {
        CityR17ConfigSO knobs = _r17 != null ? _r17.Config : null;
        if (knobs == null || _lights == null)
            return Color.white;
        HallBakedCycle.Weights4 w = HallBakedCycle.Weights(_lights.Hour);
        return Color.Lerp(Color.white, CityR17ConfigSO.HourColour(w.x, w.y, w.z, w.w), knobs.viewHourTint);
    }

    /// <summary>Draws the timeline at <paramref name="clock"/>, the parallax's spring stepped by <paramref name="dt"/> (the frame's seconds on the game feel's clock).</summary>
    private void Draw(float clock, float dt)
    {
        float veil = config != null ? CityLookTimeline.Veil(clock, config.citySeconds, config.cityFadeFrom, config.cityFadeSeconds) : 0f;
        float reveal = config != null ? CityLookTimeline.Reveal(clock, config.citySeconds, config.cityFadeFrom, config.cityFadeSeconds) : 0f;
        if (screen != null)
        {
            screen.alpha = veil;
            screen.blocksRaycasts = IsOn;
            bool shown = veil > 0f;
            if (screen.gameObject.activeSelf != shown)
                screen.gameObject.SetActive(shown);
        }
        if (_hall != null && config != null)
        {
            float pan = CityLookTimeline.Pan(clock, config.citySeconds);
            if (clock <= 0f)
                pan = 0f;
            if (pan != _pan) // exact: the ends (0 and 1) must land exactly
            {
                _pan = pan;
                _hall.SetPan(pan);
            }
        }
        Color tint = HourTint();
        if (panorama != null && panorama.color != new Color(tint.r, tint.g, tint.b, reveal))
            panorama.color = new Color(tint.r, tint.g, tint.b, reveal);
        if (panorama != null && _shownReveal != reveal)
        {
            _shownReveal = reveal;
            foreach (Vehicle v in _traffic)
                if (reveal <= 0f && v.Image != null)
                    v.Image.color = Color.clear;
        }
        if (_r17 != null)
        {
            // the r17 city draws itself while the view shows (its own clock, look and Reduced Motion)
            _r17.ViewShown = reveal > 0f;
            _r17.Night = _lights != null ? HallBakedCycle.Weights(_lights.Hour).w : 0f;
            if (fitter != null && !Mathf.Approximately(fitter.aspectRatio, _r17.Aspect))
                fitter.aspectRatio = _r17.Aspect;
            return;
        }
        if (_material == null || reveal <= 0f)
        {
            _shown = 0f;
            _revealed = false;
            return;
        }
        bool moving = !UiMotion.Amount.Still && (_exterior == null || _exterior.animateCity);
        HallBakedCycle.Weights4 w = HallBakedCycle.Weights(_lights != null ? _lights.Hour : 12f);
        _material.SetVector(WeightsId, new Vector4(w.x, w.y, w.z, w.w));
        _material.SetFloat(RainId, _exterior != null ? _exterior.rain : 0f);
        _material.SetFloat(SecondsId, Time.time);
        _material.SetFloat(MotionId, moving ? 1f : 0f);

        // The depth parallax: the sweep as it comes into view, then the pointer's look (each kept small enough to ease within
        // the speed limit: no crawl at it); the pan follows them on a spring that never moves the nearest layer more than a
        // pixel at 1080p a frame of a 30 fps capture (BUG-69), from where the city first shows; both on the frame's dt.
        _shown += IsOn ? dt : 0f;
        float cityPan = 0f;
        float maxSpeed = CityParallax.MaxSpeed(1f - 2f * _crop, ShownWidthPx(), UnityEngine.Screen.height, TrafficDepth);
        if (moving && config != null)
        {
            Mouse mouse = Mouse.current;
            float x = mouse != null && UnityEngine.Screen.width > 0 ? Mathf.Clamp(mouse.position.ReadValue().x / UnityEngine.Screen.width * 2f - 1f, -1f, 1f) : 0f;
            float sweep = CityParallax.SweepShare(config.cityParallax, config.citySettleSeconds, maxSpeed);
            cityPan = sweep * CityLookTimeline.Sweep(_shown, config.citySettleSeconds) + x * CityParallax.LookShare(config.cityLookParallax, maxSpeed);
        }
        if (!_revealed || !moving)
        {
            _cityPan = cityPan;
            _panVelocity = 0f;
        }
        else
            _cityPan = CityParallax.Follow(_cityPan, ref _panVelocity, cityPan, maxSpeed, dt);
        _revealed = true;
        panorama.uvRect = new Rect(_crop + _cityPan, 0f, 1f - 2f * _crop, 1f);
        DrawTraffic(_cityPan, moving, w, reveal);
    }

    /// <summary>The panorama's width on the screen in pixels (its rect through the canvas' scale).</summary>
    private float ShownWidthPx()
    {
        Canvas canvas = panorama.canvas;
        return panorama.rectTransform.rect.width * (canvas != null ? canvas.rootCanvas.scaleFactor : 1f);
    }

    /// <summary>The traffic at its place on its pass (CityLookTimeline.Travel at cityTrafficPace over CityLookTimeline.Flight: the lane's height, speed and direction, across the whole painting from off the frame to off the frame), in the panorama's crop and TrafficDepth times its pan, sized cityTrafficScale times the hall window's, lit by the hour as the city is (the shader's light), as revealed as the city.</summary>
    private void DrawTraffic(float pan, bool moving, HallBakedCycle.Weights4 w, float reveal)
    {
        if (_traffic.Count == 0 || _canvas.x <= 0f || _canvas.y <= 0f || config == null)
            return;
        Rect area = panorama.rectTransform.rect;
        float span = 1f - 2f * _crop;
        float shift = pan * TrafficDepth;
        float total = w.x + w.y + w.z + w.w;
        Color light = total > 0f
            ? (new Color(0.95f, 0.97f, 1f) * w.x + Color.white * w.y + new Color(0.75f, 0.55f, 0.55f) * w.z + new Color(0.22f, 0.29f, 0.43f) * w.w) / total
            : Color.white;
        light.a = reveal;
        float seconds = moving ? Time.time * config.cityTrafficPace : 0f;
        foreach (Vehicle v in _traffic)
        {
            HallCityExterior.Lane lane = v.Lane;
            Vector2 sprite = v.Image.sprite.rect.size;
            float half = lane.widthPixels * config.cityTrafficScale * 0.5f / _canvas.x;
            float along = CityLookTimeline.Travel(seconds, lane.phase, lane.speed, CityLookTimeline.FlightLength(half, _reach) * _canvas.x);
            float u = CityLookTimeline.Flight(along, lane.xEnd >= lane.xStart, half, _reach);
            float x = (u - shift - _crop) / span, y = 1f - lane.yPixels / _canvas.y;
            float width = lane.widthPixels / _canvas.x / span * area.width * config.cityTrafficScale;
            v.Rect.anchoredPosition = new Vector2(x * area.width, y * area.height);
            v.Rect.sizeDelta = new Vector2(width, sprite.x > 0f ? width * sprite.y / sprite.x : width);
            v.Rect.localScale = new Vector3(lane.xEnd < lane.xStart ? -1f : 1f, 1f, 1f);
            v.Image.color = light;
        }
    }

    /// <summary>The edge buttons: "◀ City" while the view may turn, "Desk ▶" while it looks at the city.</summary>
    private void Show()
    {
        if (lookButton != null && lookButton.gameObject.activeSelf != (_live && !IsOn))
            lookButton.gameObject.SetActive(_live && !IsOn);
        if (backButton != null && backButton.gameObject.activeSelf != IsOn)
            backButton.gameObject.SetActive(IsOn);
    }

    /// <summary>The city click's target graphic: a clear Image of no size under <paramref name="screen"/> that takes no raycast and draws nothing (made once).</summary>
    private static Graphic ClickArea(Transform screen)
    {
        const string Name = "CityClickArea";
        Transform existing = screen.Find(Name);
        if (existing != null && existing.TryGetComponent(out Image found))
            return found;
        var go = new GameObject(Name, typeof(RectTransform));
        go.transform.SetParent(screen, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = Vector2.zero;
        Image image = go.AddComponent<Image>();
        image.color = Color.clear;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>The hall windows' living city material (the first of the exterior's panels drawing it), or null.</summary>
    private static Material LivingMaterial(HallCityExterior exterior)
    {
        if (exterior == null || exterior.panelRenderers == null)
            return null;
        foreach (SpriteRenderer panel in exterior.panelRenderers)
            if (panel != null && panel.sharedMaterial != null && panel.sharedMaterial.shader.name == LivingCityShader)
                return panel.sharedMaterial;
        return null;
    }
}
