using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using SmartTeaching.Core;

namespace SmartTeaching.UI
{
    /// <summary>
    /// Status panel for PointCloud visualizers with draggable functionality
    /// </summary>
    public class PointCloudStatusPanel : MonoBehaviour, IPointerDownHandler, IDragHandler, IBeginDragHandler, IEndDragHandler
    {
        [Header("Panel Settings")]
        [SerializeField] private string panelTitle = "PointCloud Status";
        [SerializeField] private Color titleBarColor = new Color(0.2f, 0.2f, 0.2f, 0.9f);
        
        [Header("UI References")]
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private TextMeshProUGUI pointCountText;
        [SerializeField] private TextMeshProUGUI fpsText;
        [SerializeField] private Button toggleButton;
        [SerializeField] private Button clearButton;
        [SerializeField] private Button settingsButton;
        
        [Header("Drag Settings")]
        [SerializeField] private RectTransform canvasRect;
        [SerializeField] private RectTransform panelRect;
        
        private Vector2 pointerOffset;
        private bool isDragging = false;
        private CanvasGroup canvasGroup;
        
        // References to visualizers
        private SimplifiedPointCloudVisualizer simplifiedVisualizer;
        private RobotPointCloudAttacher robotAttacher;
        
        void Awake()
        {
            // Get or add CanvasGroup for drag transparency
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
            
            // Get panel RectTransform
            if (panelRect == null)
                panelRect = GetComponent<RectTransform>();
            
            // Find canvas
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
                canvasRect = canvas.GetComponent<RectTransform>();
            
            SetupUI();
            StyleButtons();
        }
        
        void Start()
        {
            // Find visualizers
            simplifiedVisualizer = FindFirstObjectByType<SimplifiedPointCloudVisualizer>();
            robotAttacher = FindFirstObjectByType<RobotPointCloudAttacher>();
            
            SetupButtonHandlers();
        }
        
        void Update()
        {
            UpdateStatus();
        }
        
        void SetupUI()
        {
            // Set panel title
            if (titleText != null)
                titleText.text = panelTitle;
        }
        
        void StyleButtons()
        {
            // Style buttons to be text-only (no background)
            StyleTextOnlyButton(toggleButton);
            StyleTextOnlyButton(clearButton);
            StyleTextOnlyButton(settingsButton);
        }
        
        void StyleTextOnlyButton(Button button)
        {
            if (button == null) return;
            
            // Get or add Image component
            Image buttonImage = button.GetComponent<Image>();
            if (buttonImage != null)
            {
                // Make background transparent
                buttonImage.color = new Color(0, 0, 0, 0);
            }
            
            // Adjust button colors for text-only appearance
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(1, 1, 1, 1); // White text
            colors.highlightedColor = new Color(0.8f, 0.8f, 1f, 1); // Light blue on hover
            colors.pressedColor = new Color(0.6f, 0.6f, 0.8f, 1); // Darker blue on press
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            button.colors = colors;
            
            // Ensure text is visible
            TextMeshProUGUI buttonText = button.GetComponentInChildren<TextMeshProUGUI>();
            if (buttonText != null)
            {
                buttonText.color = Color.white;
                buttonText.fontStyle = FontStyles.Bold;
            }
        }
        
        void SetupButtonHandlers()
        {
            if (toggleButton != null)
            {
                toggleButton.onClick.AddListener(OnToggleClicked);
                TextMeshProUGUI text = toggleButton.GetComponentInChildren<TextMeshProUGUI>();
                if (text != null) text.text = "Toggle";
            }
            
            if (clearButton != null)
            {
                clearButton.onClick.AddListener(OnClearClicked);
                TextMeshProUGUI text = clearButton.GetComponentInChildren<TextMeshProUGUI>();
                if (text != null) text.text = "Clear";
            }
            
            if (settingsButton != null)
            {
                settingsButton.onClick.AddListener(OnSettingsClicked);
                TextMeshProUGUI text = settingsButton.GetComponentInChildren<TextMeshProUGUI>();
                if (text != null) text.text = "Settings";
            }
        }
        
