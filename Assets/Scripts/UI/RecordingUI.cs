using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using SmartTeaching.RobotMotion;
using SmartTeaching.RobotMotion.Presets;
using SmartTeaching.Motion.Yaml;
using SmartTeaching.Motion.Yaml.Recording;  // For UltimateMotionRecorder, PrecisionMotionRecorder, etc.
using System;
using System.Threading.Tasks;

namespace SmartTeaching.UI
{
    public class RecordingUI : MonoBehaviour
    {
        [Header("Recording Controls")]
        public Button startRecordingButton;
        public Button stopRecordingButton;
        public Button pauseRecordingButton;
        public Button clearRecordingButton;
        public Button recordButton; // Single button for N key shortcut
        
        [Header("Recording Status Display")]
        public TextMeshProUGUI statusText;
        public TextMeshProUGUI timerText;
        public TextMeshProUGUI frameCountText;
        public Image recordingIndicator;
    
        [Header("Recording Settings")]
        public TMP_InputField recordingNameInput;
        public Slider recordingRateSlider;
        public TextMeshProUGUI recordingRateText;
        public Toggle loopRecordingToggle;
        public Slider maxDurationSlider;
        public TextMeshProUGUI maxDurationText;
    
        [Header("Visual Indicators")]
        public GameObject recordingPanel;
        public Color idleColor = new Color(0.5f, 0.5f, 0.5f, 1f);
        public Color recordingColor = new Color(1f, 0f, 0f, 1f);
        public Color pausedColor = new Color(1f, 1f, 0f, 1f);
    
        [Header("Recording List")]
        public Transform recordingListContent;
        public GameObject recordingItemPrefab;
        public ScrollRect recordingListScrollView;
        
        [Header("YAML Integration")]
        public Button saveAsYamlButton;
        public Button loadYamlButton;
        public Toggle autoSaveYamlToggle;
        public TMP_InputField yamlFileNameInput;
        public TMP_Dropdown yamlFormatDropdown;
        public Button publishToROS2Button;
        
        [Header("FK/IK Recording Mode")]
        public Toggle fkRecordingToggle;
        public TextMeshProUGUI recordingModeText;
        
        // Manager references
        private MotionRecordingManager recorder;
        private PresetManager presetManager;
        private YamlMotionManager yamlManager;
        // Using MonoBehaviour because newer recorders don't inherit from MotionRecorder
        private MonoBehaviour yamlRecorder;
        
        // Recording state (now managed by MotionRecordingManager)
        private float recordingTime = 0f;
        private int frameCount = 0;
        private float recordingStartTime;
        private Coroutine recordingCoroutine;
    
        private void Start()
        {
            // Get manager references
            recorder = MotionRecordingManager.Instance;
            presetManager = PresetManager.Instance;
            yamlManager = YamlMotionManager.Instance;
            
            // Initialize YAML recorder from YamlMotionManager
            if (yamlManager != null && yamlManager.recorder != null)
            {
                yamlRecorder = yamlManager.recorder;
                Debug.Log("[RecordingUI] Using MotionRecorder from YamlMotionManager");
            }
            else
            {
                // Try to find SingleRecorderManager first
                var singleManager = FindObjectOfType<SmartTeaching.Motion.Yaml.Recording.SingleRecorderManager>();
                if (singleManager != null)
                {
                    yamlRecorder = singleManager.GetActiveRecorder();
                    Debug.Log("[RecordingUI] Using active recorder from SingleRecorderManager");
                }
                else
                {
                    // Find robot and get the active recorder
                    GameObject robot = GameObject.Find("rb10_1300e");
                    if (robot != null)
                    {
                        // Try UltimateMotionRecorder first (highest priority)
                        yamlRecorder = robot.GetComponent<SmartTeaching.Motion.Yaml.Recording.UltimateMotionRecorder>();
                        
                        // Try PrecisionMotionRecorder
                        if (yamlRecorder == null)
                        {
                            yamlRecorder = robot.GetComponent<SmartTeaching.Motion.Yaml.Recording.PrecisionMotionRecorder>();
                        }
                        
                        // Try ImprovedMotionRecorder
                        if (yamlRecorder == null)
                        {
                            yamlRecorder = robot.GetComponent<SmartTeaching.Motion.Yaml.Recording.ImprovedMotionRecorder>();
                        }
                        
                        // Try RobustMotionRecorder
                        if (yamlRecorder == null)
                        {
                            yamlRecorder = robot.GetComponent<SmartTeaching.Motion.Yaml.RobustMotionRecorder>();
                        }
                        
                        // Fall back to base MotionRecorder
                        if (yamlRecorder == null)
                        {
                            yamlRecorder = robot.GetComponent<SmartTeaching.Motion.Yaml.MotionRecorder>();
                        }
                        
                        Debug.Log($"[RecordingUI] Using {yamlRecorder?.GetType().Name} from robot");
                    }
                }
                
                if (yamlRecorder == null)
                {
                    Debug.LogError("[RecordingUI] No valid MotionRecorder found!");
                }
            }
            
            // Sync the initial recording interval if we found a recorder
            if (yamlRecorder != null && recordingRateSlider != null)
            {
                float fps = recordingRateSlider.value;
                float interval = 1f / fps;
                SyncYamlRecorderInterval(interval);
                Debug.Log($"[RecordingUI] Initial sync: {fps:F2} FPS = {interval:F3}s interval");
            }
            
            // Subscribe to events
            if (recorder != null)
            {
                recorder.OnRecordingStateChanged += OnRecordingStateChanged;
                recorder.OnRecordingStarted += OnRecordingStarted;
                recorder.OnRecordingStopped += OnRecordingStopped;
                recorder.OnFrameRecorded += OnFrameRecorded;
            }
            
            InitializeUI();
            InitializeYamlUI();
            UpdateUIState(MotionRecordingManager.RecordingState.Idle);
        }
        
