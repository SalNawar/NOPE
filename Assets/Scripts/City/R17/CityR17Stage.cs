using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

/// <summary>
/// Draws the r17 city into a render texture (CITY-R17): one command buffer a frame, run with
/// <see cref="Graphics.ExecuteCommandBuffer"/> before the cameras render, so the city needs no camera, no layer and
/// no renderer entry (the forward renderer's contact-shading feature and the 2D renderer's sorting never touch it).
/// The frame follows the page's own order (<see cref="CityR17Order"/>): each plane, then what the page draws in the
/// slot after it. World units are plate px with y up (a plate point (x, y) is (x, -y)); everything at parallax f is
/// placed as the page's setDepth places it. The city composites in the look-dev's gamma space (the textures are
/// imported without sRGB decoding and the target is a linear-format texture), so its blends match the canvas; the
/// two readers (the city view's image and the hall's windows) decode it once.
/// </summary>
public sealed class CityR17Stage : IDisposable
{
    private static readonly int VpId = Shader.PropertyToID("_CityVP");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int UvId = Shader.PropertyToID("_UV");
    private static readonly int Uv2Id = Shader.PropertyToID("_UV2");
    private static readonly int TintId = Shader.PropertyToID("_Tint");
    private static readonly int HazeId = Shader.PropertyToID("_Haze");
    private static readonly int ClipXId = Shader.PropertyToID("_ClipX");
    private static readonly int MorphId = Shader.PropertyToID("_Morph");
    private static readonly int BlurId = Shader.PropertyToID("_Blur");

    /// <summary>The sprite shader's passes.</summary>
    public const int PassAlpha = 0, PassAdd = 1, PassDepthMask = 2, PassMorph = 3, PassGrade = 4;

    private readonly CityR17ConfigSO _config;
    private readonly CityR17Scene _scene;
    private readonly CityR17Art _art;
    private readonly List<CityR17Order.Step> _steps;
    private readonly StepKind[] _stepKinds;
    private readonly Material _sprite, _lamp;
    private readonly Mesh _quad;
    private readonly Texture2D _soft;
    private readonly Texture2D _beam;
    private readonly Mesh[] _lampMeshes;
    private readonly Color32[][] _lampColors;
    private readonly List<CityR17Lamp>[] _lampsByPlane;
    private readonly int[][] _adFrames;
    private readonly List<MaterialPropertyBlock> _blocks = new List<MaterialPropertyBlock>(128);
    private readonly CommandBuffer _cmd = new CommandBuffer { name = "City R17" };
    private readonly Texture2D[] _planeTex;
    private readonly CityR17Rect[] _planeRect;
    private readonly Texture2D[] _cloudTex, _adTex, _trainCars, _trainGlows;
    private readonly Texture2D _fireTex, _spillBase, _spill, _parapet, _paint;
    private readonly Texture2D[] _smokeTex, _mouthTex;
    private readonly Texture2D _hiveClean, _hiveCloth;
    private readonly Mesh _clothMesh;
    private readonly Vector3[] _clothVerts;
    private readonly float[] _clothRestX;
    private readonly int[] _clothBlob, _clothRow;
    private readonly float[] _clothRows;
    private int _blocksUsed;
    private RenderTexture _target, _output;

    /// <summary>The traffic's draws (null without a fleet).</summary>
    public CityR17TrafficDraw Traffic;

    /// <summary>A stage for the parsed scene and art map, with the config's shaders and textures.</summary>
    public CityR17Stage(CityR17ConfigSO config, CityR17Scene scene, CityR17Art art)
    {
        _config = config;
        _scene = scene;
        _art = art;
        _steps = CityR17Order.Steps(scene);
        _stepKinds = new StepKind[_steps.Count];
        for (int i = 0; i < _steps.Count; i++)
            _stepKinds[i] = KindOf(_steps[i].System);
        _sprite = NewMaterial(config.spriteShader, "City R17 sprites");
        _lamp = NewMaterial(config.lampShader, "City R17 lamps");
        _quad = UnitQuad();
        _soft = SoftTile(false);
        _beam = SoftTile(true);

        _planeTex = new Texture2D[scene.Planes.Length];
        _planeRect = new CityR17Rect[scene.Planes.Length];
        for (int i = 0; i < scene.Planes.Length; i++)
        {
            CityR17Art.Entry e = Entry("Planes/" + scene.Planes[i].File);
            _planeTex[i] = Tex(scene.Planes[i].File);
            _planeRect[i] = CityR17Art.PaddedPlate(e);
        }
        _cloudTex = new Texture2D[scene.Clouds.List.Length];
        for (int i = 0; i < _cloudTex.Length; i++)
            _cloudTex[i] = Tex(scene.Clouds.List[i].File);
        _adTex = new Texture2D[scene.Ads.Sheets.Length];
        for (int i = 0; i < _adTex.Length; i++)
            _adTex[i] = Tex(scene.Ads.Sheets[i]);
        _adFrames = new int[scene.Ads.Screens.Length][];
        for (int i = 0; i < _adFrames.Length; i++)
            _adFrames[i] = CityR17Loops.Expand(scene.Ads.Screens[i].Rle, scene.Ads.N);
        _fireTex = Tex(scene.Fire.Sheets[0]);
        _spillBase = Tex(scene.Fire.SpillBase);
        _spill = Tex(scene.Fire.Spill);
        _smokeTex = new Texture2D[scene.Smoke.Stacks.Length];
        _mouthTex = new Texture2D[scene.Smoke.Stacks.Length];
        for (int i = 0; i < _smokeTex.Length; i++)
        {
            _smokeTex[i] = Tex(scene.Smoke.Stacks[i].Sheets[0]);
            _mouthTex[i] = Tex(scene.Smoke.Stacks[i].MouthSheets[0]);
        }
        _trainCars = new Texture2D[scene.Train.Cars.Length];
        _trainGlows = new Texture2D[scene.Train.Cars.Length];
        for (int i = 0; i < _trainCars.Length; i++)
        {
            _trainCars[i] = Tex(scene.Train.Cars[i].File);
            _trainGlows[i] = Tex(scene.Train.Cars[i].Glow);
        }
        _parapet = Tex(scene.Train.ParapetFile);
        _paint = Tex(scene.Train.PaintFile);
        if (scene.Laundry != null)
        {
            _hiveClean = Tex(scene.Laundry.Clean);
            _hiveCloth = Tex(scene.Laundry.Cloth);
            CityR17Art.Entry ce = Entry("Hive/" + scene.Laundry.Cloth);
            if (_hiveCloth != null && ce != null && ce.HasPlate)
                _clothMesh = ClothMesh(scene.Laundry, ce, out _clothVerts, out _clothRestX, out _clothBlob, out _clothRow, out _clothRows);
        }

        _lampsByPlane = new List<CityR17Lamp>[scene.Planes.Length];
        foreach (CityR17Lamp lamp in scene.Lights.Lamps)
            if (lamp.Plane >= 0 && lamp.Plane < _lampsByPlane.Length)
                (_lampsByPlane[lamp.Plane] ??= new List<CityR17Lamp>()).Add(lamp);
        _lampMeshes = new Mesh[scene.Planes.Length];
        _lampColors = new Color32[scene.Planes.Length][];
        for (int p = 0; p < _lampsByPlane.Length; p++)
            if (_lampsByPlane[p] != null)
                _lampMeshes[p] = LampMesh(_lampsByPlane[p], out _lampColors[p]);
    }

    /// <summary>What the city view and the hall's windows show (the resolved, mipmapped frame).</summary>
    public RenderTexture Output => _output;

