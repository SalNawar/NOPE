using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The traveller in the office: the layered figure standing behind the desk,
/// shown from presentation until the decision (GameManager.SetTravellerAtDesk),
/// empty otherwise. The office binder stands it at the art office's traveller
/// anchor (Stand: a billboard facing the office camera, sized in metres and
/// tinted into the room's light, since the art is unlit). Its anchor (the
/// figure's shoulders) is the one point the traveller wheel's ring and the
/// speech bubble centre on; its hit zone (the figure above the desk) opens the wheel.
/// A soft contact shadow lies under it (on the sill where the desk hides the feet). It forms out of a
/// short time glitch of its own sprite when shown, and leaves by the same glitch. An approved
/// traveller first walks to the portal ring (Leave): a copy of the figure plays the exit, so the
/// next call is not delayed (MotionKnobs.traveller*; Reduced Motion: a plain fade).
/// </summary>
public sealed class TravellerView : MonoBehaviour
{
    /// <summary>How far above the head top (canvas px) the hit zone reaches: tall hats and buns.</summary>
    private const int HatReach = 120;

    /// <summary>The layered figure (Figure child: a SortingGroup with one renderer per LookLayer; one canvas unit tall, feet at its origin).</summary>
    [SerializeField] private LookSpriteStack figure;

    /// <summary>Where the wheel and the bubble centre (the traveller's shoulders).</summary>
    [SerializeField] private Transform anchor;

    /// <summary>The click box over the figure (opens the wheel).</summary>
    [SerializeField] private BoxCollider hitZone;

    /// <summary>Where the wheel and the bubble centre.</summary>
    public Transform Anchor => anchor;

    /// <summary>The head in world space, from the shoulders to the top of the head (a match line meets the face there; the desk-first redesign, item 11).</summary>
    public Bounds Face
    {
        get
        {
            if (figure == null)
                return new Bounds(transform.position, Vector3.zero);
            Transform body = figure.transform;
            Vector3 shoulders = body.TransformPoint(0f, LookCanvas.LocalY(LookCanvas.Shoulders), 0f);
            Vector3 top = body.TransformPoint(0f, LookCanvas.LocalY(LookCanvas.HeadTop), 0f);
            float size = Vector3.Distance(shoulders, top);
            return new Bounds((shoulders + top) / 2f, new Vector3(size * 0.8f, size, size * 0.1f));
        }
    }

    /// <summary>The top of the head in world space (the speech bubble sits just above it: BubbleLayout).</summary>
    public Vector3 HeadTop => Landmark(LookCanvas.HeadTop);

    /// <summary>The mouth in world space (the speech bubble's tail points at it).</summary>
    public Vector3 Mouth => Landmark(LookCanvas.Mouth);

    /// <summary>A landmark of the look's canvas (pixels from its top) on the figure's centre line, in world space (the anchor without a figure).</summary>
    private Vector3 Landmark(int canvasY) =>
        figure != null ? figure.transform.TransformPoint(0f, LookCanvas.LocalY(canvasY), 0f) : anchor != null ? anchor.position : transform.position;

    private void Awake() => Clear();

    /// <summary>The contact shadow under the figure (a generated soft ellipse, laid flat), made on first use: the binder stands the figure before this view wakes.</summary>
    private SpriteRenderer Shadow => _shadow != null ? _shadow : (_shadow = MakeShadow(transform));

    private SpriteRenderer _shadow;

    /// <summary>The desk top that hides the feet (the shadow lies on it), and the figure height in metres (Stand).</summary>
    private float _sillY, _height = 1.8f;

    /// <summary>The sprite layers' own material (restored when a glitch ends), and the glitch material.</summary>
    private Material _plain, _glitchMaterial;

    /// <summary>The soft ellipse sprite (white, alpha falling off from the middle), made once.</summary>
    private static Sprite _ellipse;

    /// <summary>The glitch that forms the figure (Show), or null.</summary>
    private Coroutine _forming;

    /// <summary>The seconds of the forming glitch Show asked for while this view slept (the booth wakes it after Show: OnEnable starts it); 0 none.</summary>
    private float _formSeconds;

    private void OnEnable()
    {
        if (_formSeconds > 0f && _forming == null)
            _forming = StartCoroutine(Form(_formSeconds));
    }

    /// <summary>How many sorting steps under the live figure the leaving copy is drawn (its shadow lies one step lower).</summary>
    private const int GhostBelow = 2;

    /// <summary>The copy of the figure that is leaving (Depart), or null.</summary>
    private GameObject _ghost;

