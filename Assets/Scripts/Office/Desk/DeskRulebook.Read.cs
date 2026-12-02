using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The rulebook folder's lift to read (folder-read-lift, the director's call of 2026-12-02: in the wide desk view its print
/// was 5.7 px x-height at 1920x1080 and 4.2 px at 1280x1024). In the desk view a click on the open folder lifts it toward the
/// eye, as a click lifts a paper (D65, D82): the same pose rule (ReadClose.Fill and Clamp, DeskDocument.ReadPlace), the same
/// clock (readClose.seconds, DeskZones.Ease) and the same one turn (ReadTurn.Desk: one thing lifted at a time). It stays
/// lifted through every click on it (a tab, PREV, NEXT, a row: they act as at rest; DeskViewRules.FolderLiftedAfterClick)
/// and goes down at a press outside it, a right-click or Esc (ControlRules.BackOut's DropRead), a drag of it (the drag holds
/// it as at rest: ReadAtRest), the folder shutting or the desk view ending. Hover does nothing.
/// </summary>
public sealed partial class DeskRulebook
{
    /// <summary>True while a click holds the folder lifted (the lift's clock goes to 1).</summary>
    private bool _readPinned;

    /// <summary>The lift's clock: 0 at rest, 1 lifted (linear; drawn through DeskZones.Ease).</summary>
    private float _readNow;

    /// <summary>The camera the folder lifts toward.</summary>
    private Camera _readEye;

    /// <summary>The frame of the last left press on one of the folder's boxes, the frame of the last left press seen anywhere (judged a frame later: the press on a box may come in the next frame), and whether the folder was open at its press.</summary>
    private int _pressedFrame = -1, _pressSeen = -1;
    private bool _openAtPress;

    /// <summary>The booklet's rest pose under the lift (root-local place, turn, scale), last drawn (ShowMotion).</summary>
    private Vector3 _readRestLocal, _readRestScale = Vector3.one;
    private Quaternion _readRestTurn = Quaternion.identity;

    /// <summary>Every box on the folder notes its press; a click on any but the cover lifts or keeps the lift (a rules or seal row in inspect mode picks, which lifts nothing at rest). A drag begun on the lifted folder holds it as at rest.</summary>
    private void WireRead()
    {
        foreach (Clickable c in rows.Concat(paperRows).Concat(sealRows).Concat(tabs).Append(guidePrev).Append(guideNext).Append(card))
        {
            if (c == null)
                continue;
            bool pickRow = rows.Contains(c) || sealRows.Contains(c);
            c.Pressed += ReadPressed;
            c.onClick.AddListener(() => ReadClicked(pickRow && _inspecting));
        }
        if (folderCover != null && folderCover.CoverClick != null)
            folderCover.CoverClick.Pressed += ReadPressed;
        if (drag != null)
            drag.PressAtRest = ReadAtRest;
    }

    private void ReadPressed()
    {
        _pressedFrame = Time.frameCount;
        _openAtPress = !Shut;
    }

    /// <summary>A left click on the folder: it lifts (or stays lifted) by DeskViewRules.FolderLiftedAfterClick. A shut folder only opens.</summary>
    private void ReadClicked(bool picked)
    {
        bool pin = DeskViewRules.FolderLiftedAfterClick(_readPinned, DeskView.PapersOpen, _openAtPress && !Shut && !_pocketed, picked);
        if (pin == _readPinned)
            return;
        int id = GetInstanceID();
        if (pin)
        {
            _readEye = Camera.main;
            ReadTurn.Desk.Leave(id);
            _readPinned = _readEye != null && ReadTurn.Desk.Want(id, true);
        }
        else
        {
            _readPinned = false;
            ReadTurn.Desk.Want(id, false);
        }
    }

    /// <summary>After the frame's input: the lift ends when it should (a press outside, the turn gone, a drag, shut, carried, the desk view ended), then its clock steps and the folder is drawn.</summary>
    private void LateUpdate()
    {
        int id = GetInstanceID();
        Mouse mouse = Mouse.current;
        bool outside = false;
        if (_pressSeen >= 0 && Time.frameCount > _pressSeen)
        {
            outside = _pressedFrame < _pressSeen;
            _pressSeen = -1;
        }
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            _pressSeen = Time.frameCount;
        if (_readPinned && (outside || !DeskView.PapersOpen || ReadTurn.Desk.Lifted != id || (drag != null && drag.IsDragging) || Shut || _pocketed
                            || _carry.Running || (card != null && !card.Interactable)))
            _readPinned = false;
        if (!_readPinned)
            ReadTurn.Desk.Want(id, false);
        float goal = _readPinned && _readEye != null ? 1f : 0f;
        if (_readNow == goal && goal == 0f)
            return;
        float seconds = MotionPreference.Reduced || _config == null ? 0f : _config.readClose.seconds;
        _readNow = seconds > 0f ? Mathf.MoveTowards(_readNow, goal, Time.unscaledDeltaTime / seconds) : goal;
        ShowMotion();
    }

