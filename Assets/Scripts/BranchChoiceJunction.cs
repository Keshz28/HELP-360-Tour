using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// A reusable two-way-CHOICE junction (one source route, two destinations).
/// When the viewer walks forward to a time near the end of a source video,
/// the clip pauses and a choice panel appears. Choose with Quest A/X,
/// keyboard E/R, or the on-screen buttons (if the scene's UI ray is configured).
///
/// No existing script must be replaced. Attach to the FloorManager object.
/// Designed for the first Block B Ground Floor branch at ~26 seconds.
/// </summary>
[DisallowMultipleComponent]
public class BranchChoiceJunction : MonoBehaviour
{
    [Header("Wiring")]
    public FloorManager floorManager;
    public MenuController menuController;
    [Tooltip("Main Camera inside the XR Origin; auto-found if blank.")]
    public Transform head;

    [Header("Source junction")]
    [Tooltip("FloorManager index of the currently recorded walkway.")]
    public int sourceIndex = 0;
    [Tooltip("Pause and show choices when forward travel reaches this timestamp.")]
    [Min(0f)] public float stopAtSeconds = 26f;
    [Tooltip("After cancelling, backtrack this many seconds to re-arm the choice.")]
    [Min(0.1f)] public float rearmBacktrackSeconds = 1f;

    [Header("Destination choices")]
    public string firstLabel = "Classroom Front";
    public int firstDestinationIndex = 8;
    public string secondLabel = "Block A Walkway";
    public int secondDestinationIndex = 9;
    [Tooltip("Destination clips start at the beginning. Return junctions can be added separately.")]
    [Min(0f)] public float destinationStartSeconds = 0f;

    [Header("Choice panel")]
    public string panelTitle = "Block A junction";
    [Range(0.75f, 3f)] public float panelDistance = 1.5f;
    [Range(-0.5f, 0.5f)] public float heightOffset = -0.12f;

    private InputAction firstAction;
    private InputAction secondAction;
    private InputAction cancelAction;
    private GameObject panel;
    private bool ready;
    private bool choosing;
    private bool suppressedUntilBacktrack;
    private bool scrubWasEnabled;
    // Records the last location to recognise a timed return from either branch.
    private int previousLocationIndex = -1;

    private void Awake()
    {
        firstAction = new InputAction("ChooseFirstBranch", InputActionType.Button);
        firstAction.AddBinding("<XRController>{RightHand}/primaryButton");  // Quest A
        firstAction.AddBinding("<Keyboard>/e");

        secondAction = new InputAction("ChooseSecondBranch", InputActionType.Button);
        secondAction.AddBinding("<XRController>{LeftHand}/primaryButton"); // Quest X
        secondAction.AddBinding("<Keyboard>/r");

        cancelAction = new InputAction("CancelBranch", InputActionType.Button);
        cancelAction.AddBinding("<XRController>{LeftHand}/secondaryButton"); // Quest Y
        cancelAction.AddBinding("<Keyboard>/escape");
    }

    private void OnEnable()
    {
        firstAction?.Enable();
        secondAction?.Enable();
        cancelAction?.Enable();
    }

    private void OnDisable()
    {
        if (choosing) CloseChoice();
        firstAction?.Disable();
        secondAction?.Disable();
        cancelAction?.Disable();
    }

    private void Start()
    {
        if (floorManager == null) floorManager = GetComponent<FloorManager>();
        if (menuController == null) menuController = GetComponent<MenuController>();
        if (head == null && Camera.main != null) head = Camera.main.transform;

        if (floorManager == null || floorManager.forwardPlayer == null || head == null)
        {
            Debug.LogError("BranchChoiceJunction: assign FloorManager and Main Camera.", this);
            enabled = false;
            return;
        }

        if (!ValidFloor(sourceIndex) || !ValidFloor(firstDestinationIndex) ||
            !ValidFloor(secondDestinationIndex) ||
            firstDestinationIndex == secondDestinationIndex ||
            sourceIndex == firstDestinationIndex || sourceIndex == secondDestinationIndex)
        {
            Debug.LogError("BranchChoiceJunction: check source/destination indices and video clips.", this);
            enabled = false;
            return;
        }

        previousLocationIndex = floorManager.CurrentFloor;
        BuildPanel();
        floorManager.FloorChanged += OnFloorChanged;
        ready = true;
    }

    private bool ValidFloor(int index)
    {
        return floorManager.floors != null && index >= 0 &&
               index < floorManager.floors.Length &&
               floorManager.floors[index] != null &&
               floorManager.floors[index].forwardClip != null;
    }

