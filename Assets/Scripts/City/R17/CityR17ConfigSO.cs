using UnityEngine;

/// <summary>
/// The r17 city's switch, data, art and knobs (CITY-R17). Loaded from Resources
/// (<c>Assets/Resources/CityR17/CityR17Config.asset</c>) by <see cref="CityR17.Attach"/>, so the city view and the
/// hall's windows pick it up with no scene change. <see cref="live"/> off (or data that fails to parse) leaves the
/// old living-city painting exactly as it was: the switch is the fallback, never a revert.
/// </summary>
[CreateAssetMenu(menuName = "TimeDesk/City R17 Config", fileName = "CityR17Config")]
public sealed class CityR17ConfigSO : ScriptableObject
{
    [Header("Switch")]
    [Tooltip("The r17 city as the city view's backdrop and in the hall's windows. Off: the old living-city painting.")]
    public bool live = true;

    [Header("Data (Assets/Data/City/R17, exported from the r17 page)")]
    public TextAsset sceneJson;
    public TextAsset trafficJson;
    public TextAsset vehiclesJson;
    public TextAsset artJson;

    [Header("Art (Assets/Art/City/R17; matched by file name)")]
    public Texture2D[] art = new Texture2D[0];

    [Header("Shaders")]
    public Shader spriteShader;
    public Shader vehicleShader;
    public Shader lampShader;
    public Shader windowShader;
    public Shader presentShader;

    [Header("Framing")]
    [Tooltip("Off: the whole plate letterboxed (21:9, the look-dev's frame; Saleh: 'you should be able to see the FULL picture'). On: fill the screen's height and pan across the plate with the look (no bars).")]
    public bool fillScreen;

    [Tooltip("The render texture's size against the framed output (1: one texel per screen pixel).")]
    [Range(0.5f, 2f)] public float renderScale = 1f;

    [Tooltip("MSAA samples for the 3D traffic's edges (1, 2, 4 or 8; the look-dev drew them antialiased).")]
    public int msaa = 4;

    [Header("Look")]
    [Tooltip("The nearest plane never moves faster than this (output px a second; BUG-69: 1 px per 30 fps frame).")]
    public float parallaxRateCap = 30f;

    [Tooltip("Seconds without pointer motion before the city view's look eases back to rest (the page's 4).")]
    public float idleSeconds = 4f;

    [Header("Ad screens under the leading culture (D61)")]
    [Tooltip("A screen whose emblem can be at least this wide and this tall (plate px; 42 is 40 px at 1080p) shows the leading culture's emblem and colours; the smaller ones keep their ads.")]
    public float cultureMinW = 42f;
    public float cultureMinH = 18f;

    [Range(0f, 1f)]
    [Tooltip("How far the city's lamps blend from their own colour toward the leading culture's ground colour (0 keeps them; none before a leader).")]
    public float lampCultureTint = 0.35f;

    [Header("Traffic")]
    [Tooltip("How far (m) the ink hull sits behind its body in depth, so it only shows round the silhouette (the look-dev culls front faces; the port draws both and pushes the ink back).")]
    public float hullPush = 0.8f;

    [Tooltip("The windscreens' soft sun glint (0 off, 1 the look-dev's).")]
    [Range(0f, 1f)] public float glint = 1f;

    [Header("Hall windows")]
    [Tooltip("The hall's windows show the r17 city (their panels' material swapped at runtime; the old flyers hidden).")]
    public bool windowCity = true;

    [Tooltip("How much the hall's turn moves the city's camera (0: none, 1: the full look).")]
    [Range(0f, 1f)] public float windowParallax = 0.6f;

    [Tooltip("The hall windows' city redraws at most this often (fps) while the city view is not up (the loops run at 24).")]
    public float windowFps = 30f;

    [Tooltip("How much the hall's hour tints the city in its windows (the hall's own _StateWeights; 0: always noon). D9: the painted plate stays one daytime painting and the hour is a layer over it.")]
    [Range(0f, 1f)] public float windowHourTint = 1f;

    [Tooltip("How much the hall's hour tints the full-screen city view, with the hall windows' blend (HourColour; D9, CITY-03). 0: the day city at every hour.")]
    [Range(0f, 1f)] public float viewHourTint = 0.8f;

    [Tooltip("A warm grade over the city in the hall's windows only, so its deep day blue sits in the warm hall (city-41: the left window read as night beside the day floor). Rgb is the warm tone the city's brightness takes, alpha how far it replaces the city's hue (0: the city's own colours).")]
    public Color windowGrade = new Color(1f, 0.9f, 0.75f, 0.8f);