    /// <summary>The dolly's focus (plate px), slightly above the Hall plinth.</summary>
    public double FocusX => _scene.FocusX;

    /// <summary>The dolly's focus (plate px).</summary>
    public double FocusY => _scene.FocusY;

    /// <summary>The framing the targets were sized for.</summary>
    public CityR17Framing Framing { get; private set; }

    /// <summary>The plate rect the last frame showed (x, y, w, h; plate px, y down), with the fill mode's pan.</summary>
    public Vector4 View { get; private set; }

    /// <summary>
    /// Sizes the targets for a framing (recreating them when the size changes; the output keeps its object, so a
    /// reader holding it stays valid).
    /// </summary>
    public void Resize(CityR17Framing framing)
    {
        Framing = framing;
        int w = framing.OutW, h = framing.OutH, msaa = Mathf.ClosestPowerOfTwo(Mathf.Clamp(_config.msaa, 1, 8));
        if (_target == null || _target.width != w || _target.height != h || _target.antiAliasing != msaa)
        {
            if (_target != null)
            {
                _target.Release();
                CityR17.Release(_target);
            }
            var desc = new RenderTextureDescriptor(w, h, GraphicsFormat.R8G8B8A8_UNorm, GraphicsFormat.D24_UNorm_S8_UInt)
            {
                msaaSamples = msaa,
                useMipMap = false,
                autoGenerateMips = false,
                sRGB = false,
            };
            _target = new RenderTexture(desc) { name = "City R17 (draw)", hideFlags = HideFlags.DontSave };
            _target.Create();
        }
        if (_output == null)
        {
            var desc = new RenderTextureDescriptor(w, h, GraphicsFormat.R8G8B8A8_UNorm, GraphicsFormat.None)
            {
                useMipMap = true,
                autoGenerateMips = false,
                sRGB = false,
            };
            _output = new RenderTexture(desc) { name = "City R17", hideFlags = HideFlags.DontSave, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            _output.Create();
        }
        else if (_output.width != w || _output.height != h)
        {
            _output.Release();
            _output.width = w;
            _output.height = h;
            _output.Create();
        }
    }

    // ------------------------------------------------------------------ the frame

    /// <summary>Everything a frame needs: the clock, the look, and the comfort switches.</summary>
    public struct FrameState
    {
        /// <summary>The loops' clock (s).</summary>
        public double Seconds;

        /// <summary>Plate px of shift per unit parallax (x, y) from the look.</summary>
        public double ShiftX, ShiftY;

        /// <summary>The fill mode's pan (plate px; 0 when letterboxed).</summary>
        public double Pan;

        /// <summary>Reduced Motion: the smoke and the fire hold one drawing.</summary>
        public bool Reduced;

        /// <summary>The hall's night share, 0 to 1: it fades the spotlights in.</summary>
        public float Night;

        /// <summary>The rain's share, 0 (clear) to 1 (rain), faded over the config's rainFadeSeconds: the streaks, the veils and the weather grade.</summary>
        public float Rain;

        /// <summary>The leading culture's departure-board plate art, or null (neutral: every screen shows its ad).</summary>
        public Texture2D Emblem;

        /// <summary>The leading culture's two palette colours: the screens' ground and the band at their foot.</summary>
        public Color Ground, Band;
    }

    private FrameState _f;
    private double _sc, _x0, _y0;

    /// <summary>Records and runs the whole frame into <see cref="Output"/>.</summary>
    public void Render(in FrameState state)
    {
        if (_target == null)
            return;
        _f = state;
        _blocksUsed = 0;
        CityR17Framing fr = Framing;
        _sc = fr.PxPerPlate;
        _x0 = fr.X + state.Pan;
        _y0 = fr.Y;
        View = new Vector4((float)_x0, (float)_y0, (float)fr.W, (float)fr.H);
        Matrix4x4 proj = Matrix4x4.Ortho((float)_x0, (float)(_x0 + fr.W), (float)-(_y0 + fr.H), (float)-_y0, -100f, 100f);
        Matrix4x4 vp = GL.GetGPUProjectionMatrix(proj, true);

        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        CommandBuffer cmd = _cmd;
        cmd.Clear();
        cmd.SetRenderTarget(_target);
        cmd.ClearRenderTarget(true, true, Color.black);
        cmd.SetGlobalMatrix(VpId, vp);
        Traffic?.Begin(cmd, this, state.ShiftX, state.ShiftY, _sc);
        for (int i = 0; i < _steps.Count; i++)
        {
            int plane = _steps[i].Plane;
            switch (_stepKinds[i])
            {
                case StepKind.Plane: DrawPlane(cmd, plane); break;
                case StepKind.Clouds:
                    DrawClouds(cmd);
                    if (state.Rain > 0f)
                        DrawSkyVeil(cmd, fr);
                    break;
                case StepKind.Traffic:
                    Traffic?.Draw(cmd, plane);
                    DrawTrails(cmd, plane);
                    break;
                case StepKind.Lights:
                    DrawLamps(cmd, plane);
                    break;
                case StepKind.Ads: DrawAds(cmd); break;
                case StepKind.Train: DrawTrain(cmd); break;
                case StepKind.Smoke: DrawSmoke(cmd, false); break;
                case StepKind.Fire: DrawFire(cmd); break;
                case StepKind.SmokeMouth: DrawSmoke(cmd, true); break;
                case StepKind.Laundry: DrawLaundry(cmd); break;
            }
            // a rain layer stands in front of the planes up to its own and behind the later ones (drawn after the plane's last step)
            if (state.Rain > 0f && (i + 1 == _steps.Count || _stepKinds[i + 1] == StepKind.Plane))
                for (int l = 0; l < _config.rainLayers.Length; l++)
                    if (_config.rainLayers[l].afterPlane == plane)
                        DrawRainLayer(cmd, fr, l);
            if (state.Rain > 0f && plane == _config.splashAfterPlane && _stepKinds[i] == StepKind.Plane)
                DrawSplashes(cmd, fr);
        }
        DrawSpots(cmd);
        if (state.Rain > 0f)
            DrawGrade(cmd, fr, state.Rain);
        else
            cmd.Blit(_target, _output);
        cmd.GenerateMips(_output);
        long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
        Graphics.ExecuteCommandBuffer(cmd);
        long t2 = System.Diagnostics.Stopwatch.GetTimestamp();
        RecordMs = (t1 - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        SubmitMs = (t2 - t1) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
    }

    /// <summary>The last frame's recording time on the main thread (ms).</summary>
    public double RecordMs { get; private set; }

    /// <summary>The last frame's submit time (ms): queueing the command buffer (with a render thread) or running it.</summary>
    public double SubmitMs { get; private set; }

    private enum StepKind
    {
        None,
        Plane,
        Clouds,
        Traffic,
        Lights,
        Ads,
        Train,
        Smoke,
        Fire,
        SmokeMouth,
        Laundry,
    }

    private static StepKind KindOf(string system) => system switch
    {
        "plane" => StepKind.Plane,
        "clouds" => StepKind.Clouds,
        "traffic" => StepKind.Traffic,
        "lights" => StepKind.Lights,
        "ads" => StepKind.Ads,
        "train" => StepKind.Train,
        "smoke" => StepKind.Smoke,
        "fire" => StepKind.Fire,
        "smokeMouth" => StepKind.SmokeMouth,
        "laundry" => StepKind.Laundry,
        _ => StepKind.None,
    };

    // ------------------------------------------------------------------ placement (the page's setDepth)

    /// <summary>The world x of plate x at parallax f.</summary>
    public double WorldX(double x, double f) => _scene.FocusX + (x - _scene.FocusX) * DollyScale(f) + _f.ShiftX * f;

    /// <summary>The plate y (down) of plate y at parallax f.</summary>
    public double PlacedY(double y, double f) => _scene.FocusY + (y - _scene.FocusY) * DollyScale(f) + _f.ShiftY * f;

    /// <summary>The dolly's scale at parallax f (the dolly is the opt-in sway's, off: 1).</summary>
    public double DollyScale(double f) => 1;

    /// <summary>Snaps a placed plate x to the output's pixel grid (held drawings never resample).</summary>
    private double SnapX(double x) => _x0 + Math.Round((x - _x0) * _sc) / _sc;

    private double SnapY(double y) => _y0 + Math.Round((y - _y0) * _sc) / _sc;

    /// <summary>The matrix of the unit quad over a placed plate rect (x, y the top-left, plate px, y down).</summary>
    private static Matrix4x4 RectMatrix(double x, double y, double w, double h)
    {
        Matrix4x4 m = Matrix4x4.identity;
        m.m00 = (float)w;
        m.m03 = (float)x;
        m.m11 = (float)h;
        m.m13 = (float)-(y + h);
        return m;
    }

    /// <summary>The matrix that moves rest-position geometry (plate (x, -y)) as a plane with parallax f moves.</summary>
    private Matrix4x4 Glue(double f)
    {
        double s = DollyScale(f);
        Matrix4x4 m = Matrix4x4.identity;
        m.m00 = (float)s;
        m.m11 = (float)s;
        m.m03 = (float)(_scene.FocusX * (1 - s) + _f.ShiftX * f);
        m.m13 = (float)-(_scene.FocusY * (1 - s) + _f.ShiftY * f);
        return m;
    }

    /// <summary>A plate rect at parallax f, placed.</summary>
    private Matrix4x4 Placed(double x, double y, double w, double h, double f)
    {
        double s = DollyScale(f);
        return RectMatrix(WorldX(x, f), PlacedY(y, f), w * s, h * s);
    }

    private bool InView(double x, double y, double w, double h) =>
        x + w >= _x0 - 2 && x <= _x0 + Framing.W + 2 && y + h >= _y0 - 2 && y <= _y0 + Framing.H + 2;

    // ------------------------------------------------------------------ draws

    private MaterialPropertyBlock Block()
    {
        if (_blocksUsed == _blocks.Count)
            _blocks.Add(new MaterialPropertyBlock());
        MaterialPropertyBlock b = _blocks[_blocksUsed++];
        return b;
    }

    /// <summary>A pooled property block for this frame (the traffic's chunks share the pool).</summary>
    public MaterialPropertyBlock NextBlock() => Block();

    /// <summary>
    /// Draws a texture region (px, y down, in a texture of the art map's padded size) over a placed plate rect, with a
    /// tint (rgb multiply, a opacity), an optional haze tint (rgb, amount) and a world-x window.
    /// </summary>
    private void Sprite(CommandBuffer cmd, int pass, Texture tex, double sizeW, double sizeH, CityR17Rect src, Matrix4x4 m, Vector4 tint,
        Vector4 haze, bool mirror = false, float clipMin = -1e9f, float clipMax = 1e9f, float blurPx = 0f)
    {
        if (tex == null)
            return;
        MaterialPropertyBlock b = Block();
        b.SetTexture(MainTexId, tex);
        b.SetVector(UvId, Uv(src, sizeW, sizeH, mirror));
        b.SetVector(TintId, tint);
        b.SetVector(HazeId, haze);
        b.SetVector(ClipXId, new Vector4(clipMin, clipMax, 0, 0));
        // always set: the pooled blocks keep what an earlier draw put in them
        b.SetVector(BlurId, blurPx > 0f ? new Vector4((float)(blurPx / sizeW), (float)(blurPx / sizeH), 0, 0) : Vector4.zero);
        cmd.DrawMesh(_quad, m, _sprite, 0, pass, b);
    }

    private static Vector4 Uv(CityR17Rect src, double sizeW, double sizeH, bool mirror)
    {
        float u0 = (float)(src.X / sizeW), du = (float)(src.W / sizeW);
        float v0 = (float)(1 - (src.Y + src.H) / sizeH), dv = (float)(src.H / sizeH);
        return mirror ? new Vector4(u0 + du, v0, -du, dv) : new Vector4(u0, v0, du, dv);
    }

    private static readonly Vector4 White = new Vector4(1, 1, 1, 1), NoHaze = Vector4.zero;

    /// <summary>The grade's factors at a rain share: x exposure, y saturation (each eased from 1, none, to the config's value), z the share; <paramref name="tint"/> the eased tint.</summary>
    public Vector4 GradeAt(float rain, out Color tint)
    {
        float k = Mathf.Clamp01(rain);
        tint = Color.Lerp(Color.white, _config.rainGradeTint, k);
        return new Vector4(Mathf.Lerp(1f, _config.rainGrade.x, k), Mathf.Lerp(1f, _config.rainGrade.y, k), k, 0f);
    }

    /// <summary>
    /// The rain's weather grade (city-rain, 2026-12-02), the frame's resolve: the drawn frame copied into the output with its exposure
    /// and saturation lowered a little and a cool overcast tint multiplied in, all by the rain's share. A multiply, not a veil: the art keeps its contrast.
    /// </summary>
    private void DrawGrade(CommandBuffer cmd, CityR17Framing fr, float rain)
    {
        Vector4 g = GradeAt(rain, out Color tint);
        cmd.SetRenderTarget(_output);
        MaterialPropertyBlock b = Block();
        b.SetTexture(MainTexId, _target);
        b.SetVector(UvId, new Vector4(0, 0, 1, 1));
        b.SetVector(TintId, new Vector4(tint.r * g.x, tint.g * g.x, tint.b * g.x, g.y));
        b.SetVector(HazeId, NoHaze);
        b.SetVector(ClipXId, new Vector4(-1e9f, 1e9f, 0, 0));
        b.SetVector(BlurId, Vector4.zero);
        cmd.DrawMesh(_quad, RectMatrix(_x0, _y0, fr.W, fr.H), _sprite, 0, PassGrade, b);
    }

    private Texture2D _skyRamp;

    /// <summary>The overcast veil over the sky and the clouds (drawn right after the clouds, so every plane in front covers it): a soft vertical ramp, full at the top, 60 % at the bottom.</summary>
    private void DrawSkyVeil(CommandBuffer cmd, CityR17Framing fr)
    {
        if (_skyRamp == null)
        {
            _skyRamp = new Texture2D(1, 64, TextureFormat.RGBA32, false, true) { name = "City R17 sky veil", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var px = new Color32[64];
            for (int y = 0; y < 64; y++)
                px[y] = new Color32(255, 255, 255, (byte)(255f * Mathf.Lerp(0.6f, 1f, y / 63f)));   // row 0 is the bottom
            _skyRamp.SetPixels32(px);
            _skyRamp.Apply(false, true);
        }
        Color c = _config.rainSkyVeil;
        Sprite(cmd, PassAlpha, _skyRamp, 1, 64, new CityR17Rect(0, 0.5, 1, 63), RectMatrix(_x0, _y0, fr.W, fr.H), new Vector4(c.r, c.g, c.b, c.a * _f.Rain), NoHaze);
    }

    /// <summary>
    /// One depth layer of the rain (CITY-RAIN-LOOK; redrawn 2026-12-02): its mist over what is behind it, then its streak tile falling at the layer's
    /// speed (held under Reduced Motion), read pixel for pixel (scale 1), so a streak keeps its width in screen px. All layers share the slant of
    /// <see cref="CityWeather.RainSlantRun"/>.
    /// </summary>
    private void DrawRainLayer(CommandBuffer cmd, CityR17Framing fr, int l)
    {
        CityR17ConfigSO.RainLayer layer = _config.rainLayers[l];
        Matrix4x4 view = RectMatrix(_x0, _y0, fr.W, fr.H);
        if (layer.veil > 0f)
            Sprite(cmd, PassAlpha, Texture2D.whiteTexture, 4, 4, new CityR17Rect(1, 1, 2, 2), view, new Vector4(layer.color.r, layer.color.g, layer.color.b, layer.veil * _f.Rain), NoHaze);
        _rain ??= new Texture2D[_config.rainLayers.Length];
        if (_rain[l] == null)
            _rain[l] = RainTile(layer, 2353 + 97 * l);
        double tilePerPlate = _sc * Math.Max(0.1f, layer.scale);
        (float rx, float ry) = CityWeather.RainSource(_f.Seconds, (float)(layer.speed * tilePerPlate), RainTileSize, _f.Reduced);
        rx -= (float)(_f.ShiftX * layer.parallax * tilePerPlate);
        Sprite(cmd, PassAlpha, _rain[l], RainTileSize, RainTileSize, new CityR17Rect(rx, ry, fr.W * tilePerPlate, fr.H * tilePerPlate), view,
            new Vector4(layer.color.r, layer.color.g, layer.color.b, layer.alpha * _f.Rain), NoHaze);
    }

    /// <summary>
    /// Splashes on the near roofs (city-43; redrawn 2026-12-02): soft small ellipses in a band along the bottom of the view, two patterns,
    /// each fading in and out over splashStep and moving on while it is clear, half a life apart. Held still under Reduced Motion.
    /// </summary>
    private void DrawSplashes(CommandBuffer cmd, CityR17Framing fr)
    {
        if (_config.splashAlpha <= 0f)
            return;
        _splash ??= SplashTile(_config.splashFlecks, 2353 + 7);
        double h = fr.H * _config.splashBand, step = Math.Max(0.05, _config.splashStep);
        Color c = _config.splashColor;
        for (int k = 0; k < 2; k++)
        {
            double t = _f.Seconds + k * step * 0.5;
            float life = _f.Reduced ? 0.5f : (float)(t / step - Math.Floor(t / step));
            float a = Mathf.Sin(Mathf.PI * life);
            (float sx, float sy) = CityWeather.SplashSource(t + k * 7.31, step, SplashTileSize, _f.Reduced);
            Sprite(cmd, PassAlpha, _splash, SplashTileSize, SplashTileSize, new CityR17Rect(sx, sy, fr.W * _sc, h * _sc), RectMatrix(_x0, _y0 + fr.H - h, fr.W, h),
                new Vector4(c.r, c.g, c.b, _config.splashAlpha * a * a * _f.Rain), NoHaze);
        }
    }

    private const int SplashTileSize = 512;
    private Texture2D _splash;

    /// <summary>The splash tile: soft flat ellipses (about 3 by 1 px, a drop's splash seen side on), bilinear; wraps on both edges.</summary>
    private static Texture2D SplashTile(int flecks, int seed)
    {
        var px = new Color32[SplashTileSize * SplashTileSize];
        for (int i = 0; i < px.Length; i++)
            px[i] = new Color32(255, 255, 255, 0);
        var rng = new System.Random(seed);
        for (int i = 0; i < flecks; i++)
        {
            float cx = (float)(rng.NextDouble() * SplashTileSize), cy = (float)(rng.NextDouble() * SplashTileSize);
            float rx = 1.2f + (float)rng.NextDouble(), ry = 0.55f, bright = 0.5f + 0.5f * (float)rng.NextDouble();
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int x = Mathf.FloorToInt(cx) + dx, y = Mathf.FloorToInt(cy) + dy;
                    float ex = (x + 0.5f - cx) / rx, ey = (y + 0.5f - cy) / ry;
                    Plot(px, SplashTileSize, x, y, bright * Mathf.Exp(-1.1f * (ex * ex + ey * ey)));
                }
        }
        return Tile(px, SplashTileSize, "City R17 splash tile");
    }

    private const int RainTileSize = 1024;
    private Texture2D[] _rain;

    /// <summary>The rain tiles made so far (null entries are layers not drawn yet), for the QA rig.</summary>
    public Texture2D[] RainTiles => _rain;

    /// <summary>The splash tile, or null before the first splash, for the QA rig.</summary>
    public Texture2D SplashTexture => _splash;

    /// <summary>
    /// A layer's streak tile (white, its alpha the streak; wrapping on both edges, drawn once from a seed), in output px: antialiased slanted
    /// streaks of random length on the shared slant (a few percent of jitter), a soft core <c>width</c> px wide, the alpha falling to zero at
    /// both ends (no hard caps), each with its own brightness, so no two look alike and none is a block.
    /// </summary>
    private static Texture2D RainTile(CityR17ConfigSO.RainLayer layer, int seed)
    {
        var px = new Color32[RainTileSize * RainTileSize];
        for (int i = 0; i < px.Length; i++)
            px[i] = new Color32(255, 255, 255, 0);   // white under the clear pixels, so the filter never darkens a streak's edge
        var rng = new System.Random(seed);
        float lo = Mathf.Max(3f, layer.length.x), hi = Mathf.Max(lo, layer.length.y);
        float sigma = Mathf.Max(0.35f, layer.width / 2.355f);   // the width is the core's full width at half height
        for (int i = 0; i < layer.streaks; i++)
        {
            float cx = (float)(rng.NextDouble() * RainTileSize), cy = (float)(rng.NextDouble() * RainTileSize);
            float len = lo + (hi - lo) * (float)rng.NextDouble();
            float slant = (1f / CityWeather.RainSlantRun) * (1f + 0.12f * ((float)rng.NextDouble() - 0.5f));
            float bright = 0.4f + 0.6f * (float)rng.NextDouble();
            float inv = 1f / Mathf.Sqrt(1f + slant * slant), dx = slant * inv, dy = inv;   // unit direction, down the screen
            int half = Mathf.CeilToInt(len * 0.5f) + 2, side = Mathf.CeilToInt(sigma * 3f) + 1;
            for (int yy = -half; yy <= half; yy++)
            {
                int y = Mathf.FloorToInt(cy) + yy;
                int xc = Mathf.FloorToInt(cx + yy * slant);
                for (int x = xc - side; x <= xc + side; x++)
                {
                    float ox = x + 0.5f - cx, oy = y + 0.5f - cy;
                    float u = (ox * dx + oy * dy) / (len * 0.5f), across = ox * dy - oy * dx;
                    if (u <= -1f || u >= 1f)
                        continue;
                    float end = Mathf.Cos(u * Mathf.PI * 0.5f);   // falls to 0 at both ends
                    Plot(px, RainTileSize, x, y, bright * end * end * Mathf.Exp(-0.5f * across * across / (sigma * sigma)));
                }
            }
        }
        return Tile(px, RainTileSize, "City R17 rain tile");
    }

    /// <summary>Raises a wrapped pixel's alpha to <paramref name="v"/> (0 to 1) when that is more.</summary>
    private static void Plot(Color32[] px, int size, int x, int y, float v)
    {
        x = ((x % size) + size) % size;
        y = ((y % size) + size) % size;
        byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(255f * v), 0, 255);
        int i = y * size + x;
        if (b > px[i].a)
            px[i].a = b;
    }

    /// <summary>A wrapping, bilinear, non-mipped, readable linear-colour texture from <paramref name="px"/>.</summary>
    private static Texture2D Tile(Color32[] px, int size, string name)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
        {
            name = name,
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave,
        };
        tex.SetPixels32(px);
        tex.Apply(false, false);   // kept readable: the QA rig measures the streaks (about 4 MB a tile)
        return tex;
    }

