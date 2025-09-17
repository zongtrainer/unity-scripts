using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Collections;
using TMPro;
using System.Linq;
using SmartTeaching.Motion.Yaml;
using System.Threading.Tasks;

namespace SmartTeaching.UI
{
    public class MotionEditorUI : MonoBehaviour
    {
        [Header("Timeline Controls")]
        public GameObject timelinePanel;
        public Slider timelineSlider;
        public TextMeshProUGUI currentTimeText;
        public TextMeshProUGUI totalTimeText;
        public Button playButton;
        public Button pauseButton;
        public Button stopButton;
        public Button loopButton;
        public Slider playbackSpeedSlider;
        public TextMeshProUGUI playbackSpeedText;
        
        [Header("Keyframe Controls")]
        public GameObject keyframePanel;
        public Button addKeyframeButton;
        public Button deleteKeyframeButton;
        public Button copyKeyframeButton;
        public Button pasteKeyframeButton;
        public ScrollRect keyframeListScrollView;
        public Transform keyframeListContent;
        public GameObject keyframePrefab;
        
        [Header("Joint Controls")]
        public GameObject jointControlPanel;
        public TMP_Dropdown jointSelectionDropdown;
        public Slider[] jointSliders = new Slider[6];
        public TMP_InputField[] jointValueInputs = new TMP_InputField[6];
        public TextMeshProUGUI[] jointLabels = new TextMeshProUGUI[6];
        public Button resetJointButton;
        public Button applyJointButton;
        
        [Header("Graph Editor")]
        public GameObject graphEditorPanel;
        public RawImage graphDisplay;
        public TMP_Dropdown graphTypeDropdown;
        public Toggle showGridToggle;
        public Toggle snapToGridToggle;
        public Slider zoomSlider;
        public TextMeshProUGUI zoomText;
        
        [Header("Motion Properties")]
        public TMP_InputField motionNameInput;
        public TMP_InputField motionDescriptionInput;
        public TextMeshProUGUI motionDurationText;
        public TextMeshProUGUI keyframeCountText;
        public Toggle smoothMotionToggle;
        public Slider smoothnessSlider;
        public TextMeshProUGUI smoothnessText;
        
        [Header("Tools")]
        public Button interpolateButton;
        public Button reverseButton;
        public Button mirrorButton;
        public Button optimizeButton;
        public TMP_Dropdown interpolationTypeDropdown;
        public Slider reductionSlider;
        public TextMeshProUGUI reductionText;
        
        [Header("Import/Export")]
        public Button importMotionButton;
        public Button exportMotionButton;
        public TMP_Dropdown exportFormatDropdown;
        public Toggle includeMetadataToggle;
        
        [Header("YAML Integration")]
        public Button yamlIntegrationButton; // Main button to open popup
        public GameObject yamlPopupPanel; // Popup panel container
        public Button yamlPopupCloseButton; // Close button for popup
        
        // YAML popup content controls
        public Button importYamlButton;
        public Button exportYamlButton;
        public Button previewYamlButton;
        public TMP_InputField yamlFileInput;
        public GameObject yamlPreviewPanel;
        public TMP_InputField yamlPreviewText;
        public Button publishToROS2Button;
        public TextMeshProUGUI ros2StatusText;
        
        [Header("Preview")]
        public GameObject previewPanel;
        public RawImage robotPreview;
        public Button resetViewButton;
        public Toggle showAxesToggle;
        public Toggle wireframeToggle;
        
        [Header("Status")]
        public TextMeshProUGUI statusText;
        public Image statusIndicator;
        public GameObject unsavedIndicator;
        
        // Motion data structures
        [System.Serializable]
        public class Keyframe
        {
            public float time;
            public float[] jointValues = new float[6];
            public string interpolationType = "linear";
            public bool selected = false;
        }
        
        [System.Serializable]
        public class MotionData
        {
            public string name;
            public string description;
            public List<Keyframe> keyframes = new List<Keyframe>();
            public float duration;
            public bool smoothMotion = true;
            public float smoothness = 0.5f;
        }
        
        private MotionData currentMotion;
        private Keyframe selectedKeyframe;
        private Keyframe copiedKeyframe;
        private bool isPlaying = false;
        private bool isLooping = false;
        private bool hasUnsavedChanges = false;
        private float currentTime = 0f;
        private float playbackSpeed = 1f;
        private Coroutine playbackCoroutine;
        
        // YAML Integration
        private YamlMotionManager yamlManager;
        private SmartTeaching.Motion.Yaml.MotionEditor yamlEditor;
        private YamlMotionData currentYamlData;
        
        private void Start()
        {
            InitializeUI();
            InitializeYamlIntegration();
            CreateNewMotion();
            UpdateDisplay();
        }
        
