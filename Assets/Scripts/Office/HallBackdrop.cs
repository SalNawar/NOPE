using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Draws the anime hall's painted layers through the URP 2D Renderer, so the
/// hall's Light2Ds (HallLightingRig) light them, while the office camera keeps
/// its Universal (forward) renderer for the preserved 3D desk (its NOPE/Desk
/// Anime shader has no 2D pass: under a 2D Renderer the desk would not draw
/// at all) and everything the gameplay draws over it (docs/HALL_LIGHTING.md,
/// "The renderer"). URP cannot stack a 2D camera and a forward one, so this
/// makes, at runtime and never saved, a camera with a 2D Renderer of its own
/// (see <see cref="renderer2D"/>) that sees only the HallBackdrop layer (the painted layers, the portal
/// effects, the dust and the Light2Ds live there), copies the office camera's
/// pose and lens each frame before any camera renders, and renders into a
/// texture of the screen's size; and a full-screen triangle under the office
/// camera (TimeDesk/HallBackdrop: drawn first, behind everything, only for that
/// camera) that shows it. The office camera never sees the layer. When the
/// pipeline has no 2D Renderer, or the lighting is switched off, the office
/// camera draws the layer itself (the painted layers' Sprite-Lit material draws
/// them unlit there), so the hall never goes missing. The texture is HDR when
/// the device can render one (BUG-51/26b: lit diffusers and the portals glow
/// past white, which the office finish's bloom picks up). It is redrawn every
/// frame: the portal vortexes, the dust and the city's traffic animate inside
/// it (so "redraw only when the hour changes", FIX_PLAN BUG-65h, would freeze them).
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class HallBackdrop : MonoBehaviour
{
    /// <summary>The office camera (the hall's player camera): its pose, lens and screen are copied.</summary>
    [SerializeField] private Camera source;

    /// <summary>TimeDesk/HallBackdrop (the full-screen draw of the lit hall).</summary>
    [SerializeField] private Shader composite;

    /// <summary>
    /// The 2D Renderer the camera renders with (Assets/Settings/HallRenderer2D.asset,
    /// in the pipeline's renderer list): its own, so its per-frame light and
    /// shadow texture tables are not rebuilt each time the PC's desktop cameras
    /// (on the default 2D Renderer, with other layer batches) render, which
    /// allocated every frame; null or unlisted: the pipeline's first 2D Renderer.
    /// </summary>
    [SerializeField] private ScriptableRendererData renderer2D;

    private static readonly int BackdropTex = Shader.PropertyToID("_BackdropTex");
    private static readonly int BrightnessId = Shader.PropertyToID("_Brightness");
    private static readonly int GradeId = Shader.PropertyToID("_Grade");
    private static readonly int CanvasEdgeId = Shader.PropertyToID("_CanvasEdge");

    /// <summary>The bottom corners of the painted canvas (world space; its widest layers' lowest edge), found once the layers exist.</summary>
    private Vector3 _edgeLeft, _edgeRight;
    private bool _hasEdge;
    private int _edgeSearchFrame = -1000;

    private Camera _camera;
    private RenderTexture _texture;
    private Material _material;
    private GameObject _screen;
    private MeshRenderer _screenRenderer;
    private Mesh _mesh;
    private bool _want;
    private float _scale = 1f;
    private float _brightness = 1f;
    private Color _grade = Color.white;

    /// <summary>True while the 2D camera draws the hall (false: the office camera draws the layer unlit).</summary>
    public bool Active => _camera != null;

    /// <summary>The office camera the hall is drawn for (the rig turns its post-processing on for the office finish).</summary>
    public Camera Source => source;

    /// <summary>The current lit painting, for the art's foreground seam colour match.</summary>
    public RenderTexture RenderedTexture => _texture;

    /// <summary>
    /// How bright the lit hall shows on screen: the scale of its sRGB values
    /// (1: as lit; never below 0). HallLightingRig sets it each frame from
    /// its knobs (HallLightingSO.paintedDeskBrightness while the painted desk
    /// is installed, else 1); the full-screen draw (TimeDesk/HallBackdrop
    /// _Brightness) and the foreground floor's seam (HallForegroundFloor)
    /// apply it. It applies only while the 2D pass draws the hall (<see cref="Active"/>).
    /// </summary>
    public float Brightness
    {
        get => _brightness;
        set
        {
            float brightness = Mathf.Max(0f, value);
            if (brightness == _brightness)
                return;
            _brightness = brightness;
            if (_material != null)
                _material.SetFloat(BrightnessId, _brightness);
        }
    }

    /// <summary>
    /// The lit hall's grade on screen, per channel, on top of
    /// <see cref="Brightness"/>: the scale of its sRGB values' red, green and
    /// blue (white: none; alpha unused). HallLightingRig sets it from
    /// HallLightingSO.paintedBoothGrade while the painted desk (and its booth,
    /// desk v3 round 13) is installed, else white; the full-screen draw
    /// (_Grade) and the foreground floor's seam apply it with the brightness.
    /// </summary>
    public Color Grade
    {
        get => _grade;
        set
        {
            var grade = new Color(Mathf.Max(0f, value.r), Mathf.Max(0f, value.g), Mathf.Max(0f, value.b), 1f);
            if (grade == _grade)
                return;
            _grade = grade;
            if (_material != null)
                _material.SetColor(GradeId, _grade);
        }
    }

    /// <summary>The layer the painted hall lives on (OfficeLayers.HallBackdrop; -1 when the project lacks it).</summary>
    public int Layer => OfficeLayers.HallBackdropLayer;

    /// <summary>Turns the 2D pass on or off (HallLightingRig, from its knobs), its texture at <paramref name="resolution"/> of the screen.</summary>
    public void SetOn(bool on, float resolution)
    {
        _scale = Mathf.Clamp(resolution, 0.25f, 1f);
        if (on == _want)
            return;
        _want = on;
        if (on)
            Build();
        else
            Teardown();
    }

    private void OnEnable()
    {
        RenderPipelineManager.beginContextRendering += OnBeginContext;
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginContextRendering -= OnBeginContext;
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        _want = false;
        Teardown();
    }

    /// <summary>Makes the 2D camera and the full-screen draw; without a 2D Renderer, a composite shader or the layer, lets the office camera draw the layer.</summary>
    private void Build()
    {
        Teardown();
        int layer = Layer;
        int renderer = Renderer2DIndex(renderer2D);
        if (source == null || layer < 0)
            return;
        if (renderer < 0 || composite == null)
        {
            if (Application.isPlaying)
                Debug.LogWarning($"[HallBackdrop] {(renderer < 0 ? "The render pipeline has no 2D Renderer" : "No TimeDesk/HallBackdrop shader")}: the hall draws unlit through the office camera. See docs/HALL_LIGHTING.md.", this);
            DrawLayerWithSource(true);
            return;
        }
        DrawLayerWithSource(false);

        var go = new GameObject("Hall backdrop camera (2D lights, made at runtime)") { hideFlags = HideFlags.DontSave };
        go.transform.SetParent(transform, false);
        _camera = go.AddComponent<Camera>();
        _camera.cullingMask = 1 << layer;
        _camera.clearFlags = CameraClearFlags.SolidColor;
        _camera.allowHDR = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf);
        _camera.allowMSAA = false;
        _camera.useOcclusionCulling = false;
        UniversalAdditionalCameraData data = _camera.GetUniversalAdditionalCameraData();
        data.SetRenderer(renderer);
        data.renderPostProcessing = false;
        data.antialiasing = AntialiasingMode.None;
        data.requiresColorOption = CameraOverrideOption.Off;
        data.requiresDepthOption = CameraOverrideOption.Off;
        data.renderShadows = true;

        _material = new Material(composite) { name = "HallBackdrop (runtime)", hideFlags = HideFlags.DontSave };
        _material.SetFloat(BrightnessId, _brightness);
        _material.SetColor(GradeId, _grade);
        _mesh = new Mesh { name = "HallBackdrop triangle", hideFlags = HideFlags.DontSave };
        _mesh.SetVertices(new[] { new Vector3(-1f, -1f, 0f), new Vector3(3f, -1f, 0f), new Vector3(-1f, 3f, 0f) });
        _mesh.SetTriangles(new[] { 0, 1, 2 }, 0);
        _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);

        _screen = new GameObject("Hall backdrop (the lit hall, made at runtime)") { hideFlags = HideFlags.DontSave, layer = source.gameObject.layer };
        _screen.transform.SetParent(source.transform, false);
        _screen.AddComponent<MeshFilter>().sharedMesh = _mesh;
        _screenRenderer = _screen.AddComponent<MeshRenderer>();
        _screenRenderer.sharedMaterial = _material;
        _screenRenderer.shadowCastingMode = ShadowCastingMode.Off;
        _screenRenderer.receiveShadows = false;
        _screenRenderer.lightProbeUsage = LightProbeUsage.Off;
        _screenRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        _screenRenderer.forceRenderingOff = true;
        Sync();
    }

    /// <summary>Destroys what Build made and gives the layer back to the office camera's culling as it was.</summary>
    private void Teardown()
    {
        Kill(_screen);
        Kill(_camera != null ? _camera.gameObject : null);
        Kill(_material);
        Kill(_mesh);
        if (_texture != null)
        {
            _texture.Release();
            Kill(_texture);
        }
        _screen = null;
        _screenRenderer = null;
        _camera = null;
        _material = null;
        _mesh = null;
        _texture = null;
        DrawLayerWithSource(!_want);
    }

    /// <summary>Adds the layer to the office camera's culling (<paramref name="draw"/>: the painted hall drawn unlit, the lighting off) or takes it out (the 2D camera draws it; the office camera must never draw it over its own full-screen draw).</summary>
    private void DrawLayerWithSource(bool draw)
    {
        int layer = Layer;
        if (source == null || layer < 0)
            return;
        if (draw)
            source.cullingMask |= 1 << layer;
        else
            source.cullingMask &= ~(1 << layer);
    }

    /// <summary>Before any camera renders this frame: the 2D camera takes the office camera's pose, lens and screen.</summary>
    private void OnBeginContext(ScriptableRenderContext context, List<Camera> cameras)
    {
        if (_camera != null)
            Sync();
    }

    /// <summary>The full-screen draw shows only in the office camera (not the scene view, not the desktop's cameras).</summary>
    private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
    {
        if (_screenRenderer != null)
            _screenRenderer.forceRenderingOff = camera != source;
    }

    private void Sync()
    {
        if (source == null)
            return;
        Transform from = source.transform, to = _camera.transform;
        to.SetPositionAndRotation(from.position, from.rotation);
        _camera.fieldOfView = source.fieldOfView;
        _camera.nearClipPlane = source.nearClipPlane;
        _camera.farClipPlane = source.farClipPlane;
        _camera.orthographic = source.orthographic;
        _camera.orthographicSize = source.orthographicSize;
        _camera.backgroundColor = source.backgroundColor;
        _camera.depth = source.depth - 2f;
        UpdateCanvasEdge();

        int width = Mathf.Max(16, Mathf.RoundToInt(source.pixelWidth * _scale));
        int height = Mathf.Max(16, Mathf.RoundToInt(source.pixelHeight * _scale));
        if (_texture == null || _texture.width != width || _texture.height != height)
        {
            if (_texture != null)
            {
                _camera.targetTexture = null;
                _texture.Release();
                Kill(_texture);
            }
            _texture = new RenderTexture(width, height, 24, _camera.allowHDR ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32,
                                         _camera.allowHDR ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB)
            {
                name = "HallBackdrop (runtime)",
                hideFlags = HideFlags.DontSave,
                antiAliasing = 1,
                filterMode = FilterMode.Bilinear,
            };
            _texture.Create();
            _camera.targetTexture = _texture;
            _material.SetTexture(BackdropTex, _texture);
        }
        _camera.aspect = source.aspect;
    }

    /// <summary>
    /// Tells the composite where the painted canvas ends below, on screen, so the window never shows the empty gap under it as a black band
    /// when the camera tilts (the desk view). The edge is the lowest bottom of the layers that span the canvas (found once, searched again
    /// every second until the layers exist).
    /// </summary>
    private void UpdateCanvasEdge()
    {
        if (!_hasEdge && Time.frameCount - _edgeSearchFrame > 60)
        {
            _edgeSearchFrame = Time.frameCount;
            var layers = new List<SpriteRenderer>();
            float widest = 0f;
            foreach (SpriteRenderer r in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude))
            {
                if (r.gameObject.layer != Layer || r.sprite == null)
                    continue;
                layers.Add(r);
                widest = Mathf.Max(widest, r.bounds.size.x);
            }
            float low = float.MaxValue, left = float.MaxValue, right = float.MinValue, z = 0f;
            foreach (SpriteRenderer r in layers)
            {
                Bounds b = r.bounds;
                if (b.size.x < widest * 0.9f)
                    continue;
                left = Mathf.Min(left, b.min.x);
                right = Mathf.Max(right, b.max.x);
                if (b.min.y < low)
                {
                    low = b.min.y;
                    z = b.center.z;
                }
            }
            if (low != float.MaxValue)
            {
                _edgeLeft = new Vector3(left, low, z);
                _edgeRight = new Vector3(right, low, z);
                _hasEdge = true;
            }
        }
        if (_material == null)
            return;
        if (!_hasEdge)
        {
            _material.SetVector(CanvasEdgeId, new Vector4(0f, -1f, 1f, -1f));
            return;
        }
        Vector3 a = source.WorldToViewportPoint(_edgeLeft), b2 = source.WorldToViewportPoint(_edgeRight);
        _material.SetVector(CanvasEdgeId, a.z > 0f && b2.z > 0f ? new Vector4(a.x, a.y, b2.x, b2.y) : new Vector4(0f, -1f, 1f, -1f));
    }

    /// <summary>The index of <paramref name="wanted"/> in the pipeline's renderer list, else of its first 2D Renderer, or -1.</summary>
    private static int Renderer2DIndex(ScriptableRendererData wanted)
    {
        if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp))
            return -1;
        System.ReadOnlySpan<ScriptableRendererData> list = urp.rendererDataList;
        int first = -1;
        for (int i = 0; i < list.Length; i++)
        {
            if (wanted != null && ReferenceEquals(list[i], wanted))
                return i;
            if (first < 0 && list[i] is Renderer2DData)
                first = i;
        }
        return first;
    }

    private static void Kill(Object o)
    {
        if (o == null)
            return;
        if (Application.isPlaying)
            Destroy(o);
        else
            DestroyImmediate(o);
    }
}
