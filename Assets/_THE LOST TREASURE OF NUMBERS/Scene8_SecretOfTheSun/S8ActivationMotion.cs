using UnityEngine;

// Scene 8: lets an ACTIVATION TRACK drive a smooth move (no Animation Tracks needed).
// Put it on a small trigger object and switch that object on with an Activation Track clip:
//   ON  -> the target moves / turns from its start pose to the end pose in 'duration' seconds (eased)
//   OFF -> the target goes straight back to its start pose (so rewinding / replaying is always correct)
// In the editor (Timeline Preview, not playing) it shows the end pose while ON, so scrubbing shows the result.
[ExecuteAlways]
public sealed class S8ActivationMotion : MonoBehaviour
{
    public Transform target;
    [Tooltip("Pose of the target before the move (local).")]
    public Vector3 startLocalPosition;
    public Vector3 startLocalEuler;
    [Tooltip("How far the target moves (local units).")]
    public Vector3 moveBy;
    [Tooltip("How much the target turns (degrees, around its own axes).")]
    public Vector3 rotateBy;
    public float duration = 1.8f;

    float startTime;
    bool running;

    void OnEnable()
    {
        if (target == null) return;
        if (!Application.isPlaying) { Apply(1f); return; }
        startTime = Time.time;
        running = true;
        Apply(0f);
    }

    void Update()
    {
        if (!running || target == null) return;
        float k = duration <= 0f ? 1f : Mathf.Clamp01((Time.time - startTime) / duration);
        Apply(Mathf.SmoothStep(0f, 1f, k));
        if (k >= 1f) running = false;
    }

    void OnDisable()
    {
        running = false;
        if (target != null) Apply(0f);
    }

    void Apply(float k)
    {
        target.localPosition = startLocalPosition + moveBy * k;
        target.localRotation = Quaternion.Euler(startLocalEuler) * Quaternion.Euler(rotateBy * k);
    }
}
