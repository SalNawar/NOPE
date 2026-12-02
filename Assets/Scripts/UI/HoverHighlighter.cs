using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// One persistent instance (created by InteractionFeedbackBootstrap). Each frame
/// it reads what the pointer is over from the EventSystem (reusing the Input
/// System UI module's own raycast) and, when that changes, moves the hover
/// highlight and swaps the cursor: the hand cursor on any interactable
/// Clickable (an office object) or Selectable (UI), the arrow elsewhere
/// (Saleh's D15). A paper, the rulebook and its tabs (an IHoverLift on the
/// Clickable or above it) lift, Papers, Please-style, and get no outline; a
/// prop gets a thin rim of InteractionFeedbackSO.outlinePixels round its
/// silhouette: its meshes drawn again through Graphics.RenderMesh in two
/// steps, every frame while hovered, only on the camera the pointer's raycast
/// looks through (BUG-10a; no scene objects, no renderer features, the art's
/// own objects untouched): first as they are into the stencil (the mask: its
/// whole silhouette), then pushed out in screen space from the mesh's centre
/// where the mask is not (the hull: TimeDesk/HoverHull), so only a rim around
/// the silhouette shows, never depth-tested against the desk under it (the
/// review of the desk v3 capture: the felt and the shell cut the old rim into
/// dashes) and never over the object itself, thin parts included. The rim is
/// the same screen px for every object, and it fades in on the new object and
/// out on the old one (outlineFadeSeconds, HoverFade; a cut under Reduced
/// Motion): it never pops. While anything is held (HoldRegistry.Desk) nothing
/// is hovered: no outline or lift flashes under a carried paper. A Clickable
/// with no outline renderers (a hit zone) gets the hand cursor only.
/// </summary>
public sealed class HoverHighlighter : MonoBehaviour
{
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int WidthPxId = Shader.PropertyToID("_WidthPx");
    private static readonly int CentreId = Shader.PropertyToID("_Centre"), HalfId = Shader.PropertyToID("_Half");
    private static readonly int MaskId = Shader.PropertyToID("_Mask");
    private static readonly int StencilCompId = Shader.PropertyToID("_StencilComp");
    private static readonly int StencilPassId = Shader.PropertyToID("_StencilPass");
    private static readonly int ColorMaskId = Shader.PropertyToID("_ColorMask");

    /// <summary>The hull's and the mask's render queues: every mask (Transparent+49) draws before every hull (Transparent+50), whatever the objects' distances.</summary>
    public const int HullQueue = 3050, MaskQueue = 3049;

    /// <summary>Cursor textures and outline look.</summary>
    [SerializeField] private InteractionFeedbackSO settings;

    /// <summary>Reused raycast results (fallback path only).</summary>
    private readonly List<RaycastResult> _hits = new List<RaycastResult>();

    /// <summary>The hovered object's meshes and their renderers (rebuilt when the target changes).</summary>
    private readonly List<(Mesh mesh, Renderer renderer)> _hull = new List<(Mesh, Renderer)>();

    /// <summary>The object left last, its outline fading out.</summary>
    private readonly List<(Mesh mesh, Renderer renderer)> _fading = new List<(Mesh, Renderer)>();

    /// <summary>How far the hovered object's outline and the left one's have faded in (0 to 1).</summary>
    private float _shown, _fadingShown;

    /// <summary>Each outline's colour with its fade and each mesh's centre (made once; one block each, so neither overwrites the other's draw).</summary>
    private MaterialPropertyBlock _shownBlock, _fadingBlock;

    /// <summary>The outline material with the settings' colour and width (made once): the hull, drawn where the mask is not.</summary>
    private Material _hullMaterial;

    /// <summary>The same shader as the mask (made once): the hovered meshes' silhouette into the stencil, no colour.</summary>
    private Material _maskMaterial;

    /// <summary>The camera the pointer's raycast looks through (the office camera): the outline draws on it alone (BUG-10a).</summary>
    private Camera _eventCamera;

