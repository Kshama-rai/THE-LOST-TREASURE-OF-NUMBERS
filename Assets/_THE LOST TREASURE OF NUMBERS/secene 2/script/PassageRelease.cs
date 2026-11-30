using System.Collections;
using UnityEngine;

// Scene 4 exit clue: releases the sealed stone passage and reveals the chamber beyond.
// Call Open() from a Timeline signal.
public class PassageRelease : MonoBehaviour
{
    [Header("Passage (moves when released)")]
    public Transform passage;

    [Tooltip("World-space movement of the passage when it is released.")]
    public Vector3 openOffset = new Vector3(0f, -6.5f, 0f);

    public float openingDuration = 3f;
    public float openingDelay = 0f;

    [Header("Revealed Chamber")]
    [Tooltip("Objects switched on when the passage starts opening.")]
    public GameObject[] revealObjects;

    [Tooltip("Lights that fade in while the passage opens.")]
    public Light[] revealLights;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip openingAudio;

    private Vector3 closedPosition;
    private float[] lightTargets;
    private bool isOpening;
    private bool isOpened;

    private void Awake()
    {
        if (passage != null)
            closedPosition = passage.position;

        if (revealLights != null)
        {
            lightTargets = new float[revealLights.Length];
            for (int i = 0; i < revealLights.Length; i++)
                if (revealLights[i] != null)
                    lightTargets[i] = revealLights[i].intensity;
        }
    }

    // CALL FROM TIMELINE SIGNAL
    public void Open()
    {
        if (isOpening || isOpened)
            return;

        isOpening = true;
        StartCoroutine(OpenSequence());
    }

    private IEnumerator OpenSequence()
    {
        if (openingDelay > 0f)
            yield return new WaitForSecondsRealtime(openingDelay);

        if (revealObjects != null)
            foreach (GameObject go in revealObjects)
                if (go != null)
                    go.SetActive(true);

        if (revealLights != null)
            foreach (Light l in revealLights)
                if (l != null)
                    l.intensity = 0f;

        if (audioSource != null && openingAudio != null)
            audioSource.PlayOneShot(openingAudio);

        Vector3 target = closedPosition + openOffset;
        float elapsed = 0f;

        while (elapsed < openingDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / openingDuration));

            if (passage != null)
                passage.position = Vector3.Lerp(closedPosition, target, t);

            if (revealLights != null)
                for (int i = 0; i < revealLights.Length; i++)
                    if (revealLights[i] != null)
                        revealLights[i].intensity = lightTargets[i] * t;

            yield return null;
        }

        if (passage != null)
            passage.position = target;

        isOpening = false;
        isOpened = true;
        Debug.Log("[PassageRelease] Stone passage released");
    }

    // RESET (for testing)
    public void ResetPassage()
    {
        StopAllCoroutines();
        if (passage != null)
            passage.position = closedPosition;
        isOpening = false;
        isOpened = false;
    }

    [ContextMenu("Test Open Passage")]
    private void TestOpen()
    {
        if (Application.isPlaying)
            Open();
    }
}
