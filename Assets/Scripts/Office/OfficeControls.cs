using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The office's one input model (Saleh 2026-10-06: "copy the controls of
/// Papers, Please 1:1 ... always have some shortcuts to pull the stamp ...
/// similarly for the pc ... I should hold to pick and sometimes right click to
/// cancel but not all actions like matching"): the one poller of the
/// office's keys and of the right mouse button, applying ControlRules. A
/// right-click or Esc backs out of the innermost mode, one per press
/// (BackOut: a drag, the wheel, the PC, the value held, the city, the
/// reading view, then inspect mode), after the PC's own chain had its
/// turn (DesktopKeyboard runs first and stamps the frame it took the press:
/// a menu, the card, the search, a field, a held value on the PC). SPACE
/// toggles inspect mode (so does the INSPECT plate in the bottom right corner,
/// over a SPACE keycap: a click needs no key, Saleh 2026-12-01: "no way for me to
/// know that i need to press space to compare"), TAB the reading view over the stamp rack, Q the PC (its grey tab on the
/// overlay's left edge does the same: TogglePc), A and D (or the arrows) look
/// at the city and back, D (or S) turns to the switchboard on the right wall
/// and A (or S) back (SwitchboardView binds itself here at load: BindSwitchboard),
/// F1 shows the keys (the PC's shortcut card, whose
/// desk section is ControlRules.DeskCard); each closes what is in its way
/// first (the wheel, the city, the switchboard), so a key does the same from
/// every desk state. While anything is held (the desk's HoldRegistry: a paper, the
/// folder, a dater, a tool; or a plug on the switchboard), a right-click, Esc or a view key (TAB, Q, A, D, S,
/// F1) lets go of it first and does nothing else (BUG-55: no view change under
/// a held thing, nothing committed), and losing the focus (Alt+Tab) lets go
/// of it without committing it. While an overlay holds the input
/// (InputGate.Blocked) it takes no input at all; F1 does nothing while the PC
/// cannot open (PcFrame.CanOpen: the screen is off, BUG-58c).
/// Left-clicks act where they land (the documents, the stamps, the
/// tabs, the buttons). It runs after the desktop's poller and before the
/// EventSystem; Build Office UI builds it and the PC's tab; BoothCoordinator
/// says when the tab is live.
/// </summary>
[DefaultExecutionOrder(-1080)]
public sealed class OfficeControls : MonoBehaviour
{
    /// <summary>The office view (the PC frame open or not).</summary>
    [SerializeField] private OfficeViewController view;

    /// <summary>The desktop's keyboard poller (optional): it takes a back-out press first while the PC is open, and says when a text field types.</summary>
    [SerializeField] private DesktopKeyboard keyboard;

    /// <summary>The booth (the shift's phase: a traveller at the desk, a newsletter).</summary>
    [SerializeField] private BoothCoordinator booth;

    /// <summary>The traveller wheel.</summary>
    [SerializeField] private TravellerWheel wheel;

    /// <summary>Inspect mode (and the value held on the workbench).</summary>
    [SerializeField] private DeskInspect inspect;

    /// <summary>The stamp rack.</summary>
    [SerializeField] private DeskStampTray stamps;

    /// <summary>The reading view.</summary>
    [SerializeField] private DeskView deskView;

    /// <summary>The city view.</summary>
    [SerializeField] private CityView cityView;

    /// <summary>The documents (a drag a back-out cancels; a carried stamp is the stamp rack's).</summary>
    [SerializeField] private DeskController desk;

    /// <summary>The PC's grey tab (on the overlay's left edge): a click switches to the PC and back.</summary>
    [SerializeField] private Button pcTab;

    /// <summary>The tab's label: "PC" at the desk, "DESK" on the PC, with the key.</summary>
    [SerializeField] private TMP_Text pcTabLabel;

    private bool _pcLive;
    private bool _pcShownOpen;
    private SwitchboardView _switchboard;
    private Button _inspectPlate;
    private CanvasGroup _inspectGroup;
    private Image _inspectFace;
    private CanvasGroup _pcBack, _boardBack;
    private TMP_Text _inspectLabel;
    private bool _inspectLabelOn;

