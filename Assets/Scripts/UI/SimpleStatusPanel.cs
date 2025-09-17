using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using SmartTeaching.Core;

namespace SmartTeaching.UI
{
    /// <summary>
    /// 간단한 상태 표시 패널 (드래그 가능)
    /// </summary>
    public class SimpleStatusPanel : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        [Header("Panel Info")]
        [SerializeField] private string panelName = "Status Panel";
        
        [Header("UI Components")]
        [SerializeField] private Text titleText;
        [SerializeField] private Text statusText;
        
        private RectTransform rectTransform;
        private Canvas canvas;
        private CanvasGroup canvasGroup;
        private Vector2 startPosition;
        private Vector2 moveOffset;
        
        void Awake()
        {
            // Get required components
            rectTransform = GetComponent<RectTransform>();
            canvas = GetComponentInParent<Canvas>();
            
            // Add CanvasGroup if missing
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
            
            // Set layer to UI
            gameObject.layer = LayerMask.NameToLayer("UI");
            
            // Make sure it can receive raycasts
            Image img = GetComponent<Image>();
            if (img == null)
            {
                img = gameObject.AddComponent<Image>();
            }
            img.raycastTarget = true;
            
            // Set default color
            img.color = new Color(0.2f, 0.2f, 0.2f, 0.9f);
        }
        
        void Start()
        {
            SetupUI();
            
            // Find visualizers for status updates
            InvokeRepeating(nameof(UpdateStatus), 0f, 0.5f);
        }
        
        void SetupUI()
        {
            // Create title if missing
            if (titleText == null)
            {
                GameObject titleObj = new GameObject("Title");
                titleObj.transform.SetParent(transform);
                titleObj.layer = LayerMask.NameToLayer("UI");
                
                RectTransform titleRect = titleObj.AddComponent<RectTransform>();
                titleRect.anchorMin = new Vector2(0, 0.7f);
                titleRect.anchorMax = new Vector2(1, 1);
                titleRect.offsetMin = Vector2.zero;
                titleRect.offsetMax = Vector2.zero;
                titleRect.localScale = Vector3.one;
                
                titleText = titleObj.AddComponent<Text>();
                titleText.text = panelName;
                titleText.alignment = TextAnchor.MiddleCenter;
                titleText.color = Color.white;
                titleText.fontSize = 14;
                titleText.font = Font.CreateDynamicFontFromOSFont("Arial", 14);
            }
            
            // Create status text if missing  
            if (statusText == null)
            {
                GameObject statusObj = new GameObject("Status");
                statusObj.transform.SetParent(transform);
                statusObj.layer = LayerMask.NameToLayer("UI");
                
                RectTransform statusRect = statusObj.AddComponent<RectTransform>();
                statusRect.anchorMin = new Vector2(0, 0);
                statusRect.anchorMax = new Vector2(1, 0.7f);
                statusRect.offsetMin = new Vector2(10, 10);
                statusRect.offsetMax = new Vector2(-10, -10);
                statusRect.localScale = Vector3.one;
                
                statusText = statusObj.AddComponent<Text>();
                statusText.text = "Status: Ready\nPoints: 0";
                statusText.alignment = TextAnchor.UpperLeft;
                statusText.color = new Color(0.9f, 0.9f, 0.9f);
                statusText.fontSize = 12;
                statusText.font = Font.CreateDynamicFontFromOSFont("Arial", 12);
            }
        }
        
        void UpdateStatus()
        {
            // Try to find visualizers and update status
            SimplifiedPointCloudVisualizer simplified = FindFirstObjectByType<SimplifiedPointCloudVisualizer>();
            RobotPointCloudAttacher robot = FindFirstObjectByType<RobotPointCloudAttacher>();
            
            string status = "Status: ";
            string points = "Points: ";
            
            if (panelName.Contains("Simplified") && simplified != null)
            {
                status += simplified.enabled ? "Active" : "Inactive";
                points += "0"; // Would need actual point count from visualizer
            }
            else if (panelName.Contains("Robot") && robot != null)
            {
                status += robot.enabled ? "Active" : "Inactive";
                points += "0"; // Would need actual point count from visualizer
            }
            else
            {
                status += "Ready";
                points += "0";
            }
            
            if (statusText != null)
            {
                statusText.text = status + "\n" + points + "\n" + 
                                 $"FPS: {(1f / Time.deltaTime):F0}";
            }
        }
        
        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;
            
            // Calculate offset between mouse and panel position
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvas.transform as RectTransform,
                eventData.position,
                canvas.worldCamera,
                out startPosition);
            
            moveOffset = rectTransform.anchoredPosition - startPosition;
            
            // Visual feedback
            canvasGroup.alpha = 0.8f;
            
            Debug.Log($"[SimpleStatusPanel] {panelName} - Start dragging");
        }
        
        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;
            
            Vector2 currentPosition;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvas.transform as RectTransform,
                eventData.position,
                canvas.worldCamera,
                out currentPosition);
            
            rectTransform.anchoredPosition = currentPosition + moveOffset;
        }
        
        public void OnPointerUp(PointerEventData eventData)
        {
            // Restore opacity
            canvasGroup.alpha = 1f;
            
            Debug.Log($"[SimpleStatusPanel] {panelName} - End dragging at {rectTransform.anchoredPosition}");
        }
        
        public void SetPanelName(string name)
        {
            panelName = name;
            if (titleText != null)
                titleText.text = name;
        }
    }
}