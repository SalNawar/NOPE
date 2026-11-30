using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The travellers waiting behind the one at the desk (the audit's hall-art-13, the D5 queue): one dim figure
/// per waiting traveller, up to DeskConfigSO.hallQueueLimit, standing in line behind the traveller's spot.
/// Each figure is a premade pose sprite with a contact shadow. When a verdict ends a slot the front figure
/// leaves the line, every other figure steps one place forward and a new one joins at the back.
/// </summary>
public sealed class HallQueue : MonoBehaviour
{
    private static readonly string[] Poses =
    {
        "CharacterPoses/egypt-current-explaining", "CharacterPoses/greece-current-guarded",
        "CharacterPoses/greece-current-explaining", "CharacterPoses/egypt-current-guarded"
    };

    private sealed class Figure
    {
        public Transform Root;
        public int Slot;
    }

    private readonly List<Figure> _line = new List<Figure>();
    private DayOrchestrator _orchestrator;
    private Transform _traveller;
    private Vector3 _viewer;
    private DeskConfigSO _config;
    private SpriteRenderer _reference;
    private int _last = -1, _made;

    /// <summary>The figures in line, the front first (a QA rig reads them).</summary>
    public IReadOnlyList<Transform> Figures
    {
        get
        {
            var list = new List<Transform>(_line.Count);
            foreach (Figure f in _line)
                list.Add(f.Root);
            return list;
        }
    }

    /// <summary>How many figures the waiting travellers call for now.</summary>
    public int Expected => _orchestrator != null && _config != null ? DaySlotSequencer.QueueFigures(_orchestrator.Waiting, _config.hallQueueLimit) : 0;

    /// <summary>The traveller's spot (its feet), the camera it faces away from and the knobs; the binder calls it at every bind.</summary>
    public void Bind(TravellerView traveller, Vector3 viewer, DeskConfigSO config)
    {
        _traveller = traveller.transform;
        _viewer = viewer;
        _config = config;
        _reference = traveller.GetComponentInChildren<SpriteRenderer>(true);
        _last = -1;
    }

    private void Update()
    {
        if (_traveller == null || _reference == null)
            return;
        if (_orchestrator == null)
        {
            _orchestrator = FindAnyObjectByType<DayOrchestrator>(FindObjectsInactive.Include);
            if (_orchestrator == null)
                return;
        }
        int waiting = _orchestrator.Waiting;
        if (waiting != _last)
        {
            Retarget(waiting, _last < 0 ? 0 : _last - waiting);
            _last = waiting;
        }
        float step = _config.hallQueueSpeed * UiMotion.Delta(Time.deltaTime);
        foreach (Figure f in _line)
        {
            Vector3 to = SlotPoint(f.Slot);
            f.Root.position = UiMotion.Amount.Still ? to : Vector3.MoveTowards(f.Root.position, to, step);
        }
    }

    /// <summary>Lets the front <paramref name="left"/> figures go, moves the others up and fills the back to the wanted count.</summary>
    private void Retarget(int waiting, int left)
    {
        bool first = _last < 0;
        for (int i = 0; i < left && _line.Count > 0; i++)
        {
            Destroy(_line[0].Root.gameObject);
            _line.RemoveAt(0);
        }
        int want = DaySlotSequencer.QueueFigures(waiting, _config.hallQueueLimit);
        while (_line.Count > want)
        {
            Destroy(_line[_line.Count - 1].Root.gameObject);
            _line.RemoveAt(_line.Count - 1);
        }
        for (int i = 0; i < _line.Count; i++)
            _line[i].Slot = i;
        while (_line.Count < want)
        {
            Figure f = Make(_line.Count);
            if (first)
                f.Root.position = SlotPoint(f.Slot);
            _line.Add(f);
        }
    }

    /// <summary>Where slot <paramref name="slot"/> (0 the front) stands: to the right of the traveller and back, away from the camera.</summary>
    private Vector3 SlotPoint(int slot)
    {
        Vector3 back = Vector3.ProjectOnPlane(_traveller.position - _viewer, Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, back);
        Vector2 at = _config.hallQueueFirst + _config.hallQueueStep * slot;
        return _traveller.position + right * at.x + back * at.y;
    }

    private Figure Make(int slot)
    {
        var root = new GameObject("Queue figure " + _made);
        root.transform.SetParent(transform, false);
        root.transform.rotation = _traveller.rotation;
        var body = new GameObject("Body").AddComponent<SpriteRenderer>();
        body.transform.SetParent(root.transform, false);
        body.transform.localScale = Vector3.one * (_config.travellerHeight / LookCanvas.LocalY(LookCanvas.HeadTop));
        body.sprite = Resources.Load<Sprite>(Poses[_made++ % Poses.Length]);
        body.color = _config.hallQueueTint;
        Style(body, _reference.sortingLayerID, _reference);
        var shadow = new GameObject("Contact shadow").AddComponent<SpriteRenderer>();
        shadow.transform.SetParent(root.transform, false);
        shadow.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        shadow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        shadow.transform.localScale = new Vector3(UiMotion.Knobs.travellerShadowWidth, UiMotion.Knobs.travellerShadowHeight, 1f);
        shadow.sprite = TravellerView.Ellipse;
        shadow.color = new Color(0f, 0f, 0f, UiMotion.Knobs.travellerShadowAlpha);
        Style(shadow, _reference.sortingLayerID, _reference);
        root.transform.position = SlotPoint(slot + 1);
        return new Figure { Root = root.transform, Slot = slot };
    }

    /// <summary>Draws <paramref name="r"/> like the traveller's layers: their sorting layer, order (equal, so depth sorts) and material.</summary>
    private static void Style(SpriteRenderer r, int layerId, SpriteRenderer reference)
    {
        SortingGroup group = reference.GetComponentInParent<SortingGroup>();
        r.sortingLayerID = layerId;
        r.sortingOrder = group != null ? group.sortingOrder : reference.sortingOrder;
        r.gameObject.layer = reference.gameObject.layer;
        r.sharedMaterial = reference.sharedMaterial;
    }
}