    /// <summary>The INSPECT plate's face while inspect mode is on (warm bone: a lit key, no neon).</summary>
    private static readonly Color InspectLit = new Color(1f, 0.72f, 0.25f);

    /// <summary>The switchboard bound to these controls (null until it installs itself).</summary>
    public SwitchboardView Switchboard => _switchboard;

    /// <summary>What the last right-click or Esc backed out of (the probes read it).</summary>
    public BackOutStep LastBackOut { get; private set; }

    private void Awake()
    {
        if (pcTab != null)
            pcTab.onClick.AddListener(TogglePc);
        LabelPcTab(false);
    }

    private void Start()
    {
        BuildInspectPlate();
        BuildBackPlates();
    }

    /// <summary>
    /// The BACK plate (the same word, look and place in every view that is not the office view): a copy of the STAMPS tab's plate in the top right
    /// corner (ChromeLayout.BackPlate). The desk view and the city view each adopt one and fade it as they faded their own back control; this class owns
    /// the one for the PC (printed with Q: Esc never leaves the PC) and the one for the switchboard, which has its own canvas over the office's (BindSwitchboard).
    /// A click does what Esc does (BackOut).
    /// </summary>
    private void BuildBackPlates()
    {
        if (stamps == null || stamps.TabRect == null)
            return;
        if (deskView != null)
            deskView.AdoptBack(MakeBackPlate("DeskViewBack", ControlRules.BackKey, null));
        if (cityView != null)
            cityView.AdoptBack(MakeBackPlate("CityBack", ControlRules.BackKey, null));
        _pcBack = MakeBackPlate("BackPlate", ControlRules.PcKey, null).GetComponent<CanvasGroup>();
        _pcBack.gameObject.SetActive(true);
        if (_switchboard != null)
            BuildBoardBack();
    }

    private void BuildBoardBack()
    {
        if (_boardBack != null || stamps == null || stamps.TabRect == null)
            return;
        _boardBack = MakeBackPlate("BoardBackPlate", ControlRules.BackKey, _switchboard.transform).GetComponent<CanvasGroup>();
        _boardBack.gameObject.SetActive(true);
    }

    private Button MakeBackPlate(string plateName, string keyText, Transform parent)
    {
        RectTransform source = stamps.TabRect;
        Transform overlay = parent != null ? parent : pcTab != null ? pcTab.transform.parent : source.parent;
        GameObject copy = Instantiate(source.gameObject, overlay);
        copy.name = plateName;
        var rect = (RectTransform)copy.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-ChromeLayout.BackPlateInsetRight, -ChromeLayout.BackPlateInsetTop);
        rect.sizeDelta = new Vector2(ChromeLayout.BackPlateWidth, ChromeLayout.BackPlateTall);
        rect.SetAsLastSibling(); // on top of the open PC frame, as the PC tab is

