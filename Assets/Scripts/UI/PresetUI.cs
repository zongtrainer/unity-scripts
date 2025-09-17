using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using System.Collections;
using TMPro;
using System.Linq;
// using SmartTeaching.RobotMotion; // MotionRecordingManager를 사용하지 않는다면 주석 처리
using SmartTeaching.RobotMotion.Presets;
using System;
using System.Threading.Tasks;

namespace SmartTeaching.UI
{
    public class PresetUI : MonoBehaviour
    {
        [Header("Preset List")]
        public ScrollRect presetListScrollView;
        public Transform presetListContent;
        public GameObject presetItemPrefab;
        public Button refreshListButton;
        public TMP_InputField searchInput;
        
        [Header("Preset Controls")]
        public Button loadPresetButton;
        public Button savePresetButton;
        public Button deletePresetButton;
        public Button duplicatePresetButton;
        public Button exportPresetButton;
        public Button importPresetButton;
        
        [Header("Preset Details")]
        public TextMeshProUGUI selectedPresetNameText;
        public TextMeshProUGUI presetDescriptionText;
        public TextMeshProUGUI presetDateText;
        public TextMeshProUGUI presetSizeText;
        public Image presetThumbnail;
        
        [Header("Preset Editor")]
        public TMP_InputField presetNameInput;
        public TMP_InputField presetDescriptionInput;
        public Toggle autoLoadToggle;
        public Toggle shareableToggle;
        public Slider playbackSpeedSlider;
        public TextMeshProUGUI playbackSpeedText;
        
        [Header("Preview Panel")]
        public GameObject previewPanel;
        public Button playPreviewButton;
        public Button stopPreviewButton;
        public Button replayButton;
        public Slider previewProgressSlider;
        public TextMeshProUGUI previewTimeText;
        public RawImage previewDisplay;
        public Transform ikTarget;
        
        [Header("Category Filters")]
        public Toggle allCategoryToggle;
        public Toggle recordingCategoryToggle;
        public Toggle teachingCategoryToggle;
        public Toggle customCategoryToggle;
        
        [Header("Sort Options")]
        public TMP_Dropdown sortDropdown;
        public Toggle ascendingToggle;
        
        [Header("Status")]
        public TextMeshProUGUI statusText;
        public GameObject loadingIndicator;
        public Image progressBar;
        
        private PresetManager presetManager;
        // private MotionRecordingManager recorder;
        
        private List<MotionPreset> presetList = new List<MotionPreset>();
        private MotionPreset selectedPreset;
        private bool isPreviewPlaying = false;
        private Coroutine previewCoroutine;
        private string currentSearchTerm = "";
        private string currentCategory = "all";
        private string currentSortOption = "name";
        private bool sortAscending = true;
        
        private void Start()
        {
            presetManager = PresetManager.Instance;
            
            if (presetManager != null)
            {
                presetManager.OnPresetsRefreshed += OnPresetsRefreshed;
            }
            
            InitializeUI();
            LoadPresetList();
        }
        
        private void OnDestroy()
        {
            if (presetManager != null)
            {
                presetManager.OnPresetsRefreshed -= OnPresetsRefreshed;
            }
        }
        
        private void InitializeUI()
        {
            if (loadPresetButton != null) { loadPresetButton.onClick.AddListener(LoadSelectedPreset); loadPresetButton.interactable = false; }
            if (savePresetButton != null) savePresetButton.onClick.AddListener(SaveNewPreset);
            if (deletePresetButton != null) { deletePresetButton.onClick.AddListener(DeleteSelectedPreset); deletePresetButton.interactable = false; }
            if (duplicatePresetButton != null) { duplicatePresetButton.onClick.AddListener(DuplicateSelectedPreset); duplicatePresetButton.interactable = false; }
            if (exportPresetButton != null) { exportPresetButton.onClick.AddListener(ExportSelectedPreset); exportPresetButton.interactable = false; }
            if (importPresetButton != null) importPresetButton.onClick.AddListener(ImportPreset);
            if (refreshListButton != null) refreshListButton.onClick.AddListener(RefreshPresetList);
            if (searchInput != null) searchInput.onValueChanged.AddListener(OnSearchChanged);

            if (playPreviewButton != null) { playPreviewButton.onClick.AddListener(StartPreview); playPreviewButton.interactable = false; }
            if (replayButton != null) { replayButton.onClick.AddListener(StartPreview); replayButton.interactable = false; }
            if (stopPreviewButton != null) { stopPreviewButton.onClick.AddListener(StopPreview); stopPreviewButton.interactable = false; }
            
            if (previewProgressSlider != null) { previewProgressSlider.minValue = 0f; previewProgressSlider.maxValue = 1f; previewProgressSlider.value = 0f; }
            if (playbackSpeedSlider != null) { playbackSpeedSlider.minValue = 0.25f; playbackSpeedSlider.maxValue = 4f; playbackSpeedSlider.value = 1f; playbackSpeedSlider.onValueChanged.AddListener(OnPlaybackSpeedChanged); }
            if (sortDropdown != null) { sortDropdown.ClearOptions(); sortDropdown.AddOptions(new List<string> { "Name", "Date Created", "Date Modified", "Size", "Duration" }); sortDropdown.onValueChanged.AddListener(OnSortOptionChanged); }
            
            SetupEventHandlers();
            UpdateStatus("Ready");
        }
        
