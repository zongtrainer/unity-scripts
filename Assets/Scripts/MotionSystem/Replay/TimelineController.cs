using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using SmartTeaching.MotionSystem.Core;

namespace SmartTeaching.MotionSystem.Replay
{
    /// <summary>
    /// 타임라인 컨트롤러
    /// 모션 재생 타임라인 UI를 관리합니다.
    /// </summary>
    public class TimelineController : MonoBehaviour
    {
        [Header("UI References")]
        public Slider timelineSlider;
        public TMP_Text currentTimeText;
        public TMP_Text totalTimeText;
        public Image progressFill;
        public RectTransform playhead;
        public GameObject keyframeMarkerPrefab;
        
        [Header("Keyframe Visualization")]
        public Transform keyframeContainer;
        public Color normalKeyframeColor = Color.blue;
        public Color selectedKeyframeColor = Color.yellow;
        public Color sectionColor = new Color(0, 1, 0, 0.3f);
        public Image sectionHighlight;
        
        [Header("Settings")]
        public float scrubSensitivity = 0.1f;
        public bool snapToKeyframes = false;
        public float snapDistance = 5f; // pixels
        
        private MotionReplayEngine replayEngine;
        private MotionDataJson currentMotion;
        private List<GameObject> keyframeMarkers;
        private List<float> keyframeTimes;
        private bool isDragging = false;
        private int selectedKeyframeIndex = -1;
        private float sectionStart = 0f;
        private float sectionEnd = 0f;
        
        void Awake()
        {
            keyframeMarkers = new List<GameObject>();
            keyframeTimes = new List<float>();
            
            // Replay Engine 참조
            replayEngine = GetComponentInParent<MotionReplayEngine>();
            if (replayEngine == null)
            {
                replayEngine = FindObjectOfType<MotionReplayEngine>();
            }
        }
        
        void Start()
        {
            SetupTimelineEvents();
            
            // Replay Engine 이벤트 구독
            if (replayEngine != null)
            {
                replayEngine.OnProgressChanged += UpdateProgress;
                replayEngine.OnFrameChanged += OnFrameChanged;
                replayEngine.OnStateChanged += OnPlaybackStateChanged;
            }
        }
        
        void OnDestroy()
        {
            // 이벤트 구독 해제
            if (replayEngine != null)
            {
                replayEngine.OnProgressChanged -= UpdateProgress;
                replayEngine.OnFrameChanged -= OnFrameChanged;
                replayEngine.OnStateChanged -= OnPlaybackStateChanged;
            }
        }
        
        /// <summary>
        /// 타임라인 이벤트 설정
        /// </summary>
        private void SetupTimelineEvents()
        {
            if (timelineSlider != null)
            {
                timelineSlider.onValueChanged.AddListener(OnTimelineChanged);
                
                // 드래그 이벤트 설정
                var sliderEvents = timelineSlider.gameObject.GetComponent<EventTrigger>();
                if (sliderEvents == null)
                {
                    sliderEvents = timelineSlider.gameObject.AddComponent<EventTrigger>();
                }
                
                // Pointer Down
                var pointerDown = new EventTrigger.Entry();
                pointerDown.eventID = EventTriggerType.PointerDown;
                pointerDown.callback.AddListener((data) => OnSliderDragStart());
                sliderEvents.triggers.Add(pointerDown);
                
                // Pointer Up
                var pointerUp = new EventTrigger.Entry();
                pointerUp.eventID = EventTriggerType.PointerUp;
                pointerUp.callback.AddListener((data) => OnSliderDragEnd());
                sliderEvents.triggers.Add(pointerUp);
                
                // Scroll (for fine control)
                var scroll = new EventTrigger.Entry();
                scroll.eventID = EventTriggerType.Scroll;
                scroll.callback.AddListener((data) => OnTimelineScroll(((PointerEventData)data).scrollDelta));
                sliderEvents.triggers.Add(scroll);
            }
        }
        
