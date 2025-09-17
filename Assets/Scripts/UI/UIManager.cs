using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SmartTeaching.Communication;
using SmartTeaching.Core;
using SmartTeaching.Visualization;

namespace SmartTeaching.UI
{
    /// <summary>
    /// 메인 UI 관리자 - 모든 UI 패널과 상태 표시를 관리
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        #region UI References
        [Header("Main Panels")]
        [SerializeField] private GameObject connectionPanel;
        [SerializeField] private GameObject controlPanel;
        [SerializeField] private GameObject visualizationPanel;
        [SerializeField] private GameObject statusPanel;
        [SerializeField] private GameObject settingsPanel;
        
        [Header("Connection UI")]
        [SerializeField] private TMP_InputField ipAddressInput;
        [SerializeField] private TMP_InputField portInput;
        [SerializeField] private Button connectButton;
        [SerializeField] private TextMeshProUGUI connectionStatusText;
        [SerializeField] private Image connectionIndicator;
        
        [Header("Robot Status Display")]
        [SerializeField] private TextMeshProUGUI robotStateText;
        [SerializeField] private TextMeshProUGUI positionText;
        [SerializeField] private TextMeshProUGUI rotationText;
        [SerializeField] private TextMeshProUGUI[] jointAngleTexts;
        [SerializeField] private Slider[] jointSliders;
        [SerializeField] private TextMeshProUGUI speedText;
        [SerializeField] private TextMeshProUGUI modeText;
        
        [Header("Point Cloud Display")]
        [SerializeField] private TextMeshProUGUI pointCountText;
        [SerializeField] private TextMeshProUGUI fpsText;
        [SerializeField] private TextMeshProUGUI dataRateText;
        [SerializeField] private Toggle pointCloudToggle;
        [SerializeField] private Slider pointSizeSlider;
        [SerializeField] private Dropdown colorModeDropdown;
        
        [Header("Control Buttons")]
        [SerializeField] private Button homeButton;
        [SerializeField] private Button stopButton;
        [SerializeField] private Button emergencyStopButton;
        [SerializeField] private Button resetButton;
        [SerializeField] private Toggle manualModeToggle;
        [SerializeField] private Toggle autoModeToggle;
        
        [Header("Motion Control")]
        [SerializeField] private Slider speedSlider;
        [SerializeField] private TextMeshProUGUI speedValueText;
        [SerializeField] private Button executeMotionButton;
        [SerializeField] private Button clearWaypointsButton;
        [SerializeField] private TextMeshProUGUI waypointCountText;
        
        [Header("Visualization Settings")]
        [SerializeField] private Toggle showRobotModelToggle;
        [SerializeField] private Toggle showWorkspaceToggle;
        [SerializeField] private Toggle showPathToggle;
        [SerializeField] private Toggle showGridToggle;
        [SerializeField] private Dropdown renderModeDropdown;
        
        [Header("Performance Monitoring")]
        [SerializeField] private TextMeshProUGUI memoryUsageText;
        [SerializeField] private TextMeshProUGUI cpuUsageText;
        [SerializeField] private TextMeshProUGUI latencyText;
        #endregion
        
        #region Private Fields
        // Manager references
        private ROS2Bridge ros2Bridge;
        private PointCloudManager pointCloudManager;
        private RobotControlManager robotControlManager;
        private PointCloudRenderer pointCloudRenderer;
        
        // State tracking
        private bool isConnected = false;
        private float frameRate = 0f;
        private float dataRate = 0f;
        private float updateInterval = 0.5f;
        private float lastUpdateTime = 0f;
        
        // FPS calculation
        private int frameCount = 0;
        private float deltaTime = 0f;
        
        // Colors for status indicators
        private readonly Color connectedColor = new Color(0.2f, 0.8f, 0.2f);
        private readonly Color disconnectedColor = new Color(0.8f, 0.2f, 0.2f);
        private readonly Color warningColor = new Color(0.8f, 0.8f, 0.2f);
        #endregion
        
        #region Unity Lifecycle
        private void Awake()
        {
            // Find manager components
            ros2Bridge = FindFirstObjectByType<ROS2Bridge>();
            pointCloudManager = FindFirstObjectByType<PointCloudManager>();
            robotControlManager = FindFirstObjectByType<RobotControlManager>();
            pointCloudRenderer = FindFirstObjectByType<PointCloudRenderer>();
            
            InitializeUI();
        }
        
        private void Start()
        {
            SetupEventHandlers();
            LoadSettings();
            UpdateUIState();
        }
        
