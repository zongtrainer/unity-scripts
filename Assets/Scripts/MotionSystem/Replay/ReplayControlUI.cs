using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SmartTeaching.MotionSystem.Core;
using SmartTeaching.MotionSystem.Serialization;

namespace SmartTeaching.MotionSystem.Replay
{
    /// <summary>
    /// 리플레이 컨트롤 UI
    /// 모션 재생을 위한 전체 UI 컨트롤을 관리합니다.
    /// </summary>
    public class ReplayControlUI : MonoBehaviour
    {
        [Header("Control Buttons")]
        public Button playButton;
        public Button pauseButton;
        public Button stopButton;
        public Button previousFrameButton;
        public Button nextFrameButton;
        public Button loopButton;
        
        [Header("Speed Control")]
        public Slider speedSlider;
        public TMP_Text speedText;
        public Button[] speedPresetButtons; // 0.5x, 1x, 2x, 4x
        
        [Header("Loop Control")]
        public Toggle loopToggle;
        public Button setLoopStartButton;
        public Button setLoopEndButton;
        public Button clearLoopButton;
        public TMP_Text loopInfoText;
        public GameObject loopPanel;
        
        [Header("Visualization Options")]
        public Toggle trajectoryToggle;
        public Toggle ghostFramesToggle;
        public Toggle velocityToggle;
        public Toggle workspaceToggle;
        public Toggle keyframeMarkersToggle;
        public Slider ghostOpacitySlider;
        public TMP_Text ghostOpacityText;
        
        [Header("Motion Info")]
        public TMP_Text motionNameText;
        public TMP_Text motionInfoText;
        public TMP_Text frameInfoText;
        public TMP_Text statisticsText;
        
        [Header("File Management")]
        public Button loadMotionButton;
        public Button saveMotionButton;
        public TMP_Dropdown motionDropdown;
        
        [Header("Advanced Options")]
        public TMP_Dropdown replayModeDropdown;
        public Slider interpolationQualitySlider;
        public Toggle snapToKeyframesToggle;
        
        // 컴포넌트 참조
        private MotionReplayEngine replayEngine;
        private MotionVisualizationSystem visualization;
        private TimelineController timeline;
        private JsonMotionSerializer jsonSerializer;
        
        // 상태
        private float loopStartTime = 0f;
        private float loopEndTime = 0f;
        private bool isLoopSectionActive = false;
        private MotionDataJson currentMotion;
        
        // UI 아이콘 (옵션)
        private Sprite playIcon;
        private Sprite pauseIcon;
        private Sprite stopIcon;
        
        void Awake()
        {
            // 컴포넌트 찾기
            replayEngine = FindObjectOfType<MotionReplayEngine>();
            visualization = FindObjectOfType<MotionVisualizationSystem>();
            timeline = FindObjectOfType<TimelineController>();
            jsonSerializer = JsonMotionSerializer.Instance;
            
            // 컴포넌트 생성 (필요시)
            if (replayEngine == null)
            {
                GameObject replayObj = new GameObject("MotionReplayEngine");
                replayEngine = replayObj.AddComponent<MotionReplayEngine>();
            }
            
            if (visualization == null && replayEngine != null)
            {
                visualization = replayEngine.gameObject.AddComponent<MotionVisualizationSystem>();
            }
        }
        
        void Start()
        {
            SetupControlButtons();
            SetupSpeedControl();
            SetupLoopControl();
            SetupVisualizationOptions();
            SetupFileManagement();
            SetupAdvancedOptions();
            
            // 이벤트 구독
            if (replayEngine != null)
            {
                replayEngine.OnStateChanged += OnPlaybackStateChanged;
                replayEngine.OnProgressChanged += OnProgressChanged;
                replayEngine.OnFrameChanged += OnFrameChanged;
                replayEngine.OnPlaybackComplete += OnPlaybackComplete;
            }
            
            // 초기 UI 상태
            UpdateButtonStates(false);
            UpdateMotionInfo(null);
        }
        
