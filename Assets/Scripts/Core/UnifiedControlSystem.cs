using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SmartTeaching.Communication;
using SmartTeaching.Visualization;
using SmartTeaching.UI;

namespace SmartTeaching.Core
{
    /// <summary>
    /// 통합 제어 시스템 - 모든 기능을 하나로 통합
    /// Intel RealSense D455 + Rainbow Robotics RB10-1300
    /// </summary>
    public class UnifiedControlSystem : MonoBehaviour
    {
        #region Singleton
        private static UnifiedControlSystem instance;
        public static UnifiedControlSystem Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindFirstObjectByType<UnifiedControlSystem>();
                    if (instance == null)
                    {
                        GameObject go = new GameObject("UnifiedControlSystem");
                        instance = go.AddComponent<UnifiedControlSystem>();
                    }
                }
                return instance;
            }
        }
        #endregion

        #region Configuration
        [Header("System Configuration")]
        [SerializeField] private bool autoInitialize = true;
        [SerializeField] private bool debugMode = true;
        [SerializeField] private string systemName = "Smart Teaching System";
        
        [Header("Connection Settings")]
        [SerializeField] private string rosIP = "127.0.0.1";
        [SerializeField] private int rosPort = 10000;
        #pragma warning disable 0414
        [SerializeField] private float reconnectInterval = 5f;
        #pragma warning restore 0414
        
        [Header("Feature Toggles")]
        [SerializeField] private bool enablePointCloud = true;
        [SerializeField] private bool enableRGBCamera = true;
        [SerializeField] private bool enableDepthCamera = true;
        [SerializeField] private bool enableRobotControl = true;
        [SerializeField] private bool enableTeaching = true;
        
        [Header("Performance Settings")]
        [SerializeField] private int targetFrameRate = 30;
        [SerializeField] private bool useGPUAcceleration = true;
        #pragma warning disable 0414
        [SerializeField] private bool enableLOD = true;
        #pragma warning restore 0414
        #endregion

        #region Core Components
        // Communication
        private ROS2Bridge ros2Bridge;
        private ImprovedTCPClient tcpClient;
        
        // Sensors
        private RealSenseD455Manager realsenseManager;
        private PointCloudManager pointCloudManager;
        
        // Visualization
        private PointCloudRenderer pointCloudRenderer;
        private OptimizedPointCloudRenderer optimizedRenderer;
        
        // Robot Control
        private RobotControlManager robotControlManager;
        private RobotMotionExecutor motionExecutor;
        
        // UI
        private UIManager uiManager;
        
        // Teaching
        private TeachingRecorder teachingRecorder;
        private TeachingPlayback teachingPlayback;
        #endregion

        #region State Management
        private SystemState currentState = SystemState.Initializing;
        private bool isConnected = false;
        private bool isRecording = false;
        private bool isPlaying = false;
        
        // Statistics
        private int totalPointsProcessed = 0;
        private int totalRGBFrames = 0;
        private int totalDepthFrames = 0;
        private int totalMotionsExecuted = 0;
        private float systemUptime = 0f;
        
        // Events
        public event Action<SystemState> OnSystemStateChanged;
        public event Action<bool> OnConnectionStatusChanged;
        public event Action<SystemStatistics> OnStatisticsUpdated;
        #endregion

        #region Unity Lifecycle
        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            
            instance = this;
            DontDestroyOnLoad(gameObject);
            
            Application.targetFrameRate = targetFrameRate;
        }

        private void Start()
        {
            if (autoInitialize)
            {
                StartCoroutine(InitializeSystem());
            }
        }

        private void Update()
        {
            systemUptime += Time.deltaTime;
            
            // Handle keyboard shortcuts
            HandleKeyboardInput();
        }

        private void OnDestroy()
        {
            ShutdownSystem();
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                PauseSystem();
            }
            else
            {
                ResumeSystem();
            }
        }
        #endregion

        #region System Initialization
        private IEnumerator InitializeSystem()
        {
            UpdateSystemState(SystemState.Initializing);
            
            Debug.Log($"[UnifiedControlSystem] Starting {systemName} initialization...");
            
            // Step 1: Create core components
            yield return StartCoroutine(CreateCoreComponents());
            
            // Step 2: Initialize communication
            yield return StartCoroutine(InitializeCommunication());
            
            // Step 3: Initialize sensors
            if (enablePointCloud || enableRGBCamera || enableDepthCamera)
            {
                yield return StartCoroutine(InitializeSensors());
            }
            
            // Step 4: Initialize robot control
            if (enableRobotControl)
            {
                yield return StartCoroutine(InitializeRobotControl());
            }
            
            // Step 5: Initialize visualization
            yield return StartCoroutine(InitializeVisualization());
            
            // Step 6: Initialize UI
            yield return StartCoroutine(InitializeUI());
            
            // Step 7: Initialize teaching system
            if (enableTeaching)
            {
                yield return StartCoroutine(InitializeTeachingSystem());
            }
            
            // Step 8: Start monitoring
            StartCoroutine(SystemMonitoring());
            
            UpdateSystemState(SystemState.Ready);
            
            Debug.Log($"[UnifiedControlSystem] {systemName} initialization complete!");
        }

        private IEnumerator CreateCoreComponents()
        {
            // Create communication components
            if (ros2Bridge == null)
            {
                GameObject commGO = new GameObject("Communication");
                commGO.transform.SetParent(transform);
                
                ros2Bridge = commGO.AddComponent<ROS2Bridge>();
                tcpClient = commGO.AddComponent<ImprovedTCPClient>();
            }
            
            // Create sensor components
            if (realsenseManager == null)
            {
                GameObject sensorGO = new GameObject("Sensors");
                sensorGO.transform.SetParent(transform);
                
                realsenseManager = sensorGO.AddComponent<RealSenseD455Manager>();
                pointCloudManager = sensorGO.AddComponent<PointCloudManager>();
            }
            
            // Create visualization components
            if (pointCloudRenderer == null)
            {
                GameObject vizGO = new GameObject("Visualization");
                vizGO.transform.SetParent(transform);
                
                pointCloudRenderer = vizGO.AddComponent<PointCloudRenderer>();
                optimizedRenderer = vizGO.AddComponent<OptimizedPointCloudRenderer>();
            }
            
            // Create robot control components
            if (robotControlManager == null && enableRobotControl)
            {
                GameObject robotGO = new GameObject("RobotControl");
                robotGO.transform.SetParent(transform);
                
                robotControlManager = robotGO.AddComponent<RobotControlManager>();
                motionExecutor = robotGO.AddComponent<RobotMotionExecutor>();
            }
            
            yield return null;
        }

        private IEnumerator InitializeCommunication()
        {
            Debug.Log("[UnifiedControlSystem] Initializing communication...");
            
            // Configure ROS2 Bridge
            if (ros2Bridge != null)
            {
                ros2Bridge.UpdateConnectionSettings(rosIP, rosPort);
                ros2Bridge.OnConnectionStatusChanged += HandleConnectionStatusChange;
            }
            
            // Configure TCP Client as backup
            if (tcpClient != null)
            {
                // TCP client will auto-connect based on its settings
            }
            
            yield return new WaitForSeconds(1f);
        }

        private IEnumerator InitializeSensors()
        {
            Debug.Log("[UnifiedControlSystem] Initializing sensors...");
            
            // Setup RealSense D455
            if (realsenseManager != null)
            {
                realsenseManager.OnPointCloudProcessed += HandlePointCloudData;
                realsenseManager.OnRGBImageReceived += HandleRGBImage;
                realsenseManager.OnDepthImageReceived += HandleDepthImage;
            }
            
            // Setup Point Cloud Manager
            if (pointCloudManager != null)
            {
                pointCloudManager.OnPointCloudProcessed += HandleProcessedPointCloud;
            }
            
            yield return null;
        }

        private IEnumerator InitializeRobotControl()
        {
            Debug.Log("[UnifiedControlSystem] Initializing robot control...");
            
            if (robotControlManager != null)
            {
                robotControlManager.OnRobotStateChanged += HandleRobotStateChange;
                robotControlManager.OnMotionStateChanged += HandleMotionStateChange;
            }
            
            if (motionExecutor != null)
            {
                motionExecutor.OnMotionStatusChanged += HandleMotionStatus;
                motionExecutor.OnMotionError += HandleMotionError;
            }
            
            yield return null;
        }

        private IEnumerator InitializeVisualization()
        {
            Debug.Log("[UnifiedControlSystem] Initializing visualization...");
            
            // Configure renderers
            if (useGPUAcceleration && optimizedRenderer != null)
            {
                optimizedRenderer.enabled = true;
                if (pointCloudRenderer != null)
                    pointCloudRenderer.enabled = false;
            }
            else if (pointCloudRenderer != null)
            {
                pointCloudRenderer.enabled = true;
                if (optimizedRenderer != null)
                    optimizedRenderer.enabled = false;
            }
            
            yield return null;
        }

        private IEnumerator InitializeUI()
        {
            Debug.Log("[UnifiedControlSystem] Initializing UI...");
            
            // Find or create UI Manager
            if (uiManager == null)
            {
                uiManager = FindFirstObjectByType<UIManager>();
                if (uiManager == null)
                {
                    // Create UI programmatically
                    yield return StartCoroutine(CreateUI());
                }
            }
            
            yield return null;
        }

        private IEnumerator InitializeTeachingSystem()
        {
            Debug.Log("[UnifiedControlSystem] Initializing teaching system...");
            
            // Create teaching components
            GameObject teachingGO = new GameObject("TeachingSystem");
            teachingGO.transform.SetParent(transform);
            
            teachingRecorder = teachingGO.AddComponent<TeachingRecorder>();
            teachingPlayback = teachingGO.AddComponent<TeachingPlayback>();
            
            yield return null;
        }

        private IEnumerator CreateUI()
        {
            // Create Canvas
            GameObject canvasGO = new GameObject("MainCanvas");
            Canvas canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGO.AddComponent<CanvasScaler>();
            canvasGO.AddComponent<GraphicRaycaster>();
            
            // Create UI Manager
            uiManager = canvasGO.AddComponent<UIManager>();
            
            // Create basic UI elements
            CreateStatusPanel(canvasGO.transform);
            CreateControlPanel(canvasGO.transform);
            CreateVisualizationPanel(canvasGO.transform);
            
            yield return null;
        }

        private void CreateStatusPanel(Transform parent)
        {
            GameObject panel = new GameObject("StatusPanel");
            panel.transform.SetParent(parent);
            
            RectTransform rect = panel.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(0.3f, 1);
            rect.offsetMin = new Vector2(10, -200);
            rect.offsetMax = new Vector2(-10, -10);
            
            Image bg = panel.AddComponent<Image>();
            bg.color = new Color(0, 0, 0, 0.8f);
            
            // Add status text
            GameObject statusText = new GameObject("StatusText");
            statusText.transform.SetParent(panel.transform);
            
            TextMeshProUGUI text = statusText.AddComponent<TextMeshProUGUI>();
            text.text = "System Status\n--------------\nInitializing...";
            text.fontSize = 14;
            text.color = Color.white;
            
            RectTransform textRect = text.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(10, 10);
            textRect.offsetMax = new Vector2(-10, -10);
        }

        private void CreateControlPanel(Transform parent)
        {
            GameObject panel = new GameObject("ControlPanel");
            panel.transform.SetParent(parent);
            
            RectTransform rect = panel.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.7f, 0);
            rect.anchorMax = new Vector2(1, 0.5f);
            rect.offsetMin = new Vector2(10, 10);
            rect.offsetMax = new Vector2(-10, -10);
            
            Image bg = panel.AddComponent<Image>();
            bg.color = new Color(0, 0, 0, 0.8f);
            
            // Add control buttons
            CreateButton(panel.transform, "Connect", new Vector2(0.5f, 0.8f), ConnectToSystem);
            CreateButton(panel.transform, "Start Recording", new Vector2(0.5f, 0.6f), StartRecording);
            CreateButton(panel.transform, "Execute Motion", new Vector2(0.5f, 0.4f), ExecuteTestMotion);
            CreateButton(panel.transform, "Emergency Stop", new Vector2(0.5f, 0.2f), EmergencyStop);
        }

        private void CreateVisualizationPanel(Transform parent)
        {
            // Visualization settings panel
            GameObject panel = new GameObject("VisualizationPanel");
            panel.transform.SetParent(parent);
            
            RectTransform rect = panel.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 0);
            rect.anchorMax = new Vector2(0.3f, 0.5f);
            rect.offsetMin = new Vector2(10, 10);
            rect.offsetMax = new Vector2(-10, -10);
            
            Image bg = panel.AddComponent<Image>();
            bg.color = new Color(0, 0, 0, 0.8f);
        }

        private void CreateButton(Transform parent, string label, Vector2 anchorPos, UnityEngine.Events.UnityAction action)
        {
            GameObject buttonGO = new GameObject($"Button_{label}");
            buttonGO.transform.SetParent(parent);
            
            RectTransform rect = buttonGO.AddComponent<RectTransform>();
            rect.anchorMin = anchorPos - new Vector2(0.15f, 0.05f);
            rect.anchorMax = anchorPos + new Vector2(0.15f, 0.05f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            
            Image bg = buttonGO.AddComponent<Image>();
            bg.color = new Color(0.2f, 0.2f, 0.2f, 1f);
            
            Button button = buttonGO.AddComponent<Button>();
            button.targetGraphic = bg;
            button.onClick.AddListener(action);
            
            GameObject textGO = new GameObject("Text");
            textGO.transform.SetParent(buttonGO.transform);
            
            TextMeshProUGUI text = textGO.AddComponent<TextMeshProUGUI>();
            text.text = label;
            text.fontSize = 12;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            
            RectTransform textRect = text.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
        }
        #endregion

        #region System Control
        public void ConnectToSystem()
        {
            if (ros2Bridge != null)
            {
                ros2Bridge.UpdateConnectionSettings(rosIP, rosPort);
            }
            
            if (tcpClient != null)
            {
                // TCP client auto-connects
            }
            
            Debug.Log("[UnifiedControlSystem] Connecting to system...");
        }

        public void DisconnectFromSystem()
        {
            if (ros2Bridge != null)
            {
                ros2Bridge.Disconnect();
            }
            
            Debug.Log("[UnifiedControlSystem] Disconnected from system");
        }

        public void StartRecording()
        {
            if (teachingRecorder != null && !isRecording)
            {
                teachingRecorder.StartRecording();
                isRecording = true;
                Debug.Log("[UnifiedControlSystem] Started recording");
            }
        }

        public void StopRecording()
        {
            if (teachingRecorder != null && isRecording)
            {
                teachingRecorder.StopRecording();
                isRecording = false;
                Debug.Log("[UnifiedControlSystem] Stopped recording");
            }
        }

        public void PlaybackRecording()
        {
            if (teachingPlayback != null && !isPlaying)
            {
                teachingPlayback.StartPlayback();
                isPlaying = true;
                Debug.Log("[UnifiedControlSystem] Started playback");
            }
        }

        public void ExecuteTestMotion()
        {
            if (motionExecutor != null)
            {
                // Create test trajectory
                List<Vector3> positions = new List<Vector3>
                {
                    new Vector3(400, 0, 300),
                    new Vector3(500, 100, 350),
                    new Vector3(450, 150, 400),
                    new Vector3(400, 100, 350),
                    new Vector3(400, 0, 300)
                };
                
                motionExecutor.ExecuteMotion(positions);
                totalMotionsExecuted++;
                
                Debug.Log("[UnifiedControlSystem] Executing test motion");
            }
        }

        public void EmergencyStop()
        {
            if (motionExecutor != null)
            {
                motionExecutor.EmergencyStop();
            }
            
            if (robotControlManager != null)
            {
                robotControlManager.EmergencyStop();
            }
            
            UpdateSystemState(SystemState.EmergencyStop);
            
            Debug.LogWarning("[UnifiedControlSystem] EMERGENCY STOP ACTIVATED!");
        }

        public void ResetEmergencyStop()
        {
            if (motionExecutor != null)
            {
                motionExecutor.ResetEmergencyStop();
            }
            
            if (robotControlManager != null)
            {
                robotControlManager.ResetEmergencyStop();
            }
            
            UpdateSystemState(SystemState.Ready);
            
            Debug.Log("[UnifiedControlSystem] Emergency stop reset");
        }

        private void PauseSystem()
        {
            if (motionExecutor != null && motionExecutor.IsExecuting)
            {
                motionExecutor.PauseMotion();
            }
            
            UpdateSystemState(SystemState.Paused);
        }

        private void ResumeSystem()
        {
            if (motionExecutor != null && motionExecutor.IsPaused)
            {
                motionExecutor.ResumeMotion();
            }
            
            UpdateSystemState(SystemState.Ready);
        }

        private void ShutdownSystem()
        {
            UpdateSystemState(SystemState.Shutdown);
            
            StopAllCoroutines();
            
            if (ros2Bridge != null)
            {
                ros2Bridge.Disconnect();
            }
            
            Debug.Log("[UnifiedControlSystem] System shutdown complete");
        }
        #endregion

        #region Event Handlers
        private void HandleConnectionStatusChange(bool connected)
        {
            isConnected = connected;
            OnConnectionStatusChanged?.Invoke(connected);
            
            if (connected)
            {
                UpdateSystemState(SystemState.Connected);
                Debug.Log("[UnifiedControlSystem] Connected to ROS2");
            }
            else
            {
                UpdateSystemState(SystemState.Disconnected);
                Debug.LogWarning("[UnifiedControlSystem] Disconnected from ROS2");
            }
        }

        private void HandlePointCloudData(Vector3[] positions, Color32[] colors)
        {
            totalPointsProcessed += positions.Length;
            
            // Forward to visualization
            if (useGPUAcceleration && optimizedRenderer != null)
            {
                optimizedRenderer.UpdatePointCloud(positions, colors);
            }
            else if (pointCloudRenderer != null)
            {
                // pointCloudRenderer.UpdatePointCloud(positions, colors);
            }
        }

        private void HandleProcessedPointCloud(Vector3[] positions, Color32[] colors, Vector3[] normals)
        {
            // Handle processed point cloud with normals
        }

        private void HandleRGBImage(Texture2D texture)
        {
            totalRGBFrames++;
            
            // Update UI or display
            if (uiManager != null)
            {
                // uiManager.UpdateRGBDisplay(texture);
            }
        }

        private void HandleDepthImage(Texture2D texture)
        {
            totalDepthFrames++;
            
            // Update UI or display
            if (uiManager != null)
            {
                // uiManager.UpdateDepthDisplay(texture);
            }
        }

        private void HandleRobotStateChange(RobotState state)
        {
            // Update UI with robot state
            if (debugMode)
            {
                Debug.Log($"[UnifiedControlSystem] Robot state: {state.currentMode}");
            }
        }

        private void HandleMotionStateChange(bool isMoving)
        {
            // Update motion indicators
        }

        private void HandleMotionStatus(RobotMotionExecutor.MotionStatus status)
        {
            // Update motion progress
            if (debugMode)
            {
                Debug.Log($"[UnifiedControlSystem] Motion progress: {status.progress:P}");
            }
        }

        private void HandleMotionError(string error)
        {
            Debug.LogError($"[UnifiedControlSystem] Motion error: {error}");
        }

        private void HandleKeyboardInput()
        {
            // Space - Emergency Stop
            if (Input.GetKeyDown(KeyCode.Space))
            {
                EmergencyStop();
            }
            
            // R - Reset Emergency Stop
            if (Input.GetKeyDown(KeyCode.R) && currentState == SystemState.EmergencyStop)
            {
                ResetEmergencyStop();
            }
            
            // C - Connect/Disconnect
            if (Input.GetKeyDown(KeyCode.C))
            {
                if (isConnected)
                    DisconnectFromSystem();
                else
                    ConnectToSystem();
            }
            
            // T - Test Motion
            if (Input.GetKeyDown(KeyCode.T))
            {
                ExecuteTestMotion();
            }
            
            // P - Pause/Resume
            if (Input.GetKeyDown(KeyCode.P))
            {
                if (currentState == SystemState.Paused)
                    ResumeSystem();
                else
                    PauseSystem();
            }
        }
        #endregion

        #region System Monitoring
        private IEnumerator SystemMonitoring()
        {
            while (true)
            {
                yield return new WaitForSeconds(1f);
                
                // Calculate statistics
                var stats = new SystemStatistics
                {
                    systemUptime = systemUptime,
                    totalPointsProcessed = totalPointsProcessed,
                    totalRGBFrames = totalRGBFrames,
                    totalDepthFrames = totalDepthFrames,
                    totalMotionsExecuted = totalMotionsExecuted,
                    currentFPS = 1f / Time.deltaTime,
                    memoryUsage = GC.GetTotalMemory(false) / (1024f * 1024f), // MB
                    isConnected = isConnected,
                    currentState = currentState
                };
                
                OnStatisticsUpdated?.Invoke(stats);
                
                // Log statistics periodically
                if (debugMode && Time.frameCount % 300 == 0) // Every 10 seconds at 30 FPS
                {
                    Debug.Log($"[UnifiedControlSystem] Stats - Points: {totalPointsProcessed}, " +
                             $"RGB: {totalRGBFrames}, Depth: {totalDepthFrames}, " +
                             $"Motions: {totalMotionsExecuted}, FPS: {stats.currentFPS:F1}");
                }
            }
        }

        private void UpdateSystemState(SystemState newState)
        {
            if (currentState != newState)
            {
                currentState = newState;
                OnSystemStateChanged?.Invoke(newState);
                
                if (debugMode)
                {
                    Debug.Log($"[UnifiedControlSystem] State changed to: {newState}");
                }
            }
        }
        #endregion

        #region Public API
        public SystemState GetSystemState() => currentState;
        public bool IsConnected() => isConnected;
        public bool IsRecording() => isRecording;
        public bool IsPlaying() => isPlaying;
        
        public SystemStatistics GetStatistics()
        {
            return new SystemStatistics
            {
                systemUptime = systemUptime,
                totalPointsProcessed = totalPointsProcessed,
                totalRGBFrames = totalRGBFrames,
                totalDepthFrames = totalDepthFrames,
                totalMotionsExecuted = totalMotionsExecuted,
                currentFPS = 1f / Time.deltaTime,
                memoryUsage = GC.GetTotalMemory(false) / (1024f * 1024f),
                isConnected = isConnected,
                currentState = currentState
            };
        }
        #endregion

        #region Data Structures
        public enum SystemState
        {
            Initializing,
            Ready,
            Connected,
            Disconnected,
            Recording,
            Playing,
            Executing,
            Paused,
            EmergencyStop,
            Error,
            Shutdown
        }

        [Serializable]
        public class SystemStatistics
        {
            public float systemUptime;
            public int totalPointsProcessed;
            public int totalRGBFrames;
            public int totalDepthFrames;
            public int totalMotionsExecuted;
            public float currentFPS;
            public float memoryUsage;
            public bool isConnected;
            public SystemState currentState;
        }

        // Teaching system components (placeholder)
        private class TeachingRecorder : MonoBehaviour
        {
            public void StartRecording() { }
            public void StopRecording() { }
        }

        private class TeachingPlayback : MonoBehaviour
        {
            public void StartPlayback() { }
            public void StopPlayback() { }
        }
        #endregion
    }
}