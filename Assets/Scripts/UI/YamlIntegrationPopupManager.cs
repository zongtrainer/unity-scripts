using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Threading.Tasks;
using SmartTeaching.Motion.Yaml;
using System.Collections.Generic;
using System.Linq;

namespace SmartTeaching.UI
{
    /// <summary>
    /// YAML Integration 팝업 매니저
    /// MotionEditorUI의 기존 기능을 확장하는 독립적인 팝업 시스템
    /// </summary>
    public class YamlIntegrationPopupManager : MonoBehaviour
    {
        [Header("Popup Trigger")]
        public Button popupTriggerButton; // 팝업을 여는 버튼
        
        [Header("Popup Container")]
        public GameObject popupContainer; // 팝업 전체 컨테이너
        public GameObject popupBackground; // 반투명 배경
        
        [Header("Popup Window")]
        public GameObject popupWindow; // 실제 팝업 창
        public Button closeButton;
        public TextMeshProUGUI titleText;
        public Image headerImage;
        
        [Header("Tab System")]
        public GameObject tabButtonContainer;
        public Button[] tabButtons;
        public GameObject[] tabPanels;
        public Color activeTabColor = new Color(0.2f, 0.6f, 1f);
        public Color inactiveTabColor = new Color(0.9f, 0.9f, 0.9f);
        
        [Header("Import Panel")]
        public GameObject importPanel;
        public TMP_Dropdown importFileDropdown;
        public Button importRefreshButton;
        public Button importButton;
        public Toggle importMergeToggle;
        public Toggle importReplaceToggle;
        public TextMeshProUGUI importStatusText;
        
        [Header("Export Panel")]
        public GameObject exportPanel;
        public TMP_InputField exportFilenameInput;
        public TMP_InputField exportDescriptionInput;
        public Toggle exportMetadataToggle;
        public Button exportButton;
        public TextMeshProUGUI exportStatusText;
        
        [Header("Preview Panel")]
        public GameObject previewPanel;
        public TMP_InputField previewTextArea;
        public Button previewRefreshButton;
        public Button previewCopyButton;
        public TextMeshProUGUI previewStatusText;
        
        [Header("ROS2 Panel")]
        public GameObject ros2Panel;
        public TextMeshProUGUI ros2ConnectionText;
        public Button ros2ConnectButton;
        public Button ros2DisconnectButton;
        public Button ros2PublishButton;
        public TMP_InputField ros2TopicInput;
        public TextMeshProUGUI ros2StatusText;
        
        [Header("Common UI")]
        public Slider progressBar;
        public GameObject loadingIndicator;
        
        // References
        private MotionEditorUI motionEditor;
        private YamlMotionManager yamlManager;
        private SmartTeaching.Motion.Yaml.MotionEditor yamlEditor;
        private int currentTabIndex = 0;
        
        // State
        private bool isPopupOpen = false;
        private YamlMotionData currentYamlData;
        
        private void Awake()
        {
            // Find MotionEditorUI
            motionEditor = GetComponentInParent<MotionEditorUI>();
            if (motionEditor == null)
            {
                motionEditor = FindObjectOfType<MotionEditorUI>();
            }
            
            // Initialize YAML components
            yamlManager = YamlMotionManager.Instance;
            InitializeYamlEditor();
            
            // Setup popup
            SetupPopupUI();
            
            // Initially hide popup
            if (popupContainer != null)
            {
                popupContainer.SetActive(false);
            }
        }
        
        private void Start()
        {
            // Hook into existing YAML buttons if they exist
            HookExistingButtons();
            
            // Load initial data
            RefreshImportFiles();
        }
        
        private void InitializeYamlEditor()
        {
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
        }
        
        private void SetupPopupUI()
        {
            // Setup trigger button
            if (popupTriggerButton != null)
            {
                popupTriggerButton.onClick.AddListener(OpenPopup);
            }
            
            // Setup close button
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(ClosePopup);
            }
            