    private void DrawPlane(CommandBuffer cmd, int p)
    {
        CityR17Plane plane = _scene.Planes[p];
        CityR17Rect r = _planeRect[p];
        Texture2D tex = _planeTex[p];
        if (tex == null)
            return;
        double[] hz = _scene.HazeColor;
        var haze = new Vector4((float)hz[0], (float)hz[1], (float)hz[2], (float)Math.Min(0.85, plane.Haze));
        CityR17Art.Entry e = Entry("Planes/" + plane.File);
        Sprite(cmd, PassAlpha, tex, e.SizeW, e.SizeH, new CityR17Rect(0, 0, e.SizeW, e.SizeH), Placed(r.X, r.Y, r.W, r.H, plane.Parallax), White, haze,
            blurPx: _config.farBlur * Math.Max(0f, 1f - p / (float)_config.blurPlanes));
    }

    /// <summary>The far planes P01 (and P02 from slot 2) written into depth as the nearest thing, so the far traffic never draws on a megatower face (the page cuts slots 1-4 with the towers' own alpha).</summary>
    public void TowerMasks(CommandBuffer cmd, int slot)
    {
        for (int li = 1; li <= Math.Min(2, slot); li++)
        {
            CityR17Plane plane = _scene.Planes[li];
            CityR17Rect r = _planeRect[li];
            CityR17Art.Entry e = Entry("Planes/" + plane.File);
            Sprite(cmd, PassDepthMask, _planeTex[li], e.SizeW, e.SizeH, new CityR17Rect(0, 0, e.SizeW, e.SizeH), Placed(r.X, r.Y, r.W, r.H, plane.Parallax), White, NoHaze);
        }
    }