        private void Update()
        {
            // Calculate FPS
            deltaTime += Time.unscaledDeltaTime;
            frameCount++;
            
            if (Time.time - lastUpdateTime >= updateInterval)
            {
                UpdatePerformanceMetrics();
                UpdateRobotStatus();
                lastUpdateTime = Time.time;
            }
        }
        
        private void OnDestroy()
        {
            SaveSettings();
            RemoveEventHandlers();
        }
        #endregion
        
        #region Initialization
        private void InitializeUI()
        {
            // Set default values
            ipAddressInput.text = "127.0.0.1";
            portInput.text = "10000";
            
            // Initialize dropdowns
            InitializeColorModeDropdown();
            InitializeRenderModeDropdown();
            
            // Set default slider values
            speedSlider.value = 100f;
            pointSizeSlider.value = 2f;
            
            // Initialize joint sliders
            if (jointSliders != null)
            {
                for (int i = 0; i < jointSliders.Length; i++)
                {
                    int jointIndex = i; // Capture for closure
                    jointSliders[i].onValueChanged.AddListener((value) => OnJointSliderChanged(jointIndex, value));
                }
            }
            
            // Set emergency stop button color
            if (emergencyStopButton != null)
            {
                var colors = emergencyStopButton.colors;
                colors.normalColor = Color.red;
                emergencyStopButton.colors = colors;
            }
        }
        
        private void InitializeColorModeDropdown()
        {
            if (colorModeDropdown == null) return;
            
            colorModeDropdown.ClearOptions();
            var options = new List<string> { "RGB", "Depth", "Height", "Normal", "Uniform" };
            colorModeDropdown.AddOptions(options);
            colorModeDropdown.value = 0;
        }
        
        private void InitializeRenderModeDropdown()
        {
            if (renderModeDropdown == null) return;
            
            renderModeDropdown.ClearOptions();
            var options = new List<string> { "Points", "Mesh", "Voxels", "Billboards" };
            renderModeDropdown.AddOptions(options);
            renderModeDropdown.value = 0;
        }
        #endregion
        
        #region Event Handlers Setup
        private void SetupEventHandlers()
        {
            // Connection events
            if (connectButton != null)
                connectButton.onClick.AddListener(OnConnectButtonClicked);
            
            if (ros2Bridge != null)
            {
                ros2Bridge.OnConnectionStatusChanged += OnConnectionStatusChanged;
            }
            
            // Robot control events
            if (robotControlManager != null)
            {
                robotControlManager.OnRobotStateChanged += OnRobotStateChanged;
                robotControlManager.OnMotionStateChanged += OnMotionStateChanged;
                robotControlManager.OnErrorOccurred += OnErrorOccurred;
            }
            
            // Point cloud events
            if (pointCloudManager != null)
            {
                pointCloudManager.OnPointCountChanged += OnPointCountChanged;
            }
            
            // UI control events
            SetupControlButtonHandlers();
            SetupToggleHandlers();
            SetupSliderHandlers();
            SetupDropdownHandlers();
        }
        
        private void SetupControlButtonHandlers()
        {
            if (homeButton != null)
                homeButton.onClick.AddListener(OnHomeButtonClicked);
            
            if (stopButton != null)
                stopButton.onClick.AddListener(OnStopButtonClicked);
            
            if (emergencyStopButton != null)
                emergencyStopButton.onClick.AddListener(OnEmergencyStopButtonClicked);
            
            if (resetButton != null)
                resetButton.onClick.AddListener(OnResetButtonClicked);
            
            if (executeMotionButton != null)
                executeMotionButton.onClick.AddListener(OnExecuteMotionButtonClicked);
            
            if (clearWaypointsButton != null)
                clearWaypointsButton.onClick.AddListener(OnClearWaypointsButtonClicked);
        }
        
        private void SetupToggleHandlers()
        {
            if (pointCloudToggle != null)
                pointCloudToggle.onValueChanged.AddListener(OnPointCloudToggleChanged);
            
            if (manualModeToggle != null)
                manualModeToggle.onValueChanged.AddListener(OnManualModeToggleChanged);
            
            if (autoModeToggle != null)
                autoModeToggle.onValueChanged.AddListener(OnAutoModeToggleChanged);
            
            if (showRobotModelToggle != null)
                showRobotModelToggle.onValueChanged.AddListener(OnShowRobotModelToggleChanged);
            
            if (showWorkspaceToggle != null)
                showWorkspaceToggle.onValueChanged.AddListener(OnShowWorkspaceToggleChanged);
            
            if (showPathToggle != null)
                showPathToggle.onValueChanged.AddListener(OnShowPathToggleChanged);
            
            if (showGridToggle != null)
                showGridToggle.onValueChanged.AddListener(OnShowGridToggleChanged);
        }
        
