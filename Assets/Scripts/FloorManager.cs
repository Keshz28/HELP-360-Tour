using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.InputSystem;

/// <summary>
/// Manages all recorded routes using the same two VideoPlayers and ScrubController.
/// Existing Block B entries remain compatible. Use Group to organise the menu,
/// Menu Label for a short button caption, and Hide In Menu for intermediate clips.
/// </summary>
[DefaultExecutionOrder(100)]
public class FloorManager : MonoBehaviour
{
    // Keep BlockB at zero so existing serialized Block B entries stay in Block B.
    public enum LocationGroup
    {
        BlockB = 0,
        BlockA = 1,
        Places = 2
    }

    [System.Serializable]
    public class Floor
    {
        [Header("Menu Organisation")]
        public LocationGroup group = LocationGroup.BlockB;

        [Tooltip("Leave blank to use Display Name on the menu button.")]
        public string menuLabel = "";

        [Tooltip("Hide intermediate route clips from the menu; they can still be loaded by index.")]
        public bool hideInMenu = false;

        [Tooltip("Detailed location name used in the 'You are here' display.")]
        public string displayName = "Floor";

        [Tooltip("The normal, forward-walking clip.")]
        public VideoClip forwardClip;

        [Tooltip("The reversed copy. Optional - without it, backwards movement is unavailable.")]
        public VideoClip reverseClip;

        public string ButtonLabel =>
            string.IsNullOrWhiteSpace(menuLabel) ? displayName : menuLabel;
    }

    [Header("Recorded Locations")]
    [Tooltip("Leave the original seven Block B entries at indices 0-6.")]
    public Floor[] floors;

    [Header("Wiring")]
    public VideoPlayer forwardPlayer;
    public VideoPlayer reversePlayer;
    public ScrubController scrubController;

    [Tooltip("Optional fade between locations.")]
    public ScreenFader screenFader;

    [Header("Start")]
    [Tooltip("0 means the original Block B Ground Floor.")]
    public int startingFloor = 0;

    public int CurrentFloor { get; private set; } = -1;
    public event System.Action<int> FloorChanged;

    private bool precisionLoading;

    private void Start()
    {
        if (forwardPlayer == null || scrubController == null)
        {
            Debug.LogError("FloorManager: forwardPlayer and scrubController must be assigned.", this);
            enabled = false;
            return;
        }

        if (floors == null || floors.Length == 0)
        {
            Debug.LogError("FloorManager: no locations configured.", this);
            enabled = false;
            return;
        }

        // Preserve existing behaviour: first load does not fade.
        LoadFloor(startingFloor);
    }

    public void GoToFloor(int index)
    {
        if (!IsValid(index) || precisionLoading) return;
        if (index == CurrentFloor) return;
        if (screenFader != null && screenFader.IsFading) return;

        if (screenFader != null)
            screenFader.FadeThrough(() => LoadFloor(index));
        else
            LoadFloor(index);
    }

    /// <summary>
    /// For physical route junctions: switches locations and seeks to a specific
    /// second in the destination's FORWARD video. A normal menu switch still
    /// starts at 0. The asynchronous prepare/seek runs under a black VR fade.
    /// </summary>
    public void GoToFloorAtTime(int index, double seconds)
    {
        if (!IsValid(index) || precisionLoading) return;
        if (screenFader != null && screenFader.IsFading) return;
        if (index == CurrentFloor) return;

        precisionLoading = true;
        double requestedTime = Math.Max(0d, seconds);

        if (screenFader != null)
        {
            if (!screenFader.FadeThroughRoutine(() => LoadAtTimeRoutine(index, requestedTime)))
                precisionLoading = false;
        }
        else
        {
            StartCoroutine(LoadAtTimeRoutine(index, requestedTime));
        }
    }