        private void OnDestroy()
        {
            // Unsubscribe from events
            if (recorder != null)
            {
                recorder.OnRecordingStateChanged -= OnRecordingStateChanged;
                recorder.OnRecordingStarted -= OnRecordingStarted;
                recorder.OnRecordingStopped -= OnRecordingStopped;
                recorder.OnFrameRecorded -= OnFrameRecorded;
            }
        }
    
        private void Update()
        {
            if (recorder != null && recorder.CurrentState == MotionRecordingManager.RecordingState.Recording)
            {
                if (recorder.CurrentSession != null)
                {
                    recordingTime = recorder.CurrentSession.duration;
                    UpdateRecordingDisplay();
                    
                    // Check max duration
                    if (maxDurationSlider != null && recordingTime >= maxDurationSlider.value)
                    {
                        StopRecording();
                        Debug.Log("[RecordingUI] Max recording duration reached");
                    }
                }
            }
        }
    
        private void InitializeUI()
        {
            // Setup button listeners
            if (startRecordingButton != null)
                startRecordingButton.onClick.AddListener(StartRecording);
            
            if (stopRecordingButton != null)
                stopRecordingButton.onClick.AddListener(StopRecording);
            
            if (pauseRecordingButton != null)
                pauseRecordingButton.onClick.AddListener(() => TogglePauseRecording());
            
            // Setup FK/IK recording toggle
            if (fkRecordingToggle != null)
            {
                // Set initial state to FK recording (true)
                fkRecordingToggle.isOn = true;
                fkRecordingToggle.onValueChanged.AddListener(OnFKRecordingToggleChanged);
                UpdateRecordingModeDisplay(true);
            }
            
            if (clearRecordingButton != null)
                clearRecordingButton.onClick.AddListener(ClearRecording);
            
            if (recordButton != null)
            {
                recordButton.onClick.AddListener(StartRecording);
                var buttonText = recordButton.GetComponentInChildren<TextMeshProUGUI>();
                if (buttonText != null)
                    buttonText.text = "Record (N)";
            }
        
            // Setup sliders
            if (recordingRateSlider != null)
            {
                recordingRateSlider.minValue = 1f;
                recordingRateSlider.maxValue = 60f;
                
                // Calculate FPS from desired 0.3s interval
                float desiredInterval = 0.2f;
                float desiredFPS = 1f / desiredInterval;  // This will be approximately 3.33 FPS
                
                recordingRateSlider.value = desiredFPS;
                recordingRateSlider.onValueChanged.AddListener(OnRecordingRateChanged);
                OnRecordingRateChanged(desiredFPS);  // Initialize display and recorder FPS
                
                Debug.Log($"[RecordingUI] Initialized with {desiredFPS:F2} FPS ({desiredInterval:F3}s interval)");
            }
            
            if (maxDurationSlider != null)
            {
                maxDurationSlider.minValue = 10f;
                maxDurationSlider.maxValue = 600f;
                maxDurationSlider.value = 300f;
                maxDurationSlider.onValueChanged.AddListener(OnMaxDurationChanged);
            }
            
            // Initialize status display
            if (statusText != null)
                statusText.text = "Ready";
            
            if (timerText != null)
                timerText.text = "00:00";
            
            if (frameCountText != null)
                frameCountText.text = "Frames: 0";
            
            // Initial UI state
            UpdateButtonStates();
        }
        