        /// <summary>
        /// 모션 타임라인 로드
        /// </summary>
        public void LoadMotionTimeline(MotionDataJson motion)
        {
            if (motion == null)
            {
                Debug.LogWarning("[Timeline] Cannot load null motion");
                return;
            }
            
            currentMotion = motion;
            
            // 타임라인 설정
            if (timelineSlider != null)
            {
                timelineSlider.minValue = 0;
                timelineSlider.maxValue = motion.motion?.duration ?? 0f;
                timelineSlider.value = 0;
            }
            
            // 시간 표시 업데이트
            UpdateTimeDisplay(0);
            if (totalTimeText != null)
            {
                totalTimeText.text = FormatTime(motion.motion?.duration ?? 0f);
            }
            
            // 키프레임 마커 생성
            CreateKeyframeMarkers();
            
            Debug.Log($"[Timeline] Loaded motion with {motion.motion?.keyframes?.Count ?? 0} keyframes");
        }
        
        /// <summary>
        /// 키프레임 마커 생성
        /// </summary>
        private void CreateKeyframeMarkers()
        {
            // 기존 마커 제거
            ClearKeyframeMarkers();
            
            if (currentMotion?.motion?.keyframes == null || keyframeContainer == null)
                return;
                
            float duration = currentMotion.motion.duration;
            if (duration <= 0) return;
            
            // 새 마커 생성
            foreach (var keyframe in currentMotion.motion.keyframes)
            {
                GameObject marker = CreateKeyframeMarker(keyframe, duration);
                if (marker != null)
                {
                    keyframeMarkers.Add(marker);
                    keyframeTimes.Add(keyframe.time);
                }
            }
            
            Debug.Log($"[Timeline] Created {keyframeMarkers.Count} keyframe markers");
        }
        
        /// <summary>
        /// 개별 키프레임 마커 생성
        /// </summary>
        private GameObject CreateKeyframeMarker(Core.MotionKeyframe keyframe, float duration)
        {
            if (keyframeMarkerPrefab == null)
            {
                // 프리팹이 없으면 기본 마커 생성
                GameObject marker = new GameObject("KeyframeMarker");
                marker.transform.SetParent(keyframeContainer, false);
                
                Image img = marker.AddComponent<Image>();
                img.color = normalKeyframeColor;
                
                RectTransform rt = marker.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(2, 20);
                
                SetKeyframeMarkerPosition(rt, keyframe.time, duration);
                
                // 클릭 이벤트 추가
                Button btn = marker.AddComponent<Button>();
                int index = keyframeTimes.Count;
                btn.onClick.AddListener(() => OnKeyframeClicked(index));
                
                return marker;
            }
            else
            {
                GameObject marker = Instantiate(keyframeMarkerPrefab, keyframeContainer);
                
                // 위치 설정
                RectTransform rt = marker.GetComponent<RectTransform>();
                SetKeyframeMarkerPosition(rt, keyframe.time, duration);
                
                // 색상 설정
                Image img = marker.GetComponent<Image>();
                if (img != null)
                {
                    img.color = normalKeyframeColor;
                }
                
                // 툴팁 설정
                AddKeyframeTooltip(marker, keyframe);
                
                // 클릭 이벤트
                Button btn = marker.GetComponent<Button>();
                if (btn == null)
                {
                    btn = marker.AddComponent<Button>();
                }
                int index = keyframeTimes.Count;
                btn.onClick.AddListener(() => OnKeyframeClicked(index));
                
                return marker;
            }
        }
        
        /// <summary>
        /// 키프레임 마커 위치 설정
        /// </summary>
        private void SetKeyframeMarkerPosition(RectTransform rt, float time, float duration)
        {
            float normalizedPos = time / duration;
            rt.anchorMin = new Vector2(normalizedPos, 0);
            rt.anchorMax = new Vector2(normalizedPos, 1);
            rt.anchoredPosition = Vector2.zero;
            rt.offsetMin = new Vector2(-1, 0);
            rt.offsetMax = new Vector2(1, 0);
        }
        
        /// <summary>
        /// 키프레임 툴팁 추가
        /// </summary>
        private void AddKeyframeTooltip(GameObject marker, Core.MotionKeyframe keyframe)
        {
            // 간단한 툴팁 구현
            var tooltipTrigger = marker.AddComponent<SimpleTooltip>();
            tooltipTrigger.tooltipText = $"Time: {keyframe.time:F2}s\n" +
                                        $"Type: {keyframe.type}\n" +
                                        $"Speed: {keyframe.speed:F1}";
        }
        
