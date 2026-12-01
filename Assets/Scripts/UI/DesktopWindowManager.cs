using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The PC desktop's windows (the PC redesign WN1-WN3, DK8, section 3.2; on
/// the desktop canvas). It owns the one WindowStack and applies it: a window
/// shows while it is open and not minimised, the visible ones take the
/// stack's z-order as their sibling order on the window layer, and the
/// taskbar has one button per open window in open order: the app's desktop
/// glyph (DesktopIcons.GlyphOf) beside its title (BUG-21a: labelled), its
/// title in a hover hint, the focused window's with an accent bar under it,
/// a minimised one's faded; they shrink together as windows open, never
/// under their least, and past that the rest wait behind a chevron at the
/// strip's end whose click brings the next of them forward (TaskbarStrip;
/// the focused window's button always shows): no title is ever cut to a
/// letter and nothing runs over the tray. A click minimises the focused
/// window, else restores and focuses it. While the desktop takes input, the
/// EventSystem sends no navigation events (BUG-58a: no automatic navigation
/// over the desktop's many Selectables, and Enter acts once, through the
/// desktop's own keys, never also as a Submit on the last button clicked).
/// While the desktop takes input (its
/// raycaster is on: BoothRules.DesktopInteractive), a press anywhere on the
/// desktop closes the context menu and the Start menu when it lands outside
/// them, focuses the window under the pointer (its own raycast through the
/// frame camera: a button inside a window takes the pointer-down itself),
/// and on the empty desktop (the wallpaper, the icons and their layer)
/// leaves nothing focused, then tells who listens what was pressed (Pressed:
/// the Investigation app's active pane). It knows the window or icon drag under way, which
/// the Escape chain (DesktopKeyboard, redesign phase 20) may cancel. It runs
/// before the EventSystem (whose script order is -1000) and the office's
/// pollers.
/// </summary>
[DefaultExecutionOrder(-1100)]
public sealed class DesktopWindowManager : MonoBehaviour
{
    /// <summary>The desktop's knobs (the maximise area, the double-click).</summary>
    [SerializeField] private DesktopConfigSO config;

    /// <summary>The desktop canvas's raycaster (on only while the desktop takes input; the press focus uses it).</summary>
    [SerializeField] private GraphicRaycaster raycaster;

    /// <summary>The taskbar's strip of window buttons (a horizontal layout that shrinks them to fit).</summary>
    [SerializeField] private RectTransform taskbarButtons;

    /// <summary>The window button template (inactive, in the strip), cloned per open window.</summary>
    [SerializeField] private Button taskbarButtonTemplate;

    /// <summary>The Start menu's shell (a press outside the menu closes it; Escape closes it).</summary>
    [SerializeField] private DesktopShell shell;

    /// <summary>The desktop's right-click menu (a press outside it closes it; Escape closes it first).</summary>
    [SerializeField] private DesktopContextMenu contextMenu;

    /// <summary>The empty desktop's graphics (the wallpaper and the icon layer): a press on one, or on anything in it (an icon), leaves no window focused.</summary>
    [SerializeField] private Graphic[] emptyDesktop;

    /// <summary>The desktop's icons: a window button shows its app's glyph.</summary>
    [SerializeField] private DesktopIcons icons;

    /// <summary>A minimised window's button tint (flat, faded).</summary>
    [SerializeField] private Color minimisedTint = new Color(1f, 1f, 1f, 0.55f);

    /// <summary>The chevron at the strip's end (the windows that do not fit wait behind it; its label counts them); optional: without it every button shows, shrunk to fit.</summary>
    [SerializeField] private Button overflowButton;

    private readonly WindowStack _stack = new WindowStack();

    /// <summary>Each window put under the stack, by its id, and each id by its window.</summary>
    private readonly Dictionary<string, DesktopWindow> _windows = new Dictionary<string, DesktopWindow>();
    private readonly Dictionary<DesktopWindow, string> _ids = new Dictionary<DesktopWindow, string>();

    private readonly Dictionary<string, TaskbarButton> _buttons = new Dictionary<string, TaskbarButton>();
    private readonly List<string> _scratch = new List<string>();
    private readonly List<RaycastResult> _hits = new List<RaycastResult>();
    private PointerEventData _press;
    private IDesktopDrag _drag;

    /// <summary>Numbers the windows' ids.</summary>
    private int _registered;

    /// <summary>The windows behind the chevron, in taskbar order (reused).</summary>
    private readonly List<string> _hidden = new List<string>();

