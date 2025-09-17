using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SmartTeaching.Communication;
using SmartTeaching.Core;

namespace SmartTeaching.UI
{
    /// <summary>
    /// Status Panel UI - Displays system performance metrics and operational status
    /// </summary>
    public class StatusPanel : MonoBehaviour
    {
        #region Performance Monitoring
        [Header("Performance Monitoring")]
        [SerializeField] private TextMeshProUGUI memoryUsageText;
        [SerializeField] private TextMeshProUGUI cpuUsageText;
        [SerializeField] private TextMeshProUGUI latencyText;
        [SerializeField] private TextMeshProUGUI fpsText;
        [SerializeField] private TextMeshProUGUI uptimeText;
        #endregion

        #region System Status
        [Header("System Status")]
        [SerializeField] private TextMeshProUGUI systemStatusText;
        [SerializeField] private Image systemStatusIndicator;
        [SerializeField] private TextMeshProUGUI connectionStatusText;
        [SerializeField] private Image connectionIndicator;
        [SerializeField] private TextMeshProUGUI robotStatusText;
        [SerializeField] private Image robotStatusIndicator;
        #endregion

        #region Statistics
        [Header("Statistics")]
        [SerializeField] private TextMeshProUGUI totalFramesText;
        [SerializeField] private TextMeshProUGUI totalPointsProcessedText;
        [SerializeField] private TextMeshProUGUI commandsSentText;
        [SerializeField] private TextMeshProUGUI commandsReceivedText;
        [SerializeField] private TextMeshProUGUI dataTransferredText;
        [SerializeField] private TextMeshProUGUI errorsCountText;
        #endregion

        #region Graphs and Charts
        [Header("Performance Graphs")]
        [SerializeField] private Image fpsGraph;
        [SerializeField] private Image memoryGraph;
        [SerializeField] private Image latencyGraph;
        [SerializeField] private Toggle showGraphsToggle;
        [SerializeField] private GameObject graphsContainer;
        #endregion

        #region Alerts and Warnings
        [Header("Alerts")]
        [SerializeField] private Transform alertsContainer;
        [SerializeField] private GameObject alertItemPrefab;
        [SerializeField] private TextMeshProUGUI alertCountText;
        [SerializeField] private Button clearAlertsButton;
        [SerializeField] private Toggle muteAlertsToggle;
        #endregion

        #region Control Buttons
        [Header("Control Buttons")]
        [SerializeField] private Button refreshButton;
        [SerializeField] private Button exportLogButton;
        [SerializeField] private Button clearStatsButton;
        [SerializeField] private Toggle autoRefreshToggle;
        #endregion

        #region Private Fields
        // Performance tracking
        private float updateInterval = 1f;
        private float lastUpdateTime = 0f;
        private int frameCount = 0;
        private float deltaTime = 0f;
        private float currentFPS = 0f;
        private float startTime;
        
        // Statistics
        private long totalFrames = 0;
        private long totalPointsProcessed = 0;
        private int commandsSent = 0;
        private int commandsReceived = 0;
        private float dataTransferred = 0f;
        private int errorsCount = 0;
        
        // Alerts
        private List<AlertItem> activeAlerts = new List<AlertItem>();
        private Queue<float> fpsHistory = new Queue<float>(100);
        private Queue<float> memoryHistory = new Queue<float>(100);
        private Queue<float> latencyHistory = new Queue<float>(100);
        
        // Status colors
        private readonly Color goodColor = new Color(0.2f, 0.8f, 0.2f);
        private readonly Color warningColor = new Color(0.8f, 0.8f, 0.2f);
        private readonly Color errorColor = new Color(0.8f, 0.2f, 0.2f);
        private readonly Color neutralColor = new Color(0.5f, 0.5f, 0.5f);
        
        // References
        private ROS2Bridge ros2Bridge;
        private RobotControlManager robotControlManager;
        #endregion

        #region Unity Lifecycle
        void Awake()
        {
            startTime = Time.time;
            
            // Find manager components
            ros2Bridge = FindFirstObjectByType<ROS2Bridge>();
            robotControlManager = FindFirstObjectByType<RobotControlManager>();
            
            InitializeUI();
        }

        void Start()
        {
            SetupEventHandlers();
            StartCoroutine(UpdateSystemMetrics());
            
            if (autoRefreshToggle != null && autoRefreshToggle.isOn)
            {
                InvokeRepeating(nameof(RefreshStatus), 0f, updateInterval);
            }
        }

        void Update()
        {
            // Calculate FPS
            deltaTime += Time.unscaledDeltaTime;
            frameCount++;
            totalFrames++;
            
            if (Time.time - lastUpdateTime >= updateInterval)
            {
                UpdatePerformanceMetrics();
                lastUpdateTime = Time.time;
            }
        }

