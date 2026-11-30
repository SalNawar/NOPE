using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Home's table (home-night-12, "a 3D table ... a glass tablet and the pet,
/// no UI"): a worn table of real meshes seen by its own camera into a render
/// texture, a glass tablet lying on it, and the pet standing on it. The tablet
/// is the only way into Bills, Pet, House and Slots (its four entries are
/// buttons on the glass); the pet is the Home's PetStandIn. Everything is made
/// at runtime from primitives, no art file. The 3D set stands far below the
/// world so no other camera sees it.
/// </summary>
public sealed class HomeTable : MonoBehaviour
{
    /// <summary>The set's origin, far from anything else in the scene.</summary>
    private static readonly Vector3 Origin = new Vector3(0f, -1000f, 0f);

    private static readonly Color Ink = new Color(0.88f, 0.92f, 0.9f, 1f);

    /// <summary>The tablet's entries.</summary>
    public Button Bills;
    public Button Pet;
    public Button House;
    public Button Slots;

    /// <summary>The pet on the table.</summary>
    public PetStandIn PetView;

    /// <summary>The radio's line, under the table's top edge (empty when the house has no radio).</summary>
    public TMP_Text Caption;

    /// <summary>The render of the set (true while the 3D table is drawn).</summary>
    public RawImage View;

    /// <summary>Builds the table as a child of <paramref name="parent"/>; the caller places the returned rect.</summary>
    public static HomeTable Build(Transform parent)
    {
        var root = new GameObject("HomeTable", typeof(RectTransform));
        root.transform.SetParent(parent, false);
        var table = root.AddComponent<HomeTable>();
        table.MakeSet();
        return table;
    }