        void OnDestroy()
        {
            // 이벤트 구독 해제
            if (replayEngine != null)
            {
                replayEngine.OnStateChanged -= OnPlaybackStateChanged;
                replayEngine.OnProgressChanged -= OnProgressChanged;
                replayEngine.OnFrameChanged -= OnFrameChanged;
                replayEngine.OnPlaybackComplete -= OnPlaybackComplete;
            }
        }
        
        /// <summary>
        /// 컨트롤 버튼 설정
        /// </summary>
        private void SetupControlButtons()
        {
            if (playButton != null)
            {
                playButton.onClick.AddListener(OnPlayClicked);
            }
            
            if (pauseButton != null)
            {
                pauseButton.onClick.AddListener(OnPauseClicked);
            }
            
            if (stopButton != null)
            {
                stopButton.onClick.AddListener(OnStopClicked);
            }
            
            if (previousFrameButton != null)
            {
                previousFrameButton.onClick.AddListener(OnPreviousFrameClicked);
            }
            
            if (nextFrameButton != null)
            {
                nextFrameButton.onClick.AddListener(OnNextFrameClicked);
            }
            
            if (loopButton != null)
            {
                loopButton.onClick.AddListener(OnLoopButtonClicked);
            }
        }
        
        /// <summary>
        /// 속도 제어 설정
        /// </summary>
        private void SetupSpeedControl()
        {
            if (speedSlider != null)
            {
                speedSlider.minValue = 0.1f;
                speedSlider.maxValue = 4.0f;
                speedSlider.value = 1.0f;
                
                speedSlider.onValueChanged.AddListener(OnSpeedChanged);
            }
            
            // 프리셋 버튼
            float[] presets = { 0.5f, 1.0f, 2.0f, 4.0f };
            for (int i = 0; i < speedPresetButtons?.Length && i < presets.Length; i++)
            {
                float speed = presets[i];
                int index = i;
                
                speedPresetButtons[index].onClick.AddListener(() =>
                {
                    SetPlaybackSpeed(speed);
                    HighlightSpeedPreset(index);
                });
                
                // 버튼 텍스트 설정
                TMP_Text buttonText = speedPresetButtons[index].GetComponentInChildren<TMP_Text>();
                if (buttonText != null)
                {
                    buttonText.text = $"{speed}x";
                }
            }
            
            // 기본 속도 (1x) 하이라이트
            HighlightSpeedPreset(1);
        }
        
        /// <summary>
        /// 구간 반복 설정
        /// </summary>
        private void SetupLoopControl()
        {
            if (loopToggle != null)
            {
                loopToggle.onValueChanged.AddListener(OnLoopToggleChanged);
            }
            
            if (setLoopStartButton != null)
            {
                setLoopStartButton.onClick.AddListener(OnSetLoopStart);
            }
            
            if (setLoopEndButton != null)
            {
                setLoopEndButton.onClick.AddListener(OnSetLoopEnd);
            }
            
            if (clearLoopButton != null)
            {
                clearLoopButton.onClick.AddListener(OnClearLoop);
            }
            
            // 초기 상태
            if (loopPanel != null)
            {
                loopPanel.SetActive(false);
            }
        }
        
        /// <summary>
        /// 시각화 옵션 설정
        /// </summary>
        private void SetupVisualizationOptions()
        {
            if (trajectoryToggle != null)
            {
                trajectoryToggle.onValueChanged.AddListener(OnTrajectoryToggleChanged);
                trajectoryToggle.isOn = visualization?.showTrajectory ?? true;
            }
            
            if (ghostFramesToggle != null)
            {
                ghostFramesToggle.onValueChanged.AddListener(OnGhostFramesToggleChanged);
                ghostFramesToggle.isOn = visualization?.showGhostFrames ?? true;
            }
            
            if (velocityToggle != null)
            {
                velocityToggle.onValueChanged.AddListener(OnVelocityToggleChanged);
                velocityToggle.isOn = visualization?.showVelocityVectors ?? false;
            }
            
            if (workspaceToggle != null)
            {
                workspaceToggle.onValueChanged.AddListener(OnWorkspaceToggleChanged);
                workspaceToggle.isOn = visualization?.showWorkspace ?? true;
            }
            
            if (keyframeMarkersToggle != null)
            {
                keyframeMarkersToggle.onValueChanged.AddListener(OnKeyframeMarkersToggleChanged);
                keyframeMarkersToggle.isOn = visualization?.showKeyframeMarkers ?? false;
            }
            
            if (ghostOpacitySlider != null)
            {
                ghostOpacitySlider.minValue = 0f;
                ghostOpacitySlider.maxValue = 1f;
                ghostOpacitySlider.value = visualization?.ghostAlpha ?? 0.3f;
                
                ghostOpacitySlider.onValueChanged.AddListener(OnGhostOpacityChanged);
                UpdateGhostOpacityText(ghostOpacitySlider.value);
            }
        }
        