    /// <summary>True while this manager has the EventSystem's navigation events off (it gives back only what it took).</summary>
    private bool _navigationOff;

    /// <summary>One taskbar button: its glyph, its label (a window without a glyph), its hover hint's text and its focus bar.</summary>
    private struct TaskbarButton
    {
        public Button Button;
        public Image Glyph;
        public TMP_Text Label;
        public TMP_Text Hint;
        public GameObject Focus;
    }

    /// <summary>The focused window, or null (no window has the focus: the desktop's icons take the arrows and Enter).</summary>
    public DesktopWindow FocusedWindow => _stack.Focused != null && _windows.TryGetValue(_stack.Focused, out DesktopWindow w) ? w : null;

    /// <summary>Raised on each press on the desktop with the top graphic under the pointer (null: nothing), before the press's click: the Investigation app makes the pane pressed in its active one.</summary>
    public event System.Action<GameObject> Pressed;

    /// <summary>True while a title-bar or icon drag is under way (Escape cancels it).</summary>
    public bool Dragging => _drag != null;

    /// <summary>The double-click's time, in seconds.</summary>
    public float DoubleClickSeconds => config != null ? config.doubleClickSeconds : 0f;

    /// <summary>The double-click's distance, in desktop units.</summary>
    public float DoubleClickDistance => config != null ? config.doubleClickDistance : 0f;

    private void Awake()
    {
        _stack.Changed += Apply;
        _press = new PointerEventData(EventSystem.current);
        if (taskbarButtonTemplate != null)
            taskbarButtonTemplate.gameObject.SetActive(false);
        if (overflowButton != null)
        {
            overflowButton.onClick.AddListener(BringHiddenForward);
            overflowButton.gameObject.SetActive(false);
        }
        if (config == null)
            Debug.LogWarning("[DesktopWindowManager] No DesktopConfigSO wired: maximise fills the whole desktop and title bars take no double-click. Run Tools > TimeDesk > Build Office UI.", this);
        PcSkin.Install(gameObject, config); // the PC's look (D2), laid over the culture theme once it has themed the scene
    }

    private void OnDestroy()
    {
        _stack.Changed -= Apply;
        Navigation(true);
    }

    /// <summary>Shows the window (a minimised one restores), raised and focused.</summary>
    public void Open(DesktopWindow window)
    {
        if (window != null)
            _stack.Open(Register(window));
    }

    /// <summary>Raises and focuses an open window.</summary>
    public void Focus(DesktopWindow window)
    {
        if (window != null)
            _stack.Focus(Register(window));
    }

    /// <summary>Hides the window, keeping its taskbar button.</summary>
    public void Minimise(DesktopWindow window)
    {
        if (window != null)
            _stack.Minimise(Register(window));
    }

    /// <summary>Closes the window (its taskbar button goes).</summary>
    public void Close(DesktopWindow window)
    {
        if (window != null)
            _stack.Close(Register(window));
    }

    /// <summary>Closes every open window, shown or minimised, and the Start menu (a new case starts on the default screen; pc-08).</summary>
    public void CloseAll()
    {
        _stack.CloseAll();
        if (shell != null)
            shell.CloseStartMenu();
    }

    /// <summary>A window's title changed: its taskbar button reads the new one.</summary>
    public void Retitled(DesktopWindow window)
    {
        if (window != null && _ids.TryGetValue(window, out string id) && _buttons.TryGetValue(id, out TaskbarButton button) && button.Label != null)
            button.Label.text = window.Title;
    }

    /// <summary>True while the window is open, shown or minimised (a window never opened is not).</summary>
    public bool IsOpen(DesktopWindow window) => window != null && _ids.TryGetValue(window, out string id) && _stack.IsOpen(id);

    /// <summary>True while the window is open and minimised.</summary>
    public bool IsMinimised(DesktopWindow window) => window != null && _ids.TryGetValue(window, out string id) && _stack.IsMinimised(id);

    /// <summary>A title-bar or icon drag started (Escape may cancel it).</summary>
    public void BeginDrag(IDesktopDrag drag) => _drag = drag;

    /// <summary>A title-bar or icon drag ended.</summary>
    public void EndDrag(IDesktopDrag drag)
    {
        if (_drag == drag)
            _drag = null;
    }

    /// <summary>Cancels the drag under way: the window or icon goes back where it started (the Escape chain's CancelDrag).</summary>
    public void CancelDrag()
    {
        if (_drag != null)
            _drag.CancelDrag();
    }

