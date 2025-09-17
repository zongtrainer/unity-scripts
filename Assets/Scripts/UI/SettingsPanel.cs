using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.IO;
using SmartTeaching.Core;
using SmartTeaching.Communication;

namespace SmartTeaching.UI
{
    /// <summary>
    /// Settings Panel UI - Manages application settings and preferences
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        #region General Settings
        [Header("General Settings")]
        [SerializeField] private TMP_InputField applicationNameInput;
        [SerializeField] private Dropdown languageDropdown;
        [SerializeField] private Dropdown themeDropdown;
        [SerializeField] private Toggle autoSaveToggle;
        [SerializeField] private Slider autoSaveIntervalSlider;
        [SerializeField] private TextMeshProUGUI autoSaveIntervalText;
        [SerializeField] private Toggle startupAutoConnectToggle;
        #endregion

        #region Connection Settings
        [Header("Connection Settings")]
        [SerializeField] private TMP_InputField defaultIPInput;
        [SerializeField] private TMP_InputField defaultPortInput;
        [SerializeField] private Slider connectionTimeoutSlider;
        [SerializeField] private TextMeshProUGUI connectionTimeoutText;
        [SerializeField] private Slider heartbeatIntervalSlider;
        [SerializeField] private TextMeshProUGUI heartbeatIntervalText;
        [SerializeField] private Toggle autoReconnectToggle;
        [SerializeField] private Slider maxReconnectAttemptsSlider;
        [SerializeField] private TextMeshProUGUI maxReconnectAttemptsText;
        #endregion

        #region Recording Settings
        [Header("Recording Settings")]
        [SerializeField] private Slider defaultRecordingFPSSlider;
        [SerializeField] private TextMeshProUGUI defaultRecordingFPSText;
        [SerializeField] private Toggle keyframeReductionToggle;
        [SerializeField] private Slider keyframeThresholdSlider;
        [SerializeField] private TextMeshProUGUI keyframeThresholdText;
        [SerializeField] private TMP_InputField recordingPathInput;
        [SerializeField] private Button browseRecordingPathButton;
        [SerializeField] private Slider maxRecordingDurationSlider;
        [SerializeField] private TextMeshProUGUI maxRecordingDurationText;
        #endregion

        #region Performance Settings
        [Header("Performance Settings")]
        [SerializeField] private Dropdown qualityPresetDropdown;
        [SerializeField] private Slider targetFPSSlider;
        [SerializeField] private TextMeshProUGUI targetFPSText;
        [SerializeField] private Toggle vsyncToggle;
        [SerializeField] private Toggle multiThreadingToggle;
        [SerializeField] private Slider maxPointCloudPointsSlider;
        [SerializeField] private TextMeshProUGUI maxPointCloudPointsText;
        [SerializeField] private Toggle LODToggle;
        [SerializeField] private Toggle occlusionCullingToggle;
        #endregion

        #region UI Settings
        [Header("UI Settings")]
        [SerializeField] private Slider uiScaleSlider;
        [SerializeField] private TextMeshProUGUI uiScaleText;
        [SerializeField] private Toggle showTooltipsToggle;
        [SerializeField] private Slider tooltipDelaySlider;
        [SerializeField] private TextMeshProUGUI tooltipDelayText;
        [SerializeField] private Toggle showFPSToggle;
        [SerializeField] private Toggle showDebugInfoToggle;
        [SerializeField] private Toggle confirmDialogsToggle;
        #endregion

        #region Audio Settings
        [Header("Audio Settings")]
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private TextMeshProUGUI masterVolumeText;
        [SerializeField] private Slider effectsVolumeSlider;
        [SerializeField] private TextMeshProUGUI effectsVolumeText;
        [SerializeField] private Toggle audioEnabledToggle;
        [SerializeField] private Toggle alertSoundsToggle;
        #endregion

        #region Advanced Settings
        [Header("Advanced Settings")]
        [SerializeField] private Toggle developerModeToggle;
        [SerializeField] private Toggle consoleLoggingToggle;
        [SerializeField] private Dropdown logLevelDropdown;
        [SerializeField] private TMP_InputField logFilePathInput;
        [SerializeField] private Button browseLogPathButton;
        [SerializeField] private Toggle telemetryToggle;
        [SerializeField] private Toggle crashReportingToggle;
        #endregion

