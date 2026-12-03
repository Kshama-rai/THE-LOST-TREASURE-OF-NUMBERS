using UnityEngine;

[DefaultExecutionOrder(-100)]
public sealed class Level1CaptureGate : MonoBehaviour
{
    [SerializeField] private Camera captureCamera;

    private void Awake()
    {
        bool teacherStreamingConfigured =
            PlayerPrefs.GetInt("TeacherControl", 0) == 1 &&
            PlayerPrefs.HasKey("DeviceIP");
        if (teacherStreamingConfigured || captureCamera == null)
            return;

        var encoder = captureCamera.GetComponentInParent<GameViewEncoder>();
        if (encoder == null)
            return;

        encoder.enabled = false;
#if UNITY_ANDROID && !UNITY_EDITOR
        // The headset renders through the rig's eye cameras.
        captureCamera.enabled = false;
#endif
    }
}
