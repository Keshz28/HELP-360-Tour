using UnityEngine;

/// <summary>
/// Keeps the 360 sphere centred on the camera without inheriting its rotation.
///
/// The camera must sit at the exact centre of the sphere or the video looks
/// fisheyed. Parenting the sphere to the camera achieves that, but it also
/// makes the sphere turn with the head, so the same part of the video stays
/// in front of the viewer forever.
///
/// This copies the position every frame and leaves rotation alone, so the
/// video stays fixed in the world and the viewer can look around it.
///
/// Put this on Video360_Sphere, which must NOT be a child of the camera.
/// </summary>
[DefaultExecutionOrder(1000)]   // run after head tracking has moved the camera
public class FollowCameraPosition : MonoBehaviour
{
    [Tooltip("Leave empty to use the main camera automatically.")]
    public Transform target;

    private void Start()
    {
        if (target == null && Camera.main != null)
            target = Camera.main.transform;

        if (target == null)
            Debug.LogError("FollowCameraPosition: no camera found.", this);
    }

    private void LateUpdate()
    {
        if (target == null) return;

        // Position only. Rotation stays as authored, so the world holds still.
        transform.position = target.position;
    }
}
