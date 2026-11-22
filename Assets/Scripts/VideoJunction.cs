using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// First route junction: Block B Ground Floor -> Block A Entrance.
/// At a configured timestamp in the source 360 video, shows a world-space
/// prompt and lets the visitor press the Quest right-hand A button (or E
/// on a keyboard in the Editor) to load the destination via FloorManager.
///
/// Attach this NEW script to the existing FloorManager GameObject.
/// It does not alter the existing FloorManager, menu, or ScrubController.
/// This first version handles entry into Block A only. The corresponding
/// return junction and precise timeline seeking will be added separately.
/// </summary>
public class VideoJunction : MonoBehaviour
{
    [Header("Wiring")]
    public FloorManager floorManager;
    public MenuController menuController;
    [Tooltip("Optional; uses the Main Camera when left empty.")]
    public Transform head;

    [Header("Junction: Block B to Block A")]
    [Tooltip("FloorManager entry index for Block B Ground Floor.")]
    public int sourceIndex = 0;
    [Tooltip("FloorManager entry index for Block A Ground Entrance.")]
    public int destinationIndex = 7;
    [Tooltip("Timestamp in the original, forward Block B recording (seconds).")]
    public float junctionSeconds = 8f;
    [Tooltip("How many seconds before the junction the interaction becomes available.")]
    [Min(0f)] public float beforeSeconds = 1.5f;
    [Tooltip("How many seconds after the junction the interaction stays available.")]
    [Min(0f)] public float afterSeconds = 1.5f;

    [Header("Destination arrival (optional)")]
    [Tooltip("Enable for the return junction so it arrives near 8 seconds in Block B.")]
    public bool useDestinationTime = false;
    [Min(0f)] public float destinationTimeSeconds = 0f;

    [Header("On-screen prompt")]
    public string promptTitle = "Block A Entrance";
    public float promptDistance = 1.5f;
    public float promptHeightOffset = -0.23f;

    private InputAction enterAction;
    private GameObject promptRoot;
    private TextMeshProUGUI promptText;
    private bool promptShowing;
    private bool lastDirectionWasReverse;
    private bool transitionRequested;
    private bool ready;
    private float lastFloorChangeRealtime = -100f;

    private void Awake()
    {
        enterAction = new InputAction("EnterJunction", InputActionType.Button);
        enterAction.AddBinding("<XRController>{RightHand}/primaryButton"); // Quest A
        enterAction.AddBinding("<Keyboard>/e"); // Unity Editor fallback
    }

    private void OnEnable() => enterAction?.Enable();
    private void OnDisable() => enterAction?.Disable();

    private void Start()
    {
        if (floorManager == null)
            floorManager = GetComponent<FloorManager>();
        if (menuController == null)
            menuController = GetComponent<MenuController>();
        if (head == null && Camera.main != null)
            head = Camera.main.transform;

        if (floorManager == null || floorManager.forwardPlayer == null || head == null)
        {
            Debug.LogError("VideoJunction: assign FloorManager, its forward player, and a head/Main Camera.", this);
            enabled = false;
            return;
        }

        if (floorManager.floors == null ||
            sourceIndex < 0 || sourceIndex >= floorManager.floors.Length ||
            destinationIndex < 0 || destinationIndex >= floorManager.floors.Length ||
            floorManager.floors[sourceIndex] == null ||
            floorManager.floors[destinationIndex] == null ||
            floorManager.floors[destinationIndex].forwardClip == null)
        {
            Debug.LogError("VideoJunction: source/destination indices do not match configured locations.", this);
            enabled = false;
            return;
        }

        BuildPrompt();
        floorManager.FloorChanged += OnFloorChanged;
        ready = true;
    }