        void UpdateStatus()
        {
            if (simplifiedVisualizer != null)
            {
                UpdateVisualizerStatus(simplifiedVisualizer.isActiveAndEnabled, 
                                      GetPointCount(simplifiedVisualizer),
                                      "SimplifiedPointCloud");
            }
            else if (robotAttacher != null)
            {
                UpdateVisualizerStatus(robotAttacher.isActiveAndEnabled,
                                      GetPointCount(robotAttacher),
                                      "RobotPointCloud");
            }
        }
        
        void UpdateVisualizerStatus(bool isActive, int pointCount, string type)
        {
            if (statusText != null)
                statusText.text = $"Status: {(isActive ? "Active" : "Inactive")}";
            
            if (pointCountText != null)
                pointCountText.text = $"Points: {pointCount:N0}";
            
            if (fpsText != null)
                fpsText.text = $"FPS: {(1f / Time.deltaTime):F1}";
            
            if (titleText != null && !titleText.text.Contains(type))
                titleText.text = $"{type} Status";
        }
        
        int GetPointCount(MonoBehaviour visualizer)
        {
            // This would need to be implemented based on your visualizer's actual properties
            // For now, return a placeholder
            return Random.Range(1000, 50000);
        }
        
        #region Button Handlers
        void OnToggleClicked()
        {
            if (simplifiedVisualizer != null)
                simplifiedVisualizer.enabled = !simplifiedVisualizer.enabled;
            
            if (robotAttacher != null)
                robotAttacher.enabled = !robotAttacher.enabled;
            
            Debug.Log("Toggled PointCloud visualization");
        }
        
        void OnClearClicked()
        {
            Debug.Log("Clear PointCloud data");
            // Implement clear functionality based on your visualizers
        }
        
        void OnSettingsClicked()
        {
            Debug.Log("Open PointCloud settings");
            // Implement settings panel opening
        }
        #endregion
        
        #region Drag Implementation
        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;
            
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect,
                eventData.position,
                eventData.pressEventCamera,
                out Vector2 localPointerPosition
            );
            
            pointerOffset = panelRect.anchoredPosition - localPointerPosition;
        }
        
        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;
            
            isDragging = true;
            canvasGroup.alpha = 0.8f; // Make slightly transparent while dragging
            canvasGroup.blocksRaycasts = false; // Allow dragging over other UI elements
        }
        
        public void OnDrag(PointerEventData eventData)
        {
            if (!isDragging || eventData.button != PointerEventData.InputButton.Left)
                return;
            
            if (canvasRect == null)
                return;
            
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect,
                eventData.position,
                eventData.pressEventCamera,
                out Vector2 localPointerPosition
            );
            
            Vector2 newPosition = localPointerPosition + pointerOffset;
            
            // Clamp to canvas bounds
            Vector2 canvasSize = canvasRect.rect.size;
            Vector2 panelSize = panelRect.rect.size;
            
            float minX = -canvasSize.x / 2 + panelSize.x / 2;
            float maxX = canvasSize.x / 2 - panelSize.x / 2;
            float minY = -canvasSize.y / 2 + panelSize.y / 2;
            float maxY = canvasSize.y / 2 - panelSize.y / 2;
            
            newPosition.x = Mathf.Clamp(newPosition.x, minX, maxX);
            newPosition.y = Mathf.Clamp(newPosition.y, minY, maxY);
            
            panelRect.anchoredPosition = newPosition;
        }
        
        public void OnEndDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;
            
            isDragging = false;
            canvasGroup.alpha = 1f; // Restore full opacity
            canvasGroup.blocksRaycasts = true; // Re-enable UI interaction
        }
        #endregion
        
        public void SetPanelTitle(string title)
        {
            panelTitle = title;
            if (titleText != null)
                titleText.text = title;
        }
        
        public void SetVisualizerType(string type)
        {
            SetPanelTitle($"{type} Status");
        }
    }
}