        /// <summary>
        /// 키프레임 마커 제거
        /// </summary>
        private void ClearKeyframeMarkers()
        {
            foreach (var marker in keyframeMarkers)
            {
                if (marker != null)
                {
                    Destroy(marker);
                }
            }
            keyframeMarkers.Clear();
            keyframeTimes.Clear();
        }
        
        /// <summary>
        /// 타임라인 값 변경 처리
        /// </summary>
        private void OnTimelineChanged(float value)
        {
            if (isDragging && replayEngine != null)
            {
                // 키프레임 스냅
                if (snapToKeyframes)
                {
                    value = GetSnappedTime(value);
                    timelineSlider.SetValueWithoutNotify(value);
                }
                
                replayEngine.Seek(value);
            }
            
            UpdateTimeDisplay(value);
            UpdatePlayhead(value);
        }
        
        /// <summary>
        /// 슬라이더 드래그 시작
        /// </summary>
        private void OnSliderDragStart()
        {
            isDragging = true;
            
            // 재생 중이면 일시정지
            if (replayEngine != null && replayEngine.State == MotionReplayEngine.PlaybackState.Playing)
            {
                replayEngine.Pause();
            }
        }
        
        /// <summary>
        /// 슬라이더 드래그 종료
        /// </summary>
        private void OnSliderDragEnd()
        {
            isDragging = false;
        }
        
        /// <summary>
        /// 타임라인 스크롤 처리
        /// </summary>
        private void OnTimelineScroll(Vector2 scrollDelta)
        {
            if (timelineSlider != null && replayEngine != null)
            {
                float scrollAmount = scrollDelta.y * scrubSensitivity;
                float newTime = replayEngine.CurrentTime + scrollAmount;
                
                newTime = Mathf.Clamp(newTime, 0f, replayEngine.Duration);
                
                timelineSlider.value = newTime;
                replayEngine.Seek(newTime);
            }
        }
        
        /// <summary>
        /// 키프레임 클릭 처리
        /// </summary>
        private void OnKeyframeClicked(int index)
        {
            if (index >= 0 && index < keyframeTimes.Count)
            {
                selectedKeyframeIndex = index;
                float time = keyframeTimes[index];
                
                // 해당 시간으로 이동
                if (replayEngine != null)
                {
                    replayEngine.Seek(time);
                }
                
                if (timelineSlider != null)
                {
                    timelineSlider.value = time;
                }
                
                // 마커 하이라이트
                HighlightKeyframe(index);
                
                Debug.Log($"[Timeline] Jumped to keyframe {index} at {time:F2}s");
            }
        }
        
        /// <summary>
        /// 키프레임 하이라이트
        /// </summary>
        private void HighlightKeyframe(int index)
        {
            for (int i = 0; i < keyframeMarkers.Count; i++)
            {
                if (keyframeMarkers[i] != null)
                {
                    Image img = keyframeMarkers[i].GetComponent<Image>();
                    if (img != null)
                    {
                        img.color = (i == index) ? selectedKeyframeColor : normalKeyframeColor;
                    }
                }
            }
        }
        
        /// <summary>
        /// 시간 표시 업데이트
        /// </summary>
        private void UpdateTimeDisplay(float time)
        {
            if (currentTimeText != null)
            {
                currentTimeText.text = FormatTime(time);
            }
            
            if (progressFill != null && currentMotion != null)
            {
                float progress = currentMotion.motion.duration > 0 
                    ? time / currentMotion.motion.duration 
                    : 0f;
                progressFill.fillAmount = progress;
            }
        }
        
        /// <summary>
        /// 플레이헤드 업데이트
        /// </summary>
        private void UpdatePlayhead(float time)
        {
            if (playhead != null && currentMotion != null)
            {
                float normalizedPos = currentMotion.motion.duration > 0 
                    ? time / currentMotion.motion.duration 
                    : 0f;
                    
                playhead.anchorMin = new Vector2(normalizedPos, 0);
                playhead.anchorMax = new Vector2(normalizedPos, 1);
            }
        }
        
