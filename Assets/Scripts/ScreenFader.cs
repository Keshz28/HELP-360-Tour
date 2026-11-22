using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// A black VR overlay in front of the head. Existing FadeThrough(Action)
/// behaviour is retained. FadeThroughRoutine also waits for an asynchronous
/// operation (such as a video seek) while the screen stays black.
/// Attach to Main Camera, as in the original project.
/// </summary>
public class ScreenFader : MonoBehaviour
{
    [Tooltip("Fade in/out duration in seconds.")]
    [Range(0.05f, 2f)] public float fadeSeconds = 0.35f;
    [Tooltip("Black hold after the work completes.")]
    [Range(0f, 1f)] public float holdSeconds = 0.1f;
    [Tooltip("Distance in front of the head.")]
    [Range(0.05f, 1f)] public float distance = 0.3f;

    private Material fadeMaterial;
    private Transform quad;
    private Coroutine running;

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
        Collider collider = go.GetComponent<Collider>();
        if (collider != null) Destroy(collider);

        quad = go.transform;
        quad.SetParent(transform, false);
        quad.localPosition = new Vector3(0f, 0f, distance);
        quad.localRotation = Quaternion.identity;
        float size = distance * 8f;
        quad.localScale = new Vector3(size, size, 1f);

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            Debug.LogError("ScreenFader: URP Unlit shader not found.", this);
            enabled = false;
            return;
        }

        fadeMaterial = new Material(shader);
        fadeMaterial.SetFloat("_Surface", 1f);
        fadeMaterial.SetFloat("_Blend", 0f);
        fadeMaterial.SetFloat("_ZWrite", 0f);
        fadeMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        fadeMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        fadeMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        fadeMaterial.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        fadeMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Overlay;

        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        renderer.material = fadeMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void SetAlpha(float alpha)
    {
        if (fadeMaterial == null) return;
        Color color = Color.black;
        color.a = Mathf.Clamp01(alpha);
        fadeMaterial.SetColor("_BaseColor", color);
        fadeMaterial.SetColor("_Color", color);
        if (quad != null) quad.gameObject.SetActive(alpha > 0.001f);
    }

    /// <summary>Original API preserved for existing FloorManager menu transitions.</summary>
    public void FadeThrough(Action action)
    {
        if (running != null)
        {
            // Preserve legacy behaviour for other code relying on this API.
            action?.Invoke();
            return;
        }
        running = StartCoroutine(FadeRoutine(action));
    }

    /// <summary>
    /// Fade to black, wait for the supplied IEnumerator to finish, then fade
    /// back in. Returns false if another fade is already active.
    /// </summary>
    public bool FadeThroughRoutine(Func<IEnumerator> operation)
    {
        if (running != null) return false;
        running = StartCoroutine(FadeWaitingRoutine(operation));
        return true;
    }

    private IEnumerator FadeRoutine(Action action)
    {
        yield return Fade(0f, 1f);
        action?.Invoke();
        if (holdSeconds > 0f) yield return new WaitForSecondsRealtime(holdSeconds);
        yield return Fade(1f, 0f);
        running = null;
    }

    private IEnumerator FadeWaitingRoutine(Func<IEnumerator> operation)
    {
        yield return Fade(0f, 1f);
        if (operation != null)
        {
            IEnumerator work = operation();
            if (work != null) yield return StartCoroutine(work);
        }
        if (holdSeconds > 0f) yield return new WaitForSecondsRealtime(holdSeconds);
        yield return Fade(1f, 0f);
        running = null;
    }

    private IEnumerator Fade(float from, float to)
    {
        float elapsed = 0f;
        SetAlpha(from);
        while (elapsed < fadeSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            SetAlpha(Mathf.Lerp(from, to, elapsed / fadeSeconds));
            yield return null;
        }
        SetAlpha(to);
    }

    private void OnDestroy()
    {
        if (fadeMaterial != null) Destroy(fadeMaterial);
    }
}
