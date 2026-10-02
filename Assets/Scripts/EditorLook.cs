using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Mouse look for testing 360 video in the editor without a headset.
/// Hold the right mouse button and drag to look around.
///
/// Does nothing in a real build, and switches itself off the moment a
/// headset is detected, so it never fights the head tracking.
///
/// Put this on the Main Camera inside the XR rig.
/// </summary>
public class EditorLook : MonoBehaviour
{
    [Tooltip("How fast the view turns when dragging.")]
    [Range(0.05f, 1f)]
    public float sensitivity = 0.15f;

    private float yaw;
    private float pitch;

    private void Start()
    {
        // If a headset is running, the head does the looking - stand down.
        if (UnityEngine.XR.XRSettings.isDeviceActive)
        {
            enabled = false;
            return;
        }

        Vector3 e = transform.localEulerAngles;
        yaw = e.y;
        pitch = e.x;
    }

    private void LateUpdate()
    {
#if UNITY_EDITOR
        var mouse = Mouse.current;
        if (mouse == null) return;

        if (!mouse.rightButton.isPressed) return;

        Vector2 delta = mouse.delta.ReadValue();

        yaw += delta.x * sensitivity;
        pitch -= delta.y * sensitivity;
        pitch = Mathf.Clamp(pitch, -89f, 89f);

        transform.localEulerAngles = new Vector3(pitch, yaw, 0f);
#endif
    }
}