        private void SetupSliderHandlers()
        {
            if (speedSlider != null)
            {
                speedSlider.onValueChanged.AddListener(OnSpeedSliderChanged);
                OnSpeedSliderChanged(speedSlider.value); // Initialize display
            }
            
            if (pointSizeSlider != null)
            {
                pointSizeSlider.onValueChanged.AddListener(OnPointSizeSliderChanged);
            }
        }
        
        private void SetupDropdownHandlers()
        {
            if (colorModeDropdown != null)
                colorModeDropdown.onValueChanged.AddListener(OnColorModeChanged);
            
            if (renderModeDropdown != null)
                renderModeDropdown.onValueChanged.AddListener(OnRenderModeChanged);
        }
        
        private void RemoveEventHandlers()
        {
            if (ros2Bridge != null)
            {
                ros2Bridge.OnConnectionStatusChanged -= OnConnectionStatusChanged;
            }
            
            if (robotControlManager != null)
            {
                robotControlManager.OnRobotStateChanged -= OnRobotStateChanged;
                robotControlManager.OnMotionStateChanged -= OnMotionStateChanged;
                robotControlManager.OnErrorOccurred -= OnErrorOccurred;
            }
            
            if (pointCloudManager != null)
            {
                pointCloudManager.OnPointCountChanged -= OnPointCountChanged;
            }
        }
        #endregion
        
        #region Connection Management
        private void OnConnectButtonClicked()
        {
            if (ros2Bridge == null) return;
            
            if (!isConnected)
            {
                string ip = ipAddressInput.text;
                int port;
                
                if (int.TryParse(portInput.text, out port))
                {
                    ros2Bridge.UpdateConnectionSettings(ip, port);
                    SetConnectionStatus("Connecting...", warningColor);
                }
                else
                {
                    ShowError("Invalid port number");
                }
            }
            else
            {
                ros2Bridge.Disconnect();
                SetConnectionStatus("Disconnecting...", warningColor);
            }
        }
        
        private void OnConnectionStatusChanged(bool connected)
        {
            isConnected = connected;
            
            if (connected)
            {
                SetConnectionStatus("Connected", connectedColor);
                connectButton.GetComponentInChildren<TextMeshProUGUI>().text = "Disconnect";
                EnableControlPanels(true);
            }
            else
            {
                SetConnectionStatus("Disconnected", disconnectedColor);
                connectButton.GetComponentInChildren<TextMeshProUGUI>().text = "Connect";
                EnableControlPanels(false);
            }
        }
        
        private void SetConnectionStatus(string status, Color color)
        {
            if (connectionStatusText != null)
                connectionStatusText.text = status;
            
            if (connectionIndicator != null)
                connectionIndicator.color = color;
        }
        
        private void EnableControlPanels(bool enabled)
        {
            if (controlPanel != null)
                controlPanel.SetActive(enabled);
            
            if (visualizationPanel != null)
                visualizationPanel.SetActive(enabled);
        }
        #endregion
        
        #region Robot Status Updates
        private void UpdateRobotStatus()
        {
            if (robotControlManager == null || !isConnected) return;
            
            var state = robotControlManager.GetCurrentState();
            
            // Update position display
            if (positionText != null)
            {
                var pos = state.position;
                positionText.text = $"X: {pos.x:F1} Y: {pos.y:F1} Z: {pos.z:F1} mm";
            }
            
            // Update rotation display
            if (rotationText != null)
            {
                var euler = state.rotation.eulerAngles;
                rotationText.text = $"R: {euler.x:F1}° P: {euler.y:F1}° Y: {euler.z:F1}°";
            }
            
            // Update joint angles
            if (state.jointAngles != null && jointAngleTexts != null)
            {
                for (int i = 0; i < Mathf.Min(state.jointAngles.Length, jointAngleTexts.Length); i++)
                {
                    if (jointAngleTexts[i] != null)
                    {
                        jointAngleTexts[i].text = $"J{i + 1}: {state.jointAngles[i]:F1}°";
                    }
                }
            }
            
            // Update robot state text
            if (robotStateText != null)
            {
                string stateStr = state.isMoving ? "Moving" : "Idle";
                if (state.isInError) stateStr = "Error";
                robotStateText.text = $"State: {stateStr}";
                robotStateText.color = state.isInError ? disconnectedColor : 
                                      state.isMoving ? warningColor : connectedColor;
            }
            
            // Update mode display
            if (modeText != null)
            {
                modeText.text = $"Mode: {state.currentMode}";
            }
        }
        