    /// <summary>
    /// Puts a window under the stack (a new one gets an id and is hidden until
    /// opened) and returns its id; windows destroyed since (a case's document
    /// windows, closed first) are dropped.
    /// </summary>
    private string Register(DesktopWindow window)
    {
        if (_ids.TryGetValue(window, out string known))
            return known;

        _scratch.Clear();
        foreach (KeyValuePair<string, DesktopWindow> pair in _windows)
            if (pair.Value == null && !_stack.IsOpen(pair.Key))
                _scratch.Add(pair.Key);
        foreach (string gone in _scratch)
        {
            _ids.Remove(_windows[gone]);
            _windows.Remove(gone);
        }

        string id = window.name + "#" + (++_registered).ToString(CultureInfo.InvariantCulture);
        _windows.Add(id, window);
        _ids.Add(window, id);
        if (window.gameObject.activeSelf)
            window.gameObject.SetActive(false);
        return id;
    }

    /// <summary>The windows that showed or went in the last Apply (reused: the game feel animates them once the taskbar is laid out).</summary>
    private readonly List<string> _opened = new List<string>(), _closed = new List<string>();

    /// <summary>
    /// Applies the stack: which windows show, their order, the taskbar's
    /// buttons. A window that shows grows out of its taskbar button with a
    /// spring and window_open (pulled inside the layer first, so it shows on
    /// the screen: DesktopWindow.KeepInside; the motion held inside the
    /// desktop canvas, so no frame carries it off the glass: UiAppear.Within);
    /// one that goes (closed or minimised) shrinks
    /// into the taskbar with window_close, taking no clicks while it goes, then
    /// switches off (UiAppear, the game feel; the stack, not the object, says
    /// what is open).
    /// </summary>
    private void Apply()
    {
        _opened.Clear();
        _closed.Clear();
        foreach (KeyValuePair<string, DesktopWindow> pair in _windows)
        {
            if (pair.Value == null)
                continue;
            bool visible = _stack.IsOpen(pair.Key) && !_stack.IsMinimised(pair.Key);
            GameObject go = pair.Value.gameObject;
            bool showing = go.activeSelf && !UiAppear.IsClosing(go);
            if (showing == visible)
                continue;
            if (visible)
            {
                go.SetActive(true);
                pair.Value.PlaceFirst(IconBandWidth(pair.Value));
                pair.Value.KeepInside();
                _opened.Add(pair.Key);
            }
            else
                _closed.Add(pair.Key);
        }

        IReadOnlyList<string> z = _stack.ZOrder;
        for (int i = 0; i < z.Count; i++)
            if (_windows.TryGetValue(z[i], out DesktopWindow w) && w != null)
                w.transform.SetAsLastSibling();

        string[] covered = CoveredBy(_opened); // read before the open motion starts: every rect is at rest
        ApplyTaskbar();
        if (_opened.Count + _closed.Count > 0)
            AnimateWindows();
        if (covered != null)
            foreach (string id in covered)
                _stack.Minimise(id); // each change applies again; the windows it hides animate there
    }

    /// <summary>The icon band's width on the layer <paramref name="window"/> sits on (the desktop's icons keep to it: a window first opens right of it).</summary>
    private float IconBandWidth(DesktopWindow window)
    {
        if (config == null || !(window.transform.parent is RectTransform layer))
            return 0f;
        Rect rect = layer.rect;
        return config.IconBand(rect.width, rect.height).AreaWidth;
    }

    /// <summary>
    /// The visible windows that a window of <paramref name="shown"/> covers by the
    /// config's share (WindowPlace.Covers), or null: a window half under another
    /// shows only a strip of cut words, so it waits on the taskbar. The Lens
    /// screen takes no part (it is the case's own screen, over the windows).
    /// </summary>
    private string[] CoveredBy(List<string> shown)
    {
        _covered.Clear();
        foreach (string id in shown)
        {
            DesktopWindow top = _windows[id];
            if (top.TryGetComponent(out InvestigationApp _))
                continue;
            DeskRect topRect = Placed(top);
            foreach (KeyValuePair<string, DesktopWindow> pair in _windows)
                if (pair.Value != null && pair.Key != id && !shown.Contains(pair.Key) && !_covered.Contains(pair.Key)
                    && _stack.IsOpen(pair.Key) && !_stack.IsMinimised(pair.Key) && !UiAppear.IsClosing(pair.Value.gameObject)
                    && !pair.Value.TryGetComponent(out InvestigationApp _)
                    && WindowPlace.Covers(topRect, Placed(pair.Value), config != null ? config.windowCoverShare : 0.25f))
                    _covered.Add(pair.Key);
        }
        return _covered.Count > 0 ? _covered.ToArray() : null;
    }