        private void InitializeYamlUI()
        {
            // Setup YAML buttons
            if (saveAsYamlButton != null)
                saveAsYamlButton.onClick.AddListener(SaveRecordingAsYaml);
            
            if (loadYamlButton != null)
                loadYamlButton.onClick.AddListener(LoadYamlRecording);
            
            if (publishToROS2Button != null)
            {
                publishToROS2Button.onClick.AddListener(PublishToROS2);
                publishToROS2Button.interactable = false; // Initially disabled
            }
            
            // Setup YAML format dropdown
            if (yamlFormatDropdown != null)
            {
                yamlFormatDropdown.ClearOptions();
                yamlFormatDropdown.AddOptions(new List<string> { "Standard YAML", "Compact YAML", "ROS2 Compatible" });
                yamlFormatDropdown.value = 0;
            }
            
            // Setup YAML filename input
            if (yamlFileNameInput != null)
            {
                yamlFileNameInput.text = $"motion_{System.DateTime.Now:yyyyMMdd_HHmmss}";
            }
            
            // Check ROS2 connection
            if (yamlManager != null && yamlManager.ros2Bridge != null)
            {
                SmartTeaching.Motion.Yaml.ROS2YamlBridge.OnConnectionStatusChanged += OnROS2ConnectionChanged;
            }
        }
    
        public void StartRecording()
        {
            if (recorder == null) return;
            if (recorder.CurrentState != MotionRecordingManager.RecordingState.Idle) return;
            
            if (recordingNameInput != null && string.IsNullOrEmpty(recordingNameInput.text))
            {
                recordingNameInput.text = "Recording_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
            }
            
            // Get the current FPS value from the slider (or use default)
            float fps = recordingRateSlider != null ? recordingRateSlider.value : 10f;
            
            // Set recording FPS in the manager
            recorder.RecordingFPS = fps;
            
            // Start recording through manager
            recorder.StartRecording();
            
            // Start YAML recording and sync its interval
            if (yamlRecorder != null)
            {
                // Sync the recording interval with the YAML recorder
                // Convert FPS to interval (seconds per frame)
                float interval = 1f / fps;
                SyncYamlRecorderInterval(interval);
                
                // Handle different recorder types
                if (yamlRecorder is SmartTeaching.Motion.Yaml.Recording.UltimateMotionRecorder ultimate)
                {
                    ultimate.StartRecording();
                }
                else if (yamlRecorder is SmartTeaching.Motion.Yaml.Recording.PrecisionMotionRecorder precision)
                {
                    precision.StartRecording();
                }
                else if (yamlRecorder is SmartTeaching.Motion.Yaml.Recording.ImprovedMotionRecorder improved)
                {
                    improved.StartRecording();
                }
                else if (yamlRecorder is SmartTeaching.Motion.Yaml.MotionRecorder motionRecorder)
                {
                    motionRecorder.StartRecording();
                }
            }
            
            Debug.Log($"[RecordingUI] Recording started at {fps} FPS ({1f/fps:F3}s per frame)");
        }
    
        public void StopRecording()
        {
            if (recorder == null) return;
            if (recorder.CurrentState == MotionRecordingManager.RecordingState.Idle) return;
            
            // Stop recording through manager
            recorder.StopRecording();
            
            Debug.Log($"[RecordingUI] Recording stopped");
        }
    
        public void TogglePauseRecording()
        {
            if (recorder == null) return;
            
            if (recorder.CurrentState == MotionRecordingManager.RecordingState.Recording)
            {
                recorder.PauseRecording();
            }
            else if (recorder.CurrentState == MotionRecordingManager.RecordingState.Paused)
            {
                recorder.ResumeRecording();
            }
            
            Debug.Log($"[RecordingUI] Recording pause toggled");
        }
        
        public void CancelRecording()
        {
            if (recorder == null) return;
            if (recorder.CurrentState == MotionRecordingManager.RecordingState.Idle) return;
            
            recorder.CancelRecording();
            ClearRecording();
            Debug.Log("[RecordingUI] Recording cancelled");
        }
    
