using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SmartTeaching.Core;
using SmartTeaching.Visualization;

namespace SmartTeaching.UI
{
    /// <summary>
    /// Visualization Panel UI - Controls visualization settings for point clouds and robot display
    /// </summary>
    public class VisualizationPanel : MonoBehaviour
    {
        #region Point Cloud Settings
        [Header("Point Cloud Settings")]
        [SerializeField] private TextMeshProUGUI pointCountText;
        [SerializeField] private TextMeshProUGUI fpsText;
        [SerializeField] private TextMeshProUGUI dataRateText;
        [SerializeField] private Toggle pointCloudToggle;
        [SerializeField] private Slider pointSizeSlider;
        [SerializeField] private Dropdown colorModeDropdown;
        [SerializeField] private TextMeshProUGUI pointSizeValueText;
        #endregion

        #region Visualization Toggles
        [Header("Visualization Toggles")]
        [SerializeField] private Toggle showRobotModelToggle;
        [SerializeField] private Toggle showWorkspaceToggle;
        [SerializeField] private Toggle showPathToggle;
        [SerializeField] private Toggle showGridToggle;
        [SerializeField] private Toggle showCoordinateFrameToggle;
        [SerializeField] private Toggle showJointLabelsToggle;
        #endregion

        #region Render Settings
        [Header("Render Settings")]
        [SerializeField] private Dropdown renderModeDropdown;
        [SerializeField] private Slider transparencySlider;
        [SerializeField] private TextMeshProUGUI transparencyValueText;
        [SerializeField] private Dropdown qualityDropdown;
        #endregion

        #region Color Settings
        [Header("Color Settings")]
        [SerializeField] private Button robotColorButton;
        [SerializeField] private Button pathColorButton;
        [SerializeField] private Button gridColorButton;
        [SerializeField] private Image robotColorPreview;
        [SerializeField] private Image pathColorPreview;
        [SerializeField] private Image gridColorPreview;
        #endregion

        #region Advanced Settings
        [Header("Advanced Settings")]
        [SerializeField] private Toggle autoHideUIToggle;
        [SerializeField] private Toggle showStatisticsToggle;
        [SerializeField] private Button resetViewButton;
        [SerializeField] private Button screenshotButton;
        #endregion

        #region Private Fields
        private PointCloudRenderer pointCloudRenderer;
        private GameObject robotModel;
        private GameObject workspaceVisualizer;
        private GameObject motionPath;
        private GameObject gridObject;
        
        // Current settings
        private Color robotColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        private Color pathColor = new Color(0.2f, 0.8f, 0.2f, 1f);
        private Color gridColor = new Color(0.3f, 0.3f, 0.3f, 0.5f);
        
        // Performance tracking
        private float updateInterval = 0.5f;
        private float lastUpdateTime = 0f;
        private int frameCount = 0;
        private float deltaTime = 0f;
        private float currentFPS = 0f;
        private float dataRate = 0f;
        #endregion

        #region Unity Lifecycle
        void Awake()
        {
            // Find visualization components
            pointCloudRenderer = FindFirstObjectByType<PointCloudRenderer>();
            robotModel = GameObject.Find("RobotModel");
            workspaceVisualizer = GameObject.Find("WorkspaceVisualization");
            motionPath = GameObject.Find("MotionPath");
            gridObject = GameObject.Find("Grid");
            
            InitializeUI();
        }

        void Start()
        {
            SetupEventHandlers();
            LoadSettings();
            ApplyInitialSettings();
        }

        void Update()
        {
            // Calculate FPS
            deltaTime += Time.unscaledDeltaTime;
            frameCount++;
            
            if (Time.time - lastUpdateTime >= updateInterval)
            {
                UpdatePerformanceMetrics();
                lastUpdateTime = Time.time;
            }
        }

        void OnDestroy()
        {
            SaveSettings();
        }
        #endregion

        #region Initialization
        private void InitializeUI()
        {
            // Initialize dropdowns
            InitializeColorModeDropdown();
            InitializeRenderModeDropdown();
            InitializeQualityDropdown();
            
            // Set default slider values
            if (pointSizeSlider != null)
            {
                pointSizeSlider.minValue = 0.5f;
                pointSizeSlider.maxValue = 10f;
                pointSizeSlider.value = 2f;
            }
            
            if (transparencySlider != null)
            {
                transparencySlider.minValue = 0f;
                transparencySlider.maxValue = 1f;
                transparencySlider.value = 1f;
            }
            
            // Set initial color previews
            UpdateColorPreviews();
        }

