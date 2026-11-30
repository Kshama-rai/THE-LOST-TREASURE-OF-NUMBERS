using UnityEngine;
using UnityEngine.EventSystems;

public class BoardPairClick : MonoBehaviour,
    IPointerClickHandler
{
    public CounterPairAnimation pairAnimation;

    public void OnPointerClick(PointerEventData eventData)
    {
        Debug.Log("Board Click Detected");

        if (pairAnimation != null)
        {
            pairAnimation.StartPairAnimation();
        }
    }
}