        /// <summary>
        /// 파일 관리 설정
        /// </summary>
        private void SetupFileManagement()
        {
            if (loadMotionButton != null)
            {
                loadMotionButton.onClick.AddListener(OnLoadMotionClicked);
            }
            
            if (saveMotionButton != null)
            {
                saveMotionButton.onClick.AddListener(OnSaveMotionClicked);
            }
            
            if (motionDropdown != null)
            {
                RefreshMotionList();
                motionDropdown.onValueChanged.AddListener(OnMotionDropdownChanged);
            }
        }
        
        /// <summary>
        /// 고급 옵션 설정
        /// </summary>
        private void SetupAdvancedOptions()
        {
            if (replayModeDropdown != null)
            {
                replayModeDropdown.ClearOptions();
                replayModeDropdown.AddOptions(new System.Collections.Generic.List<string>
                {
                    "Normal", "Loop", "PingPong", "Section", "Frame"
                });
                replayModeDropdown.onValueChanged.AddListener(OnReplayModeChanged);
            }
            
            if (interpolationQualitySlider != null)
            {
                interpolationQualitySlider.minValue = 0.1f;
                interpolationQualitySlider.maxValue = 1.0f;
                interpolationQualitySlider.value = 1.0f;
                interpolationQualitySlider.onValueChanged.AddListener(OnInterpolationQualityChanged);
            }
            
            if (snapToKeyframesToggle != null)
            {
                snapToKeyframesToggle.onValueChanged.AddListener(OnSnapToKeyframesChanged);
            }
        }
        
        // === 이벤트 핸들러 ===
        
        private void OnPlayClicked()
        {
            if (replayEngine != null)
            {
                replayEngine.Play();
                Debug.Log("[ReplayUI] Play clicked");
            }
        }
        
        private void OnPauseClicked()
        {
            if (replayEngine != null)
            {
                replayEngine.Pause();
                Debug.Log("[ReplayUI] Pause clicked");
            }
        }
        
        private void OnStopClicked()
        {
            if (replayEngine != null)
            {
                replayEngine.Stop();
                Debug.Log("[ReplayUI] Stop clicked");
            }
        }
        
        private void OnPreviousFrameClicked()
        {
            if (replayEngine != null)
            {
                replayEngine.StepFrame(-1);
                
                // 타임라인에서도 이전 키프레임으로
                if (timeline != null)
                {
                    timeline.GoToPreviousKeyframe();
                }
            }
        }
        
        private void OnNextFrameClicked()
        {
            if (replayEngine != null)
            {
                replayEngine.StepFrame(1);
                
                // 타임라인에서도 다음 키프레임으로
                if (timeline != null)
                {
                    timeline.GoToNextKeyframe();
                }
            }
        }
        
        private void OnLoopButtonClicked()
        {
            if (loopPanel != null)
            {
                loopPanel.SetActive(!loopPanel.activeSelf);
            }
        }
        
        private void OnSpeedChanged(float value)
        {
            if (replayEngine != null)
            {
                replayEngine.SetPlaybackSpeed(value);
            }
            
            if (speedText != null)
            {
                speedText.text = $"{value:F1}x";
            }
        }
        