        private void InitializeUI()
        {
            // Timeline controls
            if (playButton != null)
                playButton.onClick.AddListener(PlayMotion);
            
            if (pauseButton != null)
                pauseButton.onClick.AddListener(PauseMotion);
            
            if (stopButton != null)
                stopButton.onClick.AddListener(StopMotion);
            
            if (loopButton != null)
                loopButton.onClick.AddListener(ToggleLoop);
            
            if (timelineSlider != null)
            {
                timelineSlider.minValue = 0f;
                timelineSlider.maxValue = 1f;
                timelineSlider.onValueChanged.AddListener(OnTimelineChanged);
            }
            
            if (playbackSpeedSlider != null)
            {
                playbackSpeedSlider.minValue = 0.1f;
                playbackSpeedSlider.maxValue = 4f;
                playbackSpeedSlider.value = 1f;
                playbackSpeedSlider.onValueChanged.AddListener(OnPlaybackSpeedChanged);
            }
            
            // Keyframe controls
            if (addKeyframeButton != null)
                addKeyframeButton.onClick.AddListener(AddKeyframe);
            
            if (deleteKeyframeButton != null)
            {
                deleteKeyframeButton.onClick.AddListener(DeleteSelectedKeyframe);
                deleteKeyframeButton.interactable = false;
            }
            
            if (copyKeyframeButton != null)
            {
                copyKeyframeButton.onClick.AddListener(CopySelectedKeyframe);
                copyKeyframeButton.interactable = false;
            }
            
            if (pasteKeyframeButton != null)
            {
                pasteKeyframeButton.onClick.AddListener(PasteKeyframe);
                pasteKeyframeButton.interactable = false;
            }
            
            // Joint controls
            SetupJointControls();
            
            // Graph editor
            if (graphTypeDropdown != null)
            {
                graphTypeDropdown.ClearOptions();
                graphTypeDropdown.AddOptions(new List<string> { "Position", "Velocity", "Acceleration", "All Joints" });
                graphTypeDropdown.onValueChanged.AddListener(OnGraphTypeChanged);
            }
            
            if (zoomSlider != null)
            {
                zoomSlider.minValue = 0.1f;
                zoomSlider.maxValue = 5f;
                zoomSlider.value = 1f;
                zoomSlider.onValueChanged.AddListener(OnZoomChanged);
            }
            
            // Motion properties
            if (smoothMotionToggle != null)
                smoothMotionToggle.onValueChanged.AddListener(OnSmoothMotionChanged);
            
            if (smoothnessSlider != null)
            {
                smoothnessSlider.minValue = 0f;
                smoothnessSlider.maxValue = 1f;
                smoothnessSlider.value = 0.5f;
                smoothnessSlider.onValueChanged.AddListener(OnSmoothnessChanged);
            }
            
            // Tools
            if (interpolateButton != null)
                interpolateButton.onClick.AddListener(InterpolateMotion);
            
            if (reverseButton != null)
                reverseButton.onClick.AddListener(ReverseMotion);
            
            if (mirrorButton != null)
                mirrorButton.onClick.AddListener(MirrorMotion);
            
            if (optimizeButton != null)
                optimizeButton.onClick.AddListener(OptimizeMotion);
            
            if (interpolationTypeDropdown != null)
            {
                interpolationTypeDropdown.ClearOptions();
                interpolationTypeDropdown.AddOptions(new List<string> { "Linear", "Cubic", "Bezier", "Catmull-Rom" });
            }
            
            if (reductionSlider != null)
            {
                reductionSlider.minValue = 0f;
                reductionSlider.maxValue = 90f;
                reductionSlider.value = 30f;
                reductionSlider.onValueChanged.AddListener(OnReductionChanged);
            }
            
            // Import/Export
            if (importMotionButton != null)
                importMotionButton.onClick.AddListener(ImportMotion);
            
            if (exportMotionButton != null)
                exportMotionButton.onClick.AddListener(ExportMotion);
            
            if (exportFormatDropdown != null)
            {
                exportFormatDropdown.ClearOptions();
                exportFormatDropdown.AddOptions(new List<string> { "JSON", "CSV", "Binary", "ROS Bag", "YAML" });
            }
            
            // Preview
            if (resetViewButton != null)
                resetViewButton.onClick.AddListener(ResetPreviewView);
            
            // Initialize status
            UpdateStatus("Ready", Color.green);
        }
        
        private void InitializeYamlIntegration()
        {
            // Get YAML manager instance
            yamlManager = YamlMotionManager.Instance;
            
            // Initialize YAML editor
            GameObject yamlEditorGO = GameObject.Find("YamlMotionEditor");
            if (yamlEditorGO == null)
            {
                yamlEditorGO = new GameObject("YamlMotionEditor");
            }
            yamlEditor = yamlEditorGO.GetComponent<SmartTeaching.Motion.Yaml.MotionEditor>();
            if (yamlEditor == null)
            {
                yamlEditor = yamlEditorGO.AddComponent<SmartTeaching.Motion.Yaml.MotionEditor>();
            }
            
            // Setup main YAML Integration button
            if (yamlIntegrationButton != null)
                yamlIntegrationButton.onClick.AddListener(OpenYamlPopup);
            
            // Setup popup close button
            if (yamlPopupCloseButton != null)
                yamlPopupCloseButton.onClick.AddListener(CloseYamlPopup);
            
            // Initially hide popup
            if (yamlPopupPanel != null)
                yamlPopupPanel.SetActive(false);
            
            // Setup YAML buttons inside popup
            if (importYamlButton != null)
                importYamlButton.onClick.AddListener(ImportFromYaml);
            
            if (exportYamlButton != null)
                exportYamlButton.onClick.AddListener(ExportToYaml);
            
            if (previewYamlButton != null)
                previewYamlButton.onClick.AddListener(ToggleYamlPreview);
            
            if (publishToROS2Button != null)
            {
                publishToROS2Button.onClick.AddListener(PublishToROS2);
                UpdateROS2Status();
            }
            
            // Setup YAML filename input
            if (yamlFileInput != null)
            {
                yamlFileInput.text = $"motion_edit_{System.DateTime.Now:yyyyMMdd_HHmmss}";
            }
            
            // Subscribe to ROS2 events
            if (yamlManager != null && yamlManager.ros2Bridge != null)
            {
                ROS2YamlBridge.OnConnectionStatusChanged += OnROS2StatusChanged;
            }
        }
        