    private void MakeSet()
    {
        var set = new GameObject("HomeTableSet").transform;
        set.SetParent(transform, false);
        set.position = Origin;

        Material wood = Lit(new Color(0.34f, 0.27f, 0.2f), 0f, 0.15f);
        Material metal = Lit(new Color(0.2f, 0.22f, 0.23f), 0.7f, 0.35f);
        Part(set, "Top", PrimitiveType.Cube, new Vector3(0f, 0.75f, 0f), new Vector3(2.2f, 0.07f, 1.3f), wood);
        foreach (Vector2 leg in new[] { new Vector2(-1f, -0.55f), new Vector2(1f, -0.55f), new Vector2(-1f, 0.55f), new Vector2(1f, 0.55f) })
            Part(set, "Leg", PrimitiveType.Cube, new Vector3(leg.x, 0.36f, leg.y), new Vector3(0.07f, 0.72f, 0.07f), metal);
        Transform slab = Part(set, "Tablet", PrimitiveType.Cube, new Vector3(-0.35f, 0.8f, -0.05f), new Vector3(0.9f, 0.03f, 0.6f), metal);
        slab.localRotation = Quaternion.Euler(-6f, 0f, 0f);

        MakeLight(set, new Vector3(0.6f, 1.9f, -1.2f), new Color(1f, 0.78f, 0.55f), 7f);
        MakeLight(set, new Vector3(-1.6f, 1.2f, -0.8f), new Color(0.6f, 0.72f, 0.85f), 3f);

        var cam = new GameObject("HomeTableCamera").AddComponent<Camera>();
        cam.transform.SetParent(set, false);
        cam.transform.localPosition = new Vector3(0f, 1.6f, -2f);
        cam.transform.LookAt(set.position + new Vector3(0f, 0.45f, 0f));
        cam.fieldOfView = 45f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.clear;
        cam.aspect = 580f / 520f;
        var texture = new RenderTexture(1024, 918, 24, RenderTextureFormat.ARGB32) { name = "HomeTable" };
        cam.targetTexture = texture;

        var rect = (RectTransform)transform;
        View = MakeImage<RawImage>(rect, "View", Color.white);
        View.texture = texture;
        View.raycastTarget = false;

        Rect screen = ProjectedRect(cam, slab, 0.12f);
        var pane = MakeImage<Image>(rect, "Glass", new Color(0.55f, 0.68f, 0.74f, 0.22f));
        Anchor(pane.rectTransform, screen);
        pane.raycastTarget = false;
        string[] labels = { UiText.Get("home.tablet.bills"), UiText.Get("home.tablet.pet"), UiText.Get("home.tablet.house"), UiText.Get("home.slots") };
        Button[] entries = new Button[4];
        for (int i = 0; i < 4; i++)
        {
            float w = screen.width / 2f, h = screen.height / 2f;
            var cell = new Rect(screen.x + (i % 2) * w + w * 0.06f, screen.y + (1 - i / 2) * h + h * 0.08f, w * 0.88f, h * 0.84f);
            entries[i] = MakeEntry(rect, labels[i], cell);
        }
        Bills = entries[0];
        Pet = entries[1];
        House = entries[2];
        Slots = entries[3];

        var petRect = new GameObject("TablePet", typeof(RectTransform)).GetComponent<RectTransform>();
        petRect.SetParent(rect, false);
        Vector3 foot = cam.WorldToViewportPoint(set.position + new Vector3(0.62f, 0.8f, -0.05f));
        Anchor(petRect, new Rect(foot.x - 0.17f, foot.y - 0.02f, 0.34f, 0.4f));
        PetView = petRect.gameObject.AddComponent<PetStandIn>();

        Caption = new GameObject("Radio", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        Caption.transform.SetParent(rect, false);
        Anchor((RectTransform)Caption.transform, new Rect(0.05f, 0.9f, 0.9f, 0.1f));
        Caption.fontSize = 16f;
        Caption.color = Ink;
        Caption.alignment = TextAlignmentOptions.Midline;
        Caption.raycastTarget = false;
    }

    /// <summary>The viewport rect of the top face of <paramref name="slab"/> as the camera sees it, shrunk by <paramref name="inset"/> of its size on each side.</summary>
    private static Rect ProjectedRect(Camera cam, Transform slab, float inset)
    {
        Vector2 min = Vector2.one, max = Vector2.zero;
        foreach (Vector2 corner in new[] { new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(-0.5f, 0.5f), new Vector2(0.5f, 0.5f) })
        {
            Vector3 p = cam.WorldToViewportPoint(slab.TransformPoint(new Vector3(corner.x, 0.5f, corner.y)));
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
        }
        Vector2 size = max - min;
        return new Rect(min + size * inset, size * (1f - 2f * inset));
    }

    private static Transform Part(Transform parent, string name, PrimitiveType type, Vector3 at, Vector3 scale, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go.transform;
    }

    private static void MakeLight(Transform parent, Vector3 at, Color colour, float intensity)
    {
        var light = new GameObject("Light").AddComponent<Light>();
        light.transform.SetParent(parent, false);
        light.transform.localPosition = at;
        light.type = LightType.Point;
        light.range = 6f;
        light.color = colour;
        light.intensity = intensity;
    }

    private static Material Lit(Color colour, float metallic, float smoothness)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Home table (runtime)", color = colour };
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        return material;
    }

    private static T MakeImage<T>(RectTransform parent, string name, Color colour) where T : Graphic
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        T graphic = go.AddComponent<T>();
        graphic.color = colour;
        var rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return graphic;
    }

    /// <summary>Puts <paramref name="rect"/> on a viewport box of the table's render (x, y from the bottom left).</summary>
    private static void Anchor(RectTransform rect, Rect box)
    {
        rect.anchorMin = box.min;
        rect.anchorMax = box.max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    /// <summary>One entry of the tablet: a dark glass key with its word.</summary>
    private static Button MakeEntry(RectTransform parent, string label, Rect box)
    {
        Image image = MakeImage<Image>(parent, "Entry_" + label, new Color(0.1f, 0.15f, 0.17f, 0.85f));
        Anchor(image.rectTransform, box);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var text = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        text.transform.SetParent(image.transform, false);
        var rect = (RectTransform)text.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        text.text = label;
        text.fontSize = 18f;
        text.enableAutoSizing = true;
        text.fontSizeMin = 8f;
        text.fontSizeMax = 22f;
        text.color = Ink;
        text.alignment = TextAlignmentOptions.Midline;
        text.raycastTarget = false;
        return button;
    }
}