        #region Control Buttons
        [Header("Control Buttons")]
        [SerializeField] private Button saveSettingsButton;
        [SerializeField] private Button loadSettingsButton;
        [SerializeField] private Button resetToDefaultsButton;
        [SerializeField] private Button exportSettingsButton;
        [SerializeField] private Button importSettingsButton;
        [SerializeField] private Button clearCacheButton;
        #endregion

        #region Tabs
        [Header("Tab Navigation")]
        [SerializeField] private Button generalTabButton;
        [SerializeField] private Button connectionTabButton;
        [SerializeField] private Button recordingTabButton;
        [SerializeField] private Button performanceTabButton;
        [SerializeField] private Button uiTabButton;
        [SerializeField] private Button audioTabButton;
        [SerializeField] private Button advancedTabButton;
        
        [SerializeField] private GameObject generalPanel;
        [SerializeField] private GameObject connectionPanel;
        [SerializeField] private GameObject recordingPanel;
        [SerializeField] private GameObject performancePanel;
        [SerializeField] private GameObject uiPanel;
        [SerializeField] private GameObject audioPanel;
        [SerializeField] private GameObject advancedPanel;
        #endregion

        #region Private Fields
        private Settings currentSettings;
        private Settings defaultSettings;
        private int currentTabIndex = 0;
        
        // Colors for UI feedback
        private readonly Color activeTabColor = new Color(0.2f, 0.6f, 1f);
        private readonly Color inactiveTabColor = new Color(0.8f, 0.8f, 0.8f);
        #endregion

        #region Unity Lifecycle
        void Awake()
        {
            InitializeDefaultSettings();
            InitializeUI();
        }

        void Start()
        {
            SetupEventHandlers();
            LoadSettings();
            ShowTab(0); // Show general tab by default
        }

        void OnDestroy()
        {
            if (autoSaveToggle?.isOn ?? false)
            {
                SaveSettings();
            }
        }
        #endregion

        #region Initialization
        private void InitializeDefaultSettings()
        {
            defaultSettings = new Settings
            {
                // General
                applicationName = "Robot Motion System",
                language = "English",
                theme = "Dark",
                autoSave = true,
                autoSaveInterval = 60f,
                startupAutoConnect = false,
                
                // Connection
                defaultIP = "127.0.0.1",
                defaultPort = 10000,
                connectionTimeout = 5f,
                heartbeatInterval = 1f,
                autoReconnect = true,
                maxReconnectAttempts = 5,
                
                // Recording
                defaultRecordingFPS = 30,
                keyframeReduction = true,
                keyframeThreshold = 0.01f,
                recordingPath = Application.persistentDataPath,
                maxRecordingDuration = 300f,
                
                // Performance
                qualityPreset = 2, // High
                targetFPS = 60,
                vsync = true,
                multiThreading = true,
                maxPointCloudPoints = 100000,
                LOD = true,
                occlusionCulling = true,
                
                // UI
                uiScale = 1f,
                showTooltips = true,
                tooltipDelay = 0.5f,
                showFPS = false,
                showDebugInfo = false,
                confirmDialogs = true,
                
                // Audio
                masterVolume = 1f,
                effectsVolume = 0.8f,
                audioEnabled = true,
                alertSounds = true,
                
                // Advanced
                developerMode = false,
                consoleLogging = true,
                logLevel = 1, // Warning
                logFilePath = Application.persistentDataPath,
                telemetry = false,
                crashReporting = true
            };
            
            currentSettings = defaultSettings.Clone();
        }

        private void InitializeUI()
        {
            // Initialize dropdowns
            InitializeLanguageDropdown();
            InitializeThemeDropdown();
            InitializeQualityDropdown();
            InitializeLogLevelDropdown();
            
            // Set slider ranges
            SetupSliderRanges();
        }

        private void InitializeLanguageDropdown()
        {
            if (languageDropdown == null) return;
            
            languageDropdown.ClearOptions();
            var options = new List<string> { "English", "한국어", "日本語", "中文", "Español", "Français", "Deutsch" };
            languageDropdown.AddOptions(options);
        }

        private void InitializeThemeDropdown()
        {
            if (themeDropdown == null) return;
            
            themeDropdown.ClearOptions();
            var options = new List<string> { "Dark", "Light", "Auto" };
            themeDropdown.AddOptions(options);
        }

