using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class DraggablePanel : MonoBehaviour, IPointerDownHandler, IDragHandler, IBeginDragHandler, IEndDragHandler
{
    [Header("Settings")]
    public bool enableDragging = true;
    public bool debugMode = true;
    
    private Vector2 clickOffset;
    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;
    private bool isDragging = false;
    
    void Start()
    {
        rectTransform = GetComponent<RectTransform>();
        
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
        
        Image img = GetComponent<Image>();
        if (img != null)
            img.raycastTarget = true;
        
        if (debugMode)
            Debug.Log("[DraggablePanel] Ready for dragging");
    }
    
    public void OnPointerDown(PointerEventData eventData)
    {
        if (!enableDragging || eventData.button != PointerEventData.InputButton.Left)
            return;
            
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            rectTransform.parent as RectTransform,
            eventData.position,
            eventData.pressEventCamera,
            out clickOffset
        );
        clickOffset = clickOffset - (Vector2)rectTransform.localPosition;
        
        if (debugMode)
            Debug.Log("[DraggablePanel] LEFT CLICK - Ready to drag");
    }
    
    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!enableDragging || eventData.button != PointerEventData.InputButton.Left)
            return;
            
        isDragging = true;
        canvasGroup.alpha = 0.8f;
        transform.SetAsLastSibling();
        
        if (debugMode)
            Debug.Log("[DraggablePanel] START DRAGGING");
    }
    
    public void OnDrag(PointerEventData eventData)
    {
        if (!enableDragging || !isDragging)
            return;
            
        Vector2 localPoint;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            rectTransform.parent as RectTransform,
            eventData.position,
            eventData.pressEventCamera,
            out localPoint
        );
        
        rectTransform.localPosition = localPoint - clickOffset;
    }
    
    public void OnEndDrag(PointerEventData eventData)
    {
        if (!isDragging)
            return;
            
        isDragging = false;
        canvasGroup.alpha = 1f;
        
        if (debugMode)
            Debug.Log("[DraggablePanel] END DRAGGING at " + rectTransform.localPosition);
    }
}