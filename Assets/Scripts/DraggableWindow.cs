using UnityEngine;
using UnityEngine.EventSystems;

public class DraggableWindow : MonoBehaviour, IDragHandler, IBeginDragHandler
{
    private RectTransform rectTransform;
    private Canvas canvas;
    private Vector2 startMousePos;
    private Vector2 startWindowPos;
    
    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        canvas = GetComponentInParent<Canvas>();
    }
    
    public void OnBeginDrag(PointerEventData eventData)
    {
        startMousePos = eventData.position;
        startWindowPos = rectTransform.anchoredPosition;
    }
    
    public void OnDrag(PointerEventData eventData)
    {
        Vector2 currentMousePos = eventData.position;
        Vector2 diff = currentMousePos - startMousePos;
        
        // Canvas 스케일 고려
        float scaleFactor = canvas.scaleFactor;
        rectTransform.anchoredPosition = startWindowPos + (diff / scaleFactor);
    }
}