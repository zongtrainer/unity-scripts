using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace SmartTeaching.UI
{
    public class SimpleDraggablePanel : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private RectTransform rectTransform;
        private Canvas canvas;
        private Vector2 offset;
        private CanvasGroup canvasGroup;
        
        void Awake()
        {
            rectTransform = GetComponent<RectTransform>();
            canvas = GetComponentInParent<Canvas>();
            
            // Add CanvasGroup for visual feedback
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
            
            // Ensure it can receive raycasts
            Image img = GetComponent<Image>();
            if (img != null)
            {
                img.raycastTarget = true;
            }
        }
        
        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;
                
            // Calculate offset
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvas.transform as RectTransform,
                eventData.position,
                eventData.pressEventCamera,
                out Vector2 localPoint
            );
            
            offset = rectTransform.anchoredPosition - localPoint;
            
            // Visual feedback
            canvasGroup.alpha = 0.8f;
            transform.SetAsLastSibling(); // Bring to front
        }
        
        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;
                
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvas.transform as RectTransform,
                eventData.position,
                eventData.pressEventCamera,
                out Vector2 localPoint
            );
            
            rectTransform.anchoredPosition = localPoint + offset;
        }
        
        public void OnPointerUp(PointerEventData eventData)
        {
            // Restore opacity
            canvasGroup.alpha = 1f;
        }
    }
}