        private void SetupJointControls()
        {
            if (jointSelectionDropdown != null)
            {
                jointSelectionDropdown.ClearOptions();
                jointSelectionDropdown.AddOptions(new List<string> 
                { 
                    "All Joints", "Joint 1", "Joint 2", "Joint 3", 
                    "Joint 4", "Joint 5", "Joint 6" 
                });
                jointSelectionDropdown.onValueChanged.AddListener(OnJointSelectionChanged);
            }
            
            // Setup joint sliders and inputs
            for (int i = 0; i < 6; i++)
            {
                int jointIndex = i;
                
                if (jointSliders[i] != null)
                {
                    jointSliders[i].minValue = -180f;
                    jointSliders[i].maxValue = 180f;
                    jointSliders[i].value = 0f;
                    jointSliders[i].onValueChanged.AddListener((value) => OnJointSliderChanged(jointIndex, value));
                }
                
                if (jointValueInputs[i] != null)
                {
                    jointValueInputs[i].text = "0.0";
                    jointValueInputs[i].onEndEdit.AddListener((value) => OnJointInputChanged(jointIndex, value));
                }
                
                if (jointLabels[i] != null)
                {
                    jointLabels[i].text = $"Joint {i + 1}:";
                }
            }
            
            if (resetJointButton != null)
                resetJointButton.onClick.AddListener(ResetJoints);
            
            if (applyJointButton != null)
                applyJointButton.onClick.AddListener(ApplyJointChanges);
        }
        
        private void CreateNewMotion()
        {
            currentMotion = new MotionData
            {
                name = "New Motion",
                description = "",
                duration = 10f
            };
            
            // Add initial keyframe at time 0
            AddKeyframe(0f);
            
            hasUnsavedChanges = false;
            UpdateUnsavedIndicator();
        }
        
        public void UpdateDisplay()
        {
            // Update motion properties
            if (motionNameInput != null)
                motionNameInput.text = currentMotion.name;
            
            if (motionDescriptionInput != null)
                motionDescriptionInput.text = currentMotion.description;
            
            if (motionDurationText != null)
                motionDurationText.text = $"Duration: {currentMotion.duration:F1}s";
            
            if (keyframeCountText != null)
                keyframeCountText.text = $"Keyframes: {currentMotion.keyframes.Count}";
            
            if (smoothMotionToggle != null)
                smoothMotionToggle.isOn = currentMotion.smoothMotion;
            
            if (smoothnessSlider != null)
                smoothnessSlider.value = currentMotion.smoothness;
            
            // Update timeline
            UpdateTimeline();
            
            // Update keyframe list
            UpdateKeyframeList();
            
            // Update graph
            UpdateGraph();
            
            // Update preview
            UpdatePreview();
        }
        
        private void UpdateTimeline()
        {
            if (currentTimeText != null)
            {
                int minutes = (int)(currentTime / 60);
                int seconds = (int)(currentTime % 60);
                int milliseconds = (int)((currentTime % 1) * 100);
                currentTimeText.text = $"{minutes:D2}:{seconds:D2}.{milliseconds:D2}";
            }
            
            if (totalTimeText != null)
            {
                int minutes = (int)(currentMotion.duration / 60);
                int seconds = (int)(currentMotion.duration % 60);
                totalTimeText.text = $"{minutes:D2}:{seconds:D2}";
            }
            
            if (timelineSlider != null && !isPlaying)
            {
                timelineSlider.value = currentMotion.duration > 0 ? currentTime / currentMotion.duration : 0f;
            }
        }
        
        private void UpdateKeyframeList()
        {
            if (keyframeListContent == null)
                return;
            
            // Clear existing items
            foreach (Transform child in keyframeListContent)
            {
                Destroy(child.gameObject);
            }
            
            // Sort keyframes by time
            var sortedKeyframes = currentMotion.keyframes.OrderBy(k => k.time).ToList();
            
            // Create list items
            foreach (var keyframe in sortedKeyframes)
            {
                CreateKeyframeListItem(keyframe);
            }
        }
        
