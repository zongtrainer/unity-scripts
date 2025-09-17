using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using SmartTeaching.Communication;
using SmartTeaching.Visualization;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Main system controller that integrates TCP client and point cloud rendering
    /// </summary>
    public class UnityPointCloudSystem : MonoBehaviour
    {
        [Header("Connection")]
        [SerializeField] private string dockerIP = "localhost";
        [SerializeField] private int dockerPort = 10000;
        [SerializeField] private bool autoConnect = true;
        [SerializeField] private float autoConnectDelay = 2f;
        
        [Header("Point Cloud")]
        [SerializeField] private float pointSize = 0.05f;
        #pragma warning disable 0414
        [SerializeField] private int maxPoints = 5000;
        #pragma warning restore 0414
        [SerializeField] private bool useOptimizedRenderer = true;
        
        [Header("UI Elements")]
        [SerializeField] private Text statusText;
        [SerializeField] private Text statsText;
        [SerializeField] private Button connectButton;
        [SerializeField] private Button disconnectButton;
        [SerializeField] private Slider pointSizeSlider;
        [SerializeField] private Toggle autoReconnectToggle;
        
        // Components
        private ImprovedTCPClient tcpClient;
        private OptimizedPointCloudRenderer optimizedRenderer;
        
        // Stats
        private int totalPointsReceived = 0;
        private int messagesReceived = 0;
        private float lastStatsUpdate = 0f;
        private float dataRate = 0f;
        
        private void Awake()
        {
            // Get or create TCP client
            tcpClient = GetComponent<ImprovedTCPClient>();
            if (tcpClient == null)
            {
                tcpClient = gameObject.AddComponent<ImprovedTCPClient>();
            }
            
            // Get or create optimized renderer
            optimizedRenderer = GetComponent<OptimizedPointCloudRenderer>();
            if (optimizedRenderer == null && useOptimizedRenderer)
            {
                optimizedRenderer = gameObject.AddComponent<OptimizedPointCloudRenderer>();
            }
            
            // Setup components
            SetupTCPClient();
            SetupUI();
        }
        
        private void SetupTCPClient()
        {
            // Subscribe to events
            tcpClient.OnConnectionChanged += OnConnectionChanged;
            tcpClient.OnPointCloudReceived += OnPointCloudReceived;
            tcpClient.OnRobotPoseReceived += OnRobotPoseReceived;
            
            Debug.Log($"[UnityPointCloudSystem] TCP client configured for {dockerIP}:{dockerPort}");
        }
        
        private void SetupUI()
        {
            // Create UI if not assigned
            if (statusText == null || connectButton == null)
            {
                CreateUI();
            }
            
            // Setup button listeners
            if (connectButton != null)
            {
                connectButton.onClick.RemoveAllListeners();
                connectButton.onClick.AddListener(OnConnectButtonClicked);
            }
            
            if (disconnectButton != null)
            {
                disconnectButton.onClick.RemoveAllListeners();
                disconnectButton.onClick.AddListener(OnDisconnectButtonClicked);
                disconnectButton.interactable = false;
            }
            
            // Setup slider
            if (pointSizeSlider != null)
            {
                pointSizeSlider.value = pointSize;
                pointSizeSlider.onValueChanged.RemoveAllListeners();
                pointSizeSlider.onValueChanged.AddListener(OnPointSizeChanged);
            }
            
            // Setup toggle
            if (autoReconnectToggle != null)
            {
                autoReconnectToggle.isOn = true;
                autoReconnectToggle.onValueChanged.RemoveAllListeners();
                autoReconnectToggle.onValueChanged.AddListener(OnAutoReconnectChanged);
            }
            
            UpdateUI();
        }
        
        private void CreateUI()
        {
            // Create Canvas if none exists
            Canvas canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasGO = new GameObject("Canvas");
                canvas = canvasGO.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvasGO.AddComponent<CanvasScaler>();
                canvasGO.AddComponent<GraphicRaycaster>();
                
                // Add EventSystem if none exists
                if (FindFirstObjectByType<EventSystem>() == null)
                {
                    GameObject eventSystemGO = new GameObject("EventSystem");
                    eventSystemGO.AddComponent<EventSystem>();
                    eventSystemGO.AddComponent<InputSystemUIInputModule>();
                }
            }
            
            // Create main panel
            GameObject panel = new GameObject("ControlPanel");
            panel.transform.SetParent(canvas.transform);
            RectTransform panelRect = panel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0, 1);
            panelRect.anchorMax = new Vector2(0, 1);
            panelRect.pivot = new Vector2(0, 1);
            panelRect.anchoredPosition = new Vector2(10, -10);
            panelRect.sizeDelta = new Vector2(300, 200);
            
            Image panelImage = panel.AddComponent<Image>();
            panelImage.color = new Color(0, 0, 0, 0.7f);
            
            // Create status text
            CreateText(panel.transform, "StatusText", new Vector2(10, -10), new Vector2(-20, 30), 
                "Status: Initializing...", 14, out statusText);
            
            // Create stats text
            CreateText(panel.transform, "StatsText", new Vector2(10, -45), new Vector2(-20, 60), 
                "Points: 0\nMessages: 0\nFPS: 0", 12, out statsText);
            
            // Create connect button
            CreateButton(panel.transform, "ConnectButton", new Vector2(10, -120), new Vector2(130, 30), 
                "Connect", out connectButton);
            
            // Create disconnect button
            CreateButton(panel.transform, "DisconnectButton", new Vector2(150, -120), new Vector2(130, 30), 
                "Disconnect", out disconnectButton);
            
            // Create point size slider
            CreateSlider(panel.transform, "PointSizeSlider", new Vector2(10, -160), new Vector2(-20, 20), 
                0.01f, 0.2f, pointSize, out pointSizeSlider);
            
            // Create auto-reconnect toggle
            CreateToggle(panel.transform, "AutoReconnectToggle", new Vector2(10, -185), new Vector2(-20, 20), 
                "Auto Reconnect", true, out autoReconnectToggle);
        }
        
        private void CreateText(Transform parent, string name, Vector2 anchoredPos, Vector2 sizeDelta, 
            string text, int fontSize, out Text textComponent)
        {
            GameObject textGO = new GameObject(name);
            textGO.transform.SetParent(parent);
            RectTransform textRect = textGO.AddComponent<RectTransform>();
            textRect.anchorMin = new Vector2(0, 1);
            textRect.anchorMax = new Vector2(1, 1);
            textRect.pivot = new Vector2(0, 1);
            textRect.anchoredPosition = anchoredPos;
            textRect.sizeDelta = sizeDelta;
            
            textComponent = textGO.AddComponent<Text>();
            textComponent.text = text;
            textComponent.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            textComponent.fontSize = fontSize;
            textComponent.color = Color.white;
        }
        
        private void CreateButton(Transform parent, string name, Vector2 anchoredPos, Vector2 sizeDelta, 
            string text, out Button button)
        {
            GameObject buttonGO = new GameObject(name);
            buttonGO.transform.SetParent(parent);
            RectTransform buttonRect = buttonGO.AddComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0, 1);
            buttonRect.anchorMax = new Vector2(0, 1);
            buttonRect.pivot = new Vector2(0, 1);
            buttonRect.anchoredPosition = anchoredPos;
            buttonRect.sizeDelta = sizeDelta;
            
            Image buttonImage = buttonGO.AddComponent<Image>();
            buttonImage.color = new Color(0.2f, 0.6f, 1f, 0.8f);
            
            button = buttonGO.AddComponent<Button>();
            
            // Button text
            GameObject textGO = new GameObject("Text");
            textGO.transform.SetParent(buttonGO.transform);
            RectTransform textRect = textGO.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            
            Text buttonText = textGO.AddComponent<Text>();
            buttonText.text = text;
            buttonText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            buttonText.fontSize = 12;
            buttonText.color = Color.white;
            buttonText.alignment = TextAnchor.MiddleCenter;
        }
        
        private void CreateSlider(Transform parent, string name, Vector2 anchoredPos, Vector2 sizeDelta, 
            float minValue, float maxValue, float value, out Slider slider)
        {
            GameObject sliderGO = new GameObject(name);
            sliderGO.transform.SetParent(parent);
            RectTransform sliderRect = sliderGO.AddComponent<RectTransform>();
            sliderRect.anchorMin = new Vector2(0, 1);
            sliderRect.anchorMax = new Vector2(1, 1);
            sliderRect.pivot = new Vector2(0, 1);
            sliderRect.anchoredPosition = anchoredPos;
            sliderRect.sizeDelta = sizeDelta;
            
            slider = sliderGO.AddComponent<Slider>();
            slider.minValue = minValue;
            slider.maxValue = maxValue;
            slider.value = value;
            
            // Background
            GameObject background = new GameObject("Background");
            background.transform.SetParent(sliderGO.transform);
            RectTransform bgRect = background.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            
            Image bgImage = background.AddComponent<Image>();
            bgImage.color = new Color(0.2f, 0.2f, 0.2f, 0.8f);
            
            // Handle
            GameObject handle = new GameObject("Handle");
            handle.transform.SetParent(sliderGO.transform);
            RectTransform handleRect = handle.AddComponent<RectTransform>();
            handleRect.sizeDelta = new Vector2(20, 20);
            
            Image handleImage = handle.AddComponent<Image>();
            handleImage.color = Color.white;
            
            slider.targetGraphic = handleImage;
            slider.handleRect = handleRect;
        }
        
        private void CreateToggle(Transform parent, string name, Vector2 anchoredPos, Vector2 sizeDelta, 
            string text, bool isOn, out Toggle toggle)
        {
            GameObject toggleGO = new GameObject(name);
            toggleGO.transform.SetParent(parent);
            RectTransform toggleRect = toggleGO.AddComponent<RectTransform>();
            toggleRect.anchorMin = new Vector2(0, 1);
            toggleRect.anchorMax = new Vector2(1, 1);
            toggleRect.pivot = new Vector2(0, 1);
            toggleRect.anchoredPosition = anchoredPos;
            toggleRect.sizeDelta = sizeDelta;
            
            toggle = toggleGO.AddComponent<Toggle>();
            toggle.isOn = isOn;
            
            // Background
            GameObject background = new GameObject("Background");
            background.transform.SetParent(toggleGO.transform);
            RectTransform bgRect = background.AddComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0, 0.5f);
            bgRect.anchorMax = new Vector2(0, 0.5f);
            bgRect.pivot = new Vector2(0, 0.5f);
            bgRect.anchoredPosition = Vector2.zero;
            bgRect.sizeDelta = new Vector2(20, 20);
            
            Image bgImage = background.AddComponent<Image>();
            bgImage.color = new Color(0.2f, 0.2f, 0.2f, 0.8f);
            
            // Checkmark
            GameObject checkmark = new GameObject("Checkmark");
            checkmark.transform.SetParent(background.transform);
            RectTransform checkRect = checkmark.AddComponent<RectTransform>();
            checkRect.anchorMin = Vector2.zero;
            checkRect.anchorMax = Vector2.one;
            checkRect.offsetMin = Vector2.zero;
            checkRect.offsetMax = Vector2.zero;
            
            Image checkImage = checkmark.AddComponent<Image>();
            checkImage.color = Color.green;
            
            // Label
            GameObject label = new GameObject("Label");
            label.transform.SetParent(toggleGO.transform);
            RectTransform labelRect = label.AddComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0, 0);
            labelRect.anchorMax = new Vector2(1, 1);
            labelRect.pivot = new Vector2(0, 0.5f);
            labelRect.anchoredPosition = new Vector2(25, 0);
            labelRect.sizeDelta = new Vector2(-25, 0);
            
            Text labelText = label.AddComponent<Text>();
            labelText.text = text;
            labelText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            labelText.fontSize = 12;
            labelText.color = Color.white;
            labelText.alignment = TextAnchor.MiddleLeft;
            
            toggle.targetGraphic = bgImage;
            toggle.graphic = checkImage;
        }
        
        private void Start()
        {
            Debug.Log("[UnityPointCloudSystem] System initialized");
            
            if (autoConnect)
            {
                Invoke(nameof(AutoConnect), autoConnectDelay);
            }
        }
        
        private void AutoConnect()
        {
            if (!tcpClient.IsConnected)
            {
                Debug.Log("[UnityPointCloudSystem] Auto-connecting to Docker...");
                tcpClient.ConnectToServer();
            }
        }
        
        private void Update()
        {
            UpdateStats();
        }
        
        private void UpdateStats()
        {
            if (Time.time - lastStatsUpdate >= 1f)
            {
                if (optimizedRenderer != null)
                {
                    dataRate = messagesReceived / (Time.time - lastStatsUpdate);
                    messagesReceived = 0;
                    lastStatsUpdate = Time.time;
                }
                
                UpdateUI();
            }
        }
        
        private void OnConnectionChanged(bool connected)
        {
            Debug.Log($"[UnityPointCloudSystem] Connection changed: {connected}");
            UpdateUI();
        }
        
        private void OnPointCloudReceived(Vector3[] points, Color[] colors)
        {
            if (points == null || points.Length == 0) return;
            
            totalPointsReceived += points.Length;
            messagesReceived++;
            
            // Update optimized renderer
            if (optimizedRenderer != null)
            {
                optimizedRenderer.UpdatePointCloud(points, colors);
            }
            
            Debug.Log($"[UnityPointCloudSystem] Received {points.Length} points");
        }
        
        private void OnRobotPoseReceived(Vector3 position, Quaternion rotation)
        {
            Debug.Log($"[UnityPointCloudSystem] Robot pose: {position}, {rotation.eulerAngles}");
        }
        
        private void OnConnectButtonClicked()
        {
            if (!tcpClient.IsConnected)
            {
                tcpClient.ConnectToServer();
            }
        }
        
        private void OnDisconnectButtonClicked()
        {
            if (tcpClient.IsConnected)
            {
                tcpClient.Disconnect();
            }
        }
        
        private void OnPointSizeChanged(float value)
        {
            pointSize = value;
            if (optimizedRenderer != null)
            {
                optimizedRenderer.SetPointSize(value);
            }
        }
        
        private void OnAutoReconnectChanged(bool value)
        {
            // This would need to be implemented in ImprovedTCPClient
            Debug.Log($"[UnityPointCloudSystem] Auto-reconnect: {value}");
        }
        
        private void UpdateUI()
        {
            if (statusText != null)
            {
                string status = tcpClient.IsConnected ? "Connected" : "Disconnected";
                statusText.text = $"Status: {status}\nIP: {tcpClient.ConnectionInfo}";
            }
            
            if (statsText != null)
            {
                int activePoints = optimizedRenderer != null ? optimizedRenderer.ActivePointCount : 0;
                float fps = optimizedRenderer != null ? optimizedRenderer.CurrentFPS : 0f;
                
                statsText.text = $"Points: {activePoints}\nTotal Received: {totalPointsReceived}\nData Rate: {dataRate:F1} msg/s\nFPS: {fps:F1}";
            }
            
            if (connectButton != null)
            {
                connectButton.interactable = !tcpClient.IsConnected;
            }
            
            if (disconnectButton != null)
            {
                disconnectButton.interactable = tcpClient.IsConnected;
            }
        }
        
        private void OnDestroy()
        {
            // Unsubscribe from events
            if (tcpClient != null)
            {
                tcpClient.OnConnectionChanged -= OnConnectionChanged;
                tcpClient.OnPointCloudReceived -= OnPointCloudReceived;
                tcpClient.OnRobotPoseReceived -= OnRobotPoseReceived;
            }
        }
        
        // Public properties for debugging
        public bool IsConnected => tcpClient != null && tcpClient.IsConnected;
        public int ActivePoints => optimizedRenderer != null ? optimizedRenderer.ActivePointCount : 0;
        public int TotalPointsReceived => totalPointsReceived;
    }
}