    private void DrawClouds(CommandBuffer cmd)
    {
        CityR17CloudSet set = _scene.Clouds;
        double f = _f.Seconds * _scene.Fps;
        for (int i = set.List.Length - 1; i >= 0; i--)   // the config lists near, mid, far: far first
        {
            CityR17Cloud c = set.List[i];
            Texture2D tex = _cloudTex[i];
            if (tex == null)
                continue;
            double x = CityR17Loops.CloudX(c, f, set.ScRef) - set.Pad, y = c.Top - set.Pad;
            double wx = WorldX(x, c.Par), wy = PlacedY(y, c.Par);
            if (!InView(wx, wy, c.W, c.H))
                continue;
            CityR17Loops.CloudDrawing(c, f, out int j, out double w);
            CityR17Art.Entry e = Entry("Clouds/" + c.File);
            CityR17Rect a = CityR17Loops.CloudCell(c, j), b = CityR17Loops.CloudCell(c, (j + 1) % c.N);
            MaterialPropertyBlock blk = Block();
            blk.SetTexture(MainTexId, tex);
            blk.SetVector(UvId, Uv(a, e.SizeW, e.SizeH, false));
            blk.SetVector(Uv2Id, Uv(b, e.SizeW, e.SizeH, false));
            blk.SetFloat(MorphId, (float)w);
            blk.SetVector(TintId, White);
            blk.SetVector(HazeId, NoHaze);
            blk.SetVector(ClipXId, new Vector4(-1e9f, 1e9f, 0, 0));
            cmd.DrawMesh(_quad, RectMatrix(wx, wy, c.W, c.H), _sprite, 0, PassMorph, blk);
        }
    }

