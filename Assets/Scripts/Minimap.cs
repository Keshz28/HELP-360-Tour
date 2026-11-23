using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// A floor-plan minimap with a dot that moves along the corridor you walked.
///
/// 360 video records no position, so the dot cannot simply "follow the user".
/// Instead each location gets a path drawn on its floor plan, and the dot is
/// placed along that path in proportion to how far through the clip playback is.
/// Walk halfway through the clip, the dot sits halfway along the corridor.
///
/// Builds its own canvas at runtime. Attach it to the left controller for a
/// wrist-mounted map, or leave the anchor empty to pin it to the view.
///
/// Put this on the FloorManager object.
/// </summary>
public class Minimap : MonoBehaviour
{
    [System.Serializable]
    public class Route
    {
        [Tooltip("A label for you - which clip this is. Not used by the code.")]
        public string note = "";

        [Tooltip("The FloorManager recorded-location index this route belongs to.")]
        public int locationIndex;

        [Tooltip("The floor plan shown while at this location.")]
        public Sprite mapImage;

        [Tooltip("Points along the corridor you walked, in order, as fractions of the image. " +
                 "(0,0) is the bottom-left corner, (1,1) the top-right. " +
                 "Two points is enough for a straight corridor; add more for corners.")]
        public Vector2[] pathPoints =
        {
            new Vector2(0.5f, 0.9f),
            new Vector2(0.5f, 0.1f)
        };
    }

    [Header("Wiring")]
    [Tooltip("Leave empty to use the FloorManager on this same object.")]
    public FloorManager floorManager;

    [Tooltip("One entry per location that has a floor plan. Locations with no entry hide the map.")]
    public Route[] routes;

    [Header("Placement")]
    [Tooltip("Drag the LEFT controller here for a wrist-mounted map. " +
             "Leave empty and it pins to the camera instead.")]
    public Transform anchor;

    [Tooltip("Position relative to the anchor, in metres.")]
    public Vector3 localPosition = new Vector3(0f, 0.04f, 0.06f);

    [Tooltip("Rotation relative to the anchor, in degrees. 60 on X tilts it to face you when worn on the wrist.")]
    public Vector3 localEuler = new Vector3(60f, 0f, 0f);

    [Tooltip("How wide the map is in the world, in metres.")]
    [Range(0.05f, 1f)]
    public float widthMetres = 0.22f;

    [Header("Appearance")]
    public Color frameColour = new Color(0.07f, 0.07f, 0.08f, 0.92f);
    public Color dotColour = new Color(0.91f, 0.21f, 0.56f, 1f);   // same pink as "you are here"
    public Color arrowColour = new Color(0.26f, 0.67f, 0.80f, 1f); // same blue as the menu

    [Tooltip("Dot size as a fraction of the map width.")]
    [Range(0.01f, 0.15f)]
    public float dotSize = 0.045f;

    [Tooltip("Show a small arrow pointing the way you are walking.")]
    public bool showTravelArrow = true;

    [Header("Debug")]
    [Tooltip("Log the dot's normalized position once a second, to help set the path points.")]
    public bool logPosition = false;

    private const float CanvasPixels = 500f;
    private const float Padding = 14f;

    private RectTransform mapRect;
    private Image mapImage;
    private RectTransform dotRect;
    private RectTransform arrowRect;
    private GameObject root;

    private Route currentRoute;
    private bool reverseWasLast;
    private float nextLogTime;

    // ---------------------------------------------------------------- setup

    private void Start()
    {
        if (floorManager == null)
            floorManager = GetComponent<FloorManager>();

        if (floorManager == null || floorManager.forwardPlayer == null)
        {
            Debug.LogError("Minimap: needs a FloorManager with a forward player.", this);
            enabled = false;
            return;
        }

        if (anchor == null && Camera.main != null)
        {
            anchor = Camera.main.transform;
            Debug.Log("Minimap: no anchor set, pinning to the camera. " +
                      "Drag the left controller into Anchor for a wrist-mounted map.", this);
        }

        Build();

        floorManager.FloorChanged += OnFloorChanged;
        OnFloorChanged(floorManager.CurrentFloor);
    }

    private void OnDestroy()
    {
        if (floorManager != null)
            floorManager.FloorChanged -= OnFloorChanged;
    }

    private void Build()
    {
        root = new GameObject("Minimap", typeof(RectTransform), typeof(Canvas));
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 90;

        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.sizeDelta = new Vector2(CanvasPixels, CanvasPixels);
        rootRect.localScale = Vector3.one * (widthMetres / CanvasPixels);

        root.transform.SetParent(anchor, false);
        root.transform.localPosition = localPosition;
        root.transform.localRotation = Quaternion.Euler(localEuler);

        // Dark frame behind the plan, so white floor plans stay readable.
        GameObject frame = NewImage("Frame", rootRect, frameColour);
        Stretch(frame.GetComponent<RectTransform>());

        // The floor plan itself.
        GameObject map = NewImage("Plan", rootRect, Color.white);
        mapRect = map.GetComponent<RectTransform>();
        mapImage = map.GetComponent<Image>();
        mapRect.anchorMin = mapRect.anchorMax = new Vector2(0.5f, 0.5f);
        mapRect.pivot = new Vector2(0.5f, 0.5f);
        mapRect.anchoredPosition = Vector2.zero;

        // Travel arrow sits under the dot so the dot stays readable on top.
        GameObject arrow = NewImage("Arrow", mapRect, arrowColour);
        arrow.GetComponent<Image>().sprite = MakeTriangleSprite();
        arrowRect = arrow.GetComponent<RectTransform>();
        arrowRect.sizeDelta = Vector2.one * (CanvasPixels * dotSize * 2.1f);
        arrow.SetActive(showTravelArrow);

        GameObject dot = NewImage("Dot", mapRect, dotColour);
        dot.GetComponent<Image>().sprite = MakeCircleSprite();
        dotRect = dot.GetComponent<RectTransform>();
        dotRect.sizeDelta = Vector2.one * (CanvasPixels * dotSize);
    }