        /// <summary>
        /// 진행률 업데이트 (ReplayEngine 이벤트)
        /// </summary>
        private void UpdateProgress(float progress)
        {
            if (!isDragging && timelineSlider != null && currentMotion != null)
            {
                float time = progress * currentMotion.motion.duration;
                timelineSlider.SetValueWithoutNotify(time);
                UpdateTimeDisplay(time);
                UpdatePlayhead(time);
            }
        }
        
        /// <summary>
        /// 프레임 변경 처리 (ReplayEngine 이벤트)
        /// </summary>
        private void OnFrameChanged(Core.MotionKeyframe frame)
        {
            // 현재 프레임에 해당하는 키프레임 마커 찾기
            int nearestIndex = FindNearestKeyframeIndex(frame.time);
            if (nearestIndex != selectedKeyframeIndex)
            {
                selectedKeyframeIndex = nearestIndex;
                HighlightKeyframe(nearestIndex);
            }
        }
        
        /// <summary>
        /// 재생 상태 변경 처리
        /// </summary>
        private void OnPlaybackStateChanged(MotionReplayEngine.PlaybackState state)
        {
            // UI 상태 업데이트
            switch (state)
            {
                case MotionReplayEngine.PlaybackState.Playing:
                    if (timelineSlider != null)
                    {
                        timelineSlider.interactable = true;
                    }
                    break;
                    
                case MotionReplayEngine.PlaybackState.Stopped:
                    UpdateTimeDisplay(0);
                    UpdatePlayhead(0);
                    selectedKeyframeIndex = -1;
                    HighlightKeyframe(-1);
                    break;
            }
        }
        
        /// <summary>
        /// 구간 설정
        /// </summary>
        public void SetSection(float start, float end)
        {
            sectionStart = Mathf.Max(0, start);
            sectionEnd = Mathf.Min(currentMotion?.motion?.duration ?? 0f, end);
            
            UpdateSectionHighlight();
            
            if (replayEngine != null)
            {
                replayEngine.SetLoopSection(sectionStart, sectionEnd);
            }
        }
        
        /// <summary>
        /// 구간 하이라이트 업데이트
        /// </summary>
        private void UpdateSectionHighlight()
        {
            if (sectionHighlight != null && currentMotion != null)
            {
                float duration = currentMotion.motion.duration;
                if (duration > 0 && sectionEnd > sectionStart)
                {
                    sectionHighlight.gameObject.SetActive(true);
                    
                    RectTransform rt = sectionHighlight.rectTransform;
                    float startNorm = sectionStart / duration;
                    float endNorm = sectionEnd / duration;
                    
                    rt.anchorMin = new Vector2(startNorm, 0);
                    rt.anchorMax = new Vector2(endNorm, 1);
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    
                    sectionHighlight.color = sectionColor;
                }
                else
                {
                    sectionHighlight.gameObject.SetActive(false);
                }
            }
        }
        
        /// <summary>
        /// 구간 초기화
        /// </summary>
        public void ClearSection()
        {
            sectionStart = 0;
            sectionEnd = currentMotion?.motion?.duration ?? 0f;
            
            if (sectionHighlight != null)
            {
                sectionHighlight.gameObject.SetActive(false);
            }
            
            if (replayEngine != null)
            {
                replayEngine.mode = MotionReplayEngine.ReplayMode.Normal;
            }
        }
        
        /// <summary>
        /// 키프레임 스냅
        /// </summary>
        private float GetSnappedTime(float time)
        {
            if (keyframeTimes.Count == 0)
                return time;
                
            float nearestTime = time;
            float minDistance = float.MaxValue;
            
            foreach (float kfTime in keyframeTimes)
            {
                float distance = Mathf.Abs(kfTime - time);
                if (distance < minDistance && distance < snapDistance * 0.01f * currentMotion.motion.duration)
                {
                    minDistance = distance;
                    nearestTime = kfTime;
                }
            }
            
            return nearestTime;
        }
        