        private void InitializeColorModeDropdown()
        {
            if (colorModeDropdown == null) return;
            
            colorModeDropdown.ClearOptions();
            var options = new List<string> { "RGB", "Depth", "Height", "Normal", "Intensity", "Uniform" };
            colorModeDropdown.AddOptions(options);
            colorModeDropdown.value = 0;
        }

        private void InitializeRenderModeDropdown()
        {
            if (renderModeDropdown == null) return;
            
            renderModeDropdown.ClearOptions();
            var options = new List<string> { "Points", "Mesh", "Voxels", "Billboards", "Splats" };
            renderModeDropdown.AddOptions(options);
            renderModeDropdown.value = 0;
        }

        private void InitializeQualityDropdown()
        {
            if (qualityDropdown == null) return;
            
            qualityDropdown.ClearOptions();
            var options = new List<string> { "Low", "Medium", "High", "Ultra" };
            qualityDropdown.AddOptions(options);
            qualityDropdown.value = 2; // Default to High
        }
        #endregion

        #region Event Handlers Setup
        private void SetupEventHandlers()
        {
            // Point Cloud Settings
            if (pointCloudToggle != null)
                pointCloudToggle.onValueChanged.AddListener(OnPointCloudToggleChanged);
            
            if (pointSizeSlider != null)
                pointSizeSlider.onValueChanged.AddListener(OnPointSizeChanged);
            
            if (colorModeDropdown != null)
                colorModeDropdown.onValueChanged.AddListener(OnColorModeChanged);
            
            // Visualization Toggles
            if (showRobotModelToggle != null)
                showRobotModelToggle.onValueChanged.AddListener(OnShowRobotModelChanged);
            
            if (showWorkspaceToggle != null)
                showWorkspaceToggle.onValueChanged.AddListener(OnShowWorkspaceChanged);
            
            if (showPathToggle != null)
                showPathToggle.onValueChanged.AddListener(OnShowPathChanged);
            
            if (showGridToggle != null)
                showGridToggle.onValueChanged.AddListener(OnShowGridChanged);
            
            if (showCoordinateFrameToggle != null)
                showCoordinateFrameToggle.onValueChanged.AddListener(OnShowCoordinateFrameChanged);
            
            if (showJointLabelsToggle != null)
                showJointLabelsToggle.onValueChanged.AddListener(OnShowJointLabelsChanged);
            
            // Render Settings
            if (renderModeDropdown != null)
                renderModeDropdown.onValueChanged.AddListener(OnRenderModeChanged);
            
            if (transparencySlider != null)
                transparencySlider.onValueChanged.AddListener(OnTransparencyChanged);
            
            if (qualityDropdown != null)
                qualityDropdown.onValueChanged.AddListener(OnQualityChanged);
            
            // Color Settings
            if (robotColorButton != null)
                robotColorButton.onClick.AddListener(OnRobotColorButtonClicked);
            
            if (pathColorButton != null)
                pathColorButton.onClick.AddListener(OnPathColorButtonClicked);
            
            if (gridColorButton != null)
                gridColorButton.onClick.AddListener(OnGridColorButtonClicked);
            
            // Advanced Settings
            if (resetViewButton != null)
                resetViewButton.onClick.AddListener(OnResetViewClicked);
            
            if (screenshotButton != null)
                screenshotButton.onClick.AddListener(OnScreenshotClicked);
        }
        #endregion

        #region Point Cloud Event Handlers
        private void OnPointCloudToggleChanged(bool enabled)
        {
            if (pointCloudRenderer != null)
                pointCloudRenderer.enabled = enabled;
            
            Debug.Log($"[VisualizationPanel] Point cloud {(enabled ? "enabled" : "disabled")}");
        }

        private void OnPointSizeChanged(float value)
        {
            if (pointCloudRenderer != null)
                pointCloudRenderer.SetPointSize(value);
            
            if (pointSizeValueText != null)
                pointSizeValueText.text = value.ToString("F1");
        }