    private readonly List<string> _covered = new List<string>();

    /// <summary>A window's rect on the glass, in desktop units (the windows sit on different layers).</summary>
    private DeskRect Placed(DesktopWindow window)
    {
        var rect = (RectTransform)window.transform;
        RectTransform glass = Glass;
        Rect own = rect.rect;
        Vector3 centre = glass.InverseTransformPoint(rect.TransformPoint(own.center));
        Vector3 scale = new Vector3(rect.lossyScale.x / glass.lossyScale.x, rect.lossyScale.y / glass.lossyScale.y, 1f);
        return new DeskRect(centre.x, centre.y, own.width * scale.x, own.height * scale.y);
    }

    /// <summary>The windows that showed grow out of the taskbar, those that went shrink into it (the taskbar laid out first, so a new button is where it will be).</summary>
    private void AnimateWindows()
    {
        if (taskbarButtons != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(taskbarButtons);
        foreach (string id in _opened)
        {
            UiAppear.Of(_windows[id].gameObject, AppearStyle.Pop).Within(Glass).Open(TaskbarPoint(id, _windows[id]));
            Sounds.Play(SoundCues.WindowOpen);
        }
        foreach (string id in _closed)
        {
            UiAppear.Of(_windows[id].gameObject, AppearStyle.Pop).Within(Glass).Close(TaskbarPoint(id, _windows[id]));
            Sounds.Play(SoundCues.WindowClose);
        }
    }

    /// <summary>The desktop canvas's rect, the glass (the frame camera draws it exactly there): a window's motion stays inside it.</summary>
    private RectTransform Glass
    {
        get
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            return canvas != null ? canvas.rootCanvas.transform as RectTransform : null;
        }
    }

    /// <summary>Where window <paramref name="id"/> grows from or shrinks into: its taskbar button, else the taskbar's strip, else its own place.</summary>
    private Vector3 TaskbarPoint(string id, DesktopWindow window)
    {
        if (_buttons.TryGetValue(id, out TaskbarButton button) && button.Button != null)
            return button.Button.transform.position;
        return taskbarButtons != null ? taskbarButtons.position : window.transform.position;
    }

    /// <summary>One button per open window in open order: the glyph (or the title), the title in its hint, the focus bar when focused, faded when minimised.</summary>
    private void ApplyTaskbar()
    {
        if (taskbarButtons == null || taskbarButtonTemplate == null)
            return;

        RemoveClosedButtons();
        IReadOnlyList<string> order = _stack.TaskbarOrder;
        for (int i = 0; i < order.Count; i++)
            if (_windows.TryGetValue(order[i], out DesktopWindow window) && window != null)
                ShowButton(order[i], window);
        FitButtons(order);
    }

    /// <summary>
    /// The buttons share the strip (TaskbarStrip.Fit): each as wide as the fit
    /// says; those that do not fit wait behind the chevron, except the focused
    /// window's, which takes the last shown place.
    /// </summary>
    private void FitButtons(IReadOnlyList<string> order)
    {
        _hidden.Clear();
        float least = config != null ? config.taskbarButtonLeast : 120f;
        float preferred = config != null ? Mathf.Max(config.taskbarButtonWidth, least) : least;
        float chevron = config != null ? config.taskbarChevronWidth : 48f;
        HorizontalLayoutGroup row = taskbarButtons.GetComponent<HorizontalLayoutGroup>();
        float spacing = row != null ? row.spacing : 0f;
        float room = taskbarButtons.rect.width - (row != null ? row.padding.horizontal : 0);
        int count = _buttons.Count;
        TaskbarFit fit = overflowButton != null && room > 0f
            ? TaskbarStrip.Fit(count, room, preferred, least, spacing, chevron)
            : new TaskbarFit(count, preferred, false);

        // The focused window's button always shows: past the fit, it takes the last shown place.
        int focusedAt = -1;
        for (int i = 0; i < order.Count; i++)
            if (order[i] == _stack.Focused)
                focusedAt = i;
        int plain = focusedAt >= fit.Shown && fit.Shown > 0 ? fit.Shown - 1 : fit.Shown;

        int shown = 0;
        for (int i = 0; i < order.Count; i++)
        {
            if (!_buttons.TryGetValue(order[i], out TaskbarButton button) || button.Button == null)
                continue;
            bool show = shown < plain || (i == focusedAt && fit.Shown > 0);
            if (show)
                shown++;
            else
                _hidden.Add(order[i]);
            if (button.Button.gameObject.activeSelf != show)
                button.Button.gameObject.SetActive(show);
            if (show && button.Button.TryGetComponent(out LayoutElement size))
            {
                size.minWidth = Mathf.Min(fit.Width, least);
                size.preferredWidth = fit.Width;
            }
            if (show)
                Label(button, fit.Width);
        }

        if (overflowButton == null)
            return;
        bool chevronShown = _hidden.Count > 0;
        if (overflowButton.gameObject.activeSelf != chevronShown)
            overflowButton.gameObject.SetActive(chevronShown);
        overflowButton.transform.SetAsLastSibling();
        TMP_Text waiting = overflowButton.GetComponentInChildren<TMP_Text>(true);
        if (chevronShown && waiting != null)
            waiting.text = TaskbarStrip.ChevronLabel(_hidden.Count); // a glyph and a count: no key, so a theme refresh never writes a template over it
    }

