using UnityEngine;
using UnityEngine.Video;

/// <summary>
/// Temporary diagnostic for the junction prompts.
///
/// On start it lists every VideoJunction on this object, says whether each
/// one is still enabled, and prints the time window it is watching for.
/// A junction that disabled itself during Start shows as OFF - that one
/// can never display a prompt, whatever its timing values say.
///
/// Then once a second it reports the clip actually playing, its real
/// length, and the current playback time, so the configured junction
/// seconds can be checked against a timeline that genuinely exists.
///
/// Put this on the FloorManager object. Remove it once the problem is found.
/// </summary>
public class JunctionDebug : MonoBehaviour
{
    [Tooltip("Leave empty to use the FloorManager on this same object.")]
    public FloorManager floorManager;

    [Tooltip("How often to report the playback position, in seconds.")]
    [Range(0.25f, 5f)]
    public float logEverySeconds = 1f;

    private float nextLogTime;

    private void Start()
    {
        if (floorManager == null)
            floorManager = GetComponent<FloorManager>();

        if (floorManager == null)
        {
            Debug.LogError("JunctionDebug: no FloorManager found on this object.", this);
            enabled = false;
            return;
        }

        VideoJunction[] junctions = GetComponents<VideoJunction>();

        Debug.Log($"=== JunctionDebug: {junctions.Length} VideoJunction component(s) on {name} ===");

        foreach (VideoJunction j in junctions)
        {
            string state = j.enabled ? "ON " : "OFF";
            float opens = j.junctionSeconds - j.beforeSeconds;
            float closes = j.junctionSeconds + j.afterSeconds;

            Debug.Log($"  [{state}] \"{j.promptTitle}\"   " +
                      $"source={j.sourceIndex}  destination={j.destinationIndex}   " +
                      $"visible {opens:F1}s to {closes:F1}s");
        }

        Debug.Log("=== Any junction listed as OFF disabled itself: its destination " +
                  "location is missing or has no forward clip assigned. ===");
    }

    private void Update()
    {
        if (floorManager == null || floorManager.forwardPlayer == null) return;

        if (Time.unscaledTime < nextLogTime) return;
        nextLogTime = Time.unscaledTime + logEverySeconds;

        VideoPlayer fp = floorManager.forwardPlayer;
        string clipName = (fp.clip != null) ? fp.clip.name : "NO CLIP";

        Debug.Log($"JunctionDebug: location index {floorManager.CurrentFloor}  |  " +
                  $"clip \"{clipName}\"  |  length {fp.length:F2}s  |  now at {fp.time:F2}s");
    }
}