        private void OnColorModeChanged(int modeIndex)
        {
            if (pointCloudRenderer != null)
            {
                pointCloudRenderer.SetColorMode((PointCloudRenderer.ColorMode)modeIndex);
            }
        }
        #endregion

        #region Visualization Toggle Event Handlers
        private void OnShowRobotModelChanged(bool show)
        {
            if (robotModel != null)
                robotModel.SetActive(show);
        }

        private void OnShowWorkspaceChanged(bool show)
        {
            if (workspaceVisualizer != null)
                workspaceVisualizer.SetActive(show);
        }

        private void OnShowPathChanged(bool show)
        {
            if (motionPath != null)
                motionPath.SetActive(show);
        }

        private void OnShowGridChanged(bool show)
        {
            if (gridObject != null)
                gridObject.SetActive(show);
        }

        private void OnShowCoordinateFrameChanged(bool show)
        {
            GameObject coordFrame = GameObject.Find("CoordinateFrame");
            if (coordFrame != null)
                coordFrame.SetActive(show);
        }

        private void OnShowJointLabelsChanged(bool show)
        {
            GameObject[] jointLabels = GameObject.FindGameObjectsWithTag("JointLabel");
            foreach (var label in jointLabels)
            {
                label.SetActive(show);
            }
        }
        #endregion

        #region Render Settings Event Handlers
        private void OnRenderModeChanged(int modeIndex)
        {
            if (pointCloudRenderer != null)
            {
                pointCloudRenderer.SetRenderMode((PointCloudRenderer.RenderMode)modeIndex);
            }
            
            Debug.Log($"[VisualizationPanel] Render mode changed to index {modeIndex}");
        }

        private void OnTransparencyChanged(float value)
        {
            // Apply transparency to robot model
            if (robotModel != null)
            {
                Renderer[] renderers = robotModel.GetComponentsInChildren<Renderer>();
                foreach (var renderer in renderers)
                {
                    foreach (var material in renderer.materials)
                    {
                        Color color = material.color;
                        color.a = value;
                        material.color = color;
                        
                        // Enable transparency rendering
                        if (value < 1f)
                        {
                            material.SetFloat("_Mode", 3); // Transparent mode
                            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                            material.SetInt("_ZWrite", 0);
                            material.DisableKeyword("_ALPHATEST_ON");
                            material.EnableKeyword("_ALPHABLEND_ON");
                            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                            material.renderQueue = 3000;
                        }
                        else
                        {
                            material.SetFloat("_Mode", 0); // Opaque mode
                            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
                            material.SetInt("_ZWrite", 1);
                            material.DisableKeyword("_ALPHATEST_ON");
                            material.DisableKeyword("_ALPHABLEND_ON");
                            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                            material.renderQueue = -1;
                        }
                    }
                }
            }
            
            if (transparencyValueText != null)
                transparencyValueText.text = $"{(value * 100):F0}%";
        }

        private void OnQualityChanged(int qualityIndex)
        {
            // Apply quality settings
            switch (qualityIndex)
            {
                case 0: // Low
                    QualitySettings.SetQualityLevel(0);
                    break;
                case 1: // Medium
                    QualitySettings.SetQualityLevel(2);
                    break;
                case 2: // High
                    QualitySettings.SetQualityLevel(4);
                    break;
                case 3: // Ultra
                    QualitySettings.SetQualityLevel(5);
                    break;
            }
            
            Debug.Log($"[VisualizationPanel] Quality changed to {qualityDropdown.options[qualityIndex].text}");
        }
        #endregion

        #region Color Settings Event Handlers
        private void OnRobotColorButtonClicked()
        {
            // In a real implementation, this would open a color picker
            robotColor = new Color(Random.Range(0f, 1f), Random.Range(0f, 1f), Random.Range(0f, 1f), 1f);
            ApplyRobotColor();
            UpdateColorPreviews();
        }

        private void OnPathColorButtonClicked()
        {
            // In a real implementation, this would open a color picker
            pathColor = new Color(Random.Range(0f, 1f), Random.Range(0f, 1f), Random.Range(0f, 1f), 1f);
            ApplyPathColor();
            UpdateColorPreviews();
        }

        private void OnGridColorButtonClicked()
        {
            // In a real implementation, this would open a color picker
            gridColor = new Color(Random.Range(0f, 1f), Random.Range(0f, 1f), Random.Range(0f, 1f), 0.5f);
            ApplyGridColor();
            UpdateColorPreviews();
        }