        Transform label = copy.transform.Find("Label");
        if (label != null)
        {
            TMP_Text text = label.GetComponent<TMP_Text>();
            ThemeTag tag = text.GetComponent<ThemeTag>();
            if (tag != null)
                tag.Configure(tag.Role, tag.Part, "controls.backTab", tag.BaseStyle, tag.TextKind, tag.ShrinkToFit);
            if (text.TryGetComponent(out KeyedText keyed))
                keyed.Configure("controls.backTab", "{0}"); // the copy keeps the STAMPS tab's KeyedText: re-key it
            text.text = UiText.Get("controls.backTab");
        }
        Transform cap = copy.transform.Find("Keycap");
        if (cap != null)
            cap.GetComponentInChildren<TMP_Text>().text = keyText;
        CanvasGroup group = copy.TryGetComponent(out CanvasGroup found) ? found : copy.AddComponent<CanvasGroup>();
        group.alpha = 0f; // the copy keeps the STAMPS tab's fade: each view sets its own
        group.blocksRaycasts = group.interactable = false;
        Button button = copy.GetComponent<Button>();
        button.interactable = true;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => BackOut());
        copy.SetActive(false);
        return button;
    }

    /// <summary>The PC's plate and the switchboard's show while their view is up (they have no view script of their own to fade them).</summary>
    private void ShowBackPlate()
    {
        if (_pcBack == null)
            return;
        ControlState s = State();
        Show(_pcBack, !s.Newsletter && s.PcOpen);
        Show(_boardBack, !s.Newsletter && s.Switchboard);
    }

    private static void Show(CanvasGroup group, bool shown)
    {
        if (group == null)
            return;
        group.alpha = shown ? 1f : 0f;
        group.blocksRaycasts = group.interactable = shown;
    }

    /// <summary>
    /// The INSPECT plate: a copy of the STAMPS tab's plate (the same kit skin and
    /// keycap) in the bottom right corner (ChromeLayout.InspectPlate), its word
    /// INSPECT over a SPACE keycap, under the overlay beside the PC's tab. A click
    /// does what SPACE does (Press). It lies in the bottom band a lifted paper
    /// keeps clear, so it never covers a paper being read.
    /// </summary>
    private void BuildInspectPlate()
    {
        RectTransform source = stamps != null ? stamps.TabRect : null;
        if (source == null)
            return;
        Transform overlay = pcTab != null ? pcTab.transform.parent : source.parent;
        GameObject copy = Instantiate(source.gameObject, overlay);
        copy.name = "InspectPlate";
        var rect = (RectTransform)copy.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(-ChromeLayout.InspectPlateInset, ChromeLayout.InspectPlateInset);
        rect.sizeDelta = new Vector2(ChromeLayout.InspectPlateWidth, ChromeLayout.InspectPlateTall);

        Transform label = copy.transform.Find("Label");
        if (label != null)
        {
            ((RectTransform)label).anchorMax = new Vector2(0.5f, 1f);
            _inspectLabel = label.GetComponent<TMP_Text>();
            KeyInspectLabel(false);
        }
        Transform cap = copy.transform.Find("Keycap");
        if (cap != null)
        {
            var capRect = (RectTransform)cap;
            capRect.anchorMin = capRect.anchorMax = new Vector2(0.76f, 0.5f);
            capRect.sizeDelta = new Vector2(100f, capRect.sizeDelta.y); // SPACE is wider than TAB
            TMP_Text key = cap.GetComponentInChildren<TMP_Text>();
            key.text = ControlRules.InspectKey;
            key.fontSizeMax = key.fontSize;
            key.fontSizeMin = 10f;
            key.enableAutoSizing = true;
            key.textWrappingMode = TextWrappingModes.NoWrap;
        }

        _inspectGroup = copy.TryGetComponent(out CanvasGroup group) ? group : copy.AddComponent<CanvasGroup>();
        _inspectGroup.alpha = 0f;
        _inspectGroup.blocksRaycasts = false;
        _inspectPlate = copy.GetComponent<Button>();
        _inspectPlate.interactable = true;
        _inspectPlate.onClick.AddListener(() => Press(ControlKey.Inspect));
        _inspectFace = copy.GetComponent<Image>();
        _inspectRim = copy.AddComponent<Outline>();
        _inspectRim.effectColor = InspectLit;
        _inspectRim.effectDistance = new Vector2(3f, -3f);
        _inspectRim.enabled = false;
        BuildInspectFrame(overlay);
        copy.SetActive(true);
    }

    /// <summary>A thin frame in the lit colour round the screen edge while inspect mode is on. It takes no raycasts.</summary>
    private void BuildInspectFrame(Transform overlay)
    {
        var root = new GameObject("InspectFrame", typeof(RectTransform), typeof(CanvasGroup));
        root.transform.SetParent(overlay, false);
        var rect = (RectTransform)root.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        _inspectFrame = root.GetComponent<CanvasGroup>();
        _inspectFrame.alpha = 0f;
        _inspectFrame.blocksRaycasts = _inspectFrame.interactable = false;
        for (int side = 0; side < 4; side++)
        {
            var edge = new GameObject("Edge" + side, typeof(RectTransform), typeof(Image));
            edge.transform.SetParent(root.transform, false);
            var er = (RectTransform)edge.transform;
            bool horizontal = side < 2;
            bool far = side % 2 == 1;
            er.anchorMin = new Vector2(horizontal ? 0f : (far ? 1f : 0f), horizontal ? (far ? 1f : 0f) : 0f);
            er.anchorMax = new Vector2(horizontal ? 1f : (far ? 1f : 0f), horizontal ? (far ? 1f : 0f) : 1f);
            er.pivot = new Vector2(far ? 1f : 0f, far ? 1f : 0f);
            er.sizeDelta = horizontal ? new Vector2(0f, 5f) : new Vector2(5f, 0f);
            er.anchoredPosition = Vector2.zero;
            Image img = edge.GetComponent<Image>();
            img.color = InspectLit;
            img.raycastTarget = false;
        }
    }

    private Outline _inspectRim;
    private CanvasGroup _inspectFrame;

    /// <summary>Puts the plate word for inspect on or off. The copy keeps the source's KeyedText, which rewrites DESK VIEW on every enable and language change: re-key it too.</summary>
    private void KeyInspectLabel(bool on)
    {
        _inspectLabelOn = on;
        string key = on ? "controls.inspectTabOn" : "controls.inspectTab";
        ThemeTag tag = _inspectLabel.GetComponent<ThemeTag>();
        if (tag != null)
            tag.Configure(tag.Role, tag.Part, key, tag.BaseStyle, tag.TextKind, tag.ShrinkToFit);
        if (_inspectLabel.TryGetComponent(out KeyedText keyed))
            keyed.Configure(key, "{0}");
        _inspectLabel.text = UiText.Get(key);
    }

    /// <summary>The INSPECT plate shows while a traveller is at the desk, in the office view and the desk view (not on the PC, the city or the switchboard); lit while inspect mode is on.</summary>
    private void LateUpdate()
    {
        KeepDeskQuiet();
        if (_inspectPlate == null)
            return;
        ControlState s = State();
        bool shown = s.TravellerAtDesk && !s.PcOpen && !s.CityView && !s.Switchboard && !s.Newsletter;
        _inspectGroup.alpha = shown ? 1f : 0f;
        _inspectGroup.blocksRaycasts = _inspectGroup.interactable = shown;
        bool on = inspect != null && inspect.IsOn;
        if (_inspectFace != null)
            _inspectFace.color = on ? InspectLit : Color.white;
        if (_inspectLabel != null && on != _inspectLabelOn)
        {
            KeyInspectLabel(on);
            _inspectRim.enabled = on;
            _inspectFrame.alpha = on ? 1f : 0f;
            HoverHighlighter.InspectCursor = on;
        }
    }

    /// <summary>False while a full-screen view that is not the desk is up (ControlRules.DeskReachable): the slide-in reads it, and the office camera's raycaster is off, so no desk object hovers, lifts, rustles or takes a press under the pointer.</summary>
    public static bool DeskReachable { get; private set; } = true;

    /// <summary>QA only (city_view_quiet's red proof): keeps the desk reachable in every view, as the game did before ControlRules.DeskReachable.</summary>
    public static bool QaDeskAlwaysLive { get; set; }

    private PhysicsRaycaster _deskRaycaster;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { DeskReachable = true; QaDeskAlwaysLive = false; }

    private void KeepDeskQuiet()
    {
        DeskReachable = QaDeskAlwaysLive || ControlRules.DeskReachable(State());
        if (_deskRaycaster == null)
        {
            int mask = LayerMask.GetMask(OfficeLayers.Interactable);
            foreach (PhysicsRaycaster found in FindObjectsByType<PhysicsRaycaster>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!(found is Physics2DRaycaster) && found.eventMask == mask)
                    _deskRaycaster = found;
        }
        if (_deskRaycaster != null)
            _deskRaycaster.enabled = DeskReachable;
    }

    /// <summary>The office as the rules read it now.</summary>
    public ControlState State() => new ControlState(
        pcOpen: view != null && view.Current == OfficeView.MonitorFocus,
        newsletter: booth != null && booth.Phase == BoothPhase.Newsletter,
        travellerAtDesk: booth != null && booth.Phase == BoothPhase.TravellerAtDesk,
        wheelOpen: wheel != null && wheel.IsOpen,
        valueHeld: inspect != null && inspect.ValueHeld,
        inspecting: inspect != null && inspect.IsOn,
        cityView: cityView != null && cityView.IsOn,
        deskView: deskView != null && deskView.IsOn,
        dragging: HoldRegistry.Desk.IsHolding || (desk != null && desk.IsDragging) || (stamps != null && stamps.IsCarrying) || (_switchboard != null && _switchboard.IsDragging),
        textFieldFocused: keyboard != null && keyboard.TextFieldFocused,
        switchboard: _switchboard != null && _switchboard.IsOpen,
        readLifted: DeskDocument.ReadLifted);

    /// <summary>Polls the back-out (Esc, the right mouse button) and the office's keys, once per press.</summary>
    private void Update()
    {
        ShowBackPlate();
        if (InputGate.Blocked)
            return;
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        bool back = (kb != null && kb.escapeKey.wasPressedThisFrame) || (mouse != null && mouse.rightButton.wasPressedThisFrame);
        if (back && (keyboard == null || keyboard.EscapeTakenFrame != Time.frameCount))
            BackOut();
        if (kb == null)
            return;
        if (kb.spaceKey.wasPressedThisFrame && !State().PcOpen) // with the PC up, Space is the PC's inspect (DesktopKeyboard), never the desk's too
            Press(ControlKey.Inspect);
        if (kb.tabKey.wasPressedThisFrame)
            Press(ControlKey.Stamps);
        if (kb.qKey.wasPressedThisFrame)
            Press(ControlKey.Pc);
        if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
            Press(ControlKey.CityLeft);
        if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
            Press(ControlKey.CityRight);
        if (kb.f1Key.wasPressedThisFrame)
            Press(ControlKey.Help);
        if (kb.sKey.wasPressedThisFrame)
            Press(ControlKey.Switchboard);
    }

    /// <summary>Binds the switchboard (SwitchboardView installs itself into the office at load): its keys and back-out come through here.</summary>
    public void BindSwitchboard(SwitchboardView switchboard)
    {
        _switchboard = switchboard;
        if (_pcBack != null) // the plates are built (Start ran): the board's plate joins its canvas
            BuildBoardBack();
    }

    /// <summary>One office key: what ControlRules says it does here, done.</summary>
    public void Press(ControlKey key) => Do(ControlRules.Resolve(key, State()));

    /// <summary>A right-click or Esc: backs out of the innermost mode (ControlRules.BackOut) and returns what it backed out of.</summary>
    public BackOutStep BackOut()
    {
        LastBackOut = ControlRules.BackOut(State());
        switch (LastBackOut)
        {
            case BackOutStep.CancelDrag:
                LetGo();
                break;
            case BackOutStep.CloseWheel:
                wheel.Close();
                break;
            case BackOutStep.ClosePc:
                view.FocusOffice();
                break;
            case BackOutStep.DropValue:
                inspect.DropValue();
                break;
            case BackOutStep.LeaveInspect:
                inspect.SetOn(false);
                break;
            case BackOutStep.LeaveCity:
                cityView.Return();
                break;
            case BackOutStep.LeaveDeskView:
                deskView.Return();
                break;
            case BackOutStep.LeaveSwitchboard:
                _switchboard.Close();
                break;
            case BackOutStep.DropRead:
                ReadTurn.Desk.Drop();
                break;
        }
        return LastBackOut;
    }

    /// <summary>Lets go of what is held: a plug on the switchboard (its own drag, back to its socket), else the hold registry's hold (it cancels its drag: back where it was picked up), else a paper's drag or a carried dater.</summary>
    private void LetGo()
    {
        if (_switchboard != null && _switchboard.CancelDrag())
            return;
        if (HoldRegistry.Desk.IsHolding)
            HoldRegistry.Desk.Cancel();
        else if ((desk == null || !desk.CancelDrag()) && stamps != null)
            stamps.CancelCarry();
    }

    /// <summary>The game lost the focus (Alt+Tab, another window): whatever is held is let go without being committed (BUG-55: the Input System's release on focus loss never drops it).</summary>
    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
            HoldRegistry.Desk.OnFocusLost();
    }

    /// <summary>The PC's grey tab: to the PC, or back to the desk (only while the switch is live).</summary>
    public void TogglePc()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
        if (_pcLive)
            Do(view != null && view.Current == OfficeView.MonitorFocus ? ControlAction.ClosePc : ControlAction.OpenPc);
    }

    /// <summary>Shows the PC's tab as live or not (BoothRules.PcSwitchLive) and labelled for where it goes (<paramref name="pcOpen"/>: back to the desk).</summary>
    public void SetPcTab(bool live, bool pcOpen)
    {
        _pcLive = live;
        if (pcTab != null)
        {
            bool shown = live && !pcOpen; // on the PC the BACK plate is the one way out
            if (pcTab.gameObject.activeSelf != shown)
                pcTab.gameObject.SetActive(shown);
            pcTab.interactable = live;
        }
        if (pcOpen != _pcShownOpen)
            LabelPcTab(pcOpen);
    }

    /// <summary>Does <paramref name="action"/>, closing what is in its way first (the wheel; the city for the desk's tools), so a key does the same from every desk state.</summary>
    private void Do(ControlAction action)
    {
        switch (action)
        {
            case ControlAction.CancelHold:
                LetGo();
                break;
            case ControlAction.ToggleInspect:
                ClearTheDesk();
                if (inspect != null)
                    inspect.Toggle();
                break;
            case ControlAction.ToggleStamps:
                ClearTheDesk();
                if (stamps != null)
                    stamps.ToggleRack();
                break;
            case ControlAction.OpenPc:
                if (wheel != null)
                    wheel.Close();
                if (_switchboard != null)
                    _switchboard.Close();
                if (view != null)
                    view.FocusMonitor();
                break;
            case ControlAction.ClosePc:
                if (view != null)
                    view.FocusOffice();
                break;
            case ControlAction.LookAtCity:
                if (cityView != null)
                    cityView.Look();
                break;
            case ControlAction.LeaveCity:
                if (cityView != null)
                    cityView.Return();
                break;
            case ControlAction.ShowKeys:
                if (!PcFrame.CanOpen)
                    break;
                if (wheel != null)
                    wheel.Close();
                if (_switchboard != null)
                    _switchboard.Close();
                if (view != null)
                    view.FocusMonitor();
                if (keyboard != null && !keyboard.CardOpen)
                    keyboard.ToggleCard();
                break;
            case ControlAction.OpenSwitchboard:
                if (_switchboard == null)
                    break;
                ClearTheDesk();
                if (deskView != null)
                    deskView.Return();
                _switchboard.Open();
                break;
            case ControlAction.LeaveSwitchboard:
                if (_switchboard != null)
                    _switchboard.Close();
                break;
        }
    }

    /// <summary>The desk's tools need the desk: the wheel closes and the view turns back from the city or the switchboard.</summary>
    private void ClearTheDesk()
    {
        if (wheel != null)
            wheel.Close();
        if (cityView != null)
            cityView.Return();
        if (_switchboard != null)
            _switchboard.Close();
    }

    /// <summary>The PC's tab reads "PC · Q" at the desk and "DESK · Q" on the PC.</summary>
    private void LabelPcTab(bool pcOpen)
    {
        _pcShownOpen = pcOpen;
        if (pcTabLabel != null)
            pcTabLabel.text = UiText.Format(pcOpen ? "controls.deskTab" : "controls.pcTab", ControlRules.PcKey);
    }
}