        void OnDestroy()
        {
            StopAllCoroutines();
        }
        #endregion

        #region Initialization
        private void InitializeUI()
        {
            // Initialize graphs
            if (graphsContainer != null && showGraphsToggle != null)
            {
                graphsContainer.SetActive(showGraphsToggle.isOn);
            }
            
            // Set initial status
            UpdateSystemStatus(SystemStatus.Initializing);
            UpdateConnectionStatus(false);
            UpdateRobotStatus(RobotStatus.Disconnected);
            
            // Clear alerts container
            if (alertsContainer != null)
            {
                foreach (Transform child in alertsContainer)
                {
                    Destroy(child.gameObject);
                }
            }
        }

        private void SetupEventHandlers()
        {
            // Control buttons
            if (refreshButton != null)
                refreshButton.onClick.AddListener(RefreshStatus);
            
            if (exportLogButton != null)
                exportLogButton.onClick.AddListener(ExportLog);
            
            if (clearStatsButton != null)
                clearStatsButton.onClick.AddListener(ClearStatistics);
            
            if (clearAlertsButton != null)
                clearAlertsButton.onClick.AddListener(ClearAlerts);
            
            // Toggles
            if (showGraphsToggle != null)
                showGraphsToggle.onValueChanged.AddListener(OnShowGraphsChanged);
            
            if (autoRefreshToggle != null)
                autoRefreshToggle.onValueChanged.AddListener(OnAutoRefreshChanged);
            
            // Subscribe to manager events
            if (ros2Bridge != null)
            {
                ros2Bridge.OnConnectionStatusChanged += OnConnectionStatusChanged;
                // OnDataReceived event doesn't exist in ROS2Bridge
                // ros2Bridge.OnDataReceived += OnDataReceived;
            }
            
            if (robotControlManager != null)
            {
                robotControlManager.OnRobotStateChanged += OnRobotStateChanged;
                robotControlManager.OnErrorOccurred += OnErrorOccurred;
            }
        }
        #endregion

        #region Performance Monitoring
        private void UpdatePerformanceMetrics()
        {
            // Calculate FPS
            currentFPS = frameCount / deltaTime;
            frameCount = 0;
            deltaTime = 0f;
            
            if (fpsText != null)
                fpsText.text = $"FPS: {currentFPS:F1}";
            
            // Add to history for graph
            fpsHistory.Enqueue(currentFPS);
            if (fpsHistory.Count > 100)
                fpsHistory.Dequeue();
            
            // Memory usage
            float memoryMB = System.GC.GetTotalMemory(false) / (1024f * 1024f);
            if (memoryUsageText != null)
                memoryUsageText.text = $"Memory: {memoryMB:F1} MB";
            
            memoryHistory.Enqueue(memoryMB);
            if (memoryHistory.Count > 100)
                memoryHistory.Dequeue();
            
            // Update graphs
            UpdateGraphs();
        }

        private IEnumerator UpdateSystemMetrics()
        {
            while (true)
            {
                // CPU usage (simplified - would need platform-specific implementation)
                float cpuUsage = Random.Range(10f, 50f); // Mock value
                if (cpuUsageText != null)
                    cpuUsageText.text = $"CPU: {cpuUsage:F1}%";
                
                // Network latency
                float latency = ros2Bridge != null ? GetNetworkLatency() : 0f;
                if (latencyText != null)
                {
                    latencyText.text = $"Latency: {latency:F1} ms";
                    latencyText.color = latency < 50 ? goodColor : 
                                       latency < 100 ? warningColor : errorColor;
                }
                
                latencyHistory.Enqueue(latency);
                if (latencyHistory.Count > 100)
                    latencyHistory.Dequeue();
                
                // Uptime
                float uptime = Time.time - startTime;
                if (uptimeText != null)
                {
                    int hours = (int)(uptime / 3600);
                    int minutes = (int)((uptime % 3600) / 60);
                    int seconds = (int)(uptime % 60);
                    uptimeText.text = $"Uptime: {hours:D2}:{minutes:D2}:{seconds:D2}";
                }
                
                yield return new WaitForSeconds(1f);
            }
        }

        private float GetNetworkLatency()
        {
            // This would need actual implementation based on ROS2 bridge
            return Random.Range(10f, 100f); // Mock value
        }
        #endregion

        #region Status Updates
        private void UpdateSystemStatus(SystemStatus status)
        {
            if (systemStatusText != null)
            {
                systemStatusText.text = $"System: {status}";
            }
            
            if (systemStatusIndicator != null)
            {
                switch (status)
                {
                    case SystemStatus.Running:
                        systemStatusIndicator.color = goodColor;
                        break;
                    case SystemStatus.Warning:
                        systemStatusIndicator.color = warningColor;
                        break;
                    case SystemStatus.Error:
                        systemStatusIndicator.color = errorColor;
                        break;
                    default:
                        systemStatusIndicator.color = neutralColor;
                        break;
                }
            }
        }

