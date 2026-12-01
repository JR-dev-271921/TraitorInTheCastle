using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Forwards pointer events from a UI graphic to callbacks.</summary>
public class PointerRelay : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public Action<PointerEventData> onDown, onDrag, onUp;
    public void OnPointerDown(PointerEventData e) => onDown?.Invoke(e);
    public void OnDrag(PointerEventData e) => onDrag?.Invoke(e);
    public void OnPointerUp(PointerEventData e) => onUp?.Invoke(e);
}
