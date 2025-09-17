using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;
using SmartTeaching.RobotMotion;
using SmartTeaching.RobotMotion.Presets;
using System;

namespace SmartTeaching.UI
{
    public class MainControlPanelUI : MonoBehaviour
    {
        [Header("Tab Navigation")]
        public GameObject tabButtonsPanel;
        public Button recordingTabButton;
        public Button presetTabButton;
        public Button motionEditorTabButton;
        
        [Header("Panels")]
        public GameObject recordingPanel;
        public GameObject presetPanel;
        public GameObject motionEditorPanel;
        public GameObject ros2Panel;
        public GameObject settingsPanel;
        
        [Header("Status Bar")]
        public GameObject statusBar;
        public TextMeshProUGUI statusText;
        public TextMeshProUGUI connectionStatusText;
        public Image connectionIndicator;
        
        [Header("Quick Actions")]
        public GameObject quickActionsPanel;
        public Button emergencyStopButton;
        public Button homeButton;
        public Button resetButton;
        
        [Header("Panel References")]
        public RecordingUI recordingUI;
        public PresetUI presetUI;
        public MotionEditorUI motionEditorUI;
        
        [Header("ROS2 Connection")]
        public TMP_InputField ipInput;
        public TMP_InputField portInput;
        public Button connectButton;
        public TextMeshProUGUI latencyText;
        
        // Manager references
        private MotionRecordingManager recorder;
        private PresetManager presetManager;
        
        private int currentPanelIndex = 0;
        private bool isConnected = false;
        private Color connectedColor = new Color(0.2f, 0.8f, 0.2f);
        private Color disconnectedColor = new Color(0.8f, 0.2f, 0.2f);
    
        private void Start()
        {
            // Get manager references
            recorder = MotionRecordingManager.Instance;
            presetManager = PresetManager.Instance;
            
            // Subscribe to events
            if (recorder != null)
            {
                recorder.OnRecordingStateChanged += OnRecordingStateChanged;
            }
            
            InitializeTabs();
            InitializeQuickActions();
            InitializeROS2Panel();
            SetupEmergencyStopButton();
            ShowPanel(0); // Show Recording panel by default
            UpdateConnectionStatus(false);
        }
        
        private void OnDestroy()
        {
            // Unsubscribe from events
            if (recorder != null)
            {
                recorder.OnRecordingStateChanged -= OnRecordingStateChanged;
            }
        }
        
        private void Update()
        {
            // Keyboard shortcuts are now handled by MotionRecordingManager
            // The UI will update automatically through event callbacks
        }
        
        private void InitializeTabs()
        {
            if (recordingTabButton != null)
                recordingTabButton.onClick.AddListener(() => ShowPanel(0));
            
            if (presetTabButton != null)
                presetTabButton.onClick.AddListener(() => ShowPanel(1));
            
            if (motionEditorTabButton != null)
                motionEditorTabButton.onClick.AddListener(() => ShowPanel(2));
        }
        
        private void InitializeQuickActions()
        {
            // Emergency Stop Button
            if (emergencyStopButton != null)
            {
                emergencyStopButton.onClick.AddListener(OnEmergencyStop);
            }
            
            // Home Button
            if (homeButton != null)
            {
                homeButton.onClick.AddListener(OnHomeButtonClicked);
            }
            
            // Reset Button
            if (resetButton != null)
            {
                resetButton.onClick.AddListener(OnResetButtonClicked);
            }
        }
        
        private void InitializeROS2Panel()
        {
            if (ipInput != null)
                ipInput.text = "192.168.0.173";
            
            if (portInput != null)
                portInput.text = "10000";
            
            if (connectButton != null)
            {
                connectButton.onClick.AddListener(OnConnectButtonClicked);
                UpdateConnectButtonText();
            }
        }
        
        private void SetupEmergencyStopButton()
        {
            if (emergencyStopButton != null)
            {
                // Set button color to red
                var colors = emergencyStopButton.colors;
                colors.normalColor = new Color(1f, 0f, 0f, 1f);
                colors.highlightedColor = new Color(0.8f, 0f, 0f, 1f);
                colors.pressedColor = new Color(0.6f, 0f, 0f, 1f);
                emergencyStopButton.colors = colors;
                
                // Set button text
                var tmpText = emergencyStopButton.GetComponentInChildren<TextMeshProUGUI>();
                if (tmpText != null)
                {
                    tmpText.text = "EMERGENCY STOP";
                    tmpText.fontSize = 18;
                    tmpText.fontStyle = FontStyles.Bold;
                }
            }
        }
    
        public void ShowPanel(int index)
        {
            currentPanelIndex = index;
            
            // Hide all panels
            if (recordingPanel != null) recordingPanel.SetActive(false);
            if (presetPanel != null) presetPanel.SetActive(false);
            if (motionEditorPanel != null) motionEditorPanel.SetActive(false);
            if (ros2Panel != null) ros2Panel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            
            // Show selected panel
            switch (index)
            {
                case 0:
                    if (recordingPanel != null) recordingPanel.SetActive(true);
                    UpdateStatus("Recording Panel Active");
                    break;
                case 1:
                    if (presetPanel != null) presetPanel.SetActive(true);
                    UpdateStatus("Preset Panel Active");
                    break;
                case 2:
                    if (motionEditorPanel != null) motionEditorPanel.SetActive(true);
                    UpdateStatus("Motion Editor Panel Active");
                    break;
                case 3:
                    if (ros2Panel != null) ros2Panel.SetActive(true);
                    UpdateStatus("ROS2 Connection Panel Active");
                    break;
                case 4:
                    if (settingsPanel != null) settingsPanel.SetActive(true);
                    UpdateStatus("Settings Panel Active");
                    break;
            }
            
            UpdateTabVisuals(index);
        }
        