    /// <summary>
    /// A shown button's title (UI-14): beside its glyph while the button is at
    /// least the config's label width (cut with an ellipsis, never mid-letter),
    /// else the glyph alone, the title in its hover hint; a window with no
    /// glyph always shows its title.
    /// </summary>
    private void Label(TaskbarButton button, float width)
    {
        if (button.Label == null)
            return;
        bool glyph = button.Glyph != null && button.Glyph.gameObject.activeSelf;
        bool show = !glyph || PcSkinRules.TaskbarShowsLabel(width, config != null ? config.taskbarLabelLeast : 0f);
        button.Label.overflowMode = TextOverflowModes.Ellipsis;
        button.Label.textWrappingMode = TextWrappingModes.NoWrap;
        if (button.Label.gameObject.activeSelf != show)
            button.Label.gameObject.SetActive(show);
        if (button.Glyph == null)
            return;
        RectTransform at = button.Glyph.rectTransform;
        if (_glyphSize <= 0f)
            _glyphSize = at.sizeDelta.x; // the builder's glyph beside a title
        float size = show ? _glyphSize : Mathf.Max(_glyphSize, GlyphAloneSize);
        at.sizeDelta = new Vector2(size, size);
        at.anchoredPosition = new Vector2(show ? size / 2f + GlyphInset : width / 2f, at.anchoredPosition.y);
    }

    /// <summary>A taskbar glyph's inset from its button's left edge while the title shows beside it (the builder's PcSize.M).</summary>
    private const float GlyphInset = 12f;

    /// <summary>A taskbar glyph's size when it shows alone (desktop units): larger than beside a title, so a button with no title still reads.</summary>
    private const float GlyphAloneSize = 48f;

    /// <summary>The glyph's size beside a title (the built one), read from the first button.</summary>
    private float _glyphSize;

    /// <summary>The chevron: the first window waiting behind it comes forward (restored and focused, so its button shows); each click brings the next.</summary>
    private void BringHiddenForward()
    {
        if (_hidden.Count > 0)
            _stack.Open(_hidden[0]);
    }

    /// <summary>Removes the buttons of closed (or destroyed) windows.</summary>
    private void RemoveClosedButtons()
    {
        _scratch.Clear();
        foreach (KeyValuePair<string, TaskbarButton> pair in _buttons)
            if (!_stack.IsOpen(pair.Key) || !_windows.TryGetValue(pair.Key, out DesktopWindow w) || w == null)
                _scratch.Add(pair.Key);
        foreach (string gone in _scratch)
        {
            if (_buttons[gone].Button != null)
                Destroy(_buttons[gone].Button.gameObject);
            _buttons.Remove(gone);
        }
    }

