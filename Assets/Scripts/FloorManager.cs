using UnityEngine;
using UnityEngine.Video;
using UnityEngine.InputSystem;

/// <summary>
/// Holds every floor's forward and reversed clip, and swaps them on command.
///
/// Call GoToFloor(index) from anywhere - the menu uses it too.
/// While testing, number keys 1-9 jump straight to a floor in the editor.
///
/// Runs after ScrubController so the clips are in place before playback starts.
/// </summary>
[DefaultExecutionOrder(100)]
public class FloorManager : MonoBehaviour
{
    [System.Serializable]
    public class Floor
    {
        [Tooltip("Shown in the menu, e.g. \"Ground Floor\" or \"Level 3\".")]
        public string displayName = "Floor";

        [Tooltip("The normal, forward-walking clip.")]
        public VideoClip forwardClip;

        [Tooltip("The reversed copy. Optional - without it, walking backwards does nothing on this floor.")]
        public VideoClip reverseClip;
    }

    [Header("Floors")]
    [Tooltip("In the order they should appear in the menu: Ground, Level 1, Level 2 ...")]
    public Floor[] floors;

    [Header("Wiring")]
    public VideoPlayer forwardPlayer;
    public VideoPlayer reversePlayer;
    public ScrubController scrubController;

    [Tooltip("Optional. If set, changing floors fades to black and back instead of cutting.")]
    public ScreenFader screenFader;

    [Header("Start")]
    [Tooltip("Which floor the tour opens on. 0 is the first entry in the list above.")]
    public int startingFloor = 0;

    /// <summary>Index of the floor currently loaded, or -1 if none.</summary>
    public int CurrentFloor { get; private set; } = -1;

    /// <summary>Fired after a floor loads. The menu listens to this to update "You are here".</summary>
    public event System.Action<int> FloorChanged;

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
            Debug.LogError("FloorManager: no floors configured.", this);
            enabled = false;
            return;
        }

        // No fade on the very first load - there is nothing to fade from.
        LoadFloor(startingFloor);
    }

    /// <summary>
    /// Goes to a floor, fading through black if a ScreenFader is assigned.
    /// </summary>
    public void GoToFloor(int index)
    {
        if (!IsValid(index)) return;
        if (index == CurrentFloor) return;      // already there, do nothing

        if (screenFader != null)
            screenFader.FadeThrough(() => LoadFloor(index));
        else
            LoadFloor(index);
    }

    /// <summary>Convenience for the menu: look a floor up by name.</summary>
    public void GoToFloor(string displayName)
    {
        for (int i = 0; i < floors.Length; i++)
        {
            if (floors[i] != null && floors[i].displayName == displayName)
            {
                GoToFloor(i);
                return;
            }
        }
        Debug.LogWarning($"FloorManager: no floor named \"{displayName}\".", this);
    }

    /// <summary>Swaps the clips immediately, with no fade.</summary>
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
            reversePlayer.clip = floor.reverseClip;   // may be null, which is handled
            reversePlayer.time = 0d;
        }

        CurrentFloor = index;

        scrubController.OnClipsChanged();
        FloorChanged?.Invoke(index);

        Debug.Log($"FloorManager: now on {floor.displayName}" +
                  (floor.reverseClip == null ? " (no reverse clip - backward movement disabled)" : ""));
    }

    private bool IsValid(int index)
    {
        if (floors == null || index < 0 || index >= floors.Length)
        {
            Debug.LogWarning($"FloorManager: no floor at index {index}.", this);
            return false;
        }

        if (floors[index] == null || floors[index].forwardClip == null)
        {
            Debug.LogWarning($"FloorManager: floor {index} has no forward clip assigned.", this);
            return false;
        }

        return true;
    }

    public string CurrentFloorName =>
        (CurrentFloor >= 0 && CurrentFloor < floors.Length && floors[CurrentFloor] != null)
            ? floors[CurrentFloor].displayName
            : "Unknown";

    private void Update()
    {
        // Keyboard shortcuts for testing on the Mac. There is no keyboard on
        // the Quest, so Keyboard.current is null there and this does nothing.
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