        /// <summary>
        /// 가장 가까운 키프레임 인덱스 찾기
        /// </summary>
        private int FindNearestKeyframeIndex(float time)
        {
            if (keyframeTimes.Count == 0)
                return -1;
                
            int nearestIndex = 0;
            float minDistance = float.MaxValue;
            
            for (int i = 0; i < keyframeTimes.Count; i++)
            {
                float distance = Mathf.Abs(keyframeTimes[i] - time);
                if (distance < minDistance)
                {
                    minDistance = distance;
                    nearestIndex = i;
                }
            }
            
            return nearestIndex;
        }
        
        /// <summary>
        /// 시간 포맷팅
        /// </summary>
        private string FormatTime(float seconds)
        {
            if (seconds < 0) seconds = 0;
            
            int minutes = (int)(seconds / 60);
            float secs = seconds % 60;
            int milliseconds = (int)((secs - (int)secs) * 100);
            
            return $"{minutes:00}:{(int)secs:00}.{milliseconds:00}";
        }
        
        /// <summary>
        /// 다음 키프레임으로 이동
        /// </summary>
        public void GoToNextKeyframe()
        {
            if (replayEngine == null || keyframeTimes.Count == 0)
                return;
                
            float currentTime = replayEngine.CurrentTime;
            
            for (int i = 0; i < keyframeTimes.Count; i++)
            {
                if (keyframeTimes[i] > currentTime + 0.01f)
                {
                    OnKeyframeClicked(i);
                    break;
                }
            }
        }
        
        /// <summary>
        /// 이전 키프레임으로 이동
        /// </summary>
        public void GoToPreviousKeyframe()
        {
            if (replayEngine == null || keyframeTimes.Count == 0)
                return;
                
            float currentTime = replayEngine.CurrentTime;
            
            for (int i = keyframeTimes.Count - 1; i >= 0; i--)
            {
                if (keyframeTimes[i] < currentTime - 0.01f)
                {
                    OnKeyframeClicked(i);
                    break;
                }
            }
        }
    }
    
    /// <summary>
    /// 간단한 툴팁 컴포넌트
    /// </summary>
    public class SimpleTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public string tooltipText;
        private static GameObject tooltipObject;
        private static TMP_Text tooltipTextComponent;
        
        public void OnPointerEnter(PointerEventData eventData)
        {
            ShowTooltip();
        }
        
        public void OnPointerExit(PointerEventData eventData)
        {
            HideTooltip();
        }
        
        private void ShowTooltip()
        {
            if (string.IsNullOrEmpty(tooltipText))
                return;
                
            if (tooltipObject == null)
            {
                CreateTooltip();
            }
            
            if (tooltipTextComponent != null)
            {
                tooltipTextComponent.text = tooltipText;
            }
            
            tooltipObject.SetActive(true);
            tooltipObject.transform.position = Input.mousePosition + new Vector3(10, 10, 0);
        }
        
        private void HideTooltip()
        {
            if (tooltipObject != null)
            {
                tooltipObject.SetActive(false);
            }
        }
        
        private void CreateTooltip()
        {
            Canvas canvas = FindObjectOfType<Canvas>();
            if (canvas == null)
                return;
                
            tooltipObject = new GameObject("Tooltip");
            tooltipObject.transform.SetParent(canvas.transform, false);
            
            Image bg = tooltipObject.AddComponent<Image>();
            bg.color = new Color(0, 0, 0, 0.8f);
            
            RectTransform rt = tooltipObject.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(200, 60);
            
            GameObject textObj = new GameObject("Text");
            textObj.transform.SetParent(tooltipObject.transform, false);
            
            tooltipTextComponent = textObj.AddComponent<TextMeshProUGUI>();
            tooltipTextComponent.text = "";
            tooltipTextComponent.fontSize = 12;
            tooltipTextComponent.color = Color.white;
            tooltipTextComponent.alignment = TextAlignmentOptions.Center;
            
            RectTransform textRt = textObj.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(5, 5);
            textRt.offsetMax = new Vector2(-5, -5);
            
            tooltipObject.SetActive(false);
        }
    }
}