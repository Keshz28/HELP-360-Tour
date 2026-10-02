using UnityEngine;
using UnityEngine.Video;
using UnityEngine.InputSystem;

/// <summary>
/// Scrub-along-path movement for a 360 video tour.
/// Left thumbstick forward  -> video plays forward
/// Left thumbstick released -> video pauses
/// Left thumbstick back     -> reversed copy of the clip plays (if assigned)
///
/// Keyboard W / S do the same thing in the editor, for testing without a headset.
/// </summary>
public class ScrubController : MonoBehaviour
{
    [Header("Video Players")]
    [Tooltip("The player holding the normal, forward-facing clip.")]
    public VideoPlayer forwardPlayer;

    [Tooltip("Optional. The player holding the reversed copy of the same clip. " +
             "Leave empty until the reversed files exist - pulling back will simply do nothing.")]
    public VideoPlayer reversePlayer;

    [Header("Tuning")]
    [Tooltip("Playback speed when the stick is pushed all the way. 1 = the pace you actually walked.")]
    [Range(0.25f, 3f)]
    public float maxSpeed = 1f;

    [Tooltip("How far the stick must move before anything happens. Stops drift from a resting thumb.")]
    [Range(0f, 0.5f)]
    public float deadZone = 0.15f;

    // Internal state
    private InputAction scrubAction;
    private bool playingReverse;
    private bool ready;

    private void Awake()
    {
        // Built in code so there is no input asset to wire up by hand.
        scrubAction = new InputAction("Scrub", InputActionType.Value, expectedControlType: "Axis");

        // Quest left thumbstick, vertical axis
        scrubAction.AddBinding("<XRController>{LeftHand}/thumbstick/y");

        // Keyboard fallback for editor testing
        scrubAction.AddCompositeBinding("1DAxis")
            .With("Negative", "<Keyboard>/s")
            .With("Positive", "<Keyboard>/w");
    }

    private void OnEnable()
    {
        scrubAction?.Enable();
    }

    private void OnDisable()
    {
        scrubAction?.Disable();
    }

    private void Start()
    {
        if (forwardPlayer == null)
        {
            Debug.LogError("ScrubController: no forwardPlayer assigned. Nothing will move.", this);
            enabled = false;
            return;
        }

        // We drive playback ourselves, so nothing should auto-play.
        forwardPlayer.playOnAwake = false;
        forwardPlayer.isLooping = false;
        forwardPlayer.prepareCompleted += OnPrepared;
        forwardPlayer.Prepare();

        if (reversePlayer != null)
        {
            reversePlayer.playOnAwake = false;
            reversePlayer.isLooping = false;
            reversePlayer.Prepare();
        }
    }

    private void OnPrepared(VideoPlayer source)
    {
        // Show the first frame and hold there until the user moves.
        source.Play();
        source.Pause();
        ready = true;
    }

    private void Update()
    {
        if (!ready || forwardPlayer == null) return;

        float axis = scrubAction.ReadValue<float>();

        if (Mathf.Abs(axis) < deadZone)
        {
            PauseBoth();
            return;
        }

        float speed = Mathf.Abs(axis) * maxSpeed;

        if (axis > 0f)
            DriveForward(speed);
        else
            DriveReverse(speed);
    }

    private void DriveForward(float speed)
    {
        if (playingReverse && reversePlayer != null)
        {
            // Hand the position back: time in the reversed clip maps to
            // (length - time) in the forward clip.
            forwardPlayer.time = Mathf.Max(0f, (float)(forwardPlayer.length - reversePlayer.time));
            reversePlayer.Pause();
            playingReverse = false;
        }

        forwardPlayer.playbackSpeed = speed;

        if (!forwardPlayer.isPlaying)
            forwardPlayer.Play();
    }

    private void DriveReverse(float speed)
    {
        // No reversed clip yet - pulling back does nothing rather than erroring.
        if (reversePlayer == null)
        {
            forwardPlayer.Pause();
            return;
        }

        if (!playingReverse)
        {
            reversePlayer.time = Mathf.Max(0f, (float)(forwardPlayer.length - forwardPlayer.time));
            forwardPlayer.Pause();
            playingReverse = true;
        }

        reversePlayer.playbackSpeed = speed;

        if (!reversePlayer.isPlaying)
            reversePlayer.Play();
    }

    private void PauseBoth()
    {
        if (forwardPlayer != null && forwardPlayer.isPlaying)
            forwardPlayer.Pause();

        if (reversePlayer != null && reversePlayer.isPlaying)
            reversePlayer.Pause();
    }

    private void OnDestroy()
    {
        if (forwardPlayer != null)
            forwardPlayer.prepareCompleted -= OnPrepared;

        scrubAction?.Dispose();
    }
}