        private void ClearRecording()
        {
            recordingTime = 0f;
            frameCount = 0;
            UpdateRecordingDisplay();
            UpdateRecordingStatus("Ready");
            
            if (recordingNameInput != null)
                recordingNameInput.text = "";
            
            Debug.Log("[RecordingUI] Recording cleared");
        }
    
        private void OnRecordingRateChanged(float value)
        {
            if (recordingRateText != null)
                recordingRateText.text = value.ToString("F0") + " FPS";
            
            // Update recorder FPS (this will affect future recordings and current if recording)
            if (recorder != null)
            {
                recorder.RecordingFPS = value;
                
                // If currently recording, update the frame interval immediately
                if (recorder.CurrentState == MotionRecordingManager.RecordingState.Recording ||
                    recorder.CurrentState == MotionRecordingManager.RecordingState.Paused)
                {
                    Debug.Log($"[RecordingUI] Updated recording rate to {value} FPS during recording");
                }
            }
            
            // Also sync with YAML recorder interval
            if (yamlRecorder != null)
            {
                float interval = 1f / value;
                SyncYamlRecorderInterval(interval);
                
                // Check if recording based on recorder type
                bool isRecording = false;
                if (yamlRecorder is UltimateMotionRecorder ultimate)
                    isRecording = ultimate.isRecording;
                else if (yamlRecorder is PrecisionMotionRecorder precision)
                    isRecording = precision.isRecording;
                else if (yamlRecorder is ImprovedMotionRecorder improved)
                    isRecording = improved.isRecording;
                else if (yamlRecorder is SmartTeaching.Motion.Yaml.MotionRecorder motionRecorder)
                    isRecording = motionRecorder.isRecording;
                
                if (isRecording)
                {
                    Debug.Log($"[RecordingUI] Updated YAML recorder interval to {interval:F3}s ({value} FPS)");
                }
            }
        }
        
        private void OnMaxDurationChanged(float value)
        {
            if (maxDurationText != null)
            {
                int minutes = (int)(value / 60);
                int seconds = (int)(value % 60);
                maxDurationText.text = $"Max: {minutes:D2}:{seconds:D2}";
            }
        }
    
        private void UpdateButtonStates()
        {
            bool isIdle = recorder == null || recorder.CurrentState == MotionRecordingManager.RecordingState.Idle;
            bool isRecording = recorder != null && recorder.CurrentState == MotionRecordingManager.RecordingState.Recording;
            bool isPaused = recorder != null && recorder.CurrentState == MotionRecordingManager.RecordingState.Paused;
            
            if (startRecordingButton != null)
                startRecordingButton.interactable = isIdle;
            
            if (recordButton != null)
                recordButton.interactable = isIdle;
            
            if (stopRecordingButton != null)
                stopRecordingButton.interactable = isRecording || isPaused;
            
            if (pauseRecordingButton != null)
            {
                pauseRecordingButton.interactable = isRecording || isPaused;
                var buttonText = pauseRecordingButton.GetComponentInChildren<TextMeshProUGUI>();
                if (buttonText != null)
                    buttonText.text = isPaused ? "Resume" : "Pause";
            }
            
            if (clearRecordingButton != null)
                clearRecordingButton.interactable = isIdle;
        }
    
        private void UpdateRecordingDisplay()
        {
            // Update timer display
            if (timerText != null)
            {
                int minutes = (int)(recordingTime / 60);
                int seconds = (int)(recordingTime % 60);
                int milliseconds = (int)((recordingTime * 100) % 100);
                timerText.text = $"{minutes:D2}:{seconds:D2}.{milliseconds:D2}";
            }
            
            // Update frame count
            if (frameCountText != null)
            {
                if (recorder != null && recorder.CurrentSession != null)
                {
                    frameCount = recorder.CurrentSession.frames.Count;
                }
                frameCountText.text = $"Frames: {frameCount}";
            }
        }
    
        private void UpdateRecordingStatus(string status)
        {
            if (statusText != null)
            {
                statusText.text = status;
                
                // Update text color based on status
                switch (status)
                {
                    case "RECORDING":
                        statusText.color = recordingColor;
                        break;
                    case "PAUSED":
                        statusText.color = pausedColor;
                        break;
                    default:
                        statusText.color = idleColor;
                        break;
                }
            }
        }
        