    // ---------------------------------------------------------------- routing

    private void OnFloorChanged(int index)
    {
        currentRoute = null;

        if (routes != null)
        {
            foreach (Route r in routes)
            {
                if (r != null && r.locationIndex == index && r.mapImage != null)
                {
                    currentRoute = r;
                    break;
                }
            }
        }

        reverseWasLast = false;

        if (currentRoute == null)
        {
            if (root != null) root.SetActive(false);
            return;
        }

        if (root != null) root.SetActive(true);

        mapImage.sprite = currentRoute.mapImage;
        FitMapToCanvas(currentRoute.mapImage);
    }

    /// <summary>Sizes the plan to fill the canvas without distorting its aspect.</summary>
    private void FitMapToCanvas(Sprite sprite)
    {
        float available = CanvasPixels - Padding * 2f;
        float aspect = sprite.rect.width / sprite.rect.height;

        float w, h;
        if (aspect >= 1f) { w = available; h = available / aspect; }
        else              { h = available; w = available * aspect; }

        mapRect.sizeDelta = new Vector2(w, h);
    }

    // ---------------------------------------------------------------- movement

    private void Update()
    {
        if (currentRoute == null || root == null || !root.activeSelf) return;

        float t = PlaybackFraction();
        Vector2 normalized = PointAlongPath(currentRoute.pathPoints, t, out Vector2 heading);

        // Anchoring to the plan's own rect means the fractions map exactly,
        // whatever size the image ended up being.
        dotRect.anchorMin = dotRect.anchorMax = normalized;
        dotRect.anchoredPosition = Vector2.zero;

        if (showTravelArrow && arrowRect != null)
        {
            arrowRect.anchorMin = arrowRect.anchorMax = normalized;
            arrowRect.anchoredPosition = Vector2.zero;

            if (heading.sqrMagnitude > 0.000001f)
            {
                float angle = Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg - 90f;
                arrowRect.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        if (logPosition && Time.unscaledTime >= nextLogTime)
        {
            nextLogTime = Time.unscaledTime + 1f;
            Debug.Log($"Minimap: location {floorManager.CurrentFloor}, " +
                      $"{t * 100f:F0}% along, dot at ({normalized.x:F2}, {normalized.y:F2})");
        }
    }

    /// <summary>How far through the clip we are, 0 to 1, accounting for reverse playback.</summary>
    private float PlaybackFraction()
    {
        VideoPlayer forward = floorManager.forwardPlayer;
        VideoPlayer reverse = floorManager.reversePlayer;

        if (forward.isPlaying) reverseWasLast = false;
        else if (reverse != null && reverse.isPlaying) reverseWasLast = true;

        double seconds = (reverseWasLast && reverse != null && reverse.clip != null)
            ? forward.length - reverse.time
            : forward.time;

        if (forward.length <= 0d) return 0f;
        return Mathf.Clamp01((float)(seconds / forward.length));
    }

    /// <summary>
    /// Walks the polyline and returns the point at fraction t, plus the
    /// direction of travel there.
    /// </summary>
    private Vector2 PointAlongPath(Vector2[] points, float t, out Vector2 heading)
    {
        heading = Vector2.up;

        if (points == null || points.Length == 0) return new Vector2(0.5f, 0.5f);
        if (points.Length == 1) return points[0];

        // Total length first, so the dot moves at a steady pace around corners.
        float total = 0f;
        for (int i = 0; i < points.Length - 1; i++)
            total += Vector2.Distance(points[i], points[i + 1]);

        if (total <= 0f) return points[0];

        float target = Mathf.Clamp01(t) * total;
        float travelled = 0f;

        for (int i = 0; i < points.Length - 1; i++)
        {
            float segment = Vector2.Distance(points[i], points[i + 1]);
            if (segment <= 0f) continue;

            if (travelled + segment >= target)
            {
                float f = (target - travelled) / segment;
                heading = (points[i + 1] - points[i]).normalized;
                return Vector2.Lerp(points[i], points[i + 1], f);
            }

            travelled += segment;
        }

        heading = (points[points.Length - 1] - points[points.Length - 2]).normalized;
        return points[points.Length - 1];
    }

    // ---------------------------------------------------------------- helpers

    private GameObject NewImage(string name, Transform parent, Color colour)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = colour;
        img.raycastTarget = false;
        return go;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    /// <summary>A filled circle, drawn in code so there is no asset to import.</summary>
    private static Sprite MakeCircleSprite()
    {
        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float r = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                // Soften the last pixel so the edge is not jagged.
                float a = Mathf.Clamp01(r - d);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    /// <summary>A triangle pointing up, used for the direction of travel.</summary>
    private static Sprite MakeTriangleSprite()
    {
        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float fy = y / (float)(size - 1);
                float fx = x / (float)(size - 1);
                float halfWidth = 0.5f * (1f - fy);
                bool inside = Mathf.Abs(fx - 0.5f) <= halfWidth && fy <= 1f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, inside ? 1f : 0f));
            }
        }

        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }
}