        private void OnLoopToggleChanged(bool value)
        {
            if (replayEngine != null)
            {
                replayEngine.autoLoop = value;
            }
        }
        
        private void OnSetLoopStart()
        {
            if (replayEngine != null)
            {
                loopStartTime = replayEngine.CurrentTime;
                UpdateLoopInfo();
                ApplyLoopSection();
            }
        }
        
        private void OnSetLoopEnd()
        {
            if (replayEngine != null)
            {
                loopEndTime = replayEngine.CurrentTime;
                UpdateLoopInfo();
                ApplyLoopSection();
            }
        }
        
        private void OnClearLoop()
        {
            loopStartTime = 0f;
            loopEndTime = replayEngine?.Duration ?? 0f;
            isLoopSectionActive = false;
            
            if (replayEngine != null)
            {
                replayEngine.mode = MotionReplayEngine.ReplayMode.Normal;
            }
            
            if (timeline != null)
            {
                timeline.ClearSection();
            }
            
            UpdateLoopInfo();
        }
        
        private void ApplyLoopSection()
        {
            if (replayEngine != null && loopEndTime > loopStartTime)
            {
                replayEngine.SetLoopSection(loopStartTime, loopEndTime);
                isLoopSectionActive = true;
                
                if (timeline != null)
                {
                    timeline.SetSection(loopStartTime, loopEndTime);
                }
            }
        }
        
        private void OnTrajectoryToggleChanged(bool value)
        {
            if (visualization != null)
            {
                visualization.showTrajectory = value;
                visualization.RefreshVisualization();
            }
        }
        
        private void OnGhostFramesToggleChanged(bool value)
        {
            if (visualization != null)
            {
                visualization.showGhostFrames = value;
                visualization.RefreshVisualization();
            }
        }
        
        private void OnVelocityToggleChanged(bool value)
        {
            if (visualization != null)
            {
                visualization.showVelocityVectors = value;
                visualization.RefreshVisualization();
            }
        }
        
        private void OnWorkspaceToggleChanged(bool value)
        {
            if (visualization != null)
            {
                visualization.showWorkspace = value;
                visualization.RefreshVisualization();
            }
        }
        
        private void OnKeyframeMarkersToggleChanged(bool value)
        {
            if (visualization != null)
            {
                visualization.showKeyframeMarkers = value;
                visualization.RefreshVisualization();
            }
        }
        
        private void OnGhostOpacityChanged(float value)
        {
            if (visualization != null)
            {
                visualization.ghostAlpha = value;
                visualization.UpdateGhostOpacity();
            }
            
            UpdateGhostOpacityText(value);
        }
        
        private void UpdateGhostOpacityText(float value)
        {
            if (ghostOpacityText != null)
            {
                ghostOpacityText.text = $"{(value * 100):F0}%";
            }
        }
        
        private void OnLoadMotionClicked()
        {
            // 파일 브라우저 열기 (Unity Editor에서)
            #if UNITY_EDITOR
            string path = UnityEditor.EditorUtility.OpenFilePanel("Load Motion", "Assets/MotionData/JSON", "json");
            if (!string.IsNullOrEmpty(path))
            {
                LoadMotionFromFile(path);
            }
            #else
            Debug.LogWarning("[ReplayUI] File browser not available in runtime");
            #endif
        }
        
        private void OnSaveMotionClicked()
        {
            if (currentMotion == null)
            {
                Debug.LogWarning("[ReplayUI] No motion loaded to save");
                return;
            }
            
            #if UNITY_EDITOR
            string path = UnityEditor.EditorUtility.SaveFilePanel("Save Motion", "Assets/MotionData/JSON", "motion", "json");
            if (!string.IsNullOrEmpty(path))
            {
                SaveMotionToFile(path);
            }
            #else
            Debug.LogWarning("[ReplayUI] File browser not available in runtime");
            #endif
        }
        
        private void OnMotionDropdownChanged(int index)
        {
            if (motionDropdown != null && index >= 0)
            {
                string selectedMotion = motionDropdown.options[index].text;
                LoadMotionByName(selectedMotion);
            }
        }
        