        private void OnRobotStateChanged(RobotState state)
        {
            // Immediate UI updates for critical state changes
            if (state.isInError)
            {
                ShowError("Robot in error state");
            }
        }
        
        private void OnMotionStateChanged(bool isMoving)
        {
            if (stopButton != null)
                stopButton.interactable = isMoving;
            
            if (executeMotionButton != null)
                executeMotionButton.interactable = !isMoving;
        }
        
        private void OnErrorOccurred(string error)
        {
            ShowError(error);
        }
        #endregion
        
        #region Point Cloud Updates
        private void OnPointCountChanged(int count)
        {
            if (pointCountText != null)
            {
                pointCountText.text = $"Points: {count:N0}";
            }
        }
        
        private void OnPointCloudToggleChanged(bool enabled)
        {
            if (pointCloudRenderer != null)
                pointCloudRenderer.enabled = enabled;
        }
        
        private void OnPointSizeSliderChanged(float value)
        {
            if (pointCloudRenderer != null)
                pointCloudRenderer.SetPointSize(value);
        }
        
        private void OnColorModeChanged(int modeIndex)
        {
            if (pointCloudRenderer != null)
            {
                pointCloudRenderer.SetColorMode((PointCloudRenderer.ColorMode)modeIndex);
            }
        }
        
        private void OnRenderModeChanged(int modeIndex)
        {
            if (pointCloudRenderer != null)
            {
                pointCloudRenderer.SetRenderMode((PointCloudRenderer.RenderMode)modeIndex);
            }
        }
        #endregion
        
        #region Control Button Handlers
        private void OnHomeButtonClicked()
        {
            if (robotControlManager != null)
            {
                // Move to home position
                Vector3 homePosition = new Vector3(0, 500, 500);
                Quaternion homeRotation = Quaternion.identity;
                robotControlManager.MoveToPosition(homePosition, homeRotation);
            }
        }
        
        private void OnStopButtonClicked()
        {
            if (robotControlManager != null)
            {
                robotControlManager.StopMotion();
            }
        }
        
        private void OnEmergencyStopButtonClicked()
        {
            if (robotControlManager != null)
            {
                robotControlManager.EmergencyStop();
                ShowError("EMERGENCY STOP ACTIVATED");
            }
        }
        
        private void OnResetButtonClicked()
        {
            if (robotControlManager != null)
            {
                robotControlManager.ResetEmergencyStop();
                ShowMessage("System reset");
            }
        }
        
        private void OnExecuteMotionButtonClicked()
        {
            // Execute waypoint motion (implementation depends on waypoint system)
            ShowMessage("Executing motion path");
        }
        
        private void OnClearWaypointsButtonClicked()
        {
            // Clear waypoint list
            if (waypointCountText != null)
                waypointCountText.text = "Waypoints: 0";
            
            ShowMessage("Waypoints cleared");
        }
        #endregion
        
        #region Mode and Speed Controls
        private void OnManualModeToggleChanged(bool isOn)
        {
            if (isOn && autoModeToggle != null)
            {
                autoModeToggle.isOn = false;
            }
        }
        
        private void OnAutoModeToggleChanged(bool isOn)
        {
            if (isOn && manualModeToggle != null)
            {
                manualModeToggle.isOn = false;
            }
        }
        
        private void OnSpeedSliderChanged(float value)
        {
            if (speedValueText != null)
            {
                speedValueText.text = $"{value:F0} mm/s";
            }
            
            if (robotControlManager != null)
            {
                robotControlManager.SetMaxSpeeds(value, value * 0.5f);
            }
        }
        
        private void OnJointSliderChanged(int jointIndex, float value)
        {
            // Manual joint control (if enabled)
            Debug.Log($"Joint {jointIndex + 1} set to {value}°");
        }
        #endregion
        
        #region Visualization Controls
        private void OnShowRobotModelToggleChanged(bool isOn)
        {
            // Toggle robot model visibility
            GameObject robotModel = GameObject.Find("RobotModel");
            if (robotModel != null)
                robotModel.SetActive(isOn);
        }
        