            // Setup background click to close
            if (popupBackground != null)
            {
                Button bgButton = popupBackground.GetComponent<Button>();
                if (bgButton == null)
                {
                    bgButton = popupBackground.AddComponent<Button>();
                }
                bgButton.onClick.AddListener(ClosePopup);
                
                // Make background semi-transparent
                Image bgImage = popupBackground.GetComponent<Image>();
                if (bgImage != null)
                {
                    bgImage.color = new Color(0, 0, 0, 0.5f);
                }
            }
            
            // Setup tabs
            SetupTabs();
            
            // Setup import panel
            SetupImportPanel();
            
            // Setup export panel
            SetupExportPanel();
            
            // Setup preview panel
            SetupPreviewPanel();
            
            // Setup ROS2 panel
            SetupROS2Panel();
            
            // Set initial tab
            SwitchToTab(0);
        }
        
        private void SetupTabs()
        {
            if (tabButtons == null || tabButtons.Length == 0)
                return;
            
            for (int i = 0; i < tabButtons.Length; i++)
            {
                int index = i;
                if (tabButtons[i] != null)
                {
                    tabButtons[i].onClick.AddListener(() => SwitchToTab(index));
                }
            }
        }
        
        private void SetupImportPanel()
        {
            if (importRefreshButton != null)
                importRefreshButton.onClick.AddListener(RefreshImportFiles);
            
            if (importButton != null)
                importButton.onClick.AddListener(ImportYaml);
            
            // Setup toggle group
            if (importMergeToggle != null && importReplaceToggle != null)
            {
                importReplaceToggle.isOn = true;
                importMergeToggle.onValueChanged.AddListener((value) => {
                    if (value) importReplaceToggle.isOn = false;
                });
                importReplaceToggle.onValueChanged.AddListener((value) => {
                    if (value) importMergeToggle.isOn = false;
                });
            }
        }
        
        private void SetupExportPanel()
        {
            if (exportButton != null)
                exportButton.onClick.AddListener(ExportYaml);
            
            if (exportFilenameInput != null)
                exportFilenameInput.text = $"motion_{System.DateTime.Now:yyyyMMdd_HHmmss}";
            
            if (exportMetadataToggle != null)
                exportMetadataToggle.isOn = true;
        }
        
        private void SetupPreviewPanel()
        {
            if (previewRefreshButton != null)
                previewRefreshButton.onClick.AddListener(RefreshPreview);
            
            if (previewCopyButton != null)
                previewCopyButton.onClick.AddListener(CopyPreviewToClipboard);
        }
        
        private void SetupROS2Panel()
        {
            if (ros2ConnectButton != null)
                ros2ConnectButton.onClick.AddListener(ConnectROS2);
            
            if (ros2DisconnectButton != null)
                ros2DisconnectButton.onClick.AddListener(DisconnectROS2);
            
            if (ros2PublishButton != null)
                ros2PublishButton.onClick.AddListener(PublishToROS2);
            
            if (ros2TopicInput != null)
                ros2TopicInput.text = "/yaml_motion/trajectory";
            
            UpdateROS2Status();
        }
        
        private void HookExistingButtons()
        {
            // Hook into existing YAML buttons in MotionEditorUI
            if (motionEditor != null)
            {
                // Import button
                if (motionEditor.importYamlButton != null)
                {
                    motionEditor.importYamlButton.onClick.RemoveAllListeners();
                    motionEditor.importYamlButton.onClick.AddListener(() => {
                        OpenPopup();
                        SwitchToTab(0); // Import tab
                    });
                }
                
                // Export button
                if (motionEditor.exportYamlButton != null)
                {
                    motionEditor.exportYamlButton.onClick.RemoveAllListeners();
                    motionEditor.exportYamlButton.onClick.AddListener(() => {
                        OpenPopup();
                        SwitchToTab(1); // Export tab
                    });
                }
                
                // Preview button
                if (motionEditor.previewYamlButton != null)
                {
                    motionEditor.previewYamlButton.onClick.RemoveAllListeners();
                    motionEditor.previewYamlButton.onClick.AddListener(() => {
                        OpenPopup();
                        SwitchToTab(2); // Preview tab
                    });
                }
                
                // ROS2 button
                if (motionEditor.publishToROS2Button != null)
                {
                    motionEditor.publishToROS2Button.onClick.RemoveAllListeners();
                    motionEditor.publishToROS2Button.onClick.AddListener(() => {
                        OpenPopup();
                        SwitchToTab(3); // ROS2 tab
                    });
                }
            }
        }
        