        private void OnReplayModeChanged(int index)
        {
            if (replayEngine != null)
            {
                replayEngine.mode = (MotionReplayEngine.ReplayMode)index;
                Debug.Log($"[ReplayUI] Replay mode changed to: {replayEngine.mode}");
            }
        }
        
        private void OnInterpolationQualityChanged(float value)
        {
            if (replayEngine != null)
            {
                replayEngine.interpolationQuality = value;
            }
        }
        
        private void OnSnapToKeyframesChanged(bool value)
        {
            if (timeline != null)
            {
                timeline.snapToKeyframes = value;
            }
        }
        
        // === 재생 엔진 이벤트 핸들러 ===
        
        private void OnPlaybackStateChanged(MotionReplayEngine.PlaybackState state)
        {
            UpdateButtonStates(state == MotionReplayEngine.PlaybackState.Playing);
            
            switch (state)
            {
                case MotionReplayEngine.PlaybackState.Playing:
                    Debug.Log("[ReplayUI] Playback started");
                    break;
                case MotionReplayEngine.PlaybackState.Paused:
                    Debug.Log("[ReplayUI] Playback paused");
                    break;
                case MotionReplayEngine.PlaybackState.Stopped:
                    Debug.Log("[ReplayUI] Playback stopped");
                    break;
            }
        }
        
        private void OnProgressChanged(float progress)
        {
            // Progress bar update (if exists)
            // Timeline은 자체 이벤트로 업데이트
        }
        
        private void OnFrameChanged(Core.MotionKeyframe frame)
        {
            UpdateFrameInfo(frame);
        }
        
        private void OnPlaybackComplete()
        {
            Debug.Log("[ReplayUI] Playback completed");
            
            if (!replayEngine.autoLoop && !isLoopSectionActive)
            {
                UpdateButtonStates(false);
            }
        }
        
        // === UI 업데이트 메서드 ===
        
        private void UpdateButtonStates(bool isPlaying)
        {
            if (playButton != null)
            {
                playButton.interactable = !isPlaying;
            }
            
            if (pauseButton != null)
            {
                pauseButton.interactable = isPlaying;
            }
            
            if (previousFrameButton != null)
            {
                previousFrameButton.interactable = !isPlaying;
            }
            
            if (nextFrameButton != null)
            {
                nextFrameButton.interactable = !isPlaying;
            }
        }
        
        private void UpdateMotionInfo(MotionDataJson motion)
        {
            currentMotion = motion;
            
            if (motionNameText != null)
            {
                motionNameText.text = motion?.metadata?.description ?? "No Motion Loaded";
            }
            
            if (motionInfoText != null)
            {
                if (motion != null)
                {
                    motionInfoText.text = $"Duration: {motion.motion?.duration:F2}s\n" +
                                         $"Keyframes: {motion.motion?.keyframes?.Count ?? 0}\n" +
                                         $"Robot: {motion.metadata?.robotModel}\n" +
                                         $"FPS: {motion.metadata?.fps}";
                }
                else
                {
                    motionInfoText.text = "No motion data";
                }
            }
            
            if (statisticsText != null && motion?.motion?.statistics != null)
            {
                var stats = motion.motion.statistics;
                statisticsText.text = $"Path Length: {stats.pathLength:F2}m\n" +
                                     $"Avg Speed: {stats.averageSpeed:F2}m/s\n" +
                                     $"Max Velocity: {stats.maxVelocity:F2}m/s";
            }
        }
        
        private void UpdateFrameInfo(Core.MotionKeyframe frame)
        {
            if (frameInfoText != null && frame != null)
            {
                string info = $"Time: {frame.time:F2}s\n";
                
                if (frame.ikData != null)
                {
                    info += $"Position: {frame.ikData.position.ToVector3():F3}\n";
                    info += $"Rotation: {frame.ikData.rotation.ToQuaternion().eulerAngles:F1}\n";
                }
                
                info += $"Speed: {frame.speed:F1}";
                
                frameInfoText.text = info;
            }
        }
        