    /// <summary>The guide's target (a paper on the counter at tutorial step 2): its rim shows whole until the guide clears it (SetGuided), on <see cref="_guidedCamera"/>.</summary>
    private readonly List<(Mesh mesh, Renderer renderer)> _guided = new List<(Mesh, Renderer)>();
    private Camera _guidedCamera;
    private MaterialPropertyBlock _guidedBlock;

    /// <summary>The prop pressed while hovered: its rim stays off until the pointer leaves it (a pressed AVAILABLE sign keeps no rim).</summary>
    private Component _pressed;

    /// <summary>The cameras the hovered object's outline and the left one's draw on: the pointer's camera when each was hovered.</summary>
    private Camera _hullCamera, _fadingCamera;

    /// <summary>The hovered paper's or folder's lift (null on a prop).</summary>
    private IHoverLift _lift;

    /// <summary>Reused pointer data for the fallback raycast.</summary>
    private PointerEventData _pointerData;

    /// <summary>EventSystem the fallback pointer data belongs to.</summary>
    private EventSystem _pointerDataOwner;

    /// <summary>Object under the pointer last frame.</summary>
    private GameObject _lastHitObject;

    /// <summary>Nearest Clickable/Selectable of <see cref="_lastHitObject"/> (interactable or not).</summary>
    private Component _lastCandidate;

    /// <summary>Currently highlighted Clickable or Selectable (null = nothing).</summary>
    private Component _hovered;

    /// <summary>True when the hand cursor is showing.</summary>
    private bool _handCursor;

    /// <summary>True once a cursor was set by this component.</summary>
    private bool _cursorApplied;

    /// <summary>Assigns the look (call before the component first enables).</summary>
    public void Configure(InteractionFeedbackSO feedback)
    {
        settings = feedback;
    }

    private void OnEnable()
    {
        if (settings == null)
            Debug.LogWarning("HoverHighlighter: no InteractionFeedbackSO assigned, so there is no custom cursor or hover outline. Run Tools > TimeDesk > Build Office UI.", this);
        else if (settings.outlineMaterial != null && _hullMaterial == null)
        {
            _hullMaterial = new Material(settings.outlineMaterial) { name = settings.outlineMaterial.name + " (hover)" };
            _hullMaterial.SetColor(ColorId, settings.outlineColor);
            _hullMaterial.SetFloat(WidthPxId, settings.outlinePixels);
            Stencil(_hullMaterial, false);
            _maskMaterial = new Material(settings.outlineMaterial) { name = settings.outlineMaterial.name + " (hover mask)" };
            _maskMaterial.SetFloat(WidthPxId, 0f);
            Stencil(_maskMaterial, true);
        }

        SceneManager.sceneUnloaded += HandleSceneUnloaded;
    }

