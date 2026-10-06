using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds the floor menu at runtime from the FloorManager's floor list.
///
/// Doing it in code rather than by hand means the menu always matches the
/// floors that actually exist: add Block A later and the menu follows.
///
/// Layout follows the Claude Design mockup:
///   header      - title and "You are here"
///   left column - Block A (disabled), Block B, Places (disabled)
///   right grid  - one button per floor, current floor highlighted
///   bottom row  - Recenter, Resume, Home
///
/// Put this on the FloorMenu canvas.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class MenuBuilder : MonoBehaviour
{
    [Header("Wiring")]
    public FloorManager floorManager;
    public MenuController menuController;

    [Header("Colours")]
    public Color panelColour    = new Color(0.09f, 0.085f, 0.08f, 0.96f);
    public Color blueAccent     = new Color(0.26f, 0.67f, 0.80f, 1f);   // selected
    public Color pinkAccent     = new Color(0.91f, 0.21f, 0.56f, 1f);   // you are here
    public Color textColour     = new Color(0.94f, 0.94f, 0.92f, 1f);
    public Color mutedColour    = new Color(0.50f, 0.50f, 0.49f, 1f);
    public Color buttonColour   = new Color(0.16f, 0.155f, 0.15f, 1f);
    public Color disabledColour = new Color(0.13f, 0.125f, 0.12f, 1f);

    [Header("Text sizes")]
    public float titleSize  = 54f;
    public float buttonSize = 40f;
    public float smallSize  = 32f;

    private readonly List<Button> floorButtons = new List<Button>();
    private readonly List<TextMeshProUGUI> floorLabels = new List<TextMeshProUGUI>();
    private TextMeshProUGUI locationLabel;

    private void Start()
    {
        if (floorManager == null)
        {
            Debug.LogError("MenuBuilder: floorManager not assigned.", this);
            enabled = false;
            return;
        }

        ClearExistingChildren();
        Build();

        floorManager.FloorChanged += OnFloorChanged;
        OnFloorChanged(floorManager.CurrentFloor);
    }

    private void OnDestroy()
    {
        if (floorManager != null)
            floorManager.FloorChanged -= OnFloorChanged;
    }

    /// <summary>Removes anything already parented to the canvas, such as the test button.</summary>
    private void ClearExistingChildren()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
            Destroy(transform.GetChild(i).gameObject);
    }

    // ------------------------------------------------------------------ build

    private void Build()
    {
        // Background panel filling the whole canvas.
        GameObject panel = MakeImage("Panel", transform, panelColour);
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        Stretch(panelRect);

        BuildHeader(panelRect);
        BuildBlockColumn(panelRect);
        BuildFloorGrid(panelRect);
        BuildBottomRow(panelRect);
    }

    private void BuildHeader(RectTransform parent)
    {
        TextMeshProUGUI title = MakeText("Title", parent, "Campus Tour", titleSize, textColour);
        Place(title.rectTransform, 60f, -50f, 700f, 80f, TextAnchor.UpperLeft);
        title.alignment = TextAlignmentOptions.MidlineLeft;

        locationLabel = MakeText("Location", parent, "", smallSize, pinkAccent);
        Place(locationLabel.rectTransform, -60f, -50f, 700f, 80f, TextAnchor.UpperRight);
        locationLabel.alignment = TextAlignmentOptions.MidlineRight;

        // Divider under the header.
        GameObject line = MakeImage("HeaderLine", parent, new Color(1f, 1f, 1f, 0.12f));
        Place(line.GetComponent<RectTransform>(), 0f, -140f, 1480f, 2f, TextAnchor.UpperCenter);
    }

    private void BuildBlockColumn(RectTransform parent)
    {
        string[] names   = { "Block A", "Block B", "Places" };
        bool[]   enabled = { false,      true,      false   };

        float y = -190f;

        for (int i = 0; i < names.Length; i++)
        {
            bool isOn = enabled[i];

            Button b = MakeButton(names[i], parent,
                                  isOn ? names[i] : names[i] + "\n<size=24>Coming soon</size>",
                                  isOn ? buttonColour : disabledColour,
                                  isOn ? textColour : mutedColour);

            Place(b.GetComponent<RectTransform>(), 60f, y, 340f, 120f, TextAnchor.UpperLeft);

            if (!isOn)
            {
                b.interactable = false;
            }
            else
            {
                // Block B is the only one with content, so mark it selected.
                b.GetComponent<Image>().color = blueAccent;
                b.GetComponentInChildren<TextMeshProUGUI>().color = Color.black;
            }

            y -= 140f;
        }
    }

    private void BuildFloorGrid(RectTransform parent)
    {
        TextMeshProUGUI heading = MakeText("GridHeading", parent,
                                           "BLOCK B — CHOOSE A FLOOR", smallSize - 6f, mutedColour);
        Place(heading.rectTransform, 460f, -180f, 900f, 50f, TextAnchor.UpperLeft);
        heading.alignment = TextAlignmentOptions.MidlineLeft;
        heading.characterSpacing = 8f;

        floorButtons.Clear();
        floorLabels.Clear();

        const int columns = 3;
        const float cellW = 320f, cellH = 110f, gapX = 20f, gapY = 20f;
        const float startX = 460f, startY = -240f;

        for (int i = 0; i < floorManager.floors.Length; i++)
        {
            var floor = floorManager.floors[i];
            string label = (floor != null && !string.IsNullOrEmpty(floor.displayName))
                           ? floor.displayName : $"Floor {i}";

            int col = i % columns;
            int row = i / columns;

            Button b = MakeButton($"Floor_{i}", parent, label, buttonColour, textColour);
            Place(b.GetComponent<RectTransform>(),
                  startX + col * (cellW + gapX),
                  startY - row * (cellH + gapY),
                  cellW, cellH, TextAnchor.UpperLeft);

            int index = i;                       // capture for the closure
            b.onClick.AddListener(() => floorManager.GoToFloor(index));

            floorButtons.Add(b);
            floorLabels.Add(b.GetComponentInChildren<TextMeshProUGUI>());
        }
    }

    private void BuildBottomRow(RectTransform parent)
    {
        GameObject line = MakeImage("FooterLine", parent, new Color(1f, 1f, 1f, 0.12f));
        Place(line.GetComponent<RectTransform>(), 0f, 160f, 1480f, 2f, TextAnchor.LowerCenter);

        float w = 440f, h = 100f, gap = 30f;
        float totalW = w * 3 + gap * 2;
        float x = -totalW / 2f + w / 2f;

        Button recenter = MakeButton("Recenter", parent, "Recenter", buttonColour, textColour);
        Place(recenter.GetComponent<RectTransform>(), x, 50f, w, h, TextAnchor.LowerCenter);
        recenter.onClick.AddListener(Recenter);

        Button resume = MakeButton("Resume", parent, "Resume", blueAccent, Color.black);
        Place(resume.GetComponent<RectTransform>(), x + w + gap, 50f, w, h, TextAnchor.LowerCenter);
        resume.onClick.AddListener(() => { if (menuController != null) menuController.Close(); });

        Button home = MakeButton("Home", parent, "Home", buttonColour, textColour);
        Place(home.GetComponent<RectTransform>(), x + (w + gap) * 2, 50f, w, h, TextAnchor.LowerCenter);
        home.onClick.AddListener(() =>
        {
            floorManager.GoToFloor(0);
            if (menuController != null) menuController.Close();
        });
    }

    // ------------------------------------------------------------------ state

    private void OnFloorChanged(int index)
    {
        for (int i = 0; i < floorButtons.Count; i++)
        {
            bool here = (i == index);

            floorButtons[i].GetComponent<Image>().color = here ? pinkAccent : buttonColour;
            floorLabels[i].color = here ? Color.white : textColour;
            floorLabels[i].fontStyle = here ? FontStyles.Bold : FontStyles.Normal;
        }

        if (locationLabel != null)
            locationLabel.text = $"● You are here — Block B · {floorManager.CurrentFloorName}";
    }

    /// <summary>
    /// Asks the headset to treat the current head direction as forward.
    /// Does nothing meaningful outside a headset.
    /// </summary>
    private void Recenter()
    {
        var subsystems = new List<UnityEngine.XR.XRInputSubsystem>();
        SubsystemManager.GetSubsystems(subsystems);

        bool done = false;
        foreach (var s in subsystems)
            if (s.TryRecenter()) done = true;

        Debug.Log(done ? "MenuBuilder: view recentred."
                       : "MenuBuilder: recentre unavailable (no headset).");
    }

    // ------------------------------------------------------------------ helpers

    private GameObject MakeImage(string name, Transform parent, Color colour)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = colour;
        return go;
    }

    private TextMeshProUGUI MakeText(string name, Transform parent, string content,
                                     float size, Color colour)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = content;
        t.fontSize = size;
        t.color = colour;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        return t;
    }

    private Button MakeButton(string name, Transform parent, string label,
                              Color background, Color labelColour)
    {
        GameObject go = MakeImage(name, parent, background);

        Button b = go.AddComponent<Button>();
        b.targetGraphic = go.GetComponent<Image>();

        ColorBlock cb = b.colors;
        cb.normalColor      = Color.white;
        cb.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);  // brighter on hover
        cb.pressedColor     = new Color(0.8f, 0.8f, 0.8f, 1f);
        cb.disabledColor    = Color.white;
        cb.fadeDuration     = 0.08f;
        b.colors = cb;

        TextMeshProUGUI t = MakeText("Label", go.transform, label, buttonSize, labelColour);
        Stretch(t.rectTransform);
        t.alignment = TextAlignmentOptions.Center;

        return b;
    }

    private void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    /// <summary>
    /// Places a rect relative to a corner or edge of its parent, in canvas pixels.
    /// </summary>
    private void Place(RectTransform r, float x, float y, float w, float h, TextAnchor anchor)
    {
        Vector2 a = AnchorOf(anchor);
        r.anchorMin = a;
        r.anchorMax = a;
        r.pivot = a;
        r.sizeDelta = new Vector2(w, h);
        r.anchoredPosition = new Vector2(x, y);
    }

    private Vector2 AnchorOf(TextAnchor anchor)
    {
        switch (anchor)
        {
            case TextAnchor.UpperLeft:   return new Vector2(0f, 1f);
            case TextAnchor.UpperCenter: return new Vector2(0.5f, 1f);
            case TextAnchor.UpperRight:  return new Vector2(1f, 1f);
            case TextAnchor.LowerLeft:   return new Vector2(0f, 0f);
            case TextAnchor.LowerCenter: return new Vector2(0.5f, 0f);
            case TextAnchor.LowerRight:  return new Vector2(1f, 0f);
            default:                     return new Vector2(0.5f, 0.5f);
        }
    }
}