        private void UpdateUIState(MotionRecordingManager.RecordingState state)
        {
            // currentState is now managed by MotionRecordingManager
            
            // Update recording panel background if available
            if (recordingPanel != null)
            {
                Image panelImage = recordingPanel.GetComponent<Image>();
                if (panelImage != null)
                {
                    Color bgColor = Color.black;
                    bgColor.a = 0.3f;
                    
                    switch (state)
                    {
                        case MotionRecordingManager.RecordingState.Recording:
                            bgColor = recordingColor;
                            bgColor.a = 0.1f;
                            break;
                        case MotionRecordingManager.RecordingState.Paused:
                            bgColor = pausedColor;
                            bgColor.a = 0.1f;
                            break;
                    }
                    
                    panelImage.color = bgColor;
                }
            }
        }
    
        private void AddRecordingToList(string name, float duration, int frames)
        {
            if (recordingListContent != null && recordingItemPrefab != null)
            {
                GameObject item = Instantiate(recordingItemPrefab, recordingListContent);
                
                // Setup item display
                TextMeshProUGUI[] texts = item.GetComponentsInChildren<TextMeshProUGUI>();
                // If no TMP texts found, fall back to legacy Text components
                Text[] legacyTexts = null;
                if (texts.Length == 0)
                    legacyTexts = item.GetComponentsInChildren<Text>();
                
                if (texts.Length > 0 && texts[0] != null)
                {
                    texts[0].text = name;
                    if (texts.Length > 1 && texts[1] != null)
                    {
                        int minutes = (int)(duration / 60);
                        int seconds = (int)(duration % 60);
                        texts[1].text = $"{minutes:D2}:{seconds:D2} / {frames} frames";
                    }
                }
                else if (legacyTexts != null && legacyTexts.Length > 0)
                {
                    legacyTexts[0].text = name;
                    if (legacyTexts.Length > 1)
                    {
                        int minutes = (int)(duration / 60);
                        int seconds = (int)(duration % 60);
                        legacyTexts[1].text = $"{minutes:D2}:{seconds:D2} / {frames} frames";
                    }
                }
                
                // Auto-scroll to bottom
                if (recordingListScrollView != null)
                {
                    Canvas.ForceUpdateCanvases();
                    recordingListScrollView.verticalNormalizedPosition = 0f;
                }
            }
        }
    
        private IEnumerator RecordingProcess()
        {
            // Recording is now handled by MotionRecordingManager
            // This coroutine is no longer needed
            yield break;
        }
        
        // Event Handlers  
        private void OnRecordingStateChanged(MotionRecordingManager.RecordingState state)
        {
            
            UpdateUIState(state);
            UpdateButtonStates();
            
            switch (state)
            {
                case MotionRecordingManager.RecordingState.Recording:
                    UpdateRecordingStatus("RECORDING");
                    if (recordingIndicator != null)
                        recordingIndicator.color = recordingColor;
                    break;
                case MotionRecordingManager.RecordingState.Paused:
                    UpdateRecordingStatus("PAUSED");
                    if (recordingIndicator != null)
                        recordingIndicator.color = pausedColor;
                    break;
                case MotionRecordingManager.RecordingState.Idle:
                    UpdateRecordingStatus("Ready");
                    if (recordingIndicator != null)
                        recordingIndicator.color = idleColor;
                    break;
            }
        }
        
        private void OnRecordingStarted(MotionRecordingManager.RecordingSession session)
        {
            recordingTime = 0f;
            frameCount = 0;
            recordingStartTime = Time.time;
            
            Debug.Log($"[RecordingUI] Recording started: {session.sessionId}");
        }
        