        private void SetupEventHandlers()
        {
            if (allCategoryToggle != null) allCategoryToggle.onValueChanged.AddListener((value) => { if (value) FilterByCategory("all"); });
            if (recordingCategoryToggle != null) recordingCategoryToggle.onValueChanged.AddListener((value) => { if (value) FilterByCategory("recording"); });
            if (teachingCategoryToggle != null) teachingCategoryToggle.onValueChanged.AddListener((value) => { if (value) FilterByCategory("teaching"); });
            if (customCategoryToggle != null) customCategoryToggle.onValueChanged.AddListener((value) => { if (value) FilterByCategory("custom"); });
            if (ascendingToggle != null) ascendingToggle.onValueChanged.AddListener(OnSortOrderChanged);
        }

        private void LoadPresetList()
        {
            if (presetManager == null) return;
            if (loadingIndicator != null) loadingIndicator.SetActive(true);
            presetList = presetManager.LoadedPresets;
            if (loadingIndicator != null) loadingIndicator.SetActive(false);
            PopulatePresetList();
        }

        private void OnPresetsRefreshed(List<MotionPreset> presets)
        {
            presetList = presets;
            PopulatePresetList();
            UpdateStatus($"Loaded {presets.Count} presets");
        }
        
        private void PopulatePresetList()
        {
            if (presetListContent != null)
            {
                foreach (Transform child in presetListContent) { Destroy(child.gameObject); }
            }
            
            var filteredPresets = FilterPresets(presetList);
            var sortedPresets = SortPresets(filteredPresets);
            
            foreach (var preset in sortedPresets) { CreatePresetListItem(preset); }
        }
        
        private void CreatePresetListItem(MotionPreset preset)
        {
            if (presetItemPrefab == null || presetListContent == null) return;
            
            GameObject item = Instantiate(presetItemPrefab, presetListContent);
            
            TextMeshProUGUI[] texts = item.GetComponentsInChildren<TextMeshProUGUI>();
            if (texts.Length > 0)
            {
                texts[0].text = preset.presetName;
                if (texts.Length > 1 && preset.motionData != null) { texts[1].text = $"{preset.motionData.totalDuration:F1}s / {preset.motionData.keyframes.Count} frames"; }
                if (texts.Length > 2) { texts[2].text = preset.category.ToString(); }
            }
            
            Button itemButton = item.GetComponent<Button>();
            if (itemButton != null) { itemButton.onClick.AddListener(() => SelectPreset(preset)); }
        }
        
        private void SelectPreset(MotionPreset preset)
        {
            selectedPreset = preset;
            
            if (selectedPresetNameText != null) selectedPresetNameText.text = preset.presetName;
            if (presetDescriptionText != null) presetDescriptionText.text = preset.description;
            if (presetDateText != null) presetDateText.text = $"Created: {preset.createdDate:yyyy-MM-dd}\nModified: {preset.modifiedDate:yyyy-MM-dd}";
            if (presetSizeText != null && preset.motionData != null) presetSizeText.text = $"Duration: {preset.motionData.totalDuration:F1}s\nFrames: {preset.motionData.keyframes.Count}";
            if (presetNameInput != null) presetNameInput.text = preset.presetName;
            if (presetDescriptionInput != null) presetDescriptionInput.text = preset.description;

            EnableActionButtons(true);
            UpdateStatus($"Selected: {preset.presetName}");
        }
        
        private void EnableActionButtons(bool enable)
        {
            if (loadPresetButton != null) loadPresetButton.interactable = enable;
            if (deletePresetButton != null) deletePresetButton.interactable = enable;
            if (duplicatePresetButton != null) duplicatePresetButton.interactable = enable;
            if (exportPresetButton != null) exportPresetButton.interactable = enable;
            if (playPreviewButton != null) playPreviewButton.interactable = enable;
            if (replayButton != null) replayButton.interactable = enable;
        }
        
        private void RefreshPresetList() { LoadPresetList(); }
        
        private void StartPreview()
        {
            if (selectedPreset == null || isPreviewPlaying) return;
            
            isPreviewPlaying = true;
            if (playPreviewButton != null) playPreviewButton.interactable = false;
            if (replayButton != null) replayButton.interactable = false;
            if (stopPreviewButton != null) stopPreviewButton.interactable = true;
            
            if (previewCoroutine != null) StopCoroutine(previewCoroutine);
            previewCoroutine = StartCoroutine(PlayPreview());
            
            UpdateStatus($"Playing preview: {selectedPreset.presetName}");
        }
        