        private void CreateKeyframeListItem(Keyframe keyframe)
        {
            if (keyframePrefab == null || keyframeListContent == null)
                return;
            
            GameObject item = Instantiate(keyframePrefab, keyframeListContent);
            
            // Setup item display
            TextMeshProUGUI[] texts = item.GetComponentsInChildren<TextMeshProUGUI>();
            if (texts.Length > 0)
            {
                texts[0].text = $"Time: {keyframe.time:F2}s";
                if (texts.Length > 1)
                {
                    texts[1].text = keyframe.interpolationType;
                }
            }
            
            // Add selection toggle
            Toggle toggle = item.GetComponentInChildren<Toggle>();
            if (toggle != null)
            {
                toggle.isOn = keyframe.selected;
                toggle.onValueChanged.AddListener((value) => SelectKeyframe(keyframe, value));
            }
            
            // Add click handler
            Button button = item.GetComponent<Button>();
            if (button != null)
            {
                button.onClick.AddListener(() => JumpToKeyframe(keyframe));
            }
        }
        
        private void PlayMotion()
        {
            if (isPlaying)
                return;
            
            isPlaying = true;
            
            if (playButton != null)
                playButton.interactable = false;
            
            if (pauseButton != null)
                pauseButton.interactable = true;
            
            if (playbackCoroutine != null)
                StopCoroutine(playbackCoroutine);
            
            playbackCoroutine = StartCoroutine(PlaybackCoroutine());
            
            UpdateStatus("Playing", Color.green);
        }
        
        private void PauseMotion()
        {
            if (!isPlaying)
                return;
            
            isPlaying = false;
            
            if (playButton != null)
                playButton.interactable = true;
            
            if (pauseButton != null)
                pauseButton.interactable = false;
            
            if (playbackCoroutine != null)
            {
                StopCoroutine(playbackCoroutine);
                playbackCoroutine = null;
            }
            
            UpdateStatus("Paused", Color.yellow);
        }
        
        private void StopMotion()
        {
            isPlaying = false;
            currentTime = 0f;
            
            if (playButton != null)
                playButton.interactable = true;
            
            if (pauseButton != null)
                pauseButton.interactable = false;
            
            if (playbackCoroutine != null)
            {
                StopCoroutine(playbackCoroutine);
                playbackCoroutine = null;
            }
            
            UpdateTimeline();
            UpdateJointValues();
            UpdateStatus("Stopped", Color.gray);
        }
        
        private void ToggleLoop()
        {
            isLooping = !isLooping;
            
            if (loopButton != null)
            {
                var colors = loopButton.colors;
                colors.normalColor = isLooping ? new Color(0.2f, 0.6f, 1f) : Color.white;
                loopButton.colors = colors;
            }
            
            UpdateStatus(isLooping ? "Loop enabled" : "Loop disabled", Color.blue);
        }
        
        private IEnumerator PlaybackCoroutine()
        {
            while (isPlaying)
            {
                currentTime += Time.deltaTime * playbackSpeed;
                
                if (currentTime >= currentMotion.duration)
                {
                    if (isLooping)
                    {
                        currentTime = 0f;
                    }
                    else
                    {
                        StopMotion();
                        yield break;
                    }
                }
                
                UpdateTimeline();
                UpdateJointValues();
                
                if (timelineSlider != null)
                    timelineSlider.value = currentTime / currentMotion.duration;
                
                yield return null;
            }
        }
        
        private void AddKeyframe()
        {
            AddKeyframe(currentTime);
        }
        
        private void AddKeyframe(float time)
        {
            Keyframe newKeyframe = new Keyframe
            {
                time = time,
                interpolationType = interpolationTypeDropdown != null ? 
                    interpolationTypeDropdown.options[interpolationTypeDropdown.value].text : "Linear"
            };
            
            // Copy current joint values
            for (int i = 0; i < 6; i++)
            {
                if (jointSliders[i] != null)
                    newKeyframe.jointValues[i] = jointSliders[i].value;
            }
            
            currentMotion.keyframes.Add(newKeyframe);
            hasUnsavedChanges = true;
            
            UpdateDisplay();
            UpdateUnsavedIndicator();
            UpdateStatus($"Added keyframe at {time:F2}s", Color.green);
        }
        
        private void DeleteSelectedKeyframe()
        {
            if (selectedKeyframe == null)
                return;
            
            currentMotion.keyframes.Remove(selectedKeyframe);
            selectedKeyframe = null;
            hasUnsavedChanges = true;
            
            UpdateDisplay();
            UpdateUnsavedIndicator();
            UpdateKeyframeButtons();
            UpdateStatus("Keyframe deleted", Color.yellow);
        }
        
        private void CopySelectedKeyframe()
        {
            if (selectedKeyframe == null)
                return;
            
            copiedKeyframe = new Keyframe
            {
                time = selectedKeyframe.time,
                interpolationType = selectedKeyframe.interpolationType
            };
            
            for (int i = 0; i < 6; i++)
            {
                copiedKeyframe.jointValues[i] = selectedKeyframe.jointValues[i];
            }
            
            if (pasteKeyframeButton != null)
                pasteKeyframeButton.interactable = true;
            
            UpdateStatus("Keyframe copied", Color.blue);
        }
        
