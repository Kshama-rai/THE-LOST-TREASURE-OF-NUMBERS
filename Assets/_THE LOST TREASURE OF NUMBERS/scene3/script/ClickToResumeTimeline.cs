using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Playables;

// The ONLY job of this script: when the learner clicks this object, resume the timeline.
//
// How it is used (everything else lives on the timeline):
//   - An Activation Track switches this object ON while the timeline waits for the click.
//   - A Signal Emitter (Signal Receiver -> PlayableDirector.Pause) pauses the timeline.
//   - Click -> timeline.Play() -> the timeline continues from where it paused, so the next
//     audio clips and activation clips placed after the pause play automatically.
[RequireComponent(typeof(Collider))]
public class ClickToResumeTimeline : MonoBehaviour,
    IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    public PlayableDirector timeline;

    [Tooltip("Optional: switched on while the pointer is over this object.")]
    public GameObject hoverHighlight;

    Collider clickCollider;

    void Awake()
    {
        clickCollider = GetComponent<Collider>();
    }

    void OnEnable()
    {
        if (clickCollider == null) clickCollider = GetComponent<Collider>();
        clickCollider.enabled = true;
        SetHover(false);
    }

    void OnDisable()
    {
        SetHover(false);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (timeline == null || !clickCollider.enabled) return;
        if (timeline.state == PlayState.Playing) return; // only while the timeline is waiting

        clickCollider.enabled = false; // one click only
        SetHover(false);
        timeline.Play();               // resumes from the paused time
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (clickCollider.enabled) SetHover(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        SetHover(false);
    }

    void SetHover(bool on)
    {
        if (hoverHighlight != null && hoverHighlight.activeSelf != on) hoverHighlight.SetActive(on);
    }
}