    private void DrawLamps(CommandBuffer cmd, int p)
    {
        Mesh mesh = _lampMeshes[p];
        if (mesh == null)
            return;
        List<CityR17Lamp> lamps = _lampsByPlane[p];
        Color32[] cols = _lampColors[p];
        double t = _f.Seconds;
        for (int i = 0; i < lamps.Count; i++)
        {
            byte a = (byte)Math.Round(Math.Max(0, Math.Min(1, CityR17Loops.LampAlpha(lamps[i], t))) * 255);
            int v = i * 8;   // each lamp: its cel lamp quad (4) then its base disc quad (4)
            CityR17Loops.LampLook(lamps[i].Kind, out _, out double r, out double g, out double b);
            float tint = _f.Emblem != null ? _config.lampCultureTint : 0f;   // the leader's ground colour tints the lamps (city-39)
            var c = new Color32((byte)Math.Round(Mathf.Lerp((float)r, _f.Ground.r, tint) * 255), (byte)Math.Round(Mathf.Lerp((float)g, _f.Ground.g, tint) * 255),
                (byte)Math.Round(Mathf.Lerp((float)b, _f.Ground.b, tint) * 255), a);
            for (int k = 0; k < 4; k++)
                cols[v + k] = c;
        }
        mesh.colors32 = cols;
        cmd.DrawMesh(mesh, Glue(_scene.ParallaxOf(p)), _lamp, 0, 0);
    }

    /// <summary>
    /// The light trails (city-02): behind each moving vehicle of a slot, an additive streak that fades along its length, drawn after the
    /// slot's vehicles on the slot's own parallax. The slots under <see cref="CityR17ConfigSO.trailFromSlot"/> are left out (the
    /// megatowers cut their traffic by depth, which a flat quad would draw over).
    /// </summary>
    private void DrawTrails(CommandBuffer cmd, int slot)
    {
        if (Traffic == null || _config.trailAlpha <= 0f || slot < _config.trailFromSlot)
            return;
        Color c = _config.trailColor;
        IReadOnlyList<CityR17Traffic.Vehicle> all = Traffic.Frame;
        for (int i = 0; i < all.Count; i++)
        {
            CityR17Traffic.Vehicle q = all[i];
            if (!q.Vis || q.Slot != slot || q.V < 2 || q.LenPx * _sc < 4)
                continue;
            if (!CityR17Fx.ScreenDir(q.X, q.Y, q.Z, q.F0, q.F1, q.F2, out double dx, out double dy))
                continue;
            double len = q.LenPx * _config.trailSize.x, wid = Math.Max(1.5 / _sc, q.LenPx * _config.trailSize.y);
            // the rear of the vehicle on the plate (world y is up), the streak running back from it
            double ox = WorldX(q.Px, q.F) - dx * q.LenPx * 0.4, oy = -PlacedY(q.Py, q.F) + dy * q.LenPx * 0.4;
            Matrix4x4 m = Matrix4x4.TRS(new Vector3((float)ox, (float)oy, 0), Quaternion.Euler(0, 0, (float)(Math.Atan2(dy, -dx) * 180 / Math.PI)), new Vector3((float)len, (float)wid, 1))
                          * Matrix4x4.Translate(new Vector3(0, -0.5f, 0));
            Sprite(cmd, PassAdd, _soft, 1, 1, new CityR17Rect(0, 0, 1, 1), m, new Vector4(c.r, c.g, c.b, _config.trailAlpha * (1f - (float)q.Haze)), NoHaze);
        }
    }

