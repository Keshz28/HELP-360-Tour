using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Temporary floor switching from the Quest controllers, until the menu exists.
///
///   Right controller A  -> next floor up
///   Right controller B  -> previous floor down
///
/// Keyboard E / Q do the same in the editor.
///
/// Put this on the FloorManager object.
/// </summary>
public class FloorSwitchInput : MonoBehaviour
{
    [Tooltip("Leave empty to use the FloorManager on this same object.")]
    public FloorManager floorManager;

    [Tooltip("Stop at the top and bottom floors instead of wrapping around.")]
    public bool clampAtEnds = true;

    [Tooltip("Ignore further presses for this long, so one press never counts twice.")]
    [Range(0f, 1f)]
    public float cooldownSeconds = 0.35f;

    private InputAction upAction;
    private InputAction downAction;
    private float nextAllowedTime;

    private void Awake()
    {
        if (floorManager == null)
            floorManager = GetComponent<FloorManager>();

        upAction = new InputAction("FloorUp", InputActionType.Button);
        upAction.AddBinding("<XRController>{RightHand}/primaryButton");    // A
        upAction.AddBinding("<Keyboard>/e");

        downAction = new InputAction("FloorDown", InputActionType.Button);
        downAction.AddBinding("<XRController>{RightHand}/secondaryButton"); // B
        downAction.AddBinding("<Keyboard>/q");
    }

    private void OnEnable()
    {
        upAction?.Enable();
        downAction?.Enable();
    }

    private void OnDisable()
    {
        upAction?.Disable();
        downAction?.Disable();
    }

    private void Update()
    {
        if (floorManager == null) return;
        if (Time.unscaledTime < nextAllowedTime) return;

        if (upAction.WasPressedThisFrame())
            Step(+1);
        else if (downAction.WasPressedThisFrame())
            Step(-1);
    }

    private void Step(int direction)
    {
        int count = floorManager.floors != null ? floorManager.floors.Length : 0;
        if (count == 0) return;

        int target = floorManager.CurrentFloor + direction;

        if (clampAtEnds)
        {
            if (target < 0 || target >= count)
                return;                       // already at an end, do nothing
        }
        else
        {
            if (target < 0) target = count - 1;
            if (target >= count) target = 0;
        }

        floorManager.GoToFloor(target);
        nextAllowedTime = Time.unscaledTime + cooldownSeconds;
    }
}