        private void UpdateConnectionStatus(bool connected)
        {
            if (connectionStatusText != null)
            {
                connectionStatusText.text = connected ? "Connected" : "Disconnected";
                connectionStatusText.color = connected ? goodColor : errorColor;
            }
            
            if (connectionIndicator != null)
            {
                connectionIndicator.color = connected ? goodColor : errorColor;
            }
        }

        private void UpdateRobotStatus(RobotStatus status)
        {
            if (robotStatusText != null)
            {
                robotStatusText.text = $"Robot: {status}";
            }
            
            if (robotStatusIndicator != null)
            {
                switch (status)
                {
                    case RobotStatus.Ready:
                        robotStatusIndicator.color = goodColor;
                        break;
                    case RobotStatus.Moving:
                        robotStatusIndicator.color = warningColor;
                        break;
                    case RobotStatus.Error:
                        robotStatusIndicator.color = errorColor;
                        break;
                    default:
                        robotStatusIndicator.color = neutralColor;
                        break;
                }
            }
        }
        #endregion

        #region Statistics
        private void UpdateStatistics()
        {
            if (totalFramesText != null)
                totalFramesText.text = $"Frames: {totalFrames:N0}";
            
            if (totalPointsProcessedText != null)
                totalPointsProcessedText.text = $"Points: {totalPointsProcessed:N0}";
            
            if (commandsSentText != null)
                commandsSentText.text = $"Sent: {commandsSent}";
            
            if (commandsReceivedText != null)
                commandsReceivedText.text = $"Received: {commandsReceived}";
            
            if (dataTransferredText != null)
                dataTransferredText.text = $"Data: {dataTransferred:F2} MB";
            
            if (errorsCountText != null)
            {
                errorsCountText.text = $"Errors: {errorsCount}";
                errorsCountText.color = errorsCount > 0 ? errorColor : goodColor;
            }
        }

        private void ClearStatistics()
        {
            totalFrames = 0;
            totalPointsProcessed = 0;
            commandsSent = 0;
            commandsReceived = 0;
            dataTransferred = 0f;
            errorsCount = 0;
            
            UpdateStatistics();
            
            Debug.Log("[StatusPanel] Statistics cleared");
        }
        #endregion

        #region Alerts Management
        private void AddAlert(string message, AlertType type)
        {
            if (muteAlertsToggle != null && muteAlertsToggle.isOn)
                return;
            
            if (alertItemPrefab != null && alertsContainer != null)
            {
                GameObject alertItem = Instantiate(alertItemPrefab, alertsContainer);
                TextMeshProUGUI alertText = alertItem.GetComponentInChildren<TextMeshProUGUI>();
                if (alertText != null)
                {
                    alertText.text = $"[{System.DateTime.Now:HH:mm:ss}] {message}";
                    alertText.color = type == AlertType.Error ? errorColor :
                                     type == AlertType.Warning ? warningColor : goodColor;
                }
                
                AlertItem alert = new AlertItem
                {
                    message = message,
                    type = type,
                    timestamp = System.DateTime.Now,
                    gameObject = alertItem
                };
                
                activeAlerts.Add(alert);
                
                // Limit alerts to last 10
                if (activeAlerts.Count > 10)
                {
                    AlertItem oldAlert = activeAlerts[0];
                    activeAlerts.RemoveAt(0);
                    Destroy(oldAlert.gameObject);
                }
            }
            
            UpdateAlertCount();
        }

        private void ClearAlerts()
        {
            foreach (var alert in activeAlerts)
            {
                if (alert.gameObject != null)
                    Destroy(alert.gameObject);
            }
            
            activeAlerts.Clear();
            UpdateAlertCount();
            
            Debug.Log("[StatusPanel] Alerts cleared");
        }

        private void UpdateAlertCount()
        {
            if (alertCountText != null)
            {
                alertCountText.text = $"Alerts ({activeAlerts.Count})";
                alertCountText.color = activeAlerts.Count > 0 ? warningColor : goodColor;
            }
        }
        #endregion

        #region Graphs
        private void UpdateGraphs()
        {
            if (!showGraphsToggle?.isOn ?? false)
                return;
            
            // Update FPS graph
            if (fpsGraph != null)
            {
                DrawGraph(fpsGraph, fpsHistory, 0f, 120f, goodColor);
            }
            
            // Update Memory graph
            if (memoryGraph != null)
            {
                DrawGraph(memoryGraph, memoryHistory, 0f, 500f, warningColor);
            }
            
            // Update Latency graph
            if (latencyGraph != null)
            {
                DrawGraph(latencyGraph, latencyHistory, 0f, 200f, errorColor);
            }
        }