        private void InitializeQualityDropdown()
        {
            if (qualityPresetDropdown == null) return;
            
            qualityPresetDropdown.ClearOptions();
            var options = new List<string> { "Low", "Medium", "High", "Ultra" };
            qualityPresetDropdown.AddOptions(options);
        }

        private void InitializeLogLevelDropdown()
        {
            if (logLevelDropdown == null) return;
            
            logLevelDropdown.ClearOptions();
            var options = new List<string> { "Debug", "Info", "Warning", "Error", "Fatal" };
            logLevelDropdown.AddOptions(options);
        }

        private void SetupSliderRanges()
        {
            // General
            if (autoSaveIntervalSlider != null)
            {
                autoSaveIntervalSlider.minValue = 10f;
                autoSaveIntervalSlider.maxValue = 300f;
            }
            
            // Connection
            if (connectionTimeoutSlider != null)
            {
                connectionTimeoutSlider.minValue = 1f;
                connectionTimeoutSlider.maxValue = 30f;
            }
            
            if (heartbeatIntervalSlider != null)
            {
                heartbeatIntervalSlider.minValue = 0.5f;
                heartbeatIntervalSlider.maxValue = 10f;
            }
            
            if (maxReconnectAttemptsSlider != null)
            {
                maxReconnectAttemptsSlider.minValue = 1;
                maxReconnectAttemptsSlider.maxValue = 10;
            }
            
            // Recording
            if (defaultRecordingFPSSlider != null)
            {
                defaultRecordingFPSSlider.minValue = 1;
                defaultRecordingFPSSlider.maxValue = 120;
            }
            
            if (keyframeThresholdSlider != null)
            {
                keyframeThresholdSlider.minValue = 0.001f;
                keyframeThresholdSlider.maxValue = 0.1f;
            }
            
            if (maxRecordingDurationSlider != null)
            {
                maxRecordingDurationSlider.minValue = 10f;
                maxRecordingDurationSlider.maxValue = 3600f;
            }
            
            // Performance
            if (targetFPSSlider != null)
            {
                targetFPSSlider.minValue = 30;
                targetFPSSlider.maxValue = 144;
            }
            
            if (maxPointCloudPointsSlider != null)
            {
                maxPointCloudPointsSlider.minValue = 1000;
                maxPointCloudPointsSlider.maxValue = 1000000;
            }
            
            // UI
            if (uiScaleSlider != null)
            {
                uiScaleSlider.minValue = 0.5f;
                uiScaleSlider.maxValue = 2f;
            }
            
            if (tooltipDelaySlider != null)
            {
                tooltipDelaySlider.minValue = 0f;
                tooltipDelaySlider.maxValue = 2f;
            }
            
            // Audio
            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.minValue = 0f;
                masterVolumeSlider.maxValue = 1f;
            }
            