        private void StopPreview()
        {
            isPreviewPlaying = false;
            
            if (previewCoroutine != null) { StopCoroutine(previewCoroutine); previewCoroutine = null; }
            
            bool canPlay = selectedPreset != null;
            if (playPreviewButton != null) playPreviewButton.interactable = canPlay;
            if (replayButton != null) replayButton.interactable = canPlay;
            if (stopPreviewButton != null) stopPreviewButton.interactable = false;
            
            if (previewProgressSlider != null) previewProgressSlider.value = 0f;
            if (previewTimeText != null) previewTimeText.text = "00:00 / 00:00";
            
            UpdateStatus("Preview stopped");
        }
        
        private IEnumerator PlayPreview()
        {
            if (selectedPreset == null || selectedPreset.motionData == null || selectedPreset.motionData.keyframes.Count < 2) { StopPreview(); yield break; }
            if (ikTarget == null) { StopPreview(); yield break; }

            float elapsedTime = 0f;
            float duration = selectedPreset.motionData.totalDuration;
            float playbackSpeed = playbackSpeedSlider != null ? playbackSpeedSlider.value : 1f;
            var keyframes = selectedPreset.motionData.keyframes;

            ikTarget.position = keyframes[0].tcpPosition;
            ikTarget.rotation = keyframes[0].tcpRotation;

            int currentKeyframeIndex = 0;

            while (isPreviewPlaying && elapsedTime < duration)
            {
                elapsedTime += Time.deltaTime * playbackSpeed;

                while (currentKeyframeIndex < keyframes.Count - 1 && keyframes[currentKeyframeIndex + 1].time <= elapsedTime)
                {
                    currentKeyframeIndex++;
                }

                if (currentKeyframeIndex >= keyframes.Count - 1)
                {
                    ikTarget.position = keyframes[keyframes.Count - 1].tcpPosition;
                    ikTarget.rotation = keyframes[keyframes.Count - 1].tcpRotation;
                    break;
                }

                var startKeyframe = keyframes[currentKeyframeIndex];
                var endKeyframe = keyframes[currentKeyframeIndex + 1];

                float segmentDuration = endKeyframe.time - startKeyframe.time;
                float timeInSegment = elapsedTime - startKeyframe.time;
                float t = (segmentDuration > 0.001f) ? timeInSegment / segmentDuration : 1f;
                
                ikTarget.position = Vector3.Lerp(startKeyframe.tcpPosition, endKeyframe.tcpPosition, t);
                ikTarget.rotation = Quaternion.Slerp(startKeyframe.tcpRotation, endKeyframe.tcpRotation, t);

                if (previewProgressSlider != null) previewProgressSlider.value = elapsedTime / duration;
                if (previewTimeText != null)
                {
                    int currentMinutes = (int)(elapsedTime / 60); int currentSeconds = (int)(elapsedTime % 60);
                    int totalMinutes = (int)(duration / 60); int totalSeconds = (int)(duration % 60);
                    previewTimeText.text = $"{currentMinutes:D2}:{currentSeconds:D2} / {totalMinutes:D2}:{totalSeconds:D2}";
                }
                
                yield return null;
            }
            
            StopPreview();
        }

        private void OnSearchChanged(string searchTerm) { currentSearchTerm = searchTerm; PopulatePresetList(); }
        private void FilterByCategory(string category) { currentCategory = category; PopulatePresetList(); }
        private void OnSortOptionChanged(int index) { /* ... */ PopulatePresetList(); }
        private void OnSortOrderChanged(bool ascending) { sortAscending = ascending; PopulatePresetList(); }
        private void OnPlaybackSpeedChanged(float value) { if (playbackSpeedText != null) playbackSpeedText.text = $"{value:F2}x"; }
        private List<MotionPreset> FilterPresets(List<MotionPreset> presets) { /* ... */ return presets.ToList(); }
        private List<MotionPreset> SortPresets(List<MotionPreset> presets) { /* ... */ return presets.ToList(); }
        private void UpdateStatus(string message) { if (statusText != null) statusText.text = message; }

        // --- 이하 기능들은 현재 구현 범위 밖이므로 비워두거나 필요시 구현합니다 ---
        private void LoadSelectedPreset() { UpdateStatus("Load function not implemented."); }
        private void SaveNewPreset() { UpdateStatus("Save function not implemented."); }
        private void DeleteSelectedPreset() { UpdateStatus("Delete function not implemented."); }
        private void DuplicateSelectedPreset() { UpdateStatus("Duplicate function not implemented."); }
        private void ExportSelectedPreset() { UpdateStatus("Export function not implemented."); }
        private void ImportPreset() { UpdateStatus("Import function not implemented."); }
    }
}