    /// <summary>
    /// The Justice Hall's two spotlights (city-02): slow additive beams that sweep over the sky from the Hall's feet, on the Hall's plane's parallax,
    /// drawn last so no plane's alpha can hide them (held at their rest angle under Reduced Motion).
    /// </summary>
    private void DrawSpots(CommandBuffer cmd)
    {
        float alpha = _config.spotAlpha * Mathf.Lerp(_config.spotDay, _config.spotNight, Mathf.Clamp01(_f.Night));
        if (alpha <= 0f)
            return;
        double f = _scene.ParallaxOf(_config.spotPlane);
        Color c = _config.spotColor;
        var tint = new Vector4(c.r, c.g, c.b, alpha);
        for (int i = 0; i < 2; i++)
        {
            // degrees from straight up, + to the right: a beam pointing up is 90 degrees in the world; the left one leans left, the right one right
            double lean = (i == 0 ? -1 : 1) * _config.spotRest;
            double deg = 90 - CityR17Fx.SpotAngle(_f.Seconds, lean, _config.spotSweep, _config.spotPeriod * (1 + 0.3 * i), 0.5 * i, _f.Reduced);
            Matrix4x4 m = Matrix4x4.TRS(new Vector3((float)WorldX(_config.spotFoot.x + i * _config.spotGap, f), (float)-PlacedY(_config.spotFoot.y, f), 0), Quaternion.Euler(0, 0, (float)deg),
                                        new Vector3(_config.spotSize.x, _config.spotSize.y, 1)) * Matrix4x4.Translate(new Vector3(0, -0.5f, 0));
            Sprite(cmd, PassAdd, _beam, 1, 1, new CityR17Rect(0, 0, 1, 1), m, tint, NoHaze);
        }
    }