        private void DrawGraph(Image graphImage, Queue<float> data, float minValue, float maxValue, Color color)
        {
            // This is a simplified graph drawing - in production, you'd use a proper graphing library
            // or create a custom graph renderer
            graphImage.color = new Color(color.r, color.g, color.b, 0.3f);
        }

        private void OnShowGraphsChanged(bool show)
        {
            if (graphsContainer != null)
                graphsContainer.SetActive(show);
        }
        #endregion

        #region Event Handlers
        private void OnConnectionStatusChanged(bool connected)
        {
            UpdateConnectionStatus(connected);
            
            if (connected)
            {
                AddAlert("Connection established", AlertType.Info);
                UpdateSystemStatus(SystemStatus.Running);
            }
            else
            {
                AddAlert("Connection lost", AlertType.Error);
                UpdateSystemStatus(SystemStatus.Warning);
            }
        }

        private void OnRobotStateChanged(RobotState state)
        {
            RobotStatus status = state.isInError ? RobotStatus.Error :
                               state.isMoving ? RobotStatus.Moving :
                               RobotStatus.Ready;
            
            UpdateRobotStatus(status);
        }

        private void OnErrorOccurred(string error)
        {
            errorsCount++;
            UpdateStatistics();
            AddAlert(error, AlertType.Error);
        }

        private void OnDataReceived(byte[] data)
        {
            commandsReceived++;
            dataTransferred += data.Length / (1024f * 1024f); // Convert to MB
            UpdateStatistics();
        }

        private void OnAutoRefreshChanged(bool enabled)
        {
            if (enabled)
            {
                InvokeRepeating(nameof(RefreshStatus), 0f, updateInterval);
            }
            else
            {
                CancelInvoke(nameof(RefreshStatus));
            }
        }
        #endregion

        #region Control Actions
        private void RefreshStatus()
        {
            UpdatePerformanceMetrics();
            UpdateStatistics();
            
            // Check system health
            if (currentFPS < 30)
            {
                AddAlert($"Low FPS: {currentFPS:F1}", AlertType.Warning);
            }
            
            float memoryMB = System.GC.GetTotalMemory(false) / (1024f * 1024f);
            if (memoryMB > 400)
            {
                AddAlert($"High memory usage: {memoryMB:F1} MB", AlertType.Warning);
            }
        }

        private void ExportLog()
        {
            string timestamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string fileName = $"StatusLog_{timestamp}.txt";
            string path = System.IO.Path.Combine(Application.persistentDataPath, fileName);
            
            System.Text.StringBuilder log = new System.Text.StringBuilder();
            log.AppendLine($"Status Log - {System.DateTime.Now}");
            log.AppendLine($"=====================================");
            log.AppendLine($"Uptime: {Time.time - startTime:F1} seconds");
            log.AppendLine($"Total Frames: {totalFrames}");
            log.AppendLine($"Total Points: {totalPointsProcessed}");
            log.AppendLine($"Commands Sent: {commandsSent}");
            log.AppendLine($"Commands Received: {commandsReceived}");
            log.AppendLine($"Data Transferred: {dataTransferred:F2} MB");
            log.AppendLine($"Errors: {errorsCount}");
            log.AppendLine($"=====================================");
            log.AppendLine("Alerts:");
            
            foreach (var alert in activeAlerts)
            {
                log.AppendLine($"[{alert.timestamp:HH:mm:ss}] [{alert.type}] {alert.message}");
            }
            
            System.IO.File.WriteAllText(path, log.ToString());
            
            Debug.Log($"[StatusPanel] Log exported to: {path}");
            AddAlert($"Log exported to {fileName}", AlertType.Info);
        }
        #endregion

        #region Public API
        public void IncrementCommandsSent()
        {
            commandsSent++;
            UpdateStatistics();
        }

        public void IncrementPointsProcessed(int count)
        {
            totalPointsProcessed += count;
            UpdateStatistics();
        }

        public void ReportError(string error)
        {
            OnErrorOccurred(error);
        }

        public float GetCurrentFPS()
        {
            return currentFPS;
        }

        public int GetErrorCount()
        {
            return errorsCount;
        }
        #endregion

        #region Helper Classes
        private class AlertItem
        {
            public string message;
            public AlertType type;
            public System.DateTime timestamp;
            public GameObject gameObject;
        }

        private enum AlertType
        {
            Info,
            Warning,
            Error
        }

        private enum SystemStatus
        {
            Initializing,
            Running,
            Warning,
            Error,
            Stopped
        }

        private enum RobotStatus
        {
            Disconnected,
            Ready,
            Moving,
            Error
        }
        #endregion
    }
}