        private async void OnRecordingStopped(MotionRecordingManager.RecordingSession session)
        {
            Debug.Log($"[RecordingUI] Recording stopped: Duration={session.duration:F2}s, Frames={session.frames.Count}");
            
            // Auto-save as preset
            if (presetManager != null && session != null)
            {
                string presetName = recordingNameInput != null && !string.IsNullOrEmpty(recordingNameInput.text) 
                    ? recordingNameInput.text 
                    : $"Recording_{DateTime.Now:yyyyMMdd_HHmmss}";
                
                var preset = await presetManager.CreatePresetFromRecording(
                    session, 
                    presetName, 
                    "Auto-saved recording",
                    SmartTeaching.RobotMotion.Presets.PresetCategory.Custom
                );
                
                if (preset != null)
                {
                    Debug.Log($"[RecordingUI] Preset created: {preset.presetName}");
                    
                    // Auto-save as YAML if enabled
                    if (autoSaveYamlToggle != null && autoSaveYamlToggle.isOn)
                    {
                        await SavePresetAsYaml(preset);
                    }
                }
            }
            
            // Stop YAML recorder
            if (yamlRecorder != null)
            {
                bool wasRecording = false;
                
                // Check if recording and stop based on recorder type
                if (yamlRecorder is UltimateMotionRecorder ultimate)
                {
                    wasRecording = ultimate.isRecording;
                    if (wasRecording) ultimate.StopRecording();
                }
                else if (yamlRecorder is PrecisionMotionRecorder precision)
                {
                    wasRecording = precision.isRecording;
                    if (wasRecording) precision.StopRecording();
                }
                else if (yamlRecorder is ImprovedMotionRecorder improved)
                {
                    wasRecording = improved.isRecording;
                    if (wasRecording) improved.StopRecording();
                }
                else if (yamlRecorder is SmartTeaching.Motion.Yaml.MotionRecorder motionRecorder)
                {
                    wasRecording = motionRecorder.isRecording;
                    if (wasRecording) motionRecorder.StopRecording();
                }
                
                // Auto-save YAML recording
                if (wasRecording && autoSaveYamlToggle != null && autoSaveYamlToggle.isOn)
                {
                    string fileName = yamlFileNameInput != null ? yamlFileNameInput.text : $"motion_{DateTime.Now:yyyyMMdd_HHmmss}";
                    
                    // Save based on recorder type
                    if (yamlRecorder is UltimateMotionRecorder ultimateSave)
                        await ultimateSave.SaveRecordingAsYaml(fileName);
                    else if (yamlRecorder is PrecisionMotionRecorder precisionSave)
                        await precisionSave.SaveRecordingAsYaml(fileName);
                    else if (yamlRecorder is ImprovedMotionRecorder improvedSave)
                        await improvedSave.SaveRecordingAsYaml(fileName);
                    else if (yamlRecorder is SmartTeaching.Motion.Yaml.MotionRecorder motionSave)
                        await motionSave.SaveRecordingAsYaml(fileName);
                }
            }
            
            if (recordingNameInput != null && session != null)
            {
                AddRecordingToList(session.sessionName, session.duration, session.frames.Count);
            }
        }
        
        private void OnFrameRecorded(MotionRecordingManager.RecordingFrame frame)
        {
            // Update frame count when a new frame is recorded
            frameCount++;
            
            // Optional: Update any real-time visualization here
            // For example, you could update a progress bar or show joint angles
        }
        
        // YAML Integration Methods
        private async void SaveRecordingAsYaml()
        {
            if (yamlRecorder == null)
            {
                UpdateRecordingStatus("No recorder found");
                return;
            }
            
            // Check if recording based on recorder type
            bool isRecording = false;
            int waypointCount = 0;
            
            if (yamlRecorder is UltimateMotionRecorder ultimate)
            {
                isRecording = ultimate.isRecording;
                waypointCount = ultimate.recordedWaypointCount;
            }
            else if (yamlRecorder is PrecisionMotionRecorder precision)
            {
                isRecording = precision.isRecording;
                waypointCount = precision.recordedWaypointCount;
            }
            else if (yamlRecorder is ImprovedMotionRecorder improved)
            {
                isRecording = improved.isRecording;
                waypointCount = improved.recordedWaypointCount;
            }
            else if (yamlRecorder is SmartTeaching.Motion.Yaml.MotionRecorder motionRecorder)
            {
                isRecording = motionRecorder.isRecording;
                waypointCount = motionRecorder.recordedWaypointCount;
            }
            
            if (!isRecording && waypointCount == 0)
            {
                UpdateRecordingStatus("No recording to save");
                return;
            }
            
            string fileName = yamlFileNameInput != null ? yamlFileNameInput.text : $"motion_{DateTime.Now:yyyyMMdd_HHmmss}";
            bool success = false;
            
            // Save based on recorder type
            if (yamlRecorder is UltimateMotionRecorder ultimateSave)
                success = await ultimateSave.SaveRecordingAsYaml(fileName);
            else if (yamlRecorder is PrecisionMotionRecorder precisionSave)
                success = await precisionSave.SaveRecordingAsYaml(fileName);
            else if (yamlRecorder is ImprovedMotionRecorder improvedSave)
                success = await improvedSave.SaveRecordingAsYaml(fileName);
            else if (yamlRecorder is SmartTeaching.Motion.Yaml.MotionRecorder motionSave)
                success = await motionSave.SaveRecordingAsYaml(fileName);
            
            if (success)
            {
                UpdateRecordingStatus($"Saved as {fileName}.yaml");
                Debug.Log($"[RecordingUI] Recording saved as YAML: {fileName}");
            }
            else
            {
                UpdateRecordingStatus("Failed to save YAML");
                Debug.LogError("[RecordingUI] Failed to save recording as YAML");
            }
        }
        
