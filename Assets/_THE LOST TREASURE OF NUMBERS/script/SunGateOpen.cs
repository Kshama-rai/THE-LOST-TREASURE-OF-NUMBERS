using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

public class SunGateOpen : MonoBehaviour, IPointerClickHandler
{
    [Header("Sun Rotation")]
    public Transform sunObject;
    public Transform sunCenter;
    public Vector3 sunRotationAxis = new Vector3(0, 0, 1);
    public float sunRotationAngle = 360f;
    public float sunRotationDuration = 2f;

    [Header("Golden Circle Effect")]
    //public SunCircleEffect circleEffect;

    [Header("Sun Disable Settings")]
    public bool hideSunAfterRotation = true;

    [Header("Delay After Sun Rotation")]
    public float delayBeforeGateOpen = 0.5f;

    [Header("Gate Doors")]
    public Transform leftDoor;
    public Transform rightDoor;

    [Header("Opening Rotation")]
    public Vector3 leftOpenRotation = new Vector3(0, -90, 0);
    public Vector3 rightOpenRotation = new Vector3(0, 90, 0);

    [Header("Opening Settings")]
    public float openDuration = 3f;

    [Header("Audio Settings")]
    public AudioSource audioSource;
    public AudioClip sunRotationSound;
    public AudioClip gateOpenSound;

    private bool isOpened = false;

    // QWR POINTER CLICK
    public void OnPointerClick(PointerEventData eventData)
    {
        OpenGate();
    }

    public void OpenGate()
    {
        if (isOpened)
            return;

        if (sunObject == null ||
            leftDoor == null ||
            rightDoor == null)
        {
            Debug.LogWarning("Assign Sun and Gate objects.");
            return;
        }

        isOpened = true;

        StartCoroutine(SunAndGateSequence());
    }

    // =========================================
    // COMPLETE ANIMATION SEQUENCE
    // =========================================

    private IEnumerator SunAndGateSequence()
    {
        // STEP 1: Show Golden Circle
        //if (circleEffect != null)
        //{
        //    circleEffect.ShowCircle();
        //}

        // STEP 2: Rotate Sun
        yield return StartCoroutine(RotateSun());

        // STEP 3: Hide Golden Circle
        //if (circleEffect != null)
        //{
        //    circleEffect.HideCircle();
        //}

        // STEP 4: Hide Sun
        if (hideSunAfterRotation)
        {
            HideSun();
        }

        // STEP 5: Wait before opening gate
        yield return new WaitForSeconds(delayBeforeGateOpen);

        // STEP 6: Open both gates
        yield return StartCoroutine(OpenGateAnimation());

        // STEP 7: Completely disable Sun
        if (hideSunAfterRotation && sunObject != null)
        {
            sunObject.gameObject.SetActive(false);
        }
    }

    // =========================================
    // ROTATE SUN AT ITS OWN CENTER
    // =========================================

    private IEnumerator RotateSun()
    {
        if (audioSource != null && sunRotationSound != null)
        {
            audioSource.PlayOneShot(sunRotationSound);
        }

        Vector3 center = sunObject.position;

        // Manually assigned Sun center
        if (sunCenter != null)
        {
            center = sunCenter.position;
        }
        else
        {
            // Automatically calculate Sun center
            Renderer[] renderers =
                sunObject.GetComponentsInChildren<Renderer>();

            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;

                foreach (Renderer rend in renderers)
                {
                    bounds.Encapsulate(rend.bounds);
                }

                center = bounds.center;
            }
        }

        Vector3 startPosition = sunObject.position;
        Quaternion startRotation = sunObject.rotation;

        Vector3 axis = sunRotationAxis.normalized;

        if (axis == Vector3.zero)
        {
            axis = Vector3.forward;
        }

        axis = sunObject.TransformDirection(axis);

        float elapsed = 0f;

        float duration =
            Mathf.Max(0.01f, sunRotationDuration);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.SmoothStep(
                0f, 1f, elapsed / duration
            );

            float angle = sunRotationAngle * t;

            Quaternion rotation =
                Quaternion.AngleAxis(angle, axis);

            sunObject.position =
                center + rotation * (startPosition - center);

            sunObject.rotation =
                rotation * startRotation;

            yield return null;
        }

        Quaternion finalRotation =
            Quaternion.AngleAxis(sunRotationAngle, axis);

        sunObject.position =
            center + finalRotation * (startPosition - center);

        sunObject.rotation =
            finalRotation * startRotation;

        // Restore exact position after full rotation
        if (Mathf.Approximately(
            Mathf.Repeat(sunRotationAngle, 360f), 0f))
        {
            sunObject.position = startPosition;
            sunObject.rotation = startRotation;
        }
    }

    // =========================================
    // HIDE SUN AFTER ROTATION
    // =========================================

    private void HideSun()
    {
        Renderer[] renderers =
            sunObject.GetComponentsInChildren<Renderer>(true);

        foreach (Renderer rend in renderers)
        {
            rend.enabled = false;
        }

        Collider[] colliders =
            sunObject.GetComponentsInChildren<Collider>(true);

        foreach (Collider col in colliders)
        {
            col.enabled = false;
        }
    }

    // =========================================
    // OPEN BOTH GATE DOORS
    // =========================================

    private IEnumerator OpenGateAnimation()
    {
        Quaternion leftStart = leftDoor.localRotation;
        Quaternion rightStart = rightDoor.localRotation;

        Quaternion leftTarget =
            leftStart * Quaternion.Euler(leftOpenRotation);

        Quaternion rightTarget =
            rightStart * Quaternion.Euler(rightOpenRotation);

        if (audioSource != null && gateOpenSound != null)
        {
            audioSource.PlayOneShot(gateOpenSound);
        }

        float elapsed = 0f;

        float duration = Mathf.Max(0.01f, openDuration);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.SmoothStep(
                0f, 1f, elapsed / duration
            );

            leftDoor.localRotation =
                Quaternion.Slerp(leftStart, leftTarget, t);

            rightDoor.localRotation =
                Quaternion.Slerp(rightStart, rightTarget, t);

            yield return null;
        }

        leftDoor.localRotation = leftTarget;
        rightDoor.localRotation = rightTarget;
    }
}