    /// <summary>A window's button, last in the strip so far: its title and its look.</summary>
    private void ShowButton(string id, DesktopWindow window)
    {
        if (!_buttons.TryGetValue(id, out TaskbarButton button))
        {
            Button clone = Instantiate(taskbarButtonTemplate, taskbarButtons);
            clone.gameObject.name = "WindowButton";
            clone.gameObject.SetActive(true);
            clone.onClick.AddListener(() => _stack.TaskbarClick(id));
            Transform glyph = clone.transform.Find("Glyph"), label = clone.transform.Find("Label"), hint = clone.transform.Find("Hint/Label"), focus = clone.transform.Find("Focus");
            button = new TaskbarButton
            {
                Button = clone,
                Glyph = glyph != null ? glyph.GetComponent<Image>() : null,
                Label = label != null ? label.GetComponent<TMP_Text>() : null,
                Hint = hint != null ? hint.GetComponent<TMP_Text>() : null,
                Focus = focus != null ? focus.gameObject : null,
            };
            Sprite sprite = icons != null ? icons.GlyphOf(window) : null;
            if (button.Glyph != null)
            {
                button.Glyph.sprite = sprite;
                button.Glyph.gameObject.SetActive(sprite != null);
            }
            if (button.Label != null)
                button.Label.gameObject.SetActive(true); // a button names its window beside its glyph while it is wide enough (Label, UI-14)
            _buttons.Add(id, button);
        }

        button.Button.transform.SetAsLastSibling();
        if (button.Label != null)
            button.Label.text = window.Title;
        if (button.Hint != null)
            button.Hint.text = window.Title;
        if (button.Focus != null && button.Focus.activeSelf != (_stack.Focused == id))
            button.Focus.SetActive(_stack.Focused == id);
        ColorBlock colours = button.Button.colors;
        colours.normalColor = _stack.IsMinimised(id) ? minimisedTint : Color.white;
        colours.selectedColor = colours.normalColor;
        button.Button.colors = colours;
    }

    /// <summary>Polls the press while the desktop takes input (the EventSystem's navigation events off meanwhile, and while the PC frame's picture moves, when the raycaster is held off: PcFrame.PictureMoving).</summary>
    private void Update()
    {
        bool live = raycaster != null && raycaster.isActiveAndEnabled;
        Navigation(!live && !PcFrame.PictureMoving);
        if (InputGate.Blocked)
            return;
        if (!live)
            return;

        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            Press(mouse.position.ReadValue());
    }

    /// <summary>
    /// A press on the desktop at a screen point: it plays the press's one
    /// sound (a switch's toggle, else the mouse click: PcPressCue); outside
    /// the context menu or the Start menu it closes that menu; in a window it
    /// focuses that window; on the empty desktop it leaves nothing focused.
    /// </summary>
    private void Press(Vector2 screen)
    {
        GameObject top = TopHit(screen);
        Sounds.Play(PcPressCue.For(IsSwitch(top))); // one press, one sound: a switch's toggle, else the mouse click (BUG-21c, F3)
        Pressed?.Invoke(top);
        if (contextMenu != null && contextMenu.IsOpen && !contextMenu.IsPart(top))
            contextMenu.Close();
        if (shell != null && shell.StartMenuOpen && !shell.IsStartMenuPart(top))
            shell.CloseStartMenu();
        if (top == null)
            return;

        foreach (KeyValuePair<string, DesktopWindow> pair in _windows)
            if (pair.Value != null && top.transform.IsChildOf(pair.Value.transform))
            {
                _stack.Focus(pair.Key);
                return;
            }

        if (emptyDesktop == null)
            return;
        foreach (Graphic g in emptyDesktop)
            if (g != null && top.transform.IsChildOf(g.transform))
            {
                _stack.ClearFocus();
                return;
            }
    }

    /// <summary>The EventSystem's navigation events on (<paramref name="on"/>), or off while the desktop takes input; it gives back only what it took.</summary>
    private void Navigation(bool on)
    {
        EventSystem events = EventSystem.current;
        if (events == null)
            return;
        if (on && _navigationOff)
        {
            events.sendNavigationEvents = true;
            _navigationOff = false;
        }
        else if (!on && !_navigationOff && events.sendNavigationEvents)
        {
            events.sendNavigationEvents = false;
            _navigationOff = true;
        }
    }

    /// <summary>True when <paramref name="hit"/> is part of a switch (a Toggle, or a control marked PcSwitch): its press plays the toggle.</summary>
    private static bool IsSwitch(GameObject hit)
    {
        Selectable control = hit != null ? hit.GetComponentInParent<Selectable>() : null;
        return control != null && (control is Toggle || control.TryGetComponent(out PcSwitch _));
    }

    /// <summary>The top graphic under a screen point on the desktop canvas (through its event camera), or null.</summary>
    private GameObject TopHit(Vector2 screen)
    {
        _press.position = screen;
        _hits.Clear();
        raycaster.Raycast(_press, _hits);

        GameObject top = null;
        int depth = int.MinValue;
        foreach (RaycastResult hit in _hits)
            if (hit.gameObject != null && hit.depth > depth)
            {
                depth = hit.depth;
                top = hit.gameObject;
            }
        return top;
    }
}
