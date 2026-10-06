using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;

/// <summary>
/// Mouse look for testing 360 video in the editor without a headset.
/// Hold the right mouse button and drag to look around.
///
/// Does nothing in a real build, and switches itself off the moment a
/// headset is detected, so it never fights the head tracking.
///
/// While active it also disables the Tracked Pose Driver on this camera.
/// With no headset connected that driver keeps resetting the rotation to
/// its default every frame, which makes anything reading the camera's
/// facing direction - such as menu placement - behave as if the view had
/// never turned.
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

#if UNITY_EDITOR
        // No headset: stop the pose driver from overwriting our rotation.
        var driver = GetComponent<TrackedPoseDriver>();
        if (driver != null)
        {
            driver.enabled = false;
            Debug.Log("EditorLook: no headset detected, Tracked Pose Driver disabled for this session. " +
                      "It is untouched in builds.");
        }
#endif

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