    private IEnumerator LoadAtTimeRoutine(int index, double requestedTime)
    {
        // Keep W/S and the Quest thumbstick from moving the video while we seek.
        bool scrubWasEnabled = scrubController != null && scrubController.enabled;
        if (scrubController != null) scrubController.enabled = false;

        LoadFloor(index); // Preserves the existing clips, events and Inspector data.

        VideoPlayer forward = forwardPlayer;
        VideoPlayer reverse = reversePlayer;
        bool hasReverse = reverse != null && reverse.clip != null;

        float deadline = Time.realtimeSinceStartup + 20f;
        while ((!forward.isPrepared || (hasReverse && !reverse.isPrepared)) &&
               Time.realtimeSinceStartup < deadline)
            yield return null;

        if (!forward.isPrepared)
        {
            Debug.LogError("FloorManager: forward video did not prepare for timed arrival.", this);
        }
        else
        {
            double duration = forward.length;
            if (duration <= 0d && forward.clip != null) duration = forward.clip.length;
            double target = duration > 0.05d
                ? Math.Min(requestedTime, duration - 0.05d)
                : requestedTime;

            bool forwardSeekDone = true;
            bool reverseSeekDone = true;
            VideoPlayer.EventHandler forwardHandler = null;
            VideoPlayer.EventHandler reverseHandler = null;

            if (target > 0.02d && forward.canSetTime)
            {
                forwardSeekDone = false;
                forwardHandler = player => forwardSeekDone = true;
                forward.seekCompleted += forwardHandler;
                forward.time = target;
            }
            else if (target > 0.02d)
                Debug.LogWarning("FloorManager: forward decoder does not support seeking.", this);

            if (hasReverse && reverse.isPrepared && reverse.canSetTime &&
                duration > 0d)
            {
                double reverseDuration = reverse.length;
                if (reverseDuration <= 0d && reverse.clip != null)
                    reverseDuration = reverse.clip.length;
                double reverseTime = Math.Max(0d, duration - target);
                if (reverseDuration > 0.05d)
                    reverseTime = Math.Min(reverseTime, reverseDuration - 0.05d);
                if (reverseTime > 0.02d)
                {
                    reverseSeekDone = false;
                    reverseHandler = player => reverseSeekDone = true;
                    reverse.seekCompleted += reverseHandler;
                    reverse.time = reverseTime;
                }
            }

            float seekDeadline = Time.realtimeSinceStartup + 12f;
            while ((!forwardSeekDone || !reverseSeekDone) &&
                   Time.realtimeSinceStartup < seekDeadline)
                yield return null;

            if (forwardHandler != null) forward.seekCompleted -= forwardHandler;
            if (reverseHandler != null) reverse.seekCompleted -= reverseHandler;
            if (!forwardSeekDone || !reverseSeekDone)
                Debug.LogWarning("FloorManager: seek timed out. Verify arrival frame in Game view.", this);

            forward.Pause();
            if (hasReverse && reverse.isPrepared) reverse.Pause();
            // Give the RenderTexture a moment to display the sought frame.
            yield return null;
            yield return null;
            Debug.Log($"FloorManager: timed arrival at {target:F2}s, location {index}.", this);
        }

        if (scrubController != null) scrubController.enabled = scrubWasEnabled;
        precisionLoading = false;
    }

    // Preserved for compatibility with any existing scripts calling a name.
    // Prefer numeric indices for locations with the same display name.
    public void GoToFloor(string displayName)
    {
        if (floors != null)
        {
            for (int i = 0; i < floors.Length; i++)
            {
                if (floors[i] != null && floors[i].displayName == displayName)
                {
                    GoToFloor(i);
                    return;
                }
            }
        }

        Debug.LogWarning($"FloorManager: no location named \"{displayName}\".", this);
    }

    private void LoadFloor(int index)
    {
        if (!IsValid(index)) return;

        Floor floor = floors[index];

        forwardPlayer.Stop();
        forwardPlayer.clip = floor.forwardClip;
        forwardPlayer.time = 0d;

        if (reversePlayer != null)
        {
            reversePlayer.Stop();
            reversePlayer.clip = floor.reverseClip;
            reversePlayer.time = 0d;
        }

        CurrentFloor = index;
        scrubController.OnClipsChanged();
        FloorChanged?.Invoke(index);

        Debug.Log($"FloorManager: now at {floor.group} / {floor.displayName}" +
                  (floor.reverseClip == null ? " (no reverse clip)" : ""));
    }

    private bool IsValid(int index)
    {
        if (floors == null || index < 0 || index >= floors.Length)
        {
            Debug.LogWarning($"FloorManager: no location at index {index}.", this);
            return false;
        }

        if (floors[index] == null || floors[index].forwardClip == null)
        {
            Debug.LogWarning($"FloorManager: location {index} has no forward clip assigned.", this);
            return false;
        }

        return true;
    }

    public string CurrentFloorName =>
        (floors != null && CurrentFloor >= 0 && CurrentFloor < floors.Length && floors[CurrentFloor] != null)
            ? floors[CurrentFloor].displayName
            : "Unknown";

    public LocationGroup CurrentGroup =>
        (floors != null && CurrentFloor >= 0 && CurrentFloor < floors.Length && floors[CurrentFloor] != null)
            ? floors[CurrentFloor].group
            : LocationGroup.BlockB;

    private void Update()
    {
        // Keep existing Editor shortcuts. Digit 8 still tests the first Block A clip.
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.digit1Key.wasPressedThisFrame) GoToFloor(0);
        else if (kb.digit2Key.wasPressedThisFrame) GoToFloor(1);
        else if (kb.digit3Key.wasPressedThisFrame) GoToFloor(2);
        else if (kb.digit4Key.wasPressedThisFrame) GoToFloor(3);
        else if (kb.digit5Key.wasPressedThisFrame) GoToFloor(4);
        else if (kb.digit6Key.wasPressedThisFrame) GoToFloor(5);
        else if (kb.digit7Key.wasPressedThisFrame) GoToFloor(6);
        else if (kb.digit8Key.wasPressedThisFrame) GoToFloor(7);
        else if (kb.digit9Key.wasPressedThisFrame) GoToFloor(8);
    }
}