        private void PasteKeyframe()
        {
            if (copiedKeyframe == null)
                return;
            
            Keyframe pastedKeyframe = new Keyframe
            {
                time = currentTime,
                interpolationType = copiedKeyframe.interpolationType
            };
            
            for (int i = 0; i < 6; i++)
            {
                pastedKeyframe.jointValues[i] = copiedKeyframe.jointValues[i];
            }
            
            currentMotion.keyframes.Add(pastedKeyframe);
            hasUnsavedChanges = true;
            
            UpdateDisplay();
            UpdateUnsavedIndicator();
            UpdateStatus($"Keyframe pasted at {currentTime:F2}s", Color.green);
        }
        
        private void SelectKeyframe(Keyframe keyframe, bool selected)
        {
            keyframe.selected = selected;
            
            if (selected)
            {
                selectedKeyframe = keyframe;
                currentTime = keyframe.time;
                UpdateTimeline();
                UpdateJointValues();
            }
            else if (selectedKeyframe == keyframe)
            {
                selectedKeyframe = null;
            }
            
            UpdateKeyframeButtons();
        }
        
        private void JumpToKeyframe(Keyframe keyframe)
        {
            currentTime = keyframe.time;
            UpdateTimeline();
            UpdateJointValues();
            UpdateStatus($"Jumped to {keyframe.time:F2}s", Color.blue);
        }
        
        private void UpdateKeyframeButtons()
        {
            bool hasSelection = selectedKeyframe != null;
            
            if (deleteKeyframeButton != null)
                deleteKeyframeButton.interactable = hasSelection;
            
            if (copyKeyframeButton != null)
                copyKeyframeButton.interactable = hasSelection;
        }
        
        private void UpdateJointValues()
        {
            // Interpolate joint values at current time
            Keyframe prevKeyframe = null;
            Keyframe nextKeyframe = null;
            
            foreach (var keyframe in currentMotion.keyframes.OrderBy(k => k.time))
            {
                if (keyframe.time <= currentTime)
                    prevKeyframe = keyframe;
                else if (nextKeyframe == null)
                    nextKeyframe = keyframe;
            }
            
            if (prevKeyframe != null)
            {
                float[] values = new float[6];
                
                if (nextKeyframe != null && prevKeyframe != nextKeyframe)
                {
                    // Interpolate between keyframes
                    float t = (currentTime - prevKeyframe.time) / (nextKeyframe.time - prevKeyframe.time);
                    
                    for (int i = 0; i < 6; i++)
                    {
                        values[i] = Mathf.Lerp(prevKeyframe.jointValues[i], nextKeyframe.jointValues[i], t);
                    }
                }
                else
                {
                    // Use previous keyframe values
                    for (int i = 0; i < 6; i++)
                    {
                        values[i] = prevKeyframe.jointValues[i];
                    }
                }
                
                // Update UI
                for (int i = 0; i < 6; i++)
                {
                    if (jointSliders[i] != null)
                        jointSliders[i].value = values[i];
                    
                    if (jointValueInputs[i] != null)
                        jointValueInputs[i].text = values[i].ToString("F1");
                }
            }
        }
        
        private void OnTimelineChanged(float value)
        {
            if (!isPlaying)
            {
                currentTime = value * currentMotion.duration;
                UpdateTimeline();
                UpdateJointValues();
            }
        }
        
        private void OnPlaybackSpeedChanged(float value)
        {
            playbackSpeed = value;
            if (playbackSpeedText != null)
                playbackSpeedText.text = $"{value:F1}x";
        }
        
        private void OnJointSliderChanged(int jointIndex, float value)
        {
            if (jointValueInputs[jointIndex] != null)
                jointValueInputs[jointIndex].text = value.ToString("F1");
            
            hasUnsavedChanges = true;
            UpdateUnsavedIndicator();
        }
        
        private void OnJointInputChanged(int jointIndex, string value)
        {
            if (float.TryParse(value, out float floatValue))
            {
                floatValue = Mathf.Clamp(floatValue, -180f, 180f);
                
                if (jointSliders[jointIndex] != null)
                    jointSliders[jointIndex].value = floatValue;
                
                if (jointValueInputs[jointIndex] != null)
                    jointValueInputs[jointIndex].text = floatValue.ToString("F1");
                
                hasUnsavedChanges = true;
                UpdateUnsavedIndicator();
            }
        }
        
        private void OnJointSelectionChanged(int index)
        {
            // Update joint control visibility based on selection
            UpdateStatus($"Selected: {(index == 0 ? "All Joints" : $"Joint {index}")}", Color.blue);
        }
        
        private void ResetJoints()
        {
            for (int i = 0; i < 6; i++)
            {
                if (jointSliders[i] != null)
                    jointSliders[i].value = 0f;
                
                if (jointValueInputs[i] != null)
                    jointValueInputs[i].text = "0.0";
            }
            
            UpdateStatus("Joints reset to zero", Color.yellow);
        }
        