    /// <summary>
    /// The hour's colour on the city for the hall's four state shares (morning, noon, evening, night;
    /// HallBakedCycle.Weights): the same colours CityR17Window.shader blends in the hall windows, so the windows
    /// and the city view show one hour. White when the shares are all 0.
    /// </summary>
    public static Color HourColour(float morning, float noon, float evening, float night)
    {
        float sum = morning + noon + evening + night;
        if (sum <= 1e-4f)
            return Color.white;
        Color c = new Color(0.95f, 0.97f, 1f) * morning + Color.white * noon + new Color(0.75f, 0.55f, 0.55f) * evening + new Color(0.22f, 0.29f, 0.43f) * night;
        c /= sum;
        c.a = 1f;
        return c;
    }

    [Tooltip("The left wall's windows (mask red): their box on the hall canvas (uv, y down: x, y, w, h).")]
    public Vector4 leftWindowsBox = new Vector4(0f, 0f, 0.3131f, 0.6809f);

    [Tooltip("The plate rect the left wall's windows look out on (plate px, y down: x, y, w, h).")]
    public Vector4 leftWindowsPlate = new Vector4(300f, 20f, 1500f, 1086f);

    [Tooltip("The front clerestory windows (mask green): their box on the hall canvas (uv, y down).")]
    public Vector4 frontWindowsBox = new Vector4(0.4503f, 0.2942f, 0.1156f, 0.1671f);

    [Tooltip("The plate rect the front clerestory windows look out on (plate px, y down).")]
    public Vector4 frontWindowsPlate = new Vector4(1280f, 60f, 1000f, 480f);

    [Header("Rain")]
    [Tooltip("A rainy day's light cooler tint over the whole city (rgb the colour, alpha how much it covers; the view and the hall windows both show it). Alpha 0: no tint.")]
    public Color rainTint = new Color(0.40f, 0.50f, 0.64f, 0.05f);

    /// <summary>One depth layer of the rain (CITY-RAIN-LOOK): a streak tile drawn after a plane, so nearer planes hide it.</summary>
    [System.Serializable]
    public struct RainLayer
    {
        [Tooltip("The layer draws right after this plane (0 sky ... 10 deck): the planes after it stand in front of the rain.")]
        public int afterPlane;

        [Tooltip("How fast the streaks fall (plate px a second, at the tile's own scale 1).")]
        public float speed;

        [Tooltip("Size of the tile on screen: 2 gives streaks half as long and thin (far), 0.5 twice as long and thick (near).")]
        public float scale;

        [Tooltip("The streaks' colour.")]
        public Color color;

        [Tooltip("Opacity of the brightest streak (0 to 1).")]
        public float alpha;

        [Tooltip("Mist before this layer: the layer's colour over everything behind it, so far planes grow paler (0 to 1).")]
        public float veil;

        [Tooltip("Parallax: how far the layer shifts with the look, like a plane's parallax value.")]
        public float parallax;

        [Tooltip("Streaks in the 1024 px tile (the density).")]
        public int streaks;

        [Tooltip("Shortest and longest streak in tile px.")]
        public Vector2 length;

        [Tooltip("Streak width in tile px (1 or 2).")]
        public int width;
    }

    [Tooltip("The rain's depth layers, far to near: fine slow streaks behind the far planes, longer faster ones in front, a sparse near one over all. All share one slant.")]
    public RainLayer[] rainLayers =
    {
        new RainLayer { afterPlane = 3, speed = 380f, scale = 1.5f, color = new Color(0.70f, 0.78f, 0.88f), alpha = 0.55f, veil = 0.07f, parallax = 0.18f, streaks = 2600, length = new Vector2(14f, 28f), width = 1 },
        new RainLayer { afterPlane = 7, speed = 700f, scale = 1f, color = new Color(0.80f, 0.87f, 0.95f), alpha = 0.65f, veil = 0.02f, parallax = 0.42f, streaks = 700, length = new Vector2(20f, 40f), width = 1 },
        new RainLayer { afterPlane = 10, speed = 1150f, scale = 0.5f, color = new Color(0.90f, 0.95f, 1f), alpha = 0.8f, veil = 0f, parallax = 1f, streaks = 100, length = new Vector2(36f, 70f), width = 1 },
    };

    [Header("Rain splashes")]
    [Tooltip("Splash flecks on the near roofs and decks, drawn right after this plane (0 sky ... 10 deck) so nearer planes cover them (city-43).")]
    public int splashAfterPlane = 9;

    [Tooltip("Opacity of the splash flecks (0 to 1). 0: no splashes.")]
    [Range(0f, 1f)] public float splashAlpha = 0.5f;