        private void UpdateLoopInfo()
        {
            if (loopInfoText != null)
            {
                if (isLoopSectionActive)
                {
                    loopInfoText.text = $"Loop: {FormatTime(loopStartTime)} - {FormatTime(loopEndTime)}";
                }
                else
                {
                    loopInfoText.text = "No loop section";
                }
            }
        }
        
        private void SetPlaybackSpeed(float speed)
        {
            if (speedSlider != null)
            {
                speedSlider.value = speed;
            }
            
            if (replayEngine != null)
            {
                replayEngine.SetPlaybackSpeed(speed);
            }
        }
        
        private void HighlightSpeedPreset(int index)
        {
            // 모든 버튼 기본 색상으로
            for (int i = 0; i < speedPresetButtons?.Length; i++)
            {
                if (speedPresetButtons[i] != null)
                {
                    ColorBlock colors = speedPresetButtons[i].colors;
                    colors.normalColor = Color.white;
                    speedPresetButtons[i].colors = colors;
                }
            }
            
            // 선택된 버튼 하이라이트
            if (index >= 0 && index < speedPresetButtons?.Length && speedPresetButtons[index] != null)
            {
                ColorBlock colors = speedPresetButtons[index].colors;
                colors.normalColor = new Color(0.8f, 1f, 0.8f);
                speedPresetButtons[index].colors = colors;
            }
        }
        
        // === 파일 관리 메서드 ===
        
        private void RefreshMotionList()
        {
            if (motionDropdown == null || jsonSerializer == null) return;
            
            motionDropdown.ClearOptions();
            
            string[] files = jsonSerializer.GetAvailableJsonFiles();
            if (files != null && files.Length > 0)
            {
                motionDropdown.AddOptions(new System.Collections.Generic.List<string>(files));
            }
            else
            {
                motionDropdown.AddOptions(new System.Collections.Generic.List<string> { "No files found" });
            }
        }
        
        private async void LoadMotionFromFile(string path)
        {
            if (jsonSerializer == null) return;
            
            try
            {
                var motion = await jsonSerializer.LoadMotionFile(path);
                if (motion != null)
                {
                    LoadMotion(motion);
                    Debug.Log($"[ReplayUI] Loaded motion from: {path}");
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[ReplayUI] Failed to load motion: {e.Message}");
            }
        }
        
        private async void SaveMotionToFile(string path)
        {
            if (jsonSerializer == null || currentMotion == null) return;
            
            try
            {
                bool success = await jsonSerializer.SaveMotionFile(currentMotion, path);
                if (success)
                {
                    Debug.Log($"[ReplayUI] Saved motion to: {path}");
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[ReplayUI] Failed to save motion: {e.Message}");
            }
        }
        
        private void LoadMotionByName(string name)
        {
            string path = System.IO.Path.Combine(Application.dataPath, "MotionData", "JSON", name + ".json");
            LoadMotionFromFile(path);
        }
        
        /// <summary>
        /// 모션 로드
        /// </summary>
        public void LoadMotion(MotionDataJson motion)
        {
            if (motion == null) return;
            
            currentMotion = motion;
            
            // 엔진에 로드
            if (replayEngine != null)
            {
                replayEngine.LoadMotion(motion);
            }
            
            // 시각화 초기화
            if (visualization != null)
            {
                visualization.InitializeVisualization(motion);
            }
            
            // 타임라인 로드
            if (timeline != null)
            {
                timeline.LoadMotionTimeline(motion);
            }
            
            // UI 업데이트
            UpdateMotionInfo(motion);
            
            // 구간 초기화
            loopStartTime = 0f;
            loopEndTime = motion.motion?.duration ?? 0f;
            isLoopSectionActive = false;
            
            Debug.Log($"[ReplayUI] Motion loaded: {motion.metadata?.description}");
        }
        
        // === 유틸리티 메서드 ===
        
        private string FormatTime(float seconds)
        {
            if (seconds < 0) seconds = 0;
            
            int minutes = (int)(seconds / 60);
            float secs = seconds % 60;
            
            return $"{minutes:00}:{secs:05.2f}";
        }
    }
}