        private void ApplyJointChanges()
        {
            // Apply current joint values to selected keyframe or create new one
            if (selectedKeyframe != null)
            {
                for (int i = 0; i < 6; i++)
                {
                    if (jointSliders[i] != null)
                        selectedKeyframe.jointValues[i] = jointSliders[i].value;
                }
                
                UpdateStatus("Applied changes to keyframe", Color.green);
            }
            else
            {
                AddKeyframe();
            }
            
            hasUnsavedChanges = true;
            UpdateUnsavedIndicator();
            UpdateDisplay();
        }
        
        private void OnGraphTypeChanged(int index)
        {
            UpdateGraph();
        }
        
        private void OnZoomChanged(float value)
        {
            if (zoomText != null)
                zoomText.text = $"{value:F1}x";
            
            UpdateGraph();
        }
        
        private void OnSmoothMotionChanged(bool value)
        {
            currentMotion.smoothMotion = value;
            hasUnsavedChanges = true;
            UpdateUnsavedIndicator();
        }
        
        private void OnSmoothnessChanged(float value)
        {
            currentMotion.smoothness = value;
            
            if (smoothnessText != null)
                smoothnessText.text = $"{value:F2}";
            
            hasUnsavedChanges = true;
            UpdateUnsavedIndicator();
        }
        
        private void OnReductionChanged(float value)
        {
            if (reductionText != null)
                reductionText.text = $"{value:F0}%";
        }
        
        private void InterpolateMotion()
        {
            UpdateStatus("Interpolating motion...", Color.blue);
            // TODO: Implement interpolation logic
        }
        
        private void ReverseMotion()
        {
            currentMotion.keyframes.Reverse();
            
            // Adjust keyframe times
            foreach (var keyframe in currentMotion.keyframes)
            {
                keyframe.time = currentMotion.duration - keyframe.time;
            }
            
            hasUnsavedChanges = true;
            UpdateDisplay();
            UpdateUnsavedIndicator();
            UpdateStatus("Motion reversed", Color.green);
        }
        
        private void MirrorMotion()
        {
            foreach (var keyframe in currentMotion.keyframes)
            {
                for (int i = 0; i < 6; i++)
                {
                    keyframe.jointValues[i] = -keyframe.jointValues[i];
                }
            }
            
            hasUnsavedChanges = true;
            UpdateDisplay();
            UpdateUnsavedIndicator();
            UpdateStatus("Motion mirrored", Color.green);
        }
        
        private void OptimizeMotion()
        {
            float reduction = reductionSlider != null ? reductionSlider.value : 30f;
            int originalCount = currentMotion.keyframes.Count;
            
            // TODO: Implement keyframe reduction algorithm
            
            UpdateStatus($"Optimized: {originalCount} → {currentMotion.keyframes.Count} keyframes", Color.green);
        }
        
        private void ImportMotion()
        {
            UpdateStatus("Opening import dialog...", Color.blue);
            Debug.Log("[MotionEditorUI] Import motion");
            // TODO: Implement import logic
        }
        
        private void ExportMotion()
        {
            string format = exportFormatDropdown != null ? 
                exportFormatDropdown.options[exportFormatDropdown.value].text : "JSON";
            
            UpdateStatus($"Exporting motion as {format}...", Color.blue);
            Debug.Log($"[MotionEditorUI] Export motion as {format}");
            
            if (format == "YAML")
            {
                ExportToYaml();
            }
            else
            {
                // TODO: Implement other export formats
            }
        }
        
        private void ResetPreviewView()
        {
            UpdateStatus("Preview view reset", Color.blue);
            // TODO: Implement preview reset logic
        }
        
        private void UpdateGraph()
        {
            // TODO: Implement graph rendering
        }
        
        private void UpdatePreview()
        {
            // TODO: Implement robot preview update
        }
        
        private void UpdateUnsavedIndicator()
        {
            if (unsavedIndicator != null)
                unsavedIndicator.SetActive(hasUnsavedChanges);
        }
        
        private void UpdateStatus(string message, Color color)
        {
            if (statusText != null)
                statusText.text = message;
            
            if (statusIndicator != null)
                statusIndicator.color = color;
            
            Debug.Log($"[MotionEditorUI] {message}");
        }
        