        private async Task<bool> SavePresetAsYaml(SmartTeaching.RobotMotion.Presets.MotionPreset preset)
        {
            if (yamlManager == null || preset == null)
                return false;
            
            try
            {
                // Use the adapter to convert RobotMotion preset to YAML
                var adapter = GetComponent<SmartTeaching.Adapters.YamlRobotPresetAdapter>();
                if (adapter == null)
                    adapter = gameObject.AddComponent<SmartTeaching.Adapters.YamlRobotPresetAdapter>();
                var yamlData = adapter.ConvertRobotPresetToYaml(preset);
                if (yamlData != null)
                {
                    string fileName = yamlFileNameInput != null ? yamlFileNameInput.text : preset.presetName;
                    // 녹화된 데이터는 recorded 폴더에 저장
                    bool success = await yamlManager.SaveMotionToYaml(yamlData, fileName, SmartTeaching.Motion.Yaml.SaveContext.Recorded);
                    
                    if (success)
                    {
                        Debug.Log($"[RecordingUI] Preset saved as YAML to recorded folder: {fileName}");
                    }
                    return success;
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[RecordingUI] Error saving preset as YAML: {e.Message}");
            }
            
            return false;
        }
        
        private async void LoadYamlRecording()
        {
            if (yamlManager == null)
            {
                UpdateRecordingStatus("YAML Manager not initialized");
                return;
            }
            
            string fileName = yamlFileNameInput != null ? yamlFileNameInput.text : "";
            if (string.IsNullOrEmpty(fileName))
            {
                UpdateRecordingStatus("Enter filename to load");
                return;
            }
            
            try
            {
                var yamlData = await yamlManager.LoadMotionFromYaml(fileName);
                if (yamlData != null)
                {
                    // Convert to preset and load
                    var adapter = GetComponent<SmartTeaching.Adapters.YamlRobotPresetAdapter>();
                    if (adapter == null)
                        adapter = gameObject.AddComponent<SmartTeaching.Adapters.YamlRobotPresetAdapter>();
                    var preset = adapter.ConvertYamlToRobotPreset(yamlData);
                    if (preset != null && presetManager != null)
                    {
                        presetManager.LoadedPresets.Add(preset);
                        UpdateRecordingStatus($"Loaded {fileName}.yaml");
                        Debug.Log($"[RecordingUI] Loaded YAML: {fileName}");
                    }
                }
                else
                {
                    UpdateRecordingStatus("Failed to load YAML");
                }
            }
            catch (Exception e)
            {
                UpdateRecordingStatus($"Error: {e.Message}");
                Debug.LogError($"[RecordingUI] Error loading YAML: {e.Message}");
            }
        }
        
        private void PublishToROS2()
        {
            if (yamlManager == null || yamlManager.ros2Bridge == null)
            {
                UpdateRecordingStatus("ROS2 not connected");
                return;
            }
            
            if (!yamlManager.ros2Bridge.isConnected)
            {
                UpdateRecordingStatus("Connecting to ROS2...");
                yamlManager.ConnectToROS2();
                return;
            }
            
            // Get current recording or preset
            if (yamlRecorder != null)
            {
                SmartTeaching.Motion.Yaml.YamlMotionData yamlData = null;
                int waypointCount = 0;
                
                // Get waypoint count and convert to YAML based on recorder type
                if (yamlRecorder is UltimateMotionRecorder ultimate)
                {
                    waypointCount = ultimate.recordedWaypointCount;
                    if (waypointCount > 0)
                        yamlData = ultimate.ConvertToYaml(recordingNameInput.text);
                }
                else if (yamlRecorder is PrecisionMotionRecorder precision)
                {
                    waypointCount = precision.recordedWaypointCount;
                    if (waypointCount > 0)
                        yamlData = precision.ConvertToYaml(recordingNameInput.text);
                }
                else if (yamlRecorder is ImprovedMotionRecorder improved)
                {
                    waypointCount = improved.recordedWaypointCount;
                    if (waypointCount > 0)
                        yamlData = improved.ConvertToYaml(recordingNameInput.text);
                }
                else if (yamlRecorder is SmartTeaching.Motion.Yaml.MotionRecorder motionRecorder)
                {
                    waypointCount = motionRecorder.recordedWaypointCount;
                    if (waypointCount > 0)
                        yamlData = motionRecorder.ConvertToYaml(recordingNameInput.text);
                }
                
                if (yamlData != null)
                {
                    yamlManager.PublishMotionToROS2(yamlData);
                    UpdateRecordingStatus("Published to ROS2");
                    Debug.Log("[RecordingUI] Published recording to ROS2");
                }
                else
                {
                    UpdateRecordingStatus("No motion data to publish");
                }
            }
            else
            {
                UpdateRecordingStatus("No motion data to publish");
            }
        }
        
        private void OnROS2ConnectionChanged(string status)
        {
            if (publishToROS2Button != null)
            {
                bool isConnected = status.StartsWith("Connected");
                publishToROS2Button.interactable = isConnected;
                
                var buttonText = publishToROS2Button.GetComponentInChildren<TextMeshProUGUI>();
                if (buttonText != null)
                {
                    buttonText.text = isConnected ? "Publish to ROS2" : "Connect ROS2";
                }
            }
            
            Debug.Log($"[RecordingUI] ROS2 status: {status}");
        }
        
        private void OnFKRecordingToggleChanged(bool isFK)
        {
            // Update YAML recorder's FK mode based on recorder type
            if (yamlRecorder != null)
            {
                if (yamlRecorder is UltimateMotionRecorder ultimate)
                    ultimate.recordFKCoordinates = isFK;
                else if (yamlRecorder is PrecisionMotionRecorder precision)
                    precision.recordFKCoordinates = isFK;
                else if (yamlRecorder is ImprovedMotionRecorder improved)
                    improved.recordFKCoordinates = isFK;
                else if (yamlRecorder is SmartTeaching.Motion.Yaml.MotionRecorder motionRecorder)
                    motionRecorder.recordFKCoordinates = isFK;
                
                Debug.Log($"[RecordingUI] Recording mode changed to: {(isFK ? "FK (Joint angles)" : "IK (Cartesian)")}");
            }
            
            UpdateRecordingModeDisplay(isFK);
        }
        
        private void UpdateRecordingModeDisplay(bool isFK)
        {
            if (recordingModeText != null)
            {
                recordingModeText.text = isFK ? "Mode: FK (Joint Angles)" : "Mode: IK (Cartesian)";
                recordingModeText.color = isFK ? Color.green : Color.cyan;
            }
        }
        
        /// <summary>
        /// Synchronize the recording interval with the YAML recorder (UltimateMotionRecorder or others)
        /// </summary>
        private void SyncYamlRecorderInterval(float interval)
        {
            if (yamlRecorder == null) return;
            
            // Check if it's UltimateMotionRecorder and set its interval
            var ultimateRecorder = yamlRecorder as SmartTeaching.Motion.Yaml.Recording.UltimateMotionRecorder;
            if (ultimateRecorder != null)
            {
                ultimateRecorder.recordingInterval = interval;
                Debug.Log($"[RecordingUI] Synced UltimateMotionRecorder interval to {interval:F3}s");
                return;
            }
            
            // Check if it's PrecisionMotionRecorder
            var precisionRecorder = yamlRecorder as SmartTeaching.Motion.Yaml.Recording.PrecisionMotionRecorder;
            if (precisionRecorder != null)
            {
                precisionRecorder.recordingInterval = interval;
                Debug.Log($"[RecordingUI] Synced PrecisionMotionRecorder interval to {interval:F3}s");
                return;
            }
            
            // Check if it's ImprovedMotionRecorder
            var improvedRecorder = yamlRecorder as SmartTeaching.Motion.Yaml.Recording.ImprovedMotionRecorder;
            if (improvedRecorder != null)
            {
                improvedRecorder.recordingInterval = interval;
                Debug.Log($"[RecordingUI] Synced ImprovedMotionRecorder interval to {interval:F3}s");
                return;
            }
            
            // Check base MotionRecorder class
            var baseRecorder = yamlRecorder as SmartTeaching.Motion.Yaml.MotionRecorder;
            if (baseRecorder != null)
            {
                baseRecorder.recordingInterval = interval;
                Debug.Log($"[RecordingUI] Synced MotionRecorder interval to {interval:F3}s");
                return;
            }
        }
    }
}