    private void Update()
    {
        if (!ready) return;

        if (floorManager.CurrentFloor != sourceIndex)
        {
            HidePrompt();
            return;
        }

        VideoPlayer forward = floorManager.forwardPlayer;
        VideoPlayer reverse = floorManager.reversePlayer;

        if (forward.isPlaying)
            lastDirectionWasReverse = false;
        else if (reverse != null && reverse.isPlaying)
            lastDirectionWasReverse = true;

        // The reverse MP4 plays forward through reversed frames, so translate
        // its clock back onto the forward recording's timeline.
        double seconds = (lastDirectionWasReverse && reverse != null && reverse.clip != null)
            ? forward.length - reverse.time
            : forward.time;

        bool menuOpen = menuController != null && menuController.IsOpen;
        bool fading = floorManager.screenFader != null && floorManager.screenFader.IsFading;
        bool inWindow = seconds >= junctionSeconds - beforeSeconds &&
                        seconds <= junctionSeconds + afterSeconds;
        bool canEnter = inWindow && !menuOpen && !fading && !transitionRequested &&
                        Time.realtimeSinceStartup - lastFloorChangeRealtime >= 1f;

        if (canEnter)
            ShowPrompt();
        else
            HidePrompt();

        if (canEnter && enterAction.WasPressedThisFrame())
        {
            transitionRequested = true;
            HidePrompt();
            Debug.Log($"VideoJunction: {sourceIndex} to {destinationIndex} at {seconds:F2}s.", this);
            if (useDestinationTime)
                floorManager.GoToFloorAtTime(destinationIndex, destinationTimeSeconds);
            else
                floorManager.GoToFloor(destinationIndex);
        }
    }

    private void OnFloorChanged(int index)
    {
        transitionRequested = false;
        lastDirectionWasReverse = false;
        lastFloorChangeRealtime = Time.realtimeSinceStartup;
        HidePrompt();
    }

    private void BuildPrompt()
    {
        promptRoot = new GameObject("BlockA_JunctionPrompt", typeof(RectTransform), typeof(Canvas));
        Canvas canvas = promptRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 100;

        RectTransform rootRect = promptRoot.GetComponent<RectTransform>();
        rootRect.sizeDelta = new Vector2(700f, 150f);
        rootRect.localScale = Vector3.one * 0.0014f;

        GameObject background = new GameObject("Background", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        background.transform.SetParent(promptRoot.transform, false);
        RectTransform backgroundRect = background.GetComponent<RectTransform>();
        Stretch(backgroundRect);
        background.GetComponent<Image>().color = new Color(0.03f, 0.04f, 0.07f, 0.88f);

        GameObject textObject = new GameObject("PromptText", typeof(RectTransform));
        textObject.transform.SetParent(promptRoot.transform, false);
        promptText = textObject.AddComponent<TextMeshProUGUI>();
        RectTransform textRect = promptText.rectTransform;
        Stretch(textRect);
        textRect.offsetMin = new Vector2(24f, 12f);
        textRect.offsetMax = new Vector2(-24f, -12f);
        promptText.fontSize = 39f;
        promptText.enableAutoSizing = true;
        promptText.fontSizeMin = 25f;
        promptText.fontSizeMax = 39f;
        promptText.color = Color.white;
        promptText.alignment = TextAlignmentOptions.Center;
        promptText.text = promptTitle + "\nPress A to travel  (E on keyboard)";
        promptText.raycastTarget = false;

        promptRoot.SetActive(false);
    }

    private void ShowPrompt()
    {
        if (promptRoot == null || head == null || promptShowing) return;
        // Place it once in world space so it does not stay stuck to the eyes.
        Vector3 forward = head.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;
        forward.Normalize();

        promptRoot.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        promptRoot.transform.position = head.position + forward * promptDistance +
                                        Vector3.up * promptHeightOffset;
        promptRoot.SetActive(true);
        promptShowing = true;
    }

    private void HidePrompt()
    {
        if (!promptShowing) return;
        if (promptRoot != null) promptRoot.SetActive(false);
        promptShowing = false;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void OnDestroy()
    {
        if (floorManager != null)
            floorManager.FloorChanged -= OnFloorChanged;
        enterAction?.Dispose();
        if (promptRoot != null)
            Destroy(promptRoot);
    }
}