        // YAML Integration Methods
        private async void ImportFromYaml()
        {
            if (yamlFileInput == null || string.IsNullOrEmpty(yamlFileInput.text))
            {
                UpdateStatus("Enter YAML filename", Color.yellow);
                return;
            }
            
            try
            {
                if (yamlEditor != null)
                {
                    await yamlEditor.LoadMotionFromYaml(yamlFileInput.text);
                    
                    // Convert YAML waypoints to editor keyframes
                    if (yamlEditor.waypoints != null && yamlEditor.waypoints.Count > 0)
                    {
                        currentMotion.keyframes.Clear();
                        
                        foreach (var waypoint in yamlEditor.waypoints)
                        {
                            var keyframe = new Keyframe
                            {
                                time = waypoint.Id * 0.1f, // Approximate time based on ID
                                interpolationType = "linear"
                            };
                            
                            // Convert waypoint position to joint values (simplified)
                            var pos = waypoint.GetPositionInMeters();
                            var rot = waypoint.GetRotation();
                            
                            // This is a simplified conversion - actual IK would be needed
                            keyframe.jointValues[0] = pos.x * 100f;
                            keyframe.jointValues[1] = pos.y * 100f;
                            keyframe.jointValues[2] = pos.z * 100f;
                            keyframe.jointValues[3] = rot.eulerAngles.x;
                            keyframe.jointValues[4] = rot.eulerAngles.y;
                            keyframe.jointValues[5] = rot.eulerAngles.z;
                            
                            currentMotion.keyframes.Add(keyframe);
                        }
                        
                        hasUnsavedChanges = true;
                        UpdateDisplay();
                        UpdateStatus($"Imported {yamlEditor.waypoints.Count} waypoints from YAML", Color.green);
                    }
                }
            }
            catch (System.Exception e)
            {
                UpdateStatus($"Import failed: {e.Message}", Color.red);
                Debug.LogError($"[MotionEditorUI] YAML import error: {e}");
            }
        }
        
        private async void ExportToYaml()
        {
            if (yamlManager == null || currentMotion == null)
            {
                UpdateStatus("No motion to export", Color.yellow);
                return;
            }
            
            try
            {
                // Create YAML data from current motion
                var yamlData = new YamlMotionData();
                var motionDef = new MotionDefinition
                {
                    Name = currentMotion.name,
                    MotionType = "pb_add_path",
                    ExecutionMode = "pb_add",
                    CoordinateFrame = "robot_base_frame",
                    Parameters = new MotionParameters(),
                    Waypoints = new List<SmartTeaching.Motion.Yaml.Waypoint>()
                };
                
                // Convert keyframes to waypoints
                int waypointId = 0;
                foreach (var keyframe in currentMotion.keyframes)
                {
                    var waypoint = new SmartTeaching.Motion.Yaml.Waypoint
                    {
                        Id = waypointId++,
                        Type = "cartesian"
                    };
                    
                    // Simplified conversion from joint values to position
                    Vector3 position = new Vector3(
                        keyframe.jointValues[0] / 100f,
                        keyframe.jointValues[1] / 100f,
                        keyframe.jointValues[2] / 100f
                    );
                    Quaternion rotation = Quaternion.Euler(
                        keyframe.jointValues[3],
                        keyframe.jointValues[4],
                        keyframe.jointValues[5]
                    );
                    
                    waypoint.SetPositionFromMeters(position);
                    waypoint.SetRotation(rotation);
                    waypoint.Speed = 40.0f;
                    waypoint.BlendRadius = keyframe.interpolationType == "linear" ? 0f : 10f;
                    
                    motionDef.Waypoints.Add(waypoint);
                }
                
                yamlData.Motions.Add(motionDef);
                
                string filename = yamlFileInput != null ? yamlFileInput.text : currentMotion.name;
                bool success = await yamlManager.SaveMotionToYaml(yamlData, filename, SmartTeaching.Motion.Yaml.SaveContext.Exported);
                
                if (success)
                {
                    UpdateStatus($"Exported to exported/{filename}.yaml", Color.green);
                    hasUnsavedChanges = false;
                    UpdateUnsavedIndicator();
                }
                else
                {
                    UpdateStatus("Export failed", Color.red);
                }
            }
            catch (System.Exception e)
            {
                UpdateStatus($"Export error: {e.Message}", Color.red);
                Debug.LogError($"[MotionEditorUI] YAML export error: {e}");
            }
        }
        
        private void ToggleYamlPreview()
        {
            if (yamlPreviewPanel != null)
            {
                bool isActive = !yamlPreviewPanel.activeSelf;
                yamlPreviewPanel.SetActive(isActive);
                
                if (isActive)
                {
                    // Generate YAML preview from current motion
                    string yamlContent = GenerateYamlPreviewContent();
                    if (yamlPreviewText != null)
                    {
                        yamlPreviewText.text = yamlContent;
                    }
                    
                    UpdateStatus("YAML preview opened", Color.blue);
                }
                else
                {
                    UpdateStatus("YAML preview closed", Color.blue);
                }
            }
        }
        
