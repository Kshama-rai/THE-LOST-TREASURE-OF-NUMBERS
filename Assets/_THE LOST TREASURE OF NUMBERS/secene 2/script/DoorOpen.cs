
using System.Collections;
using UnityEngine;

public class DoorOpen : MonoBehaviour
{
    [Header("Door Reference")]
    public GameObject door;

    [Header("Door Rotation")]
    public Vector3 openRotation =
        new Vector3(0, 90, 0);

    [Header("Opening Settings")]
    public float openingDuration = 2f;
    public float openingDelay = 0f;

    [Header("Audio Settings")]
    public AudioSource audioSource;
    public AudioClip doorOpeningAudio;

    private Quaternion originalRotation;

    private bool isOpening = false;
    private bool isOpened = false;

    void Awake()
    {
        if (door != null)
        {
            originalRotation =
                door.transform.localRotation;
        }
    }

    // CALL FROM TIMELINE SIGNAL

    public void OpenDoor()
    {
        if (isOpening || isOpened)
            return;

        if (door == null)
        {
            Debug.LogWarning("Assign Door Object!");
            return;
        }

        isOpening = true;

        StartCoroutine(OpenDoorSequence());
    }

    IEnumerator OpenDoorSequence()
    {
        yield return new WaitForSecondsRealtime(
            openingDelay
        );

        // PLAY DOOR AUDIO

        if (audioSource != null &&
            doorOpeningAudio != null)
        {
            audioSource.PlayOneShot(
                doorOpeningAudio
            );
        }

        Quaternion startRotation =
            door.transform.localRotation;

        Quaternion targetRotation =
            originalRotation *
            Quaternion.Euler(openRotation);

        float elapsed = 0f;

        while (elapsed < openingDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(
                elapsed / openingDuration
            );

            t = Mathf.SmoothStep(0f, 1f, t);

            door.transform.localRotation =
                Quaternion.Slerp(
                    startRotation,
                    targetRotation,
                    t
                );

            yield return null;
        }

        door.transform.localRotation =
            targetRotation;

        isOpening = false;
        isOpened = true;

        Debug.Log("Door Opened Successfully");
    }

    // RESET DOOR

    public void ResetDoor()
    {
        StopAllCoroutines();

        if (door != null)
        {
            door.transform.localRotation =
                originalRotation;
        }

        isOpening = false;
        isOpened = false;
    }

    // TEST FROM INSPECTOR

    [ContextMenu("Test Open Door")]
    public void TestOpenDoor()
    {
        if (Application.isPlaying)
        {
            OpenDoor();
        }
    }
}