        private void OnShowWorkspaceToggleChanged(bool isOn)
        {
            // Toggle workspace visualization
            GameObject workspace = GameObject.Find("WorkspaceVisualization");
            if (workspace != null)
                workspace.SetActive(isOn);
        }
        
        private void OnShowPathToggleChanged(bool isOn)
        {
            // Toggle path visualization
            GameObject path = GameObject.Find("MotionPath");
            if (path != null)
                path.SetActive(isOn);
        }
        
        private void OnShowGridToggleChanged(bool isOn)
        {
            // Toggle grid display
            GameObject grid = GameObject.Find("Grid");
            if (grid != null)
                grid.SetActive(isOn);
        }
        #endregion
        
        #region Performance Monitoring
        private void UpdatePerformanceMetrics()
        {
            // Calculate FPS
            frameRate = frameCount / deltaTime;
            frameCount = 0;
            deltaTime = 0f;
            
            if (fpsText != null)
                fpsText.text = $"FPS: {frameRate:F1}";
            
            // Memory usage
            float memoryMB = System.GC.GetTotalMemory(false) / (1024f * 1024f);
            if (memoryUsageText != null)
                memoryUsageText.text = $"Memory: {memoryMB:F1} MB";
            
            // Data rate (approximate)
            if (dataRateText != null)
                dataRateText.text = $"Data: {dataRate:F1} MB/s";
            
            // Update latency (if available)
            if (latencyText != null)
                latencyText.text = $"Latency: -- ms";
        }
        #endregion
        
        #region Settings Management
        private void LoadSettings()
        {
            // Load saved settings from PlayerPrefs
            string savedIP = PlayerPrefs.GetString("ROS_IP", "127.0.0.1");
            int savedPort = PlayerPrefs.GetInt("ROS_PORT", 10000);
            
            if (ipAddressInput != null)
                ipAddressInput.text = savedIP;
            
            if (portInput != null)
                portInput.text = savedPort.ToString();
            
            // Load visualization settings
            bool showRobot = PlayerPrefs.GetInt("SHOW_ROBOT", 1) == 1;
            if (showRobotModelToggle != null)
                showRobotModelToggle.isOn = showRobot;
            
            float pointSize = PlayerPrefs.GetFloat("POINT_SIZE", 2f);
            if (pointSizeSlider != null)
                pointSizeSlider.value = pointSize;
        }
        
        private void SaveSettings()
        {
            // Save settings to PlayerPrefs
            if (ipAddressInput != null)
                PlayerPrefs.SetString("ROS_IP", ipAddressInput.text);
            
            if (portInput != null && int.TryParse(portInput.text, out int port))
                PlayerPrefs.SetInt("ROS_PORT", port);
            
            if (showRobotModelToggle != null)
                PlayerPrefs.SetInt("SHOW_ROBOT", showRobotModelToggle.isOn ? 1 : 0);
            
            if (pointSizeSlider != null)
                PlayerPrefs.SetFloat("POINT_SIZE", pointSizeSlider.value);
            
            PlayerPrefs.Save();
        }
        #endregion
        
        #region UI State Management
        private void UpdateUIState()
        {
            // Update UI based on connection state
            bool connected = isConnected;
            
            // Enable/disable controls based on connection
            if (homeButton != null)
                homeButton.interactable = connected;
            
            if (stopButton != null)
                stopButton.interactable = connected && robotControlManager?.IsMoving == true;
            
            if (executeMotionButton != null)
                executeMotionButton.interactable = connected && robotControlManager?.IsMoving == false;
            
            // Update panel visibility
            if (controlPanel != null)
                controlPanel.SetActive(connected);
        }
        
        private void ShowError(string message)
        {
            Debug.LogError($"[UI] {message}");
            // Could also show in UI notification system
        }
        
        private void ShowMessage(string message)
        {
            Debug.Log($"[UI] {message}");
            // Could also show in UI notification system
        }
        #endregion
        
        #region Public API
        public void SetConnectionInfo(string ip, int port)
        {
            if (ipAddressInput != null)
                ipAddressInput.text = ip;
            
            if (portInput != null)
                portInput.text = port.ToString();
        }
        
        public void ToggleSettingsPanel()
        {
            if (settingsPanel != null)
                settingsPanel.SetActive(!settingsPanel.activeSelf);
        }
        
        public float GetCurrentSpeed()
        {
            return speedSlider != null ? speedSlider.value : 100f;
        }
        
        public bool IsManualMode()
        {
            return manualModeToggle != null ? manualModeToggle.isOn : true;
        }
        #endregion
    }
}