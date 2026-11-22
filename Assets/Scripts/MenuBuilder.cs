using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds the existing VR menu with selectable Block A, Block B, and Places tabs.
/// The right-hand grid shows only visible locations in the selected category.
/// Uses the existing FloorManager and MenuController; no prefab changes required.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class MenuBuilder : MonoBehaviour
{
    [Header("Wiring")]
    public FloorManager floorManager;
    public MenuController menuController;

    [Header("Colours")]
    public Color panelColour    = new Color(0.09f, 0.085f, 0.08f, 0.96f);
    public Color blueAccent     = new Color(0.26f, 0.67f, 0.80f, 1f);
    public Color pinkAccent     = new Color(0.91f, 0.21f, 0.56f, 1f);
    public Color textColour     = new Color(0.94f, 0.94f, 0.92f, 1f);
    public Color mutedColour    = new Color(0.50f, 0.50f, 0.49f, 1f);
    public Color buttonColour   = new Color(0.16f, 0.155f, 0.15f, 1f);
    public Color disabledColour = new Color(0.13f, 0.125f, 0.12f, 1f);

    [Header("Text sizes")]
    public float titleSize = 54f;
    public float buttonSize = 40f;
    public float smallSize = 32f;

    private readonly List<Button> floorButtons = new List<Button>();
    private readonly List<TextMeshProUGUI> floorLabels = new List<TextMeshProUGUI>();
    private readonly List<int> floorIndices = new List<int>();
    private readonly Dictionary<FloorManager.LocationGroup, Button> groupButtons =
        new Dictionary<FloorManager.LocationGroup, Button>();

    private FloorManager.LocationGroup selectedGroup = FloorManager.LocationGroup.BlockB;
    private TextMeshProUGUI locationLabel;
    private TextMeshProUGUI gridHeading;
    private RectTransform panelRect;
    private GameObject gridRoot;
    private GameObject emptyMessage;

    private void Start()
    {
        if (floorManager == null)
        {
            Debug.LogError("MenuBuilder: floorManager not assigned.", this);
            enabled = false;
            return;
        }

        // FloorManager may load its starting location after this Start() method.
        selectedGroup = floorManager.CurrentGroup;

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

    private void ClearExistingChildren()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
            Destroy(transform.GetChild(i).gameObject);
    }

    private void Build()
    {
        GameObject panel = MakeImage("Panel", transform, panelColour);
        panelRect = panel.GetComponent<RectTransform>();
        Stretch(panelRect);

        BuildHeader(panelRect);
        BuildBlockColumn(panelRect);
        BuildGrid(panelRect);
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
        locationLabel.enableAutoSizing = true;
        locationLabel.fontSizeMin = 18f;
        locationLabel.fontSizeMax = smallSize;

        GameObject line = MakeImage("HeaderLine", parent, new Color(1f, 1f, 1f, 0.12f));
        Place(line.GetComponent<RectTransform>(), 0f, -140f, 1480f, 2f, TextAnchor.UpperCenter);
    }

    private void BuildBlockColumn(RectTransform parent)
    {
        groupButtons.Clear();

        FloorManager.LocationGroup[] groups =
        {
            FloorManager.LocationGroup.BlockA,
            FloorManager.LocationGroup.BlockB,
            FloorManager.LocationGroup.Places
        };

        float y = -190f;
        foreach (FloorManager.LocationGroup group in groups)
        {
            FloorManager.LocationGroup captured = group;
            string caption = GroupName(group);

            Button button = MakeButton(caption, parent, caption, buttonColour, textColour);
            Place(button.GetComponent<RectTransform>(), 60f, y, 340f, 120f, TextAnchor.UpperLeft);
            button.onClick.AddListener(() => SelectGroup(captured));

            groupButtons[group] = button;
            y -= 140f;
        }

        RefreshGroupButtons();
    }

    private void BuildGrid(RectTransform parent)
    {
        // Only the content of this container is rebuilt when a tab changes.
        gridRoot = new GameObject("LocationGrid", typeof(RectTransform));
        gridRoot.transform.SetParent(parent, false);
        RectTransform rect = gridRoot.GetComponent<RectTransform>();
        Stretch(rect);

        gridHeading = MakeText("GridHeading", rect, "", smallSize - 6f, mutedColour);
        Place(gridHeading.rectTransform, 460f, -180f, 950f, 50f, TextAnchor.UpperLeft);
        gridHeading.alignment = TextAlignmentOptions.MidlineLeft;
        gridHeading.characterSpacing = 8f;

        RefreshGrid();
    }

    private void SelectGroup(FloorManager.LocationGroup group)
    {
        if (selectedGroup == group) return;

        selectedGroup = group;
        RefreshGroupButtons();
        RefreshGrid();
    }

    private void RefreshGroupButtons()
    {
        foreach (var entry in groupButtons)
        {
            bool selected = (entry.Key == selectedGroup);
            Image image = entry.Value.GetComponent<Image>();
            TextMeshProUGUI text = entry.Value.GetComponentInChildren<TextMeshProUGUI>();
            if (image != null) image.color = selected ? blueAccent : buttonColour;
            if (text != null) text.color = selected ? Color.black : textColour;
        }
    }

    private void RefreshGrid()
    {
        if (gridRoot == null || gridHeading == null) return;

        gridHeading.text = selectedGroup == FloorManager.LocationGroup.Places
            ? "PLACES — CHOOSE A LOCATION"
            : GroupName(selectedGroup).ToUpperInvariant() + " — CHOOSE A FLOOR";

        // Remove the previous empty-state message, if any.
        if (emptyMessage != null)
        {
            Destroy(emptyMessage);
            emptyMessage = null;
        }

        // Remove only the old buttons; keep the heading.
        foreach (Button button in floorButtons)
            if (button != null) Destroy(button.gameObject);

        floorButtons.Clear();
        floorLabels.Clear();
        floorIndices.Clear();

        const int columns = 3;
        const float cellW = 320f, cellH = 110f, gapX = 20f, gapY = 20f;
        const float startX = 460f, startY = -240f;

        int visibleIndex = 0;
        if (floorManager.floors != null)
        {
            for (int i = 0; i < floorManager.floors.Length; i++)
            {
                FloorManager.Floor floor = floorManager.floors[i];
                if (floor == null || floor.group != selectedGroup ||
                    floor.hideInMenu || floor.forwardClip == null)
                    continue;

                int col = visibleIndex % columns;
                int row = visibleIndex / columns;

                string caption = string.IsNullOrWhiteSpace(floor.ButtonLabel)
                    ? $"Location {i}" : floor.ButtonLabel;

                Button button = MakeButton($"Location_{i}", gridRoot.transform,
                                           caption, buttonColour, textColour);
                Place(button.GetComponent<RectTransform>(),
                      startX + col * (cellW + gapX),
                      startY - row * (cellH + gapY),
                      cellW, cellH, TextAnchor.UpperLeft);

                TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>();
                label.enableAutoSizing = true;
                label.fontSizeMin = 19f;
                label.fontSizeMax = buttonSize;
                label.margin = new Vector4(12f, 6f, 12f, 6f);

                int capturedIndex = i;
                button.onClick.AddListener(() => floorManager.GoToFloor(capturedIndex));

                floorButtons.Add(button);
                floorLabels.Add(label);
                floorIndices.Add(i);
                visibleIndex++;
            }
        }

        if (visibleIndex == 0)
        {
            TextMeshProUGUI empty = MakeText("NoLocations", gridRoot.transform,
                "No locations configured yet", smallSize, mutedColour);
            emptyMessage = empty.gameObject;
            Place(empty.rectTransform, 460f, -250f, 950f, 75f, TextAnchor.UpperLeft);
            empty.alignment = TextAlignmentOptions.MidlineLeft;
        }

        RefreshFloorHighlights(floorManager.CurrentFloor);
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
            // Preserve existing Home behaviour: original Block B Ground Floor.
            floorManager.GoToFloor(0);
            if (menuController != null) menuController.Close();
        });
    }

    private void OnFloorChanged(int index)
    {
        if (floorManager.floors != null && index >= 0 && index < floorManager.floors.Length &&
            floorManager.floors[index] != null)
        {
            FloorManager.LocationGroup actualGroup = floorManager.floors[index].group;
            if (selectedGroup != actualGroup)
            {
                selectedGroup = actualGroup;
                RefreshGroupButtons();
                RefreshGrid();
            }
        }

        RefreshFloorHighlights(index);

        if (locationLabel != null)
            locationLabel.text = "● You are here — " +
                GroupName(floorManager.CurrentGroup) + " · " + floorManager.CurrentFloorName;
    }

    private void RefreshFloorHighlights(int index)
    {
        for (int i = 0; i < floorButtons.Count; i++)
        {
            bool here = (floorIndices[i] == index);
            Image img = floorButtons[i].GetComponent<Image>();
            if (img != null) img.color = here ? pinkAccent : buttonColour;
            floorLabels[i].color = here ? Color.white : textColour;
            floorLabels[i].fontStyle = here ? FontStyles.Bold : FontStyles.Normal;
        }
    }

    private static string GroupName(FloorManager.LocationGroup group)
    {
        switch (group)
        {
            case FloorManager.LocationGroup.BlockA: return "Block A";
            case FloorManager.LocationGroup.Places: return "Places";
            default: return "Block B";
        }
    }

    private void Recenter()
    {
        var subsystems = new List<UnityEngine.XR.XRInputSubsystem>();
        SubsystemManager.GetSubsystems(subsystems);

        bool done = false;
        foreach (var subsystem in subsystems)
            if (subsystem.TryRecenter()) done = true;

        Debug.Log(done ? "MenuBuilder: view recentred."
                       : "MenuBuilder: recentre unavailable (no headset).");
    }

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

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = size;
        text.color = colour;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }

    private Button MakeButton(string name, Transform parent, string label,
                              Color background, Color labelColour)
    {
        GameObject go = MakeImage(name, parent, background);

        Button button = go.AddComponent<Button>();
        button.targetGraphic = go.GetComponent<Image>();

        ColorBlock block = button.colors;
        block.normalColor = Color.white;
        block.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
        block.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        block.disabledColor = Color.white;
        block.fadeDuration = 0.08f;
        button.colors = block;

        TextMeshProUGUI labelText = MakeText("Label", go.transform, label, buttonSize, labelColour);
        Stretch(labelText.rectTransform);
        labelText.alignment = TextAlignmentOptions.Center;
        return button;
    }

    private void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void Place(RectTransform rect, float x, float y, float w, float h, TextAnchor anchor)
    {
        Vector2 a = AnchorOf(anchor);
        rect.anchorMin = a;
        rect.anchorMax = a;
        rect.pivot = a;
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, y);
    }

    private Vector2 AnchorOf(TextAnchor anchor)
    {
        switch (anchor)
        {
            case TextAnchor.UpperLeft: return new Vector2(0f, 1f);
            case TextAnchor.UpperCenter: return new Vector2(0.5f, 1f);
            case TextAnchor.UpperRight: return new Vector2(1f, 1f);
            case TextAnchor.LowerLeft: return new Vector2(0f, 0f);
            case TextAnchor.LowerCenter: return new Vector2(0.5f, 0f);
            case TextAnchor.LowerRight: return new Vector2(1f, 0f);
            default: return new Vector2(0.5f, 0.5f);
        }
    }
}