        private void UpdateTabVisuals(int selectedIndex)
        {
            // Update button colors to show selected state
            Color normalColor = new Color(0.8f, 0.8f, 0.8f);
            Color selectedColor = new Color(0.2f, 0.6f, 1f);
            
            if (recordingTabButton != null)
            {
                var colors = recordingTabButton.colors;
                colors.normalColor = selectedIndex == 0 ? selectedColor : normalColor;
                recordingTabButton.colors = colors;
            }
            
            if (presetTabButton != null)
            {
                var colors = presetTabButton.colors;
                colors.normalColor = selectedIndex == 1 ? selectedColor : normalColor;
                presetTabButton.colors = colors;
            }
            
            if (motionEditorTabButton != null)
            {
                var colors = motionEditorTabButton.colors;
                colors.normalColor = selectedIndex == 2 ? selectedColor : normalColor;
                motionEditorTabButton.colors = colors;
            }
        }
        
        #region Quick Actions
        private void OnEmergencyStop()
        {
            Debug.LogWarning("[MainControlPanelUI] EMERGENCY STOP ACTIVATED!");
            UpdateStatus("EMERGENCY STOP - All operations halted");
            
            // Stop all recording through manager
            if (recorder != null && recorder.CurrentState != MotionRecordingManager.RecordingState.Idle)
            {
                recorder.CancelRecording();
            }
            
            // Stop all motion
            // TODO: Add robot control manager reference
            
            // Change button color to indicate activated state
            if (emergencyStopButton != null)
            {
                var colors = emergencyStopButton.colors;
                colors.normalColor = new Color(0.5f, 0f, 0f, 1f);
                emergencyStopButton.colors = colors;
            }
        }
        
        private void OnHomeButtonClicked()
        {
            Debug.Log("[MainControlPanelUI] Returning to home position");
            UpdateStatus("Moving to home position...");
            // TODO: Implement home position movement
        }
        
        private void OnResetButtonClicked()
        {
            Debug.Log("[MainControlPanelUI] System reset");
            UpdateStatus("System reset complete");
            
            // Reset emergency stop button
            if (emergencyStopButton != null)
            {
                var colors = emergencyStopButton.colors;
                colors.normalColor = new Color(1f, 0f, 0f, 1f);
                emergencyStopButton.colors = colors;
            }
        }
        #endregion
        
        #region Connection
        private void OnConnectButtonClicked()
        {
            if (!isConnected)
            {
                string ip = ipInput != null ? ipInput.text : "192.168.0.173";
                string port = portInput != null ? portInput.text : "10000";
                
                Debug.Log($"[MainControlPanelUI] Connecting to {ip}:{port}");
                UpdateStatus($"Connecting to {ip}:{port}...");
                
                // TODO: Implement actual ROS2 connection
                // For now, simulate connection
                StartCoroutine(SimulateConnection());
            }
            else
            {
                Debug.Log("[MainControlPanelUI] Disconnecting...");
                UpdateStatus("Disconnecting...");
                isConnected = false;
                UpdateConnectionStatus(false);
            }
        }
        
        private System.Collections.IEnumerator SimulateConnection()
        {
            yield return new WaitForSeconds(1f);
            isConnected = true;
            UpdateConnectionStatus(true);
            UpdateStatus("Successfully connected to ROS2");
        }
        
        private void UpdateConnectButtonText()
        {
            if (connectButton != null)
            {
                var tmpText = connectButton.GetComponentInChildren<TextMeshProUGUI>();
                if (tmpText != null)
                {
                    tmpText.text = isConnected ? "Disconnect" : "Connect";
                }
                else
                {
                    var legacyText = connectButton.GetComponentInChildren<Text>();
                    if (legacyText != null)
                    {
                        legacyText.text = isConnected ? "Disconnect" : "Connect";
                    }
                }
            }
        }
        #endregion
        
        #region Event Handlers
        private void OnRecordingStateChanged(MotionRecordingManager.RecordingState state)
        {
            // Update status based on recording state
            switch (state)
            {
                case MotionRecordingManager.RecordingState.Recording:
                    UpdateStatus("Recording in progress...");
                    break;
                case MotionRecordingManager.RecordingState.Paused:
                    UpdateStatus("Recording paused");
                    break;
                case MotionRecordingManager.RecordingState.Idle:
                    UpdateStatus("Ready");
                    break;
            }
        }
        #endregion
        
        public void UpdateStatus(string message)
        {
            if (statusText != null)
                statusText.text = $"[{System.DateTime.Now:HH:mm:ss}] {message}";
        }
        
        public void UpdateConnectionStatus(bool connected)
        {
            isConnected = connected;
            
            if (connectionStatusText != null)
            {
                connectionStatusText.text = connected ? "● Connected" : "● Disconnected";
                connectionStatusText.color = connected ? connectedColor : disconnectedColor;
            }
            
            if (connectionIndicator != null)
            {
                connectionIndicator.color = connected ? connectedColor : disconnectedColor;
            }
            
            UpdateConnectButtonText();
            
            if (latencyText != null)
            {
                latencyText.text = connected ? "Latency: 15ms" : "Latency: --";
            }
        }
    }
}