    /// <summary>The streak and beam texture: white, soft across, fading to nothing along its length. The streak is strongest at u = 0; the beam (<paramref name="rampFoot"/>) grows from 0 over its first fifth so its foot shows no hard edge.</summary>
    private static Texture2D SoftTile(bool rampFoot)
    {
        const int W = 64, H = 32;
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
        {
            double across = Math.Pow(Math.Sin(Math.PI * (y + 0.5) / H), 1.5);
            for (int x = 0; x < W; x++)
            {
                double u = (x + 0.5) / W;
                double along = Math.Pow(1 - u, 1.2);
                if (rampFoot)
                {
                    double r = Math.Min(1, u / 0.2);
                    along *= r * r * (3 - 2 * r);
                }
                px[y * W + x] = new Color32(255, 255, 255, (byte)Math.Round(255 * along * across));
            }
        }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false, true)
        {
            name = rampFoot ? "City R17 beam" : "City R17 soft streak",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave,
        };
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }

    private void DrawAds(CommandBuffer cmd)
    {
        CityR17AdsData ads = _scene.Ads;
        long f = CityR17Loops.Frame(_f.Seconds, ads.Fps);
        int fi = (int)CityR17Json.Mod(f, ads.N);
        double par = _scene.ParallaxOf(ads.Plane);
        for (int i = 0; i < ads.Screens.Length; i++)
        {
            int t = _adFrames[i][fi] * 5;
            int sheet = ads.Tiles[t];
            CityR17Art.Entry e = Entry("Ads/" + ads.Sheets[sheet]);
            var src = new CityR17Rect(ads.Tiles[t + 1], ads.Tiles[t + 2], ads.Tiles[t + 3], ads.Tiles[t + 4]);
            if (!CityR17Loops.ClipTile(src, e.UsedW, e.UsedH, out CityR17Rect clip, out double dx, out double dy))
                continue;
            CityR17Rect r = ads.Screens[i].Rect;
            CityR17Rect box = ads.Screens[i].Box;
            if (_f.Emblem != null && CityR17Culture.Takes(box, _config.cultureMinW, _config.cultureMinH))
            {
                DrawCultureScreen(cmd, box, par);
                continue;
            }
            Sprite(cmd, PassAlpha, _adTex[sheet], e.SizeW, e.SizeH, clip, Placed(r.X + dx, r.Y + dy, clip.W, clip.H, par), White, NoHaze);
        }
    }

    /// <summary>One ad screen under the leading culture, inside the box of its ad's opaque pixels: its ground colour, the band at its foot and the emblem cropped from the plate art (D61).</summary>
    private void DrawCultureScreen(CommandBuffer cmd, CityR17Rect r, double par)
    {
        CityR17Culture.Layout(r, out CityR17Rect band, out CityR17Rect box);
        var whole = new CityR17Rect(0, 0, 1, 1);
        Sprite(cmd, PassAlpha, Texture2D.whiteTexture, 1, 1, whole, Placed(r.X, r.Y, r.W, r.H, par), _f.Ground, NoHaze);
        Sprite(cmd, PassAlpha, Texture2D.whiteTexture, 1, 1, whole, Placed(band.X, band.Y, band.W, band.H, par), _f.Band, NoHaze);
        Sprite(cmd, PassAlpha, _f.Emblem, _f.Emblem.width, _f.Emblem.height, CityR17Culture.Crop(box), Placed(box.X, box.Y, box.W, box.H, par), White, NoHaze);
    }

    private void Flip(CommandBuffer cmd, int[] seq5, string[] sheets, Texture2D tex, CityR17Rect at, long f, double par, string folder)
    {
        CityR17Loops.Tile(seq5, f, out int sheet, out CityR17Rect src);
        CityR17Art.Entry e = Entry(folder + "/" + sheets[sheet]);
        if (!CityR17Loops.ClipTile(src, e.UsedW, e.UsedH, out CityR17Rect clip, out double dx, out double dy))
            return;
        Sprite(cmd, PassAlpha, tex, e.SizeW, e.SizeH, clip, Placed(at.X + dx, at.Y + dy, clip.W, clip.H, par), White, NoHaze);
    }

    private void DrawSmoke(CommandBuffer cmd, bool mouth)
    {
        CityR17SmokeData sm = _scene.Smoke;
        long f = _f.Reduced ? 0 : CityR17Loops.Frame(_f.Seconds, _scene.Fps);
        double par = _scene.ParallaxOf(sm.Plane);
        for (int i = 0; i < sm.Stacks.Length; i++)
        {
            CityR17SmokeStack st = sm.Stacks[i];
            if (mouth)
                Flip(cmd, st.MouthSeq, st.MouthSheets, _mouthTex[i], st.MouthRect, f, par, "Smoke");
            else
                Flip(cmd, st.Seq, st.Sheets, _smokeTex[i], st.Rect, f, par, "Smoke");
        }
    }

    private void DrawFire(CommandBuffer cmd)
    {
        CityR17FireData fire = _scene.Fire;
        long f = _f.Reduced ? 0 : CityR17Loops.Frame(_f.Seconds, _scene.Fps);
        double par = _scene.ParallaxOf(fire.Plane);
        CityR17Art.Entry be = Entry("Fire/" + fire.SpillBase), se = Entry("Fire/" + fire.Spill);
        CityR17Rect B = fire.SpillBaseRect, P = fire.SpillRect;
        Sprite(cmd, PassAlpha, _spillBase, be.SizeW, be.SizeH, new CityR17Rect(0, 0, be.UsedW, be.UsedH), Placed(B.X, B.Y, B.W, B.H, par), White, NoHaze);
        float gain = (float)CityR17Loops.SpillGain(fire, f);
        Sprite(cmd, PassAdd, _spill, se.SizeW, se.SizeH, new CityR17Rect(0, 0, se.UsedW, se.UsedH), Placed(P.X, P.Y, P.W, P.H, par), new Vector4(1, 1, 1, gain), NoHaze);
        Flip(cmd, fire.Seq, fire.Sheets, _fireTex, fire.Rect, f, par, "Fire");
    }

    /// <summary>
    /// The laundry sway (js/fx.js drawHive): the clean patch over the painted cloth, then the cloth in 2 px rows (3 px
    /// strips, 1 px overlap), each shifted by its panel's sway this frame. Reduced Motion: the cloth hangs still.
    /// </summary>
    private void DrawLaundry(CommandBuffer cmd)
    {
        CityR17LaundryData l = _scene.Laundry;
        if (l == null)
            return;
        double f = _scene.ParallaxOf(l.Plane);
        CityR17Art.Entry pe = Entry("Hive/" + l.Clean);
        if (_hiveClean != null && pe != null && pe.HasPlate)
        {
            CityR17Rect pr = CityR17Art.PaddedPlate(pe);
            Sprite(cmd, PassAlpha, _hiveClean, pe.SizeW, pe.SizeH, new CityR17Rect(0, 0, pe.SizeW, pe.SizeH), Placed(pr.X, pr.Y, pr.W, pr.H, f), White, NoHaze);
        }
        if (_clothMesh == null)
            return;
        double t = _f.Seconds, gust = CityR17Loops.LaundryGust(t);
        for (int q = 0; q < _clothBlob.Length; q++)
        {
            float off = _f.Reduced ? 0f : (float)CityR17Loops.LaundryRow(_clothBlob[q], _clothRow[q], _clothRows[q], t, gust);
            int v = q * 4;
            float x0 = _clothRestX[q * 2] + off, x1 = _clothRestX[q * 2 + 1] + off;
            _clothVerts[v].x = x0;
            _clothVerts[v + 1].x = x1;
            _clothVerts[v + 2].x = x0;
            _clothVerts[v + 3].x = x1;
        }
        _clothMesh.vertices = _clothVerts;
        MaterialPropertyBlock b = Block();
        b.SetTexture(MainTexId, _hiveCloth);
        b.SetVector(UvId, new Vector4(0, 0, 1, 1));
        b.SetVector(TintId, White);
        b.SetVector(HazeId, NoHaze);
        b.SetVector(ClipXId, new Vector4(-1e9f, 1e9f, 0, 0));
        cmd.DrawMesh(_clothMesh, Glue(f), _sprite, 0, PassAlpha, b);
    }

    /// <summary>The cloth's rows as one mesh at rest (plate (x, -y)), uv into the cropped cloth texture; x moves per frame.</summary>
    private static Mesh ClothMesh(CityR17LaundryData l, CityR17Art.Entry e, out Vector3[] verts, out float[] restX, out int[] blob, out int[] row, out float[] rows)
    {
        var quads = new List<(int bi, int r, double x, double y, double w, double h)>();
        for (int bi = 0; bi < l.Blobs.Length; bi++)
        {
            CityR17Rect B = l.Blobs[bi];
            double x = B.X - 1, y = B.Y - 1, w = B.W + 2, h = B.H + 2;
            for (int r = 0; r < h; r += 2)
                quads.Add((bi, r, x, y + r, w, h));
        }
        int n = quads.Count;
        verts = new Vector3[n * 4];
        var uvs = new Vector2[n * 4];
        var tris = new int[n * 6];
        restX = new float[n * 2];
        blob = new int[n];
        row = new int[n];
        rows = new float[n];
        double ox = e.Plate.X, oy = e.Plate.Y;
        for (int i = 0; i < n; i++)
        {
            (int bi, int r, double x, double y, double w, double h) = quads[i];
            int v = i * 4;
            verts[v] = new Vector3((float)x, (float)-(y + 3), 0);
            verts[v + 1] = new Vector3((float)(x + w), (float)-(y + 3), 0);
            verts[v + 2] = new Vector3((float)x, (float)-y, 0);
            verts[v + 3] = new Vector3((float)(x + w), (float)-y, 0);
            float u0 = (float)((x - ox) / e.SizeW), u1 = (float)((x + w - ox) / e.SizeW);
            float vTop = (float)(1 - (y - oy) / e.SizeH), vBottom = (float)(1 - (y + 3 - oy) / e.SizeH);
            uvs[v] = new Vector2(u0, vBottom);
            uvs[v + 1] = new Vector2(u1, vBottom);
            uvs[v + 2] = new Vector2(u0, vTop);
            uvs[v + 3] = new Vector2(u1, vTop);
            int t = i * 6;
            tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1; tris[t + 3] = v + 2; tris[t + 4] = v + 3; tris[t + 5] = v + 1;
            restX[i * 2] = (float)x;
            restX[i * 2 + 1] = (float)(x + w);
            blob[i] = bi;
            row[i] = r;
            rows[i] = (float)h;
        }
        var mesh = new Mesh { name = "City R17 laundry", hideFlags = HideFlags.DontSave };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
        mesh.MarkDynamic();
        return mesh;
    }

    private void DrawTrain(CommandBuffer cmd)
    {
        CityR17TrainData d = _scene.Train;
        double f7 = _scene.ParallaxOf(d.Plane);
        CityR17Art.Entry pe = Entry("Train/" + d.PaintFile);
        if (pe != null && _paint != null)
        {
            CityR17Rect pr = CityR17Art.PaddedPlate(pe);
            Sprite(cmd, PassAlpha, _paint, pe.SizeW, pe.SizeH, new CityR17Rect(0, 0, pe.SizeW, pe.SizeH), Placed(pr.X, pr.Y, pr.W, pr.H, f7), White, NoHaze);
        }
        double frames = _f.Seconds * _scene.Fps;
        CityR17Loops.TrainPass pass = CityR17Loops.Pass(d, frames, Math.Max(0.05, _sc));
        if (pass.Active)
        {
            float xl = (float)WorldX(d.LeftMatte, _scene.ParallaxOf(d.LeftMattePlane)), xr = (float)WorldX(d.ClipX, _scene.ParallaxOf(d.ClipPlane));
            double west = CityR17Loops.TrainWestEnd(d, pass, Math.Max(0.05, _sc));
            double secondsOnFrame = Math.Floor(frames + 1e-4) / _scene.Fps;
            int cars = d.Cars.Length;
            Span<double> tops = stackalloc double[8];
            Span<double> xs = stackalloc double[8];
            Span<int> which = stackalloc int[8];
            Span<bool> mirrored = stackalloc bool[8];
            for (int i = 0; i < cars && i < 8; i++)
            {
                CityR17Loops.TrainCar(d, pass.West, i, out int car, out double ox, out bool mir);
                double w = d.Cars[car].W, xc = west + ox + w / 2;
                double top = CityR17Loops.TrainCarTop(d, xc, w, pass.Index, i, secondsOnFrame, out bool lifted);
                tops[i] = SnapY(PlacedY(top, f7)) - (lifted ? 1 / _sc : 0);
                xs[i] = SnapX(WorldX(west + ox, f7));
                which[i] = car;
                mirrored[i] = mir;
            }
            // gangway bellows behind the car ends
            double[] g = d.GangColor;
            var gang = new Vector4((float)g[0], (float)g[1], (float)g[2], 1);
            for (int j = 0; j < d.Gangways.Length && j + 1 < cars; j++)
            {
                double gx = CityR17Loops.TrainGangway(d, pass.West, j);
                double y0 = Math.Max(tops[j], tops[j + 1]);
                double x = SnapX(WorldX(west + gx, f7)) - 1 / _sc;
                Sprite(cmd, PassAlpha, Texture2D.whiteTexture, 4, 4, new CityR17Rect(1, 1, 2, 2),
                    RectMatrix(x, y0 + d.GangRows[0], d.Gangways[j][1] + 2 / _sc, d.GangRows[1] - d.GangRows[0]), gang, NoHaze, false, xl, xr);
            }
            for (int i = 0; i < cars && i < 8; i++)
            {
                CityR17TrainCar c = d.Cars[which[i]];
                CityR17Art.Entry ce = Entry("Train/" + c.File);
                Sprite(cmd, PassAlpha, _trainCars[which[i]], ce.SizeW, ce.SizeH, new CityR17Rect(0, 0, ce.UsedW, ce.UsedH),
                    RectMatrix(xs[i], tops[i], ce.UsedW, ce.UsedH), White, NoHaze, mirrored[i], xl, xr);
            }
            if (d.GlowAlpha > 0)
                for (int i = 0; i < cars && i < 8; i++)
                {
                    CityR17TrainCar c = d.Cars[which[i]];
                    CityR17Art.Entry ge = Entry("Train/" + c.Glow);
                    Sprite(cmd, PassAdd, _trainGlows[which[i]], ge.SizeW, ge.SizeH, new CityR17Rect(0, 0, ge.UsedW, ge.UsedH),
                        RectMatrix(xs[i] - d.Pad, tops[i] - d.Pad, ge.UsedW, ge.UsedH), new Vector4(1, 1, 1, (float)d.GlowAlpha), NoHaze, mirrored[i], xl, xr);
                }
        }
        // the r9 parapet BOOK on every frame: the band at the train's plane, its top right at the industry's
        CityR17Art.Entry be = Entry("Train/" + d.ParapetFile);
        if (be == null || _parapet == null)
            return;
        double bw = be.UsedW, bh = be.UsedH, sx = d.BookSx, sy = d.BookSy, X0 = d.ParapetX, Y0 = d.ParapetY, f9 = _scene.ParallaxOf(d.ClipPlane);
        Sprite(cmd, PassAlpha, _parapet, be.SizeW, be.SizeH, new CityR17Rect(0, sy, bw, bh - sy), Placed(X0, Y0 + sy, bw, bh - sy, f7), White, NoHaze);
        if (sx > 0)
            Sprite(cmd, PassAlpha, _parapet, be.SizeW, be.SizeH, new CityR17Rect(0, 0, sx, sy), Placed(X0, Y0, sx, sy, f7), White, NoHaze);
        if (sx < bw)
            Sprite(cmd, PassAlpha, _parapet, be.SizeW, be.SizeH, new CityR17Rect(sx, 0, bw - sx, sy), Placed(X0 + sx, Y0, bw - sx, sy, f9), White, NoHaze);
    }

    // ------------------------------------------------------------------ build helpers

    private CityR17Art.Entry Entry(string path) => _art.Get(path);

    private Texture2D Tex(string file)
    {
        Texture2D t = _config.Art(file);
        if (t == null)
            Debug.LogWarning("City R17: the config has no texture for " + file + "; it is skipped.");
        return t;
    }

    private static Material NewMaterial(Shader shader, string name)
    {
        if (shader == null)
            throw new InvalidOperationException("City R17: a shader is missing from the config (" + name + ").");
        return new Material(shader) { name = name, hideFlags = HideFlags.DontSave, enableInstancing = true };
    }

    private static Mesh UnitQuad()
    {
        var m = new Mesh { name = "City R17 quad", hideFlags = HideFlags.DontSave };
        m.SetVertices(new List<Vector3> { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 1, 0) });
        m.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
        m.SetTriangles(new[] { 0, 2, 1, 2, 3, 1 }, 0);
        m.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
        return m;
    }

    /// <summary>
    /// One mesh for a plane's lamps at rest: per lamp the cel lamp (a quad of 2.6 r round its point: halo ring, core,
    /// white centre; uv.z 0) and, for the ring lamps, the small painted base disc it sits on (uv.z 1; others get a
    /// collapsed quad). The alpha is written per frame (<see cref="CityR17Loops.LampAlpha"/>).
    /// </summary>
    private static Mesh LampMesh(List<CityR17Lamp> lamps, out Color32[] colors)
    {
        int n = lamps.Count;
        var verts = new Vector3[n * 8];
        var uvs = new Vector3[n * 8];
        colors = new Color32[n * 8];
        var tris = new int[n * 12];
        for (int i = 0; i < n; i++)
        {
            CityR17Lamp lamp = lamps[i];
            CityR17Loops.LampLook(lamp.Kind, out double radius, out double r, out double g, out double b);
            var col = new Color32((byte)Math.Round(r * 255), (byte)Math.Round(g * 255), (byte)Math.Round(b * 255), 0);
            float half = (float)(radius * 2.6), x = (float)lamp.X, y = (float)-lamp.Y;
            int v = i * 8;
            Corners(verts, uvs, v, x, y, half, 0);
            for (int k = 0; k < 4; k++)
                colors[v + k] = col;
            bool disc = lamp.Kind == CityR17LampKind.Ring;
            Corners(verts, uvs, v + 4, x, y, disc ? 1.1f : 0f, 1);
            for (int k = 0; k < 4; k++)
                colors[v + 4 + k] = new Color32(0xd8, 0xc7, 0x9a, 255);
            int t = i * 12;
            tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1; tris[t + 3] = v + 2; tris[t + 4] = v + 3; tris[t + 5] = v + 1;
            // the base disc first in the index order would draw over the lamp: the lamp's quad is listed after it
            tris[t + 6] = v + 4; tris[t + 7] = v + 6; tris[t + 8] = v + 5; tris[t + 9] = v + 6; tris[t + 10] = v + 7; tris[t + 11] = v + 5;
        }
        // draw order within the mesh: every base disc, then every lamp
        var ordered = new int[tris.Length];
        int o = 0;
        for (int i = 0; i < n; i++)
            for (int k = 6; k < 12; k++)
                ordered[o++] = tris[i * 12 + k];
        for (int i = 0; i < n; i++)
            for (int k = 0; k < 6; k++)
                ordered[o++] = tris[i * 12 + k];
        var mesh = new Mesh { name = "City R17 lamps", hideFlags = HideFlags.DontSave };
        mesh.vertices = verts;
        mesh.SetUVs(0, uvs);
        mesh.colors32 = colors;
        mesh.triangles = ordered;
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
        mesh.MarkDynamic();
        return mesh;
    }

    private static void Corners(Vector3[] verts, Vector3[] uvs, int v, float x, float y, float half, float mode)
    {
        verts[v] = new Vector3(x - half, y - half, 0);
        verts[v + 1] = new Vector3(x + half, y - half, 0);
        verts[v + 2] = new Vector3(x - half, y + half, 0);
        verts[v + 3] = new Vector3(x + half, y + half, 0);
        uvs[v] = new Vector3(-1, -1, mode);
        uvs[v + 1] = new Vector3(1, -1, mode);
        uvs[v + 2] = new Vector3(-1, 1, mode);
        uvs[v + 3] = new Vector3(1, 1, mode);
    }

    /// <summary>Releases the targets, materials and meshes.</summary>
    public void Dispose()
    {
        _cmd.Release();
        Traffic?.Dispose();
        foreach (RenderTexture rt in new[] { _target, _output })
            if (rt != null)
            {
                rt.Release();
                CityR17.Release(rt);
            }
        _target = _output = null;
        if (_rain != null)
            foreach (Texture2D t in _rain)
                if (t != null)
                    CityR17.Release(t);
        if (_splash != null)
            CityR17.Release(_splash);
        if (_skyRamp != null)
            CityR17.Release(_skyRamp);
        CityR17.Release(_sprite);
        CityR17.Release(_lamp);
        CityR17.Release(_quad);
        CityR17.Release(_soft);
        CityR17.Release(_beam);
        foreach (Mesh m in _lampMeshes)
            if (m != null)
                CityR17.Release(m);
        if (_clothMesh != null)
            CityR17.Release(_clothMesh);
    }
}