    // FloorManager loads at execution order 100; react after it.
    private void LateUpdate()
    {
        if (!ready) return;

        if (floorManager.CurrentFloor != sourceIndex)
        {
            if (choosing) CloseChoice();
            suppressedUntilBacktrack = false;
            return;
        }

        VideoPlayer forward = floorManager.forwardPlayer;
        if (forward == null || !forward.isPrepared) return;

        // During reverse playback, the forward VideoPlayer's time is frozen.
        // Map the reverse player's time back into the forward route timeline.
        double routeTime = forward.time;
        VideoPlayer reverse = floorManager.reversePlayer;
        if (reverse != null && reverse.clip != null && reverse.isPlaying)
            routeTime = Math.Max(0d, forward.length - reverse.time);

        if (suppressedUntilBacktrack &&
            routeTime < stopAtSeconds - rearmBacktrackSeconds)
            suppressedUntilBacktrack = false;

        if (choosing)
        {
            // Keep the route frozen even while the player keeps holding W.
            if (forward.isPlaying) forward.Pause();
            if (floorManager.reversePlayer != null && floorManager.reversePlayer.isPlaying)
                floorManager.reversePlayer.Pause();

            bool mainMenuOpen = menuController != null && menuController.IsOpen;
            if (panel != null && panel.activeSelf == mainMenuOpen)
            {
                if (!mainMenuOpen) PlacePanel();
                panel.SetActive(!mainMenuOpen);
            }
            if (mainMenuOpen) return;

            if (firstAction.WasPressedThisFrame()) Choose(firstDestinationIndex);
            else if (secondAction.WasPressedThisFrame()) Choose(secondDestinationIndex);
            else if (cancelAction.WasPressedThisFrame()) CancelChoice();
            return;
        }

        if (suppressedUntilBacktrack) return;
        if (menuController != null && menuController.IsOpen) return;
        if (floorManager.screenFader != null && floorManager.screenFader.IsFading) return;

        // Only trigger while actually travelling FORWARD. Do not interrupt
        // visitors who reverse across the same timestamp.
        if (forward.isPlaying && forward.time >= stopAtSeconds)
            OpenChoice();
    }

    private void OpenChoice()
    {
        choosing = true;
        ScrubController scrub = floorManager.scrubController;
        scrubWasEnabled = scrub != null && scrub.enabled;
        if (scrub != null) scrub.enabled = false;
        floorManager.forwardPlayer.Pause();
        if (floorManager.reversePlayer != null) floorManager.reversePlayer.Pause();
        PlacePanel();
        if (panel != null) panel.SetActive(true);
        Debug.Log($"BranchChoiceJunction: reached source {sourceIndex} at {floorManager.forwardPlayer.time:F2}s; choose {firstDestinationIndex} or {secondDestinationIndex}.", this);
    }

    private void Choose(int destinationIndex)
    {
        if (!choosing || !ValidFloor(destinationIndex)) return;
        if (floorManager.screenFader != null && floorManager.screenFader.IsFading) return;
        CloseChoice(); // Restore ScrubController before FloorManager's timed-loader caches its state.
        suppressedUntilBacktrack = true;
        Debug.Log($"BranchChoiceJunction: travelling {sourceIndex} -> {destinationIndex}.", this);
        floorManager.GoToFloorAtTime(destinationIndex, destinationStartSeconds);
    }

    private void CancelChoice()
    {
        if (!choosing) return;
        CloseChoice();
        suppressedUntilBacktrack = true;
        Debug.Log("BranchChoiceJunction: selection cancelled; reverse to re-enter the choice area.", this);
    }

    private void CloseChoice()
    {
        if (panel != null) panel.SetActive(false);
        if (choosing && floorManager != null && floorManager.scrubController != null)
            floorManager.scrubController.enabled = scrubWasEnabled;
        choosing = false;
    }

    private void OnFloorChanged(int index)
    {
        if (choosing) CloseChoice();

        // If the visitor comes BACK from either destination, they arrive
        // around 26-27s on B_G_Walkway. Do not reopen the two-choice panel
        // immediately on their next forward movement. Re-arm only once they
        // have travelled back before (stopAtSeconds - rearmBacktrackSeconds).
        bool returningFromChoice = index == sourceIndex &&
            (previousLocationIndex == firstDestinationIndex ||
             previousLocationIndex == secondDestinationIndex);
        suppressedUntilBacktrack = returningFromChoice;
        previousLocationIndex = index;
    }