        private void ApplyRobotColor()
        {
            if (robotModel != null)
            {
                Renderer[] renderers = robotModel.GetComponentsInChildren<Renderer>();
                foreach (var renderer in renderers)
                {
                    foreach (var material in renderer.materials)
                    {
                        material.color = robotColor;
                    }
                }
            }
        }

        private void ApplyPathColor()
        {
            if (motionPath != null)
            {
                LineRenderer lineRenderer = motionPath.GetComponent<LineRenderer>();
                if (lineRenderer != null)
                {
                    lineRenderer.startColor = pathColor;
                    lineRenderer.endColor = pathColor;
                }
            }
        }

        private void ApplyGridColor()
        {
            if (gridObject != null)
            {
                Renderer renderer = gridObject.GetComponent<Renderer>();
                if (renderer != null)
                {
                    renderer.material.color = gridColor;
                }
            }
        }

        private void UpdateColorPreviews()
        {
            if (robotColorPreview != null)
                robotColorPreview.color = robotColor;
            
            if (pathColorPreview != null)
                pathColorPreview.color = pathColor;
            
            if (gridColorPreview != null)
                gridColorPreview.color = gridColor;
        }
        #endregion

        #region Advanced Settings Event Handlers
        private void OnResetViewClicked()
        {
            // Reset camera to default position
            Camera mainCamera = Camera.main;
            if (mainCamera != null)
            {
                mainCamera.transform.position = new Vector3(5, 5, -5);
                mainCamera.transform.LookAt(Vector3.zero);
            }
            
            // Reset all visualization settings to defaults
            ResetToDefaults();
            
            Debug.Log("[VisualizationPanel] View reset to default");
        }

        private void OnScreenshotClicked()
        {
            StartCoroutine(TakeScreenshot());
        }

        private IEnumerator TakeScreenshot()
        {
            yield return new WaitForEndOfFrame();
            
            string timestamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string fileName = $"Screenshot_{timestamp}.png";
            string path = System.IO.Path.Combine(Application.persistentDataPath, fileName);
            
            ScreenCapture.CaptureScreenshot(path);
            
            Debug.Log($"[VisualizationPanel] Screenshot saved to: {path}");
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
            
            // Update point count
            if (pointCountText != null && pointCloudRenderer != null)
            {
                int pointCount = GetPointCount();
                pointCountText.text = $"Points: {pointCount:N0}";
            }
            
            // Calculate data rate (mock calculation)
            if (dataRateText != null)
            {
                dataRate = Random.Range(1f, 10f); // Mock data rate in MB/s
                dataRateText.text = $"Data: {dataRate:F1} MB/s";
            }
        }

        private int GetPointCount()
        {
            // This would need to be implemented based on actual point cloud system
            return Random.Range(10000, 100000);
        }
        #endregion

        #region Settings Management
        private void LoadSettings()
        {
            // Load visualization settings from PlayerPrefs
            if (showRobotModelToggle != null)
                showRobotModelToggle.isOn = PlayerPrefs.GetInt("VIS_ShowRobot", 1) == 1;
            
            if (showWorkspaceToggle != null)
                showWorkspaceToggle.isOn = PlayerPrefs.GetInt("VIS_ShowWorkspace", 1) == 1;
            
            if (showPathToggle != null)
                showPathToggle.isOn = PlayerPrefs.GetInt("VIS_ShowPath", 1) == 1;
            
            if (showGridToggle != null)
                showGridToggle.isOn = PlayerPrefs.GetInt("VIS_ShowGrid", 1) == 1;
            
            if (pointSizeSlider != null)
                pointSizeSlider.value = PlayerPrefs.GetFloat("VIS_PointSize", 2f);
            
            if (transparencySlider != null)
                transparencySlider.value = PlayerPrefs.GetFloat("VIS_Transparency", 1f);
            
            // Load colors
            robotColor = LoadColor("VIS_RobotColor", robotColor);
            pathColor = LoadColor("VIS_PathColor", pathColor);
            gridColor = LoadColor("VIS_GridColor", gridColor);
            
            UpdateColorPreviews();
        }

