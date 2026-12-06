using UnityEngine;
using UnityEngine.EventSystems;

// Short scale feedback on press, so a tap never feels dead.
public class PressFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public void OnPointerDown(PointerEventData e)
    {
        transform.localScale = Vector3.one * 0.95f;
    }

    public void OnPointerUp(PointerEventData e)
    {
        transform.localScale = Vector3.one;
    }

    public void OnPointerExit(PointerEventData e)
    {
        transform.localScale = Vector3.one;
    }
}