        public void OpenPopup()
        {
            if (popupContainer != null)
            {
                popupContainer.SetActive(true);
                isPopupOpen = true;
                
                // Animate popup appearance
                AnimatePopupOpen();
                
                // Refresh content
                RefreshCurrentTab();
            }
        }
        
        public void ClosePopup()
        {
            if (popupContainer != null)
            {
                // Animate popup close
                AnimatePopupClose();
            }
        }
        
        private void AnimatePopupOpen()
        {
            if (popupWindow != null)
            {
                // Simple scale animation using Coroutine instead of LeanTween
                popupWindow.transform.localScale = Vector3.zero;
                StartCoroutine(AnimateScale(popupWindow.transform, Vector3.zero, Vector3.one, 0.3f));
            }
        }
        
        private void AnimatePopupClose()
        {
            if (popupWindow != null)
            {
                StartCoroutine(AnimateScaleAndClose(popupWindow.transform, Vector3.one, Vector3.zero, 0.2f));
            }
            else
            {
                popupContainer.SetActive(false);
                isPopupOpen = false;
            }
        }
        
        private System.Collections.IEnumerator AnimateScale(Transform target, Vector3 from, Vector3 to, float duration)
        {
            float elapsed = 0f;
            target.localScale = from;
            
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                // Ease out back curve
                t = 1 + (--t) * t * t * (1.70158f + 1);
                target.localScale = Vector3.Lerp(from, to, t);
                yield return null;
            }
            