    /// <summary>ShowMotion's last step: notes the rest pose just drawn and, while the lift's clock runs, eases the booklet from it toward the reading pose (ReadPose).</summary>
    private void ShowRead()
    {
        _readRestLocal = booklet.localPosition;
        _readRestTurn = booklet.localRotation;
        _readRestScale = booklet.localScale;
        if (_readNow <= 0f || _readEye == null || !ReadPose(_readEye, out Vector3 at, out Quaternion turn, out float ratio, out float magnify))
            return;
        float e = DeskZones.Ease(_readNow);
        booklet.localPosition = Vector3.LerpUnclamped(_readRestLocal, at, e);
        booklet.localRotation = Quaternion.SlerpUnclamped(_readRestTurn, turn, e);
        booklet.localScale = _readRestScale * ReadClose.LiftScale(1f, ratio, magnify, e); // the screen size grows evenly, as a paper's (no pop in the last frame)
    }

    /// <summary>
    /// The reading pose (booklet-local place, turn and scale under the root), from the folder as drawn at rest: its whole open
    /// box seen through <paramref name="eye"/> grows until it fills the room above the bottom band, a margin round it
    /// (ReadClose.Fill, Clamp: a paper's rule), faces the eye and lies nearer it, in front of every prop (DeskDocument.ReadPlace).
    /// False without its box, in an orthographic view or when it lies behind the eye.
    /// </summary>
    private bool ReadPose(Camera eye, out Vector3 at, out Quaternion turn, out float ratio, out float magnify)
    {
        at = default;
        turn = Quaternion.identity;
        ratio = magnify = 1f;
        if (_cardBox == null || _config == null || eye.orthographic)
            return false;
        Transform t = _cardBox.transform;
        Vector3 centre = t.TransformPoint(_cardCentre), h = _cardSize / 2f;
        float depth = eye.WorldToScreenPoint(centre).z;
        if (depth <= 0f)
            return false;
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            Vector3 s = eye.WorldToScreenPoint(t.TransformPoint(_cardCentre + new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z)));
            min = Vector2.Min(min, s);
            max = Vector2.Max(max, s);
        }
        float w = max.x - min.x, ht = max.y - min.y;
        PaperRealSizes knobs = _config.readClose;
        float margin = Mathf.Max(0f, knobs.marginShare) * Screen.height, side = Mathf.Max(0f, knobs.sideShare) * Screen.width, bottom = knobs.bottomMargin * Screen.height;
        magnify = ReadClose.Cap(ReadClose.Fill(w, ht, Screen.width - 2f * side, Screen.height - margin, bottom), w, ht, Screen.width, Screen.height, knobs.folderCap);
        // lift-fit 2: centred in the room above the bottom band
        (float x, float y) = ReadClose.Clamp(Screen.width / 2f, (bottom + Screen.height - margin) / 2f, w * magnify / 2f + side, ht * magnify / 2f, Screen.width, Screen.height - margin, bottom);
        Rect box = Rect.MinMaxRect(x - w * magnify / 2f, y - ht * magnify / 2f, x + w * magnify / 2f, y + ht * magnify / 2f);
        if (!DeskDocument.ReadPlace(GetInstanceID(), eye, depth, box, DeskDocument.OnTopRatio(eye, transform.position.y, _config), out Vector3 world, out ratio))
            return false;
        float k = ratio * magnify;
        // turned the least way that faces the page to the eye (in the top view it barely turns), grown by k about the box's centre at the lifted place
        Quaternion faced = Quaternion.FromToRotation(booklet.up, -eye.transform.forward) * booklet.rotation;
        Vector3 pivot = world - faced * Quaternion.Inverse(booklet.rotation) * (centre - booklet.position) * k;
        at = transform.InverseTransformPoint(pivot);
        turn = Quaternion.Inverse(transform.rotation) * faced;
        return true;
    }

    /// <summary>Where a point on the drawn folder lies at rest (DeskDraggable.PressAtRest, TryBoxCorners): on the lifted folder, the same point of the booklet in its rest pose; else the point itself.</summary>
    private Vector3 ReadAtRest(Vector3 world)
    {
        if (_readNow <= 0f || booklet == null)
            return world;
        Vector3 local = booklet.InverseTransformPoint(world);
        return transform.TransformPoint(_readRestLocal + _readRestTurn * Vector3.Scale(local, _readRestScale));
    }
}