        private string GenerateYamlPreviewContent()
        {
            if (currentMotion == null || currentMotion.keyframes == null || currentMotion.keyframes.Count == 0)
            {
                return "# No motion data to preview\n";
            }
            
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine("# YAML Motion Preview");
            sb.AppendLine($"# Generated: {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine("---");
            sb.AppendLine("motions:");
            sb.AppendLine($"  - name: {currentMotion.name}");
            sb.AppendLine("    motion_type: pb_add_path");
            sb.AppendLine("    execution_mode: pb_add");
            sb.AppendLine("    coordinate_frame: robot_base_frame");
            sb.AppendLine("    parameters:");
            sb.AppendLine($"      smooth_motion: {currentMotion.smoothMotion.ToString().ToLower()}");
            sb.AppendLine($"      smoothness: {currentMotion.smoothness:F2}");
            sb.AppendLine($"      duration: {currentMotion.duration:F2}");
            sb.AppendLine("    waypoints:");
            
            int waypointId = 0;
            foreach (var keyframe in currentMotion.keyframes.OrderBy(k => k.time))
            {
                sb.AppendLine($"      - id: {waypointId++}");
                sb.AppendLine($"        time: {keyframe.time:F2}");
                sb.AppendLine("        type: cartesian");
                sb.AppendLine("        position:");
                sb.AppendLine($"          x: {keyframe.jointValues[0] / 100f:F3}");
                sb.AppendLine($"          y: {keyframe.jointValues[1] / 100f:F3}");
                sb.AppendLine($"          z: {keyframe.jointValues[2] / 100f:F3}");
                sb.AppendLine("        rotation:");
                sb.AppendLine($"          x: {keyframe.jointValues[3]:F3}");
                sb.AppendLine($"          y: {keyframe.jointValues[4]:F3}");
                sb.AppendLine($"          z: {keyframe.jointValues[5]:F3}");
                sb.AppendLine("          w: 1.0");
                sb.AppendLine($"        interpolation: {keyframe.interpolationType}");
                sb.AppendLine("        speed: 40.0");
                sb.AppendLine($"        blend_radius: {(keyframe.interpolationType == "linear" ? "0.0" : "10.0")}");
            }
            
            if (yamlEditor != null)
            {
                // If yamlEditor has additional preview content, append it
                string additionalContent = yamlEditor.GetYamlPreview();
                if (!string.IsNullOrEmpty(additionalContent))
                {
                    sb.AppendLine("\n# Additional YAML Editor Content:");
                    sb.AppendLine(additionalContent);
                }
            }
            
            return sb.ToString();
        }
        
        private void PublishToROS2()
        {
            if (yamlManager == null || yamlManager.ros2Bridge == null)
            {
                UpdateStatus("ROS2 not available", Color.red);
                return;
            }
            
            if (!yamlManager.ros2Bridge.isConnected)
            {
                UpdateStatus("Connecting to ROS2...", Color.yellow);
                yamlManager.ConnectToROS2();
                return;
            }
            
            // Create and publish current motion as YAML
            if (currentYamlData != null)
            {
                yamlManager.PublishMotionToROS2(currentYamlData);
                UpdateStatus("Published to ROS2", Color.green);
            }
            else
            {
                UpdateStatus("No YAML data to publish", Color.yellow);
            }
        }
        
        private void UpdateROS2Status()
        {
            if (ros2StatusText != null)
            {
                if (yamlManager != null && yamlManager.ros2Bridge != null && yamlManager.ros2Bridge.isConnected)
                {
                    ros2StatusText.text = "ROS2: Connected";
                    ros2StatusText.color = Color.green;
                }
                else
                {
                    ros2StatusText.text = "ROS2: Disconnected";
                    ros2StatusText.color = Color.red;
                }
            }
            
            if (publishToROS2Button != null)
            {
                publishToROS2Button.interactable = yamlManager != null && 
                    yamlManager.ros2Bridge != null && 
                    yamlManager.ros2Bridge.isConnected;
            }
        }
        
        private void OnROS2StatusChanged(string status)
        {
            UpdateROS2Status();
            UpdateStatus($"ROS2: {status}", Color.blue);
        }
        
        // YAML Popup Control Methods
        private void OpenYamlPopup()
        {
            if (yamlPopupPanel != null)
            {
                yamlPopupPanel.SetActive(true);
                
                // Optional: Pause the main editor while popup is open
                if (isPlaying)
                {
                    PauseMotion();
                }
                
                // Update status
                UpdateStatus("YAML Integration opened", Color.blue);
                
                // Refresh YAML filename with current timestamp
                if (yamlFileInput != null && string.IsNullOrEmpty(yamlFileInput.text))
                {
                    yamlFileInput.text = $"motion_edit_{System.DateTime.Now:yyyyMMdd_HHmmss}";
                }
                
                // Update ROS2 status when opening popup
                UpdateROS2Status();
            }
        }
        
        private void CloseYamlPopup()
        {
            if (yamlPopupPanel != null)
            {
                yamlPopupPanel.SetActive(false);
                
                // Also close preview panel if it was open
                if (yamlPreviewPanel != null && yamlPreviewPanel.activeSelf)
                {
                    yamlPreviewPanel.SetActive(false);
                }
                
                UpdateStatus("YAML Integration closed", Color.blue);
            }
        }
        
        // Optional: Add keyboard shortcut support
        private void Update()
        {
            // ESC key to close popup if it's open
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (yamlPopupPanel != null && yamlPopupPanel.activeSelf)
                {
                    CloseYamlPopup();
                }
            }
            
            // Optional: Add keyboard shortcut to open YAML popup (Ctrl+Y)
            if (Input.GetKey(KeyCode.LeftControl) && Input.GetKeyDown(KeyCode.Y))
            {
                if (yamlPopupPanel != null && !yamlPopupPanel.activeSelf)
                {
                    OpenYamlPopup();
                }
            }
        }
    }
}