    [Tooltip("The splash flecks' colour (a cool white, no neon).")]
    public Color splashColor = new Color(0.85f, 0.92f, 1f);

    [Tooltip("Flecks in the 512 px splash tile (the density).")]
    public int splashFlecks = 260;

    [Tooltip("The lower part of the view the splashes cover (0 to 1 of its height, from the bottom): the near roofs.")]
    [Range(0.05f, 1f)] public float splashBand = 0.4f;

    [Tooltip("Seconds a splash pattern stays before it flashes to a new place.")]
    public float splashStep = 0.09f;

    [Header("Dressing traffic")]
    [Tooltip("Extra cars on two near lanes, outside the r17 sim's golden count (city-22, city-38). 0: none. Read when the city is built.")]
    public int dressingCount = 40;

    [Tooltip("How long a dressing car is on the plate (plate px; one plate px is about 1.5 screen px in the hall's left window slot).")]
    public float dressingLenPx = 55f;

    [Tooltip("How fast the dressing cars move (metres a second).")]
    public float dressingSpeed = 8f;

    [Header("Depth (city-02)")]
    [Tooltip("Multiplies the page's parallax (45 plate px at the nearest plane), so the look moves the near planes further than the far ones. Read when the city is built. 1: the page's.")]
    [Range(1f, 3f)] public float parallaxGain = 1.8f;

    [Tooltip("How much of the fill mode's pan across the plate the look keeps (city-02). The pan moves every plane the same, so it hides the parallax that tells near from far; a small share lets the near planes move at least 3 times the far ones. 1: the whole pan, 0: none.")]
    [Range(0f, 1f)] public float panShare = 0.02f;

    [Tooltip("Depth of field: the blur radius (plate px) of the farthest plane P00. Each nearer plane is blurred less, down to sharp at plane number Blur Planes. Not a URP Volume: the city view draws through its own command buffer, with no camera. 0 off.")]
    public float farBlur = 5f;

    [Tooltip("The planes P00 up to this number are soft; this plane and the nearer ones stay sharp (6 keeps the Justice Hall's plane P07 and its neighbours clear).")]
    [Range(1, 11)] public int blurPlanes = 6;

    [Tooltip("Light trails behind the moving vehicles: the opacity of the brightest part (0 off).")]
    [Range(0f, 1f)] public float trailAlpha = 0.5f;

    [Tooltip("A trail's length and its thickness, in vehicle lengths.")]
    public Vector2 trailSize = new Vector2(2.2f, 0.22f);

    [Tooltip("The trail's colour (a warm lamp tone, not a neon).")]
    public Color trailColor = new Color(1f, 0.6f, 0.35f);

    [Tooltip("Trails start at this traffic slot: the slots before it are cut by the megatowers' depth mask, which a flat quad would draw over.")]
    public int trailFromSlot = 5;

    [Tooltip("The Justice Hall's two spotlights: the opacity of the brightest part (0 off) and the plane they stand on (the Hall's, P07).")]
    [Range(0f, 1f)] public float spotAlpha = 0.6f;
    public int spotPlane = 7;

    [Tooltip("How much of the spotlights' opacity shows by day and at night (city-02): the hall's night share blends from the first to the second. Night is above 1 because the hour's tint darkens the city and the beams with it.")]
    public float spotDay = 0f, spotNight = 2f;

    [Tooltip("The spotlights' colour (a pale lamp white).")]
    public Color spotColor = new Color(1f, 0.94f, 0.78f);

    [Tooltip("Where the left spotlight stands (plate px) and how far right the second one stands.")]
    public Vector2 spotFoot = new Vector2(1400f, 900f);
    public float spotGap = 215f;

    [Tooltip("Each spotlight leans out from straight up by this many degrees at rest and sweeps this many degrees each way.")]
    public float spotRest = 14f, spotSweep = 16f;

    [Tooltip("The first spotlight's period (s); the second takes 1.3 times as long, from the other end of its swing.")]
    public float spotPeriod = 16f;

    [Tooltip("A spotlight's length and width (plate px).")]
    public Vector2 spotSize = new Vector2(950f, 280f);

    [Header("Budget")]
    [Tooltip("The city's CPU budget a frame (ms): over it, the hall windows' redraw rate halves until it fits.")]
    public float budgetMs = 2f;

    /// <summary>The art texture with a file's name (without extension), or null.</summary>
    public Texture2D Art(string file)
    {
        string name = System.IO.Path.GetFileNameWithoutExtension(file);
        foreach (Texture2D t in art)
            if (t != null && t.name == name)
                return t;
        return null;
    }
}