    private void PlacePanel()
    {
        if (panel == null || head == null) return;
        Vector3 forward = head.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
        forward.Normalize();
        panel.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        panel.transform.position = head.position + forward * panelDistance +
                                   Vector3.up * heightOffset;
    }

    private void BuildPanel()
    {
        panel = new GameObject("BranchChoicePanel", typeof(RectTransform), typeof(Canvas));
        Canvas canvas = panel.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 150;
        canvas.worldCamera = Camera.main;

        // If the existing FloorMenu uses an XR tracked-device raycaster,
        // use that same raycaster TYPE for the new canvas. This avoids a
        // compile-time dependency on a specific XR Interaction Toolkit version.
        Type trackedRaycaster = null;
        if (menuController != null && menuController.menuRoot != null)
        {
            foreach (Component component in menuController.menuRoot.GetComponents<Component>())
            {
                if (component != null && component.GetType().Name == "TrackedDeviceGraphicRaycaster")
                {
                    trackedRaycaster = component.GetType();
                    break;
                }
            }
        }
        if (trackedRaycaster != null)
            panel.AddComponent(trackedRaycaster);
        else
            panel.AddComponent<GraphicRaycaster>();

        RectTransform root = panel.GetComponent<RectTransform>();
        root.sizeDelta = new Vector2(1120f, 540f);
        root.localScale = Vector3.one * 0.00125f;

        Image bg = MakeImage("Background", root, new Color(0.055f, 0.07f, 0.09f, 0.94f));
        Stretch(bg.rectTransform);

        TextMeshProUGUI title = MakeText("Title", root, panelTitle, 56f);
        SetRect(title.rectTransform, new Vector2(0f, 190f), new Vector2(1050f, 90f));

        TextMeshProUGUI subtitle = MakeText("Subtitle", root,
            "Choose where to continue at the end of Block B", 30f);
        subtitle.color = new Color(0.8f, 0.85f, 0.9f, 1f);
        SetRect(subtitle.rectTransform, new Vector2(0f, 115f), new Vector2(1080f, 65f));

        Button first = MakeButton("Choice_ClassroomFront", root,
            firstLabel + "\nA / E", new Color(0.13f, 0.37f, 0.48f, 1f));
        SetRect(first.GetComponent<RectTransform>(), new Vector2(-255f, -30f), new Vector2(480f, 190f));
        first.onClick.AddListener(() => Choose(firstDestinationIndex));

        Button second = MakeButton("Choice_BlockAWalkway", root,
            secondLabel + "\nX / R", new Color(0.27f, 0.26f, 0.34f, 1f));
        SetRect(second.GetComponent<RectTransform>(), new Vector2(255f, -30f), new Vector2(480f, 190f));
        second.onClick.AddListener(() => Choose(secondDestinationIndex));

        Button cancel = MakeButton("Cancel", root, "Go back / Y / Esc",
            new Color(0.16f, 0.17f, 0.2f, 1f));
        SetRect(cancel.GetComponent<RectTransform>(), new Vector2(0f, -207f), new Vector2(450f, 75f));
        cancel.onClick.AddListener(CancelChoice);

        panel.SetActive(false);
    }

    private static Image MakeImage(string name, Transform parent, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        obj.transform.SetParent(parent, false);
        Image image = obj.GetComponent<Image>();
        image.color = color;
        return image;
    }

    private static TextMeshProUGUI MakeText(string name, Transform parent, string value, float size)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        TextMeshProUGUI text = obj.AddComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.enableAutoSizing = true;
        text.fontSizeMin = 21f;
        text.fontSizeMax = size;
        text.color = Color.white;
        text.raycastTarget = false;
        text.alignment = TextAlignmentOptions.Center;
        return text;
    }

    private static Button MakeButton(string name, Transform parent, string label, Color color)
    {
        Image bg = MakeImage(name, parent, color);
        Button button = bg.gameObject.AddComponent<Button>();
        button.targetGraphic = bg;
        ColorBlock states = button.colors;
        states.normalColor = Color.white;
        states.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
        states.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        states.fadeDuration = 0.07f;
        button.colors = states;
        TextMeshProUGUI text = MakeText("Label", button.transform, label, 42f);
        Stretch(text.rectTransform);
        text.margin = new Vector4(12f, 6f, 12f, 6f);
        return button;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetRect(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = rect.anchorMin;
        rect.pivot = rect.anchorMin;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private void OnDestroy()
    {
        if (floorManager != null) floorManager.FloorChanged -= OnFloorChanged;
        firstAction?.Dispose();
        secondAction?.Dispose();
        cancelAction?.Dispose();
        if (panel != null) Destroy(panel);
    }
}