    /// <summary>LateUpdate so the UI module has already raycast this frame.</summary>
    private void LateUpdate()
    {
        if (settings == null)
            return;

        Component target = FindHoverTarget();
        if (target != _hovered)
        {
            SetHighlighted(_hovered, false);
            _hovered = target;
            SetHighlighted(_hovered, true);
        }

        if (_pressed != _hovered)
            _pressed = null;
        if (_hovered is Clickable && Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.leftButton.isPressed))
            _pressed = _hovered;
        DrawHull();
        ApplyCursor(_hovered != null);
    }

    /// <summary>Puts the guide's rim on <paramref name="target"/> (its mesh) and <paramref name="also"/> (an open booklet's second half: one rim round both) as seen through <paramref name="camera"/>, or takes it off (null).</summary>
    public void SetGuided(Renderer target, Camera camera, Renderer also = null)
    {
        _guided.Clear();
        _guidedCamera = camera;
        foreach (Renderer r in new[] { target, also })
            if (r != null && r.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
                _guided.Add((filter.sharedMesh, r));
    }

    private void OnDisable()
    {
        SceneManager.sceneUnloaded -= HandleSceneUnloaded;
        SetHighlighted(_hovered, false);
        _hovered = null;
        if (_cursorApplied)
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        _cursorApplied = false;
    }

    private void OnDestroy()
    {
        if (_hullMaterial != null)
            Destroy(_hullMaterial);
        if (_maskMaterial != null)
            Destroy(_maskMaterial);
    }

    /// <summary>Sets <paramref name="material"/> (TimeDesk/HoverHull) up as the mask (the silhouette into the stencil bit, no colour, no push, drawn first) or as the hull (the pushed-out rim where the bit is not set, drawn after every mask).</summary>
    public static void Stencil(Material material, bool mask)
    {
        material.SetFloat(MaskId, mask ? 1f : 0f);
        material.SetFloat(StencilCompId, (float)(mask ? CompareFunction.Always : CompareFunction.NotEqual));
        material.SetFloat(StencilPassId, (float)(mask ? StencilOp.Replace : StencilOp.Keep));
        material.SetFloat(ColorMaskId, mask ? 0f : (float)ColorWriteMask.All);
        material.renderQueue = mask ? MaskQueue : HullQueue;
    }

    /// <summary>The interactable under the pointer, or null (hierarchy walk only when the hit object changes); nothing while something is held (BUG-10a: no outline or lift under a carried paper).</summary>
    private Component FindHoverTarget()
    {
        if (HoldRegistry.Desk.IsHolding)
            return null;
        GameObject hit = PointerHitObject();
        if (hit != _lastHitObject)
        {
            _lastHitObject = hit;
            _lastCandidate = hit != null ? NearestCandidate(hit) : null;
        }

        // Re-checked every frame: READY and buttons toggle interactable while hovered.
        return IsInteractable(_lastCandidate) ? _lastCandidate : null;
    }

    /// <summary>
    /// Topmost object under the pointer: the Input System UI module's own raycast
    /// when that module is active (no second raycast), else a direct EventSystem raycast.
    /// Remembers the camera the hit's raycaster looks through (the outline draws on it alone).
    /// </summary>
    private GameObject PointerHitObject()
    {
        EventSystem eventSystem = EventSystem.current;
        Pointer pointer = Pointer.current;
        if (eventSystem == null || pointer == null)
            return null;

        if (eventSystem.currentInputModule is InputSystemUIInputModule module)
        {
            RaycastResult result = module.GetLastRaycastResult(pointer.deviceId);
            _eventCamera = result.module != null ? result.module.eventCamera : null;
            return result.gameObject;
        }

        if (_pointerData == null || _pointerDataOwner != eventSystem)
        {
            _pointerData = new PointerEventData(eventSystem);
            _pointerDataOwner = eventSystem;
        }

        _pointerData.position = pointer.position.ReadValue();
        _hits.Clear();
        eventSystem.RaycastAll(_pointerData, _hits);
        _eventCamera = _hits.Count > 0 && _hits[0].module != null ? _hits[0].module.eventCamera : null;
        return _hits.Count > 0 ? _hits[0].gameObject : null;
    }

    /// <summary>The nearest Clickable or Selectable on this object or its parents, or null.</summary>
    private static Component NearestCandidate(GameObject go)
    {
        for (Transform t = go.transform; t != null; t = t.parent)
        {
            if (t.TryGetComponent(out Clickable clickable))
                return clickable;
            if (t.TryGetComponent(out Selectable selectable))
                return selectable;
        }

        return null;
    }

    /// <summary>True when a candidate is enabled and currently accepts clicks.</summary>
    private static bool IsInteractable(Component candidate)
    {
        if (candidate is Clickable clickable)
            return clickable != null && clickable.isActiveAndEnabled && clickable.Interactable;
        if (candidate is Selectable selectable)
            return selectable != null && selectable.isActiveAndEnabled && selectable.IsInteractable();
        return false;
    }

    /// <summary>Turns the highlight on a target on or off: a paper's or the folder's lift, a prop's outline meshes, or a UI element's outline effect.</summary>
    private void SetHighlighted(Component target, bool on)
    {
        if (target is Clickable clickable)
        {
            if (!on)
            {
                if (_lift != null)
                {
                    // The paper left: it lies again (it had no outline to fade).
                    _lift.HoverLift(0f);
                    _lift = null;
                }
                // The object left: its outline fades out from where it was while the next one's fades in.
                _fading.Clear();
                _fading.AddRange(_hull);
                _fadingShown = _shown;
                _fadingCamera = _hullCamera;
                _hull.Clear();
                _shown = 0f;
                return;
            }
            _hull.Clear();
            _shown = 0f;
            if (clickable == null)
                return;

            _lift = clickable.GetComponentInParent<IHoverLift>();
            if (_lift != null)
            {
                // A paper, the folder or its tabs get no outline (D15) and no lift: hover alone moves and grows nothing (desk-drag-feel R5, Saleh 2026-12-02: "its hovering that makes it big").
                return;
            }
            _hullCamera = _eventCamera;
            foreach (Renderer r in clickable.Outline)
                if (r != null && r.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
                    _hull.Add((filter.sharedMesh, r));
        }
        else if (target is Selectable selectable && selectable != null && selectable.targetGraphic != null
                 && (selectable.targetGraphic.color.a > 0f || !on) && (selectable.transition != Selectable.Transition.SpriteSwap || !on))
        {
            // A transparent graphic (a click area) gets no outline: the outline copies its quad opaque. A UI kit control
            // (sprite swap) gets none either: its hover face is its highlight (the halo and the star glint).
            GameObject host = selectable.targetGraphic.gameObject;
            if (!host.TryGetComponent(out HoverUIOutline uiOutline))
            {
                if (!on)
                    return;
                uiOutline = host.AddComponent<HoverUIOutline>();
            }

            // Themed UI takes its theme's two rings; untagged UI (Title, Home) the settings' colour.
            CultureThemeService theme = CultureThemeService.Instance;
            bool rings = theme != null && theme.ActiveTheme != null && host.TryGetComponent(out ThemeTag _);
            uiOutline.twoRings = rings;
            uiOutline.effectColor = rings ? theme.ActiveTheme.ringDark : settings.uiOutlineColor;
            uiOutline.outerColor = rings ? theme.ActiveTheme.ringLight : Color.clear;
            uiOutline.effectDistance = settings.uiOutlineDistance;
            uiOutline.useGraphicAlpha = false; // translucent rows would otherwise fade the outline
            uiOutline.enabled = on;
        }
    }

    /// <summary>Draws this frame's outline hulls (every submesh of every visible outline renderer): the hovered object's fading in, the one left fading out (HoverFade), each on the camera the pointer looked through when it was hovered.</summary>
    private void DrawHull()
    {
        if (_hullMaterial == null || _maskMaterial == null)
            return;
        bool still = UiMotion.Amount.Still;
        _shown = _hull.Count > 0 ? HoverFade.Step(_shown, 1f, Time.unscaledDeltaTime, settings.outlineFadeSeconds, still) : 0f;
        _fadingShown = HoverFade.Step(_fadingShown, 0f, Time.unscaledDeltaTime, settings.outlineFadeSeconds, still);
        if (_fadingShown <= 0f)
            _fading.Clear();
        _shownBlock ??= new MaterialPropertyBlock();
        _fadingBlock ??= new MaterialPropertyBlock();
        Draw(_fading, _fadingShown, _fadingBlock, _fadingCamera);
        Draw(_hull, _pressed != null ? 0f : _shown, _shownBlock, _hullCamera);
        _guidedBlock ??= new MaterialPropertyBlock();
        Draw(_guided, 1f, _guidedBlock, _guidedCamera);
    }

    /// <summary>Draws <paramref name="hull"/> at <paramref name="shown"/> of the outline's colour (its alpha) on <paramref name="camera"/> alone (none: no draw): each mesh's silhouette into the stencil (the mask), then its rim where the mask is not (the hull), pushed out from the mesh's centre (a flat mesh square to its edges: _Half).</summary>
    private void Draw(List<(Mesh mesh, Renderer renderer)> hull, float shown, MaterialPropertyBlock block, Camera camera)
    {
        if (hull.Count == 0 || shown <= 0f || camera == null)
            return;
        Color colour = settings.outlineColor;
        colour.a *= shown;
        block.SetColor(ColorId, colour);
        var mask = new RenderParams(_maskMaterial) { camera = camera, matProps = block };
        var rim = new RenderParams(_hullMaterial) { camera = camera, matProps = block };
        foreach ((Mesh mesh, Renderer renderer) in hull)
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                continue;
            Matrix4x4 matrix = renderer.localToWorldMatrix;
            block.SetVector(CentreId, mesh.bounds.center);
            block.SetVector(HalfId, mesh.bounds.extents);
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                Graphics.RenderMesh(mask, mesh, s, matrix);
                Graphics.RenderMesh(rim, mesh, s, matrix);
            }
        }
    }

    /// <summary>True while inspect mode is on: the pointer is a magnifier (set by OfficeControls).</summary>
    public static bool InspectCursor { get; set; }

    /// <summary>QA: the magnifier is the pointer now (applied, not only asked for).</summary>
    public static bool MagnifierShown { get; private set; }

    private bool _inspectApplied;
    private static Texture2D _magnifier;

    /// <summary>A 32 px magnifier drawn in code: a lens ring (centre 11, 11 from the top left) and a handle down and right.</summary>
    private static Texture2D MakeMagnifier()
    {
        const int N = 32;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var clear = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float ty = N - 1 - y; // from the top, as the hotspot is
                float d = Mathf.Sqrt((x - 11f) * (x - 11f) + (ty - 11f) * (ty - 11f));
                bool ring = d >= 7f && d <= 10f;
                bool handle = d > 10f && x > 11 && ty > 11 && x < 30 && Mathf.Abs(x - ty) <= 2f;
                bool glass = d < 7f;
                int i = y * N + x;
                if (ring || handle)
                    clear[i] = d >= 9f || handle ? new Color32(30, 30, 30, 255) : new Color32(255, 190, 70, 255);
                else if (glass)
                    clear[i] = new Color32(255, 220, 140, 70);
            }
        tex.SetPixels32(clear);
        tex.Apply();
        return tex;
    }

    /// <summary>Sets the arrow or the hand cursor (only on change).</summary>
    private void ApplyCursor(bool hand)
    {
        if (_cursorApplied && hand == _handCursor && InspectCursor == _inspectApplied)
            return;
        _inspectApplied = MagnifierShown = InspectCursor;
        if (InspectCursor)
        {
            _magnifier ??= MakeMagnifier();
            Cursor.SetCursor(_magnifier, new Vector2(11f, 11f), CursorMode.Auto);
            _handCursor = hand;
            _cursorApplied = true;
            return;
        }

        bool useHand = hand && settings.handCursor != null;
        Texture2D texture = useHand ? settings.handCursor : settings.arrowCursor;
        Vector2 hotspot = useHand ? settings.handHotspot : settings.arrowHotspot;
        Cursor.SetCursor(texture, hotspot, CursorMode.Auto);
        _handCursor = hand;
        _cursorApplied = true;
    }

    /// <summary>Forgets the hover when a scene unloads (its objects are gone).</summary>
    private void HandleSceneUnloaded(Scene scene)
    {
        _hull.Clear();
        _fading.Clear();
        _guided.Clear();
        _lift = null;
        _eventCamera = null;
        _hullCamera = null;
        _fadingCamera = null;
        _lastHitObject = null;
        _lastCandidate = null;
        _hovered = null;
    }
}