            target.localScale = to;
        }
        
        private System.Collections.IEnumerator AnimateScaleAndClose(Transform target, Vector3 from, Vector3 to, float duration)
        {
            float elapsed = 0f;
            target.localScale = from;
            
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                // Ease in back curve
                t = t * t * ((1.70158f + 1) * t - 1.70158f);
                target.localScale = Vector3.Lerp(from, to, t);
                yield return null;
            }
            
            target.localScale = to;
            popupContainer.SetActive(false);
            isPopupOpen = false;
        }
        
        private void SwitchToTab(int index)
        {
            currentTabIndex = index;
            
            // Update tab buttons
            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] != null)
                {
                    var colors = tabButtons[i].colors;
                    colors.normalColor = (i == index) ? activeTabColor : inactiveTabColor;
                    tabButtons[i].colors = colors;
                }
            }
            
            // Update tab panels
            for (int i = 0; i < tabPanels.Length; i++)
            {
                if (tabPanels[i] != null)
                {
                    tabPanels[i].SetActive(i == index);
                }
            }
            
            // Update title
            if (titleText != null)
            {
                string[] titles = { "Import YAML", "Export YAML", "Preview YAML", "ROS2 Publishing" };
                if (index < titles.Length)
                {
                    titleText.text = titles[index];
                }
            }
            
            // Refresh current tab content
            RefreshCurrentTab();
        }
        
        private void RefreshCurrentTab()
        {
            switch (currentTabIndex)
            {
                case 0: // Import
                    RefreshImportFiles();
                    break;
                case 1: // Export
                    // Set default filename
                    if (exportFilenameInput != null && motionEditor != null)
                    {
                        var motionData = GetMotionDataFromEditor();
                        if (motionData != null)
                        {
                            exportFilenameInput.text = motionData.name + "_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
                        }
                    }
                    break;
                case 2: // Preview
                    RefreshPreview();
                    break;
                case 3: // ROS2
                    UpdateROS2Status();
                    break;
            }
        }
        
        private void RefreshImportFiles()
        {
            if (importFileDropdown != null && yamlManager != null)
            {
                importFileDropdown.ClearOptions();
                
                string[] files = yamlManager.GetAvailableYamlFiles();
                if (files != null && files.Length > 0)
                {
                    var options = files.ToList();
                    options.Insert(0, "-- Select File --");
                    importFileDropdown.AddOptions(options);
                    
                    UpdateStatus(importStatusText, $"Found {files.Length} files", Color.blue);
                }
                else
                {
                    importFileDropdown.AddOptions(new List<string> { "-- No Files Found --" });
                    UpdateStatus(importStatusText, "No YAML files found", Color.yellow);
                }
            }
        }
        
        private async void ImportYaml()
        {
            if (importFileDropdown == null || importFileDropdown.value <= 0)
            {
                UpdateStatus(importStatusText, "Please select a file", Color.yellow);
                return;
            }
            
            string filename = importFileDropdown.options[importFileDropdown.value].text;
            ShowLoading(true);
            
            try
            {
                if (yamlEditor != null)
                {
                    await yamlEditor.LoadMotionFromYaml(filename);
                    
                    if (yamlEditor.currentMotionData != null && motionEditor != null)
                    {
                        bool replace = importReplaceToggle != null && importReplaceToggle.isOn;
                        
                        if (replace)
                        {
                            // Convert and replace motion data
                            ApplyYamlToMotionEditor(yamlEditor.currentMotionData);
                            UpdateStatus(importStatusText, "Motion replaced successfully", Color.green);
                        }
                        else
                        {
                            // Merge motion data
                            MergeYamlToMotionEditor(yamlEditor.currentMotionData);
                            UpdateStatus(importStatusText, "Motion merged successfully", Color.green);
                        }
                        
                        // Update the main editor display
                        motionEditor.UpdateDisplay();
                    }
                }
            }
            catch (System.Exception e)
            {
                UpdateStatus(importStatusText, $"Import failed: {e.Message}", Color.red);
                Debug.LogError($"[YamlPopupManager] Import error: {e}");
            }
            finally
            {
                ShowLoading(false);
            }
        }
        
        private async void ExportYaml()
        {
            if (string.IsNullOrEmpty(exportFilenameInput?.text))
            {
                UpdateStatus(exportStatusText, "Please enter a filename", Color.yellow);
                return;
            }
            
            ShowLoading(true);
            
            try
            {
                // Create YAML data from current motion
                currentYamlData = CreateYamlFromMotionEditor();
                
                if (currentYamlData != null)
                {
                    // Add metadata if requested
                    if (exportMetadataToggle != null && exportMetadataToggle.isOn)
                    {
                        currentYamlData.Metadata = new Dictionary<string, object>
                        {
                            ["created_at"] = System.DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                            ["description"] = exportDescriptionInput?.text ?? "",
                            ["created_by"] = "Motion Editor"
                        };
                    }
                    
                    bool success = await yamlManager.SaveMotionToYaml(currentYamlData, exportFilenameInput.text);
                    
                    if (success)
                    {
                        UpdateStatus(exportStatusText, $"Exported to {exportFilenameInput.text}.yaml", Color.green);
                    }
                    else
                    {
                        UpdateStatus(exportStatusText, "Export failed", Color.red);
                    }
                }
            }
            catch (System.Exception e)
            {
                UpdateStatus(exportStatusText, $"Export error: {e.Message}", Color.red);
                Debug.LogError($"[YamlPopupManager] Export error: {e}");
            }
            finally
            {
                ShowLoading(false);
            }
        }
        
        private void RefreshPreview()
        {
            if (previewTextArea == null)
                return;
            
            try
            {
                currentYamlData = CreateYamlFromMotionEditor();
                
                if (currentYamlData != null)
                {
                    var serializer = new YamlDotNet.Serialization.SerializerBuilder()
                        .WithNamingConvention(YamlDotNet.Serialization.NamingConventions.UnderscoredNamingConvention.Instance)
                        .Build();
                    
                    string yamlContent = serializer.Serialize(currentYamlData);
                    previewTextArea.text = yamlContent;
                    
                    UpdateStatus(previewStatusText, "Preview updated", Color.green);
                }
                else
                {
                    previewTextArea.text = "No motion data to preview";
                    UpdateStatus(previewStatusText, "No data available", Color.yellow);
                }
            }
            catch (System.Exception e)
            {
                previewTextArea.text = $"Error: {e.Message}";
                UpdateStatus(previewStatusText, "Preview error", Color.red);
            }
        }
        
        private void CopyPreviewToClipboard()
        {
            if (previewTextArea != null && !string.IsNullOrEmpty(previewTextArea.text))
            {
                GUIUtility.systemCopyBuffer = previewTextArea.text;
                UpdateStatus(previewStatusText, "Copied to clipboard", Color.green);
            }
        }
        
        private void ConnectROS2()
        {
            if (yamlManager != null)
            {
                yamlManager.ConnectToROS2();
                UpdateStatus(ros2StatusText, "Connecting...", Color.yellow);
                Invoke("UpdateROS2Status", 1f);
            }
        }
        
        private void DisconnectROS2()
        {
            if (yamlManager != null)
            {
                yamlManager.DisconnectFromROS2();
                UpdateROS2Status();
            }
        }
        
        private void PublishToROS2()
        {
            if (currentYamlData == null)
            {
                currentYamlData = CreateYamlFromMotionEditor();
            }
            
            if (currentYamlData != null && yamlManager != null)
            {
                yamlManager.PublishMotionToROS2(currentYamlData);
                UpdateStatus(ros2StatusText, "Published successfully", Color.green);
            }
            else
            {
                UpdateStatus(ros2StatusText, "No data to publish", Color.yellow);
            }
        }
        
        private void UpdateROS2Status()
        {
            bool connected = yamlManager?.ros2Bridge?.isConnected ?? false;
            
            if (ros2ConnectionText != null)
            {
                ros2ConnectionText.text = connected ? "Connected" : "Disconnected";
                ros2ConnectionText.color = connected ? Color.green : Color.red;
            }
            
            if (ros2ConnectButton != null)
                ros2ConnectButton.interactable = !connected;
            
            if (ros2DisconnectButton != null)
                ros2DisconnectButton.interactable = connected;
            
            if (ros2PublishButton != null)
                ros2PublishButton.interactable = connected;
        }
        
        // Helper methods to interface with MotionEditorUI
        private MotionEditorUI.MotionData GetMotionDataFromEditor()
        {
            if (motionEditor == null)
                return null;
            
            // Use reflection to access private currentMotion field
            var field = typeof(MotionEditorUI).GetField("currentMotion", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            
            if (field != null)
            {
                return field.GetValue(motionEditor) as MotionEditorUI.MotionData;
            }
            
            return null;
        }
        
        private void SetMotionDataToEditor(MotionEditorUI.MotionData data)
        {
            if (motionEditor == null || data == null)
                return;
            
            // Use reflection to set private currentMotion field
            var field = typeof(MotionEditorUI).GetField("currentMotion",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            
            if (field != null)
            {
                field.SetValue(motionEditor, data);
            }
        }
        
        private YamlMotionData CreateYamlFromMotionEditor()
        {
            var motionData = GetMotionDataFromEditor();
            if (motionData == null)
                return null;
            
            var yamlData = new YamlMotionData
            {
                Version = "1.0",
                Motions = new List<MotionDefinition>()
            };
            
            var motionDef = new MotionDefinition
            {
                Name = motionData.name,
                MotionType = "pb_add_path",
                ExecutionMode = "pb_add",
                CoordinateFrame = "robot_base_frame",
                Parameters = new MotionParameters
                {
                    LinearSpeed = 50.0f,
                    AngularSpeed = 30.0f,
                    Acceleration = 100.0f,
                    BlendRadius = 10.0f,
                    MotionType = "linear"
                },
                Waypoints = new List<Waypoint>()
            };
            
            // Convert keyframes to waypoints
            int waypointId = 0;
            foreach (var keyframe in motionData.keyframes)
            {
                var waypoint = new Waypoint
                {
                    Id = waypointId++,
                    Type = "cartesian"
                };
                
                // Simplified conversion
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
            return yamlData;
        }
        
        private void ApplyYamlToMotionEditor(YamlMotionData yamlData)
        {
            if (yamlData == null || yamlData.Motions == null || yamlData.Motions.Count == 0)
                return;
            
            var motion = yamlData.Motions[0];
            var motionData = new MotionEditorUI.MotionData
            {
                name = motion.Name,
                description = "Imported from YAML",
                keyframes = new List<MotionEditorUI.Keyframe>(),
                duration = 10f,
                smoothMotion = true,
                smoothness = 0.5f
            };
            
            foreach (var waypoint in motion.Waypoints)
            {
                var keyframe = new MotionEditorUI.Keyframe
                {
                    time = waypoint.Id * 0.1f,
                    interpolationType = waypoint.BlendRadius > 0 ? "smooth" : "linear"
                };
                
                var pos = waypoint.GetPositionInMeters();
                var rot = waypoint.GetRotation();
                
                keyframe.jointValues[0] = pos.x * 100f;
                keyframe.jointValues[1] = pos.y * 100f;
                keyframe.jointValues[2] = pos.z * 100f;
                keyframe.jointValues[3] = rot.eulerAngles.x;
                keyframe.jointValues[4] = rot.eulerAngles.y;
                keyframe.jointValues[5] = rot.eulerAngles.z;
                
                motionData.keyframes.Add(keyframe);
            }
            
            SetMotionDataToEditor(motionData);
        }
        
        private void MergeYamlToMotionEditor(YamlMotionData yamlData)
        {
            var currentData = GetMotionDataFromEditor();
            if (currentData == null || yamlData == null || yamlData.Motions == null || yamlData.Motions.Count == 0)
                return;
            
            var motion = yamlData.Motions[0];
            
            // Add waypoints as new keyframes
            float timeOffset = currentData.keyframes.Count > 0 ? 
                currentData.keyframes.Max(k => k.time) + 0.5f : 0f;
            
            foreach (var waypoint in motion.Waypoints)
            {
                var keyframe = new MotionEditorUI.Keyframe
                {
                    time = timeOffset + waypoint.Id * 0.1f,
                    interpolationType = waypoint.BlendRadius > 0 ? "smooth" : "linear"
                };
                
                var pos = waypoint.GetPositionInMeters();
                var rot = waypoint.GetRotation();
                
                keyframe.jointValues[0] = pos.x * 100f;
                keyframe.jointValues[1] = pos.y * 100f;
                keyframe.jointValues[2] = pos.z * 100f;
                keyframe.jointValues[3] = rot.eulerAngles.x;
                keyframe.jointValues[4] = rot.eulerAngles.y;
                keyframe.jointValues[5] = rot.eulerAngles.z;
                
                currentData.keyframes.Add(keyframe);
            }
            
            SetMotionDataToEditor(currentData);
        }
        
        private void ShowLoading(bool show)
        {
            if (loadingIndicator != null)
                loadingIndicator.SetActive(show);
            
            if (progressBar != null)
                progressBar.gameObject.SetActive(show);
        }
        
        private void UpdateStatus(TextMeshProUGUI statusText, string message, Color color)
        {
            if (statusText != null)
            {
                statusText.text = message;
                statusText.color = color;
            }
            
            Debug.Log($"[YamlPopupManager] {message}");
        }
    }
}