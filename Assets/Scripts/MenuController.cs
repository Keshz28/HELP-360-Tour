using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Opens and closes the floor menu.
///
///   Right controller B  -> toggle the menu
///   Keyboard M          -> the same, for editor testing
///
/// When it opens, the menu is placed in front of wherever the user is
/// currently looking, then left there. It does not follow the head - the
/// user can look away from it and look back, which is far more comfortable
/// than a panel pinned to your face.
///
/// Put this on an object that stays active, NOT on the menu itself -
/// a script cannot run on an object it has just deactivated.
/// </summary>
public class MenuController : MonoBehaviour
{
    [Header("Placement")]
    [Tooltip("How far in front of the user the menu appears, in metres.")]
    [Range(0.5f, 4f)]
    public float distance = 1.5f;

    [Tooltip("How far below eye level, in metres. A small drop is easier on the neck.")]
    [Range(-0.5f, 0.5f)]
    public float heightOffset = -0.15f;

    [Header("Wiring")]
    [Tooltip("Leave empty to use the main camera.")]
    public Transform head;

    [Tooltip("The menu object to show, hide and move.")]
    public GameObject menuRoot;

    [Header("Start")]
    [Tooltip("Whether the menu is visible when the tour begins.")]
    public bool openAtStart = false;

    [Tooltip("Log where the menu was placed. Useful while setting up.")]
    public bool logPlacement = true;

    private InputAction toggleAction;

    /// <summary>True while the menu is on screen.</summary>
    public bool IsOpen => menuRoot != null && menuRoot.activeSelf;

    private void Awake()
    {
        toggleAction = new InputAction("ToggleMenu", InputActionType.Button);
        toggleAction.AddBinding("<XRController>{RightHand}/secondaryButton");  // B
        toggleAction.AddBinding("<Keyboard>/m");
    }

    private void OnEnable()  => toggleAction?.Enable();
    private void OnDisable() => toggleAction?.Disable();

    private void Start()
    {
        if (menuRoot == null)
        {
            Debug.LogError("MenuController: menuRoot is not assigned.", this);
            enabled = false;
            return;
        }

        if (head == null && Camera.main != null)
            head = Camera.main.transform;

        if (head == null)
            Debug.LogError("MenuController: no camera found; the menu cannot be placed.", this);

        if (openAtStart) Open();
        else             Close();
    }

    private void Update()
    {
        if (toggleAction.WasPressedThisFrame())
            Toggle();
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else        Open();
    }

    public void Open()
    {
        if (menuRoot == null) return;

        // Activate FIRST. Moving a deactivated RectTransform does not
        // reliably take effect, which leaves the menu at its authored spot.
        menuRoot.SetActive(true);
        PlaceInFrontOfUser();
    }

    public void Close()
    {
        if (menuRoot == null) return;
        menuRoot.SetActive(false);
    }

    /// <summary>
    /// Puts the menu in front of the user's current gaze direction, upright,
    /// and leaves it there. Pitch and roll are discarded so the panel is
    /// never tilted, however the user is holding their head.
    /// </summary>
    private void PlaceInFrontOfUser()
    {
        if (head == null)
        {
            Debug.LogWarning("MenuController: no head transform, leaving the menu where it is.", this);
            return;
        }

        // Flatten the look direction onto the horizontal plane.
        Vector3 forward = head.forward;
        forward.y = 0f;

        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;      // looking straight up or down

        forward.Normalize();

        Vector3 target = head.position + forward * distance + Vector3.up * heightOffset;

        // Set rotation before position; a canvas rebuild on rotation can
        // otherwise overwrite a position set in the same frame.
        menuRoot.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        menuRoot.transform.position = target;

        if (logPlacement)
        {
            Debug.Log($"MenuController: head at {head.position}, facing {forward}, " +
                      $"menu placed at {menuRoot.transform.position}");
        }
    }

    private void OnDestroy()
    {
        toggleAction?.Dispose();
    }
}