    /// <summary>The place an approved traveller walks to (Leave), or null.</summary>
    private Vector3? _ring;
    private System.Action _departing;

    /// <summary>How far the shadow's centre stands above the sill, as a share of its height: high enough that the dark band shows above the desk beside the legs.</summary>
    private const float ShadowLift = 0.3f;

    /// <summary>How far in front of the figure (towards the viewer) the shadow stands, in metres: nearer than the hall, so the depth test keeps it.</summary>
    private const float ShadowFront = 0.03f;

    /// <summary>The soft ellipse sprite of a contact shadow (white, alpha falling off from the middle), made once.</summary>
    public static Sprite Ellipse
    {
        get
        {
            if (_ellipse != null)
                return _ellipse;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = Mathf.Sqrt(Mathf.Pow((x + 0.5f) / n * 2f - 1f, 2) + Mathf.Pow((y + 0.5f) / n * 2f - 1f, 2));
                    float a = Mathf.Clamp01((1f - r) / 0.5f); // dark across the middle, soft over the outer half: the sides beside the legs read as a shadow, not a mist
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
                }
            tex.Apply();
            _ellipse = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            _ellipse.hideFlags = HideFlags.HideAndDontSave;
            return _ellipse;
        }
    }

    private static SpriteRenderer MakeShadow(Transform parent)
    {
        var go = new GameObject("Contact shadow");
        go.transform.SetParent(parent, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Ellipse;
        sr.enabled = false;
        return sr;
    }

    /// <summary>The shadow at <paramref name="whole"/> (1 whole figure, 0 none): black, as dark at its centre as the knob says.</summary>
    private static void ShadeShadow(SpriteRenderer shadow, float whole)
    {
        shadow.color = new Color(0f, 0f, 0f, UiMotion.Knobs.travellerShadowAlpha * whole);
        shadow.enabled = whole > 0.001f;
    }

    /// <summary>Stands the shadow at <paramref name="feet"/> (at the sill line when the desk hides the feet: a flat ellipse there would be hidden too, so it stands facing the viewer behind the figure and shows beside the legs), <paramref name="scale"/> times its size, turned with <paramref name="turn"/>, drawn <paramref name="below"/> steps under the figure's group (the leaving copy's shadow lies under the copy, which lies under the live figure).</summary>
    private void PlaceShadow(SpriteRenderer shadow, Vector3 feet, Quaternion turn, float scale, int below = 0)
    {
        MotionKnobs k = UiMotion.Knobs;
        // Equal sorting order, and a step towards the viewer: the shadow then passes the depth test against the hall.
        shadow.transform.SetPositionAndRotation(new Vector3(feet.x, Mathf.Max(feet.y, _sillY) + k.travellerShadowHeight * scale * ShadowLift, feet.z) - turn * Vector3.forward * ShadowFront, turn);
        shadow.transform.localScale = new Vector3(k.travellerShadowWidth * scale, k.travellerShadowHeight * scale, 1f);
        SpriteRenderer layer = figure != null ? figure.GetComponentInChildren<SpriteRenderer>(true) : null;
        if (layer == null)
            return;
        SortingGroup group = figure.GetComponent<SortingGroup>();
        shadow.sortingLayerID = group != null ? group.sortingLayerID : layer.sortingLayerID;
        shadow.sortingOrder = (group != null ? group.sortingOrder : layer.sortingOrder) - below;
        shadow.gameObject.layer = layer.gameObject.layer;
        if (_plain == null)
            _plain = layer.sharedMaterial;
        shadow.sharedMaterial = _plain;
    }

    /// <summary>Sets the glitch of every renderer under <paramref name="root"/> (<paramref name="amount"/> 0 whole, 1 gone; <paramref name="plain"/>: an even fade).</summary>
    private void Glitch(GameObject root, float amount, bool plain, float seed)
    {
        MotionKnobs k = UiMotion.Knobs;
        var block = new MaterialPropertyBlock();
        foreach (SpriteRenderer r in root.GetComponentsInChildren<SpriteRenderer>(true))
        {
            r.sharedMaterial = _glitchMaterial;
            r.GetPropertyBlock(block);
            block.SetFloat("_Glitch", amount);
            block.SetFloat("_Slices", Mathf.Max(1f, k.travellerGlitchSlices));
            block.SetFloat("_Shift", k.travellerGlitchShift * Mathf.Clamp01(k.travellerGlitchStrength));
            block.SetFloat("_Seed", seed);
            block.SetFloat("_Plain", plain ? 1f : 0f);
            r.SetPropertyBlock(block);
        }
    }

    /// <summary>Gives every renderer under <paramref name="root"/> its own material back.</summary>
    private void EndGlitch(GameObject root)
    {
        foreach (SpriteRenderer r in root.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (_plain != null)
                r.sharedMaterial = _plain;
            r.SetPropertyBlock(null);
        }
    }

    /// <summary>True when the glitch can play (the shader is there and the strength knob is above 0); its length in seconds.</summary>
    private bool CanGlitch(out float seconds)
    {
        MotionKnobs k = UiMotion.Knobs;
        seconds = TravellerGlitch.Seconds(k.travellerGlitchStrength, k.travellerGlitchSeconds, k.travellerFadeSeconds, UiMotion.Amount.Still);
        if (seconds <= 0f || figure == null)
            return false;
        if (_glitchMaterial == null)
        {
            Shader shader = Resources.Load<Shader>("TravellerGlitch");
            if (shader == null)
                return false;
            _glitchMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }
        if (_plain == null)
        {
            SpriteRenderer layer = figure.GetComponentInChildren<SpriteRenderer>(true);
            _plain = layer != null ? layer.sharedMaterial : null;
        }
        return _plain != null;
    }

    /// <summary>The figure forms out of the glitch (Show); the shadow comes up with it.</summary>
    private IEnumerator Form(float seconds)
    {
        bool still = UiMotion.Amount.Still;
        float seed = Random.value * 10f;
        for (float t = 0f; t < seconds; t += UiMotion.Delta(Time.unscaledDeltaTime))
        {
            float amount = TravellerGlitch.Amount(t, seconds, true);
            Glitch(figure.gameObject, amount, still, seed);
            ShadeShadow(Shadow, 1f - amount);
            yield return null;
        }
        EndGlitch(figure.gameObject);
        ShadeShadow(Shadow, 1f);
        _forming = null;
        _formSeconds = 0f;
    }

    private void StopForming()
    {
        _formSeconds = 0f;
        if (_forming == null)
            return;
        StopCoroutine(_forming);
        _forming = null;
        if (figure != null && _plain != null)
            EndGlitch(figure.gameObject);
    }

    /// <summary>
    /// Stands the traveller with their feet at <paramref name="feet"/>, turned
    /// to face <paramref name="viewer"/> (around world up only),
    /// <paramref name="height"/> metres from the soles to the top of the head,
    /// tinted <paramref name="tint"/>; the anchor moves to the shoulders and the
    /// hit zone covers the figure from <paramref name="visibleFromY"/> (the desk
    /// top that hides the legs) up past the head.
    /// </summary>
    public void Stand(Vector3 feet, Vector3 viewer, float height, Color tint, float visibleFromY)
    {
        Vector3 away = feet - viewer;
        away.y = 0f;
        transform.SetPositionAndRotation(feet, away.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(away, Vector3.up) : Quaternion.identity);

        if (figure == null)
            return;

        _sillY = visibleFromY;
        _height = height;
        PlaceShadow(Shadow, feet, transform.rotation, 1f);
        Transform body = figure.transform;
        body.localPosition = Vector3.zero;
        body.localRotation = Quaternion.identity;
        body.localScale = Vector3.one * (height / LookCanvas.LocalY(LookCanvas.HeadTop));
        figure.SetTint(tint);

        if (anchor != null)
            anchor.position = body.TransformPoint(0f, LookCanvas.LocalY(LookCanvas.Shoulders), 0f);

        if (hitZone != null)
        {
            float scale = body.localScale.y;
            float halfWidth = LookCanvas.LocalX(LookCanvas.CenterX + LookCanvas.ArmReach) * scale;
            float top = LookCanvas.LocalY(LookCanvas.HeadTop - HatReach) * scale;
            float bottom = Mathf.Clamp(visibleFromY - feet.y, 0f, top);
            hitZone.center = new Vector3(0f, (top + bottom) / 2f, 0f);
            hitZone.size = new Vector3(2f * halfWidth, top - bottom, 0.1f);
        }
    }

    /// <summary>Re-tints the figure (the anime hall's time of day, AnimeHallShiftLink: the art is unlit, the tint sits it into the hall's light).</summary>
    public void Tint(Color tint)
    {
        if (figure != null)
            figure.SetTint(tint);
    }

    /// <summary>The pending leave (Leave), or null.</summary>
    private Coroutine _leaving;

    /// <summary>What runs when the traveller has left (Leave), or null.</summary>
    private System.Action _left;

    /// <summary>
    /// The traveller leaves after <paramref name="seconds"/> (their reaction's
    /// linger, the personalities spec's R4): the figure clears and
    /// <paramref name="left"/> runs; at once for 0 or less (or while this view
    /// is inactive). Showing the next traveller ends the linger at once.
    /// </summary>
    public void Leave(float seconds, System.Action left, Vector3? ring = null, System.Action departing = null)
    {
        EndLinger();
        _ring = ring;
        _departing = departing;
        if (seconds <= 0f || !isActiveAndEnabled)
        {
            Depart();
            left?.Invoke();
            return;
        }
        _left = left;
        _leaving = StartCoroutine(LeaveAfter(seconds));
    }

    /// <summary>The linger runs out after <paramref name="seconds"/>. An approved traveller's walk and glitch-out fill its last seconds (the figure steps away from the counter then), so the bell is free at the same time as before and no copy walks over the next traveller.</summary>
    private System.Collections.IEnumerator LeaveAfter(float seconds)
    {
        float lead = _ring.HasValue && !UiMotion.Amount.Still && UiMotion.Knobs.travellerWalkSeconds > 0f && CanGlitch(out float glitch)
            ? Mathf.Min(seconds, UiMotion.Knobs.travellerWalkSeconds + glitch)
            : 0f;
        float end = Time.time + seconds; // one end time: two waits in a row can add a frame
        yield return new WaitForSeconds(seconds - lead);
        if (lead > 0f)
        {
            Depart();
            while (Time.time < end) yield return null;
        }
        _leaving = null;
        EndLinger();
    }

    /// <summary>Ends a pending leave now: the figure clears and its callback runs (nothing when none is pending).</summary>
    public void EndLinger()
    {
        if (_leaving != null)
        {
            StopCoroutine(_leaving);
            _leaving = null;
        }
        System.Action left = _left;
        _left = null;
        if (left != null)
        {
            Depart();
            left();
        }
    }

    /// <summary>Shows the traveller's look (presentation), ending a previous traveller's linger first; a null look or art shows nobody. The figure forms out of the time glitch (a plain fade under Reduced Motion).</summary>
    public void Show(TravellerLook look, CharacterArt art)
    {
        EndLinger();
        StopForming();
        if (figure == null)
            return;
        figure.Show(look, art);
        if (look == null || art == null)
        {
            ShadeShadow(Shadow, 0f);
            return;
        }
        if (CanGlitch(out float seconds))
        {
            Glitch(figure.gameObject, 1f, UiMotion.Amount.Still, 0f); // gone before the first frame: nothing pops
            ShadeShadow(Shadow, 0f);
            _formSeconds = seconds;
            if (isActiveAndEnabled)
                _forming = StartCoroutine(Form(seconds));
        }
        else
            ShadeShadow(Shadow, 1f);
    }

    /// <summary>
    /// The figure leaves the counter: a copy of it plays the exit (an approved traveller walks to the
    /// portal ring first: a straight, eased path to its place on the screen, shrinking; then both break
    /// up in the glitch; under Reduced Motion a plain fade in place), and the real figure clears at
    /// once, so the next traveller is not delayed. With the glitch off the figure just clears.
    /// </summary>
    private void Depart()
    {
        Vector3? ring = _ring;
        _ring = null;
        System.Action departing = _departing;
        _departing = null;
        departing?.Invoke(); // the speech bubble hides as the figure steps away, not after the walk over an empty counter
        if (figure != null && Shadow != null && Shadow.enabled && isActiveAndEnabled && CanGlitch(out float seconds) && figure.GetComponentInChildren<SpriteRenderer>(false) != null)
        {
            if (_ghost != null)
                Destroy(_ghost);
            _ghost = MakeGhost();
            StartCoroutine(Exit(_ghost, ring, seconds));
        }
        Clear();
    }

    /// <summary>A copy of the figure's drawn sprites in their places (no look, no pose: it only fades), on the glitch material.</summary>
    private GameObject MakeGhost()
    {
        Transform body = figure.transform;
        var root = new GameObject("Traveller leaving");
        root.transform.SetPositionAndRotation(body.position, body.rotation);
        root.transform.localScale = body.lossyScale;
        SortingGroup group = figure.GetComponent<SortingGroup>();
        if (group != null)
        {
            SortingGroup copy = root.AddComponent<SortingGroup>();
            copy.sortingLayerID = group.sortingLayerID;
            copy.sortingOrder = group.sortingOrder - GhostBelow; // behind a next traveller who forms while this one walks away
        }
        foreach (SpriteRenderer r in figure.GetComponentsInChildren<SpriteRenderer>(false))
        {
            if (r.sprite == null)
                continue;
            var part = new GameObject("part");
            part.layer = r.gameObject.layer;
            part.transform.SetParent(root.transform, false);
            part.transform.localPosition = r.transform.localPosition;
            part.transform.localRotation = r.transform.localRotation;
            part.transform.localScale = r.transform.localScale;
            SpriteRenderer c = part.AddComponent<SpriteRenderer>();
            c.sprite = r.sprite;
            c.color = r.color;
            c.flipX = r.flipX;
            c.sortingLayerID = r.sortingLayerID;
            c.sortingOrder = r.sortingOrder;
            c.sharedMaterial = _glitchMaterial;
        }
        root.layer = figure.gameObject.layer;
        return root;
    }

    /// <summary>The exit of <paramref name="ghost"/>: the walk to <paramref name="ring"/> (none: none), then the glitch out.</summary>
    private IEnumerator Exit(GameObject ghost, Vector3? ring, float seconds)
    {
        MotionKnobs k = UiMotion.Knobs;
        bool still = UiMotion.Amount.Still;
        float seed = Random.value * 10f;
        Transform t = ghost.transform;
        Vector3 from = t.position;
        Vector3 size = t.localScale;
        Quaternion turn = transform.rotation;
        SpriteRenderer shadow = MakeShadow(null);
        PlaceShadow(shadow, from, turn, 1f, GhostBelow);
        Glitch(ghost, 0f, still, seed);
        ShadeShadow(shadow, 1f);

        Vector3? to = still || k.travellerWalkSeconds <= 0f ? null : WalkEnd(ring, from);
        if (to.HasValue)
            for (float w = 0f; w < k.travellerWalkSeconds; w += UiMotion.Delta(Time.unscaledDeltaTime))
            {
                float e = TravellerGlitch.Ease(w, k.travellerWalkSeconds);
                float scale = TravellerGlitch.Scale(e, k.travellerWalkShrink);
                t.position = Vector3.Lerp(from, to.Value, e);
                t.localScale = size * scale;
                PlaceShadow(shadow, t.position, turn, scale, GhostBelow);
                yield return null;
            }

        for (float g = 0f; g < seconds; g += UiMotion.Delta(Time.unscaledDeltaTime))
        {
            float amount = TravellerGlitch.Amount(g, seconds, false);
            Glitch(ghost, amount, still, seed);
            ShadeShadow(shadow, 1f - amount);
            yield return null;
        }
        Destroy(shadow.gameObject);
        if (_ghost == ghost)
            _ghost = null;
        Destroy(ghost);
    }

    /// <summary>Where the walking feet end: the ring's place on the screen at the traveller's own distance (so it does not slip behind the hall's picture), its feet a little below the ring's middle; null without a ring or a camera.</summary>
    private Vector3? WalkEnd(Vector3? ring, Vector3 feet)
    {
        Camera cam = ring.HasValue ? Camera.main : null;
        if (cam == null)
            return null;
        Vector3 eye = cam.transform.position;
        Vector3 forward = cam.transform.forward;
        float near = Vector3.Dot(feet - eye, forward);
        float far = Vector3.Dot(ring.Value - eye, forward);
        if (near <= 0.01f || far <= 0.01f)
            return null;
        Vector3 at = eye + (ring.Value - eye) * (near / far);
        at.y -= _height * UiMotion.Knobs.travellerWalkDrop;
        return at;
    }

    private void OnDisable()
    {
        if (_ghost != null)
            Destroy(_ghost);
        _ghost = null;
    }

    /// <summary>A premade's picture changes to what they say (TravellerWheel, as each line with an expression starts in the speech bubble).</summary>
    public void SetExpression(string expression)
    {
        if (figure != null)
            figure.SetExpression(expression);
    }

    /// <summary>The traveller takes a pose's frame on a dialogue beat (TravellerWheel; TravellerPose: an instant swap, held until the next beat; Show starts neutral).</summary>
    public void SetPose(string category)
    {
        if (figure != null)
            figure.SetPose(category);
    }

    /// <summary>Hides the traveller (the decision, or no traveller yet).</summary>
    public void Clear()
    {
        StopForming();
        if (Shadow != null)
            Shadow.enabled = false;
        if (figure != null)
            figure.Clear();
    }
}
