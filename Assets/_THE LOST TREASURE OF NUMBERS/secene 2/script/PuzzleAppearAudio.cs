using UnityEngine;

public sealed class PuzzleAppearAudio : MonoBehaviour
{
    [SerializeField] private AudioSource source;
    [SerializeField] private AudioClip appearClip;
    [SerializeField, Range(0f, 1f)] private float volume = 0.25f;

    private int lastPlayedFrame = -1;

    public void Play()
    {
        int frame = Time.frameCount;
        if (!Application.isPlaying || source == null || appearClip == null || frame == lastPlayedFrame)
            return;

        lastPlayedFrame = frame;
        source.PlayOneShot(appearClip, volume);
    }
}
