using System.Collections;
using UnityEngine;

/// <summary>
/// Fades the view to black and back, so changing floors does not cut abruptly.
/// Sudden cuts are uncomfortable in VR; a short fade reads as a deliberate move.
///
/// Builds its own black quad in front of the camera at runtime, so there is
/// nothing to set up in the scene beyond adding this component.
///
/// Put this on the Main Camera inside the XR rig, then drag the camera's
/// object onto the FloorManager's Screen Fader slot (or leave it to find itself).
/// </summary>
public class ScreenFader : MonoBehaviour
{
    [Tooltip("How long the screen takes to go black, and to come back.")]
    [Range(0.05f, 2f)]
    public float fadeSeconds = 0.35f;

    [Tooltip("How long to hold on black between the two halves.")]
    [Range(0f, 1f)]
    public float holdSeconds = 0.1f;

    [Tooltip("Distance in front of the camera. Must be beyond the near clip plane.")]
    [Range(0.05f, 1f)]
    public float distance = 0.3f;

    private Material fadeMaterial;
    private Transform quad;
    private Coroutine running;

    /// <summary>True while a fade is in progress.</summary>
    public bool IsFading => running != null;

    private void Awake()
    {
        BuildQuad();
        SetAlpha(0f);
    }

    private void BuildQuad()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "FadeQuad";

        // Nothing should ever collide with it.
        Collider c = go.GetComponent<Collider>();
        if (c != null) Destroy(c);

        quad = go.transform;
        quad.SetParent(transform, false);
        quad.localPosition = new Vector3(0f, 0f, distance);
        quad.localRotation = Quaternion.identity;

        // Large enough to cover the headset's whole field of view at this distance.
        float size = distance * 8f;
        quad.localScale = new Vector3(size, size, 1f);

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            Debug.LogError("ScreenFader: URP Unlit shader not found; fading disabled.", this);
            enabled = false;
            return;
        }

        fadeMaterial = new Material(shader);

        // Switch the material to transparent. These are the properties the
        // URP Unlit shader reads; setting the colour alpha alone is not enough.
        fadeMaterial.SetFloat("_Surface", 1f);                 // 0 opaque, 1 transparent
        fadeMaterial.SetFloat("_Blend", 0f);                   // alpha blending
        fadeMaterial.SetFloat("_ZWrite", 0f);
        fadeMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        fadeMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        fadeMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        fadeMaterial.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        fadeMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Overlay;

        go.GetComponent<MeshRenderer>().material = fadeMaterial;
        go.GetComponent<MeshRenderer>().shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void SetAlpha(float a)
    {
        if (fadeMaterial == null) return;

        Color c = Color.black;
        c.a = Mathf.Clamp01(a);
        fadeMaterial.SetColor("_BaseColor", c);
        fadeMaterial.SetColor("_Color", c);   // some shader variants read this instead

        if (quad != null)
            quad.gameObject.SetActive(a > 0.001f);
    }

    /// <summary>
    /// Fades to black, runs the action, then fades back in.
    /// If a fade is already running, the request is ignored.
    /// </summary>
    public void FadeThrough(System.Action action)
    {
        if (running != null)
        {
            // Already mid-transition: just do the thing without a second fade.
            action?.Invoke();
            return;
        }

        running = StartCoroutine(FadeRoutine(action));
    }

    private IEnumerator FadeRoutine(System.Action action)
    {
        yield return Fade(0f, 1f);

        action?.Invoke();

        if (holdSeconds > 0f)
            yield return new WaitForSecondsRealtime(holdSeconds);

        yield return Fade(1f, 0f);

        running = null;
    }

    private IEnumerator Fade(float from, float to)
    {
        float t = 0f;
        SetAlpha(from);

        while (t < fadeSeconds)
        {
            // Unscaled, so a paused game or changed timescale cannot stall it.
            t += Time.unscaledDeltaTime;
            SetAlpha(Mathf.Lerp(from, to, t / fadeSeconds));
            yield return null;
        }

        SetAlpha(to);
    }
}