        private void SaveSettings()
        {
            // Save visualization settings to PlayerPrefs
            if (showRobotModelToggle != null)
                PlayerPrefs.SetInt("VIS_ShowRobot", showRobotModelToggle.isOn ? 1 : 0);
            
            if (showWorkspaceToggle != null)
                PlayerPrefs.SetInt("VIS_ShowWorkspace", showWorkspaceToggle.isOn ? 1 : 0);
            
            if (showPathToggle != null)
                PlayerPrefs.SetInt("VIS_ShowPath", showPathToggle.isOn ? 1 : 0);
            
            if (showGridToggle != null)
                PlayerPrefs.SetInt("VIS_ShowGrid", showGridToggle.isOn ? 1 : 0);
            
            if (pointSizeSlider != null)
                PlayerPrefs.SetFloat("VIS_PointSize", pointSizeSlider.value);
            
            if (transparencySlider != null)
                PlayerPrefs.SetFloat("VIS_Transparency", transparencySlider.value);
            
            // Save colors
            SaveColor("VIS_RobotColor", robotColor);
            SaveColor("VIS_PathColor", pathColor);
            SaveColor("VIS_GridColor", gridColor);
            
            PlayerPrefs.Save();
        }

        private Color LoadColor(string key, Color defaultColor)
        {
            return new Color(
                PlayerPrefs.GetFloat(key + "_R", defaultColor.r),
                PlayerPrefs.GetFloat(key + "_G", defaultColor.g),
                PlayerPrefs.GetFloat(key + "_B", defaultColor.b),
                PlayerPrefs.GetFloat(key + "_A", defaultColor.a)
            );
        }

        private void SaveColor(string key, Color color)
        {
            PlayerPrefs.SetFloat(key + "_R", color.r);
            PlayerPrefs.SetFloat(key + "_G", color.g);
            PlayerPrefs.SetFloat(key + "_B", color.b);
            PlayerPrefs.SetFloat(key + "_A", color.a);
        }

        private void ApplyInitialSettings()
        {
            // Apply loaded settings to visualization objects
            ApplyRobotColor();
            ApplyPathColor();
            ApplyGridColor();
        }

        private void ResetToDefaults()
        {
            // Reset all toggles
            if (showRobotModelToggle != null) showRobotModelToggle.isOn = true;
            if (showWorkspaceToggle != null) showWorkspaceToggle.isOn = true;
            if (showPathToggle != null) showPathToggle.isOn = true;
            if (showGridToggle != null) showGridToggle.isOn = true;
            if (pointCloudToggle != null) pointCloudToggle.isOn = true;
            
            // Reset sliders
            if (pointSizeSlider != null) pointSizeSlider.value = 2f;
            if (transparencySlider != null) transparencySlider.value = 1f;
            
            // Reset dropdowns
            if (colorModeDropdown != null) colorModeDropdown.value = 0;
            if (renderModeDropdown != null) renderModeDropdown.value = 0;
            if (qualityDropdown != null) qualityDropdown.value = 2;
            
            // Reset colors
            robotColor = new Color(0.7f, 0.7f, 0.7f, 1f);
            pathColor = new Color(0.2f, 0.8f, 0.2f, 1f);
            gridColor = new Color(0.3f, 0.3f, 0.3f, 0.5f);
            
            ApplyRobotColor();
            ApplyPathColor();
            ApplyGridColor();
            UpdateColorPreviews();
        }
        #endregion

        #region Public API
        public void SetPointCloudEnabled(bool enabled)
        {
            if (pointCloudToggle != null)
                pointCloudToggle.isOn = enabled;
        }

        public void SetRenderMode(int modeIndex)
        {
            if (renderModeDropdown != null)
                renderModeDropdown.value = modeIndex;
        }

        public void SetQuality(int qualityIndex)
        {
            if (qualityDropdown != null)
                qualityDropdown.value = qualityIndex;
        }

        public float GetCurrentFPS()
        {
            return currentFPS;
        }

        public void RefreshVisualization()
        {
            // Force refresh all visualization components
            OnPointCloudToggleChanged(pointCloudToggle?.isOn ?? false);
            OnShowRobotModelChanged(showRobotModelToggle?.isOn ?? true);
            OnShowWorkspaceChanged(showWorkspaceToggle?.isOn ?? true);
            OnShowPathChanged(showPathToggle?.isOn ?? true);
            OnShowGridChanged(showGridToggle?.isOn ?? true);
        }
        #endregion
    }
}