            if (effectsVolumeSlider != null)
            {
                effectsVolumeSlider.minValue = 0f;
                effectsVolumeSlider.maxValue = 1f;
            }
        }
        #endregion

        #region Event Handlers Setup
        private void SetupEventHandlers()
        {
            // Tab buttons
            if (generalTabButton != null)
                generalTabButton.onClick.AddListener(() => ShowTab(0));
            
            if (connectionTabButton != null)
                connectionTabButton.onClick.AddListener(() => ShowTab(1));
            
            if (recordingTabButton != null)
                recordingTabButton.onClick.AddListener(() => ShowTab(2));
            
            if (performanceTabButton != null)
                performanceTabButton.onClick.AddListener(() => ShowTab(3));
            
            if (uiTabButton != null)
                uiTabButton.onClick.AddListener(() => ShowTab(4));
            
            if (audioTabButton != null)
                audioTabButton.onClick.AddListener(() => ShowTab(5));
            
            if (advancedTabButton != null)
                advancedTabButton.onClick.AddListener(() => ShowTab(6));
            
            // Control buttons
            if (saveSettingsButton != null)
                saveSettingsButton.onClick.AddListener(SaveSettings);
            
            if (loadSettingsButton != null)
                loadSettingsButton.onClick.AddListener(LoadSettings);
            
            if (resetToDefaultsButton != null)
                resetToDefaultsButton.onClick.AddListener(ResetToDefaults);
            
            if (exportSettingsButton != null)
                exportSettingsButton.onClick.AddListener(ExportSettings);
            
            if (importSettingsButton != null)
                importSettingsButton.onClick.AddListener(ImportSettings);
            
            if (clearCacheButton != null)
                clearCacheButton.onClick.AddListener(ClearCache);
            
            // Browse buttons
            if (browseRecordingPathButton != null)
                browseRecordingPathButton.onClick.AddListener(BrowseRecordingPath);
            
            if (browseLogPathButton != null)
                browseLogPathButton.onClick.AddListener(BrowseLogPath);
            
            // Slider value change handlers
            SetupSliderHandlers();
        }

        private void SetupSliderHandlers()
        {
            // General
            if (autoSaveIntervalSlider != null)
                autoSaveIntervalSlider.onValueChanged.AddListener(value => 
                {
                    if (autoSaveIntervalText != null)
                        autoSaveIntervalText.text = $"{value:F0} seconds";
                    currentSettings.autoSaveInterval = value;
                });
            
            // Connection
            if (connectionTimeoutSlider != null)
                connectionTimeoutSlider.onValueChanged.AddListener(value => 
                {
                    if (connectionTimeoutText != null)
                        connectionTimeoutText.text = $"{value:F1} seconds";
                    currentSettings.connectionTimeout = value;
                });
            
            if (heartbeatIntervalSlider != null)
                heartbeatIntervalSlider.onValueChanged.AddListener(value => 
                {
                    if (heartbeatIntervalText != null)
                        heartbeatIntervalText.text = $"{value:F1} seconds";
                    currentSettings.heartbeatInterval = value;
                });
            
            if (maxReconnectAttemptsSlider != null)
                maxReconnectAttemptsSlider.onValueChanged.AddListener(value => 
                {
                    if (maxReconnectAttemptsText != null)
                        maxReconnectAttemptsText.text = $"{value:F0} attempts";
                    currentSettings.maxReconnectAttempts = (int)value;
                });
            
            // Recording
            if (defaultRecordingFPSSlider != null)
                defaultRecordingFPSSlider.onValueChanged.AddListener(value => 
                {
                    if (defaultRecordingFPSText != null)
                        defaultRecordingFPSText.text = $"{value:F0} FPS";
                    currentSettings.defaultRecordingFPS = (int)value;
                });
            
            if (keyframeThresholdSlider != null)
                keyframeThresholdSlider.onValueChanged.AddListener(value => 
                {
                    if (keyframeThresholdText != null)
                        keyframeThresholdText.text = value.ToString("F3");
                    currentSettings.keyframeThreshold = value;
                });
            
            if (maxRecordingDurationSlider != null)
                maxRecordingDurationSlider.onValueChanged.AddListener(value => 
                {
                    if (maxRecordingDurationText != null)
                    {
                        int minutes = (int)(value / 60);
                        int seconds = (int)(value % 60);
                        maxRecordingDurationText.text = $"{minutes}:{seconds:D2}";
                    }
                    currentSettings.maxRecordingDuration = value;
                });
            
            // Performance
            if (targetFPSSlider != null)
                targetFPSSlider.onValueChanged.AddListener(value => 
                {
                    if (targetFPSText != null)
                        targetFPSText.text = $"{value:F0} FPS";
                    currentSettings.targetFPS = (int)value;
                    Application.targetFrameRate = (int)value;
                });
            
            if (maxPointCloudPointsSlider != null)
                maxPointCloudPointsSlider.onValueChanged.AddListener(value => 
                {
                    if (maxPointCloudPointsText != null)
                        maxPointCloudPointsText.text = $"{value:N0}";
                    currentSettings.maxPointCloudPoints = (int)value;
                });
            
            // UI
            if (uiScaleSlider != null)
                uiScaleSlider.onValueChanged.AddListener(value => 
                {
                    if (uiScaleText != null)
                        uiScaleText.text = $"{value * 100:F0}%";
                    currentSettings.uiScale = value;
                });
            
            if (tooltipDelaySlider != null)
                tooltipDelaySlider.onValueChanged.AddListener(value => 
                {
                    if (tooltipDelayText != null)
                        tooltipDelayText.text = $"{value:F1} seconds";
                    currentSettings.tooltipDelay = value;
                });
            
            // Audio
            if (masterVolumeSlider != null)
                masterVolumeSlider.onValueChanged.AddListener(value => 
                {
                    if (masterVolumeText != null)
                        masterVolumeText.text = $"{value * 100:F0}%";
                    currentSettings.masterVolume = value;
                    AudioListener.volume = value;
                });
            
            if (effectsVolumeSlider != null)
                effectsVolumeSlider.onValueChanged.AddListener(value => 
                {
                    if (effectsVolumeText != null)
                        effectsVolumeText.text = $"{value * 100:F0}%";
                    currentSettings.effectsVolume = value;
                });
        }
        #endregion

        #region Tab Navigation
        private void ShowTab(int tabIndex)
        {
            currentTabIndex = tabIndex;
            
            // Hide all panels
            if (generalPanel != null) generalPanel.SetActive(false);
            if (connectionPanel != null) connectionPanel.SetActive(false);
            if (recordingPanel != null) recordingPanel.SetActive(false);
            if (performancePanel != null) performancePanel.SetActive(false);
            if (uiPanel != null) uiPanel.SetActive(false);
            if (audioPanel != null) audioPanel.SetActive(false);
            if (advancedPanel != null) advancedPanel.SetActive(false);
            
            // Show selected panel
            switch (tabIndex)
            {
                case 0:
                    if (generalPanel != null) generalPanel.SetActive(true);
                    break;
                case 1:
                    if (connectionPanel != null) connectionPanel.SetActive(true);
                    break;
                case 2:
                    if (recordingPanel != null) recordingPanel.SetActive(true);
                    break;
                case 3:
                    if (performancePanel != null) performancePanel.SetActive(true);
                    break;
                case 4:
                    if (uiPanel != null) uiPanel.SetActive(true);
                    break;
                case 5:
                    if (audioPanel != null) audioPanel.SetActive(true);
                    break;
                case 6:
                    if (advancedPanel != null) advancedPanel.SetActive(true);
                    break;
            }
            
            UpdateTabVisuals(tabIndex);
        }

        private void UpdateTabVisuals(int selectedIndex)
        {
            // Update button colors to show selected state
            Button[] tabButtons = { generalTabButton, connectionTabButton, recordingTabButton, 
                                   performanceTabButton, uiTabButton, audioTabButton, advancedTabButton };
            
            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] != null)
                {
                    var colors = tabButtons[i].colors;
                    colors.normalColor = i == selectedIndex ? activeTabColor : inactiveTabColor;
                    tabButtons[i].colors = colors;
                }
            }
        }
        #endregion

        #region Settings Management
        private void SaveSettings()
        {
            UpdateCurrentSettingsFromUI();
            
            string json = JsonUtility.ToJson(currentSettings, true);
            string path = Path.Combine(Application.persistentDataPath, "settings.json");
            File.WriteAllText(path, json);
            
            // Also save to PlayerPrefs for quick access
            SaveToPlayerPrefs();
            
            Debug.Log($"[SettingsPanel] Settings saved to {path}");
        }

        private void LoadSettings()
        {
            string path = Path.Combine(Application.persistentDataPath, "settings.json");
            
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                currentSettings = JsonUtility.FromJson<Settings>(json);
            }
            else
            {
                // Load from PlayerPrefs if file doesn't exist
                LoadFromPlayerPrefs();
            }
            
            ApplySettingsToUI();
            ApplySettingsToApplication();
        }

        private void ResetToDefaults()
        {
            currentSettings = defaultSettings.Clone();
            ApplySettingsToUI();
            ApplySettingsToApplication();
            
            Debug.Log("[SettingsPanel] Settings reset to defaults");
        }

        private void ExportSettings()
        {
            UpdateCurrentSettingsFromUI();
            
            string timestamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string fileName = $"Settings_Export_{timestamp}.json";
            string path = Path.Combine(Application.persistentDataPath, fileName);
            
            string json = JsonUtility.ToJson(currentSettings, true);
            File.WriteAllText(path, json);
            
            Debug.Log($"[SettingsPanel] Settings exported to {path}");
        }

        private void ImportSettings()
        {
            // In a real implementation, this would open a file browser
            // For now, we'll try to import from a known location
            string path = Path.Combine(Application.persistentDataPath, "Settings_Import.json");
            
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                currentSettings = JsonUtility.FromJson<Settings>(json);
                ApplySettingsToUI();
                ApplySettingsToApplication();
                
                Debug.Log($"[SettingsPanel] Settings imported from {path}");
            }
            else
            {
                Debug.LogWarning($"[SettingsPanel] Import file not found: {path}");
            }
        }

        private void ClearCache()
        {
            // Clear various caches
            Caching.ClearCache();
            PlayerPrefs.DeleteAll();
            
            // Clear any temporary files
            string tempPath = Path.Combine(Application.persistentDataPath, "temp");
            if (Directory.Exists(tempPath))
            {
                Directory.Delete(tempPath, true);
            }
            
            Debug.Log("[SettingsPanel] Cache cleared");
        }
        #endregion

        #region UI Updates
        private void UpdateCurrentSettingsFromUI()
        {
            // General
            if (applicationNameInput != null)
                currentSettings.applicationName = applicationNameInput.text;
            if (languageDropdown != null)
                currentSettings.language = languageDropdown.options[languageDropdown.value].text;
            if (themeDropdown != null)
                currentSettings.theme = themeDropdown.options[themeDropdown.value].text;
            if (autoSaveToggle != null)
                currentSettings.autoSave = autoSaveToggle.isOn;
            if (startupAutoConnectToggle != null)
                currentSettings.startupAutoConnect = startupAutoConnectToggle.isOn;
            
            // Connection
            if (defaultIPInput != null)
                currentSettings.defaultIP = defaultIPInput.text;
            if (defaultPortInput != null && int.TryParse(defaultPortInput.text, out int port))
                currentSettings.defaultPort = port;
            if (autoReconnectToggle != null)
                currentSettings.autoReconnect = autoReconnectToggle.isOn;
            
            // Recording
            if (keyframeReductionToggle != null)
                currentSettings.keyframeReduction = keyframeReductionToggle.isOn;
            if (recordingPathInput != null)
                currentSettings.recordingPath = recordingPathInput.text;
            
            // Performance
            if (qualityPresetDropdown != null)
                currentSettings.qualityPreset = qualityPresetDropdown.value;
            if (vsyncToggle != null)
                currentSettings.vsync = vsyncToggle.isOn;
            if (multiThreadingToggle != null)
                currentSettings.multiThreading = multiThreadingToggle.isOn;
            if (LODToggle != null)
                currentSettings.LOD = LODToggle.isOn;
            if (occlusionCullingToggle != null)
                currentSettings.occlusionCulling = occlusionCullingToggle.isOn;
            
            // UI
            if (showTooltipsToggle != null)
                currentSettings.showTooltips = showTooltipsToggle.isOn;
            if (showFPSToggle != null)
                currentSettings.showFPS = showFPSToggle.isOn;
            if (showDebugInfoToggle != null)
                currentSettings.showDebugInfo = showDebugInfoToggle.isOn;
            if (confirmDialogsToggle != null)
                currentSettings.confirmDialogs = confirmDialogsToggle.isOn;
            
            // Audio
            if (audioEnabledToggle != null)
                currentSettings.audioEnabled = audioEnabledToggle.isOn;
            if (alertSoundsToggle != null)
                currentSettings.alertSounds = alertSoundsToggle.isOn;
            
            // Advanced
            if (developerModeToggle != null)
                currentSettings.developerMode = developerModeToggle.isOn;
            if (consoleLoggingToggle != null)
                currentSettings.consoleLogging = consoleLoggingToggle.isOn;
            if (logLevelDropdown != null)
                currentSettings.logLevel = logLevelDropdown.value;
            if (logFilePathInput != null)
                currentSettings.logFilePath = logFilePathInput.text;
            if (telemetryToggle != null)
                currentSettings.telemetry = telemetryToggle.isOn;
            if (crashReportingToggle != null)
                currentSettings.crashReporting = crashReportingToggle.isOn;
        }

        private void ApplySettingsToUI()
        {
            // General
            if (applicationNameInput != null)
                applicationNameInput.text = currentSettings.applicationName;
            if (languageDropdown != null)
                languageDropdown.value = GetDropdownIndex(languageDropdown, currentSettings.language);
            if (themeDropdown != null)
                themeDropdown.value = GetDropdownIndex(themeDropdown, currentSettings.theme);
            if (autoSaveToggle != null)
                autoSaveToggle.isOn = currentSettings.autoSave;
            if (autoSaveIntervalSlider != null)
                autoSaveIntervalSlider.value = currentSettings.autoSaveInterval;
            if (startupAutoConnectToggle != null)
                startupAutoConnectToggle.isOn = currentSettings.startupAutoConnect;
            
            // Connection
            if (defaultIPInput != null)
                defaultIPInput.text = currentSettings.defaultIP;
            if (defaultPortInput != null)
                defaultPortInput.text = currentSettings.defaultPort.ToString();
            if (connectionTimeoutSlider != null)
                connectionTimeoutSlider.value = currentSettings.connectionTimeout;
            if (heartbeatIntervalSlider != null)
                heartbeatIntervalSlider.value = currentSettings.heartbeatInterval;
            if (autoReconnectToggle != null)
                autoReconnectToggle.isOn = currentSettings.autoReconnect;
            if (maxReconnectAttemptsSlider != null)
                maxReconnectAttemptsSlider.value = currentSettings.maxReconnectAttempts;
            
            // Recording
            if (defaultRecordingFPSSlider != null)
                defaultRecordingFPSSlider.value = currentSettings.defaultRecordingFPS;
            if (keyframeReductionToggle != null)
                keyframeReductionToggle.isOn = currentSettings.keyframeReduction;
            if (keyframeThresholdSlider != null)
                keyframeThresholdSlider.value = currentSettings.keyframeThreshold;
            if (recordingPathInput != null)
                recordingPathInput.text = currentSettings.recordingPath;
            if (maxRecordingDurationSlider != null)
                maxRecordingDurationSlider.value = currentSettings.maxRecordingDuration;
            
            // Performance
            if (qualityPresetDropdown != null)
                qualityPresetDropdown.value = currentSettings.qualityPreset;
            if (targetFPSSlider != null)
                targetFPSSlider.value = currentSettings.targetFPS;
            if (vsyncToggle != null)
                vsyncToggle.isOn = currentSettings.vsync;
            if (multiThreadingToggle != null)
                multiThreadingToggle.isOn = currentSettings.multiThreading;
            if (maxPointCloudPointsSlider != null)
                maxPointCloudPointsSlider.value = currentSettings.maxPointCloudPoints;
            if (LODToggle != null)
                LODToggle.isOn = currentSettings.LOD;
            if (occlusionCullingToggle != null)
                occlusionCullingToggle.isOn = currentSettings.occlusionCulling;
            
            // UI
            if (uiScaleSlider != null)
                uiScaleSlider.value = currentSettings.uiScale;
            if (showTooltipsToggle != null)
                showTooltipsToggle.isOn = currentSettings.showTooltips;
            if (tooltipDelaySlider != null)
                tooltipDelaySlider.value = currentSettings.tooltipDelay;
            if (showFPSToggle != null)
                showFPSToggle.isOn = currentSettings.showFPS;
            if (showDebugInfoToggle != null)
                showDebugInfoToggle.isOn = currentSettings.showDebugInfo;
            if (confirmDialogsToggle != null)
                confirmDialogsToggle.isOn = currentSettings.confirmDialogs;
            
            // Audio
            if (masterVolumeSlider != null)
                masterVolumeSlider.value = currentSettings.masterVolume;
            if (effectsVolumeSlider != null)
                effectsVolumeSlider.value = currentSettings.effectsVolume;
            if (audioEnabledToggle != null)
                audioEnabledToggle.isOn = currentSettings.audioEnabled;
            if (alertSoundsToggle != null)
                alertSoundsToggle.isOn = currentSettings.alertSounds;
            
            // Advanced
            if (developerModeToggle != null)
                developerModeToggle.isOn = currentSettings.developerMode;
            if (consoleLoggingToggle != null)
                consoleLoggingToggle.isOn = currentSettings.consoleLogging;
            if (logLevelDropdown != null)
                logLevelDropdown.value = currentSettings.logLevel;
            if (logFilePathInput != null)
                logFilePathInput.text = currentSettings.logFilePath;
            if (telemetryToggle != null)
                telemetryToggle.isOn = currentSettings.telemetry;
            if (crashReportingToggle != null)
                crashReportingToggle.isOn = currentSettings.crashReporting;
        }

        private void ApplySettingsToApplication()
        {
            // Apply quality settings
            QualitySettings.SetQualityLevel(currentSettings.qualityPreset);
            
            // Apply vsync
            QualitySettings.vSyncCount = currentSettings.vsync ? 1 : 0;
            
            // Apply target frame rate
            Application.targetFrameRate = currentSettings.targetFPS;
            
            // Apply audio settings
            AudioListener.volume = currentSettings.masterVolume;
            
            // Apply other settings as needed
            Debug.Log("[SettingsPanel] Settings applied to application");
        }
        #endregion

        #region Helper Methods
        private int GetDropdownIndex(Dropdown dropdown, string value)
        {
            for (int i = 0; i < dropdown.options.Count; i++)
            {
                if (dropdown.options[i].text == value)
                    return i;
            }
            return 0;
        }

        private void BrowseRecordingPath()
        {
            // In a real implementation, this would open a folder browser
            Debug.Log("[SettingsPanel] Browse recording path clicked");
        }

        private void BrowseLogPath()
        {
            // In a real implementation, this would open a folder browser
            Debug.Log("[SettingsPanel] Browse log path clicked");
        }

        private void SaveToPlayerPrefs()
        {
            PlayerPrefs.SetString("Settings_DefaultIP", currentSettings.defaultIP);
            PlayerPrefs.SetInt("Settings_DefaultPort", currentSettings.defaultPort);
            PlayerPrefs.SetInt("Settings_TargetFPS", currentSettings.targetFPS);
            PlayerPrefs.SetFloat("Settings_MasterVolume", currentSettings.masterVolume);
            PlayerPrefs.SetInt("Settings_QualityPreset", currentSettings.qualityPreset);
            // Add more as needed
            PlayerPrefs.Save();
        }

        private void LoadFromPlayerPrefs()
        {
            currentSettings.defaultIP = PlayerPrefs.GetString("Settings_DefaultIP", defaultSettings.defaultIP);
            currentSettings.defaultPort = PlayerPrefs.GetInt("Settings_DefaultPort", defaultSettings.defaultPort);
            currentSettings.targetFPS = PlayerPrefs.GetInt("Settings_TargetFPS", defaultSettings.targetFPS);
            currentSettings.masterVolume = PlayerPrefs.GetFloat("Settings_MasterVolume", defaultSettings.masterVolume);
            currentSettings.qualityPreset = PlayerPrefs.GetInt("Settings_QualityPreset", defaultSettings.qualityPreset);
            // Add more as needed
        }
        #endregion

        #region Public API
        public Settings GetCurrentSettings()
        {
            UpdateCurrentSettingsFromUI();
            return currentSettings.Clone();
        }

        public void SetSettings(Settings settings)
        {
            currentSettings = settings.Clone();
            ApplySettingsToUI();
            ApplySettingsToApplication();
        }

        public bool IsDeveloperModeEnabled()
        {
            return currentSettings.developerMode;
        }

        public string GetDefaultIP()
        {
            return currentSettings.defaultIP;
        }

        public int GetDefaultPort()
        {
            return currentSettings.defaultPort;
        }
        #endregion

        #region Settings Class
        [System.Serializable]
        public class Settings
        {
            // General
            public string applicationName;
            public string language;
            public string theme;
            public bool autoSave;
            public float autoSaveInterval;
            public bool startupAutoConnect;
            
            // Connection
            public string defaultIP;
            public int defaultPort;
            public float connectionTimeout;
            public float heartbeatInterval;
            public bool autoReconnect;
            public int maxReconnectAttempts;
            
            // Recording
            public int defaultRecordingFPS;
            public bool keyframeReduction;
            public float keyframeThreshold;
            public string recordingPath;
            public float maxRecordingDuration;
            
            // Performance
            public int qualityPreset;
            public int targetFPS;
            public bool vsync;
            public bool multiThreading;
            public int maxPointCloudPoints;
            public bool LOD;
            public bool occlusionCulling;
            
            // UI
            public float uiScale;
            public bool showTooltips;
            public float tooltipDelay;
            public bool showFPS;
            public bool showDebugInfo;
            public bool confirmDialogs;
            
            // Audio
            public float masterVolume;
            public float effectsVolume;
            public bool audioEnabled;
            public bool alertSounds;
            
            // Advanced
            public bool developerMode;
            public bool consoleLogging;
            public int logLevel;
            public string logFilePath;
            public bool telemetry;
            public bool crashReporting;
            
            public Settings Clone()
            {
                return JsonUtility.FromJson<Settings>(JsonUtility.ToJson(this));
            }
        }
        #endregion
    }
}