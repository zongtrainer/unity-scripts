using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using SmartTeaching.Motion.Yaml;

namespace SmartTeaching.UI
{
    /// <summary>
    /// Simple UI for controlling DirectJointRecorder
    /// </summary>
    public class DirectRecordingUI : MonoBehaviour
    {
        [Header("UI Elements")]
        public Button startButton;
        public Button stopButton;
        public Text statusText;
        public Text waypointCountText;
        
        [Header("Recorder")]
        public DirectJointRecorder recorder;
        
        void Start()
        {
            // Find recorder if not assigned
            if (recorder == null)
            {
                recorder = FindObjectOfType<DirectJointRecorder>();
                
                if (recorder == null)
                {
                    // Create recorder on robot
                    GameObject robot = GameObject.Find("rb10_1300e");
                    if (robot == null)
                    {
                        // Try finding root ArticulationBody
                        var roots = FindObjectsOfType<ArticulationBody>();
                        foreach (var ab in roots)
                        {
                            if (ab.isRoot)
                            {
                                robot = ab.gameObject;
                                break;
                            }
                        }
                    }
                    
                    if (robot != null)
                    {
                        recorder = robot.AddComponent<DirectJointRecorder>();
                        Debug.Log($"[DirectRecordingUI] Created DirectJointRecorder on {robot.name}");
                    }
                }
            }
            
            // Setup button listeners
            if (startButton != null)
            {
                startButton.onClick.AddListener(StartRecording);
            }
            
            if (stopButton != null)
            {
                stopButton.onClick.AddListener(StopRecording);
            }
            
            UpdateUI();
        }
        
        void Update()
        {
            if (recorder != null && recorder.isRecording)
            {
                UpdateWaypointCount();
            }
        }
        
        void StartRecording()
        {
            if (recorder == null)
            {
                Debug.LogError("[DirectRecordingUI] No recorder found!");
                return;
            }
            
            recorder.StartRecording();
            UpdateUI();
            
            if (statusText != null)
            {
                statusText.text = "Recording...";
                statusText.color = Color.red;
            }
        }
        
        void StopRecording()
        {
            if (recorder == null) return;
            
            recorder.StopRecording();
            UpdateUI();
            
            if (statusText != null)
            {
                statusText.text = "Stopped";
                statusText.color = Color.white;
            }
            
            // Save the recording
            StartCoroutine(SaveRecording());
        }
        
        IEnumerator SaveRecording()
        {
            yield return new WaitForSeconds(0.5f);
            
            string timestamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string fileName = $"motion_{timestamp}.yaml";
            
            // Check if recorder has waypoints
            if (recorder.recordedWaypointCount == 0)
            {
                if (statusText != null)
                {
                    statusText.text = "No waypoints to save!";
                    statusText.color = Color.yellow;
                }
                Debug.LogWarning("[DirectRecordingUI] No waypoints recorded");
                yield break;
            }
            
            // Use async operation properly in coroutine
            var saveTask = recorder.SaveRecordingAsYaml(fileName);
            
            // Wait for the task to complete
            while (!saveTask.IsCompleted)
            {
                yield return null;
            }
            
            bool saved = saveTask.Result;
            
            if (saved)
            {
                if (statusText != null)
                {
                    statusText.text = $"Saved: {fileName} ({recorder.recordedWaypointCount} waypoints)";
                    statusText.color = Color.green;
                }
                Debug.Log($"[DirectRecordingUI] Recording saved to {fileName} with {recorder.recordedWaypointCount} waypoints");
            }
            else
            {
                if (statusText != null)
                {
                    statusText.text = "Save failed!";
                    statusText.color = Color.red;
                }
                Debug.LogError("[DirectRecordingUI] Failed to save recording");
            }
        }
        
        void UpdateUI()
        {
            if (recorder == null) return;
            
            if (startButton != null)
            {
                startButton.interactable = !recorder.isRecording;
            }
            
            if (stopButton != null)
            {
                stopButton.interactable = recorder.isRecording;
            }
            
            UpdateWaypointCount();
        }
        
        void UpdateWaypointCount()
        {
            if (waypointCountText != null && recorder != null)
            {
                waypointCountText.text = $"Waypoints: {recorder.recordedWaypointCount}";
            }
        }
        
        // Editor helper to create UI
        [ContextMenu("Create Recording UI")]
        void CreateUI()
        {
            // Create canvas if needed
            Canvas canvas = FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasObj = new GameObject("Canvas");
                canvas = canvasObj.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvasObj.AddComponent<CanvasScaler>();
                canvasObj.AddComponent<GraphicRaycaster>();
            }
            
            // Create panel
            GameObject panel = new GameObject("RecordingPanel");
            panel.transform.SetParent(canvas.transform, false);
            RectTransform panelRect = panel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0, 1);
            panelRect.anchorMax = new Vector2(0, 1);
            panelRect.pivot = new Vector2(0, 1);
            panelRect.anchoredPosition = new Vector2(10, -10);
            panelRect.sizeDelta = new Vector2(200, 150);
            
            Image panelImage = panel.AddComponent<Image>();
            panelImage.color = new Color(0, 0, 0, 0.8f);
            
            // Create start button
            GameObject startBtn = new GameObject("StartButton");
            startBtn.transform.SetParent(panel.transform, false);
            RectTransform startRect = startBtn.AddComponent<RectTransform>();
            startRect.anchoredPosition = new Vector2(100, -30);
            startRect.sizeDelta = new Vector2(180, 30);
            
            Button startBtnComp = startBtn.AddComponent<Button>();
            Image startBtnImage = startBtn.AddComponent<Image>();
            startBtnImage.color = Color.green;
            
            GameObject startText = new GameObject("Text");
            startText.transform.SetParent(startBtn.transform, false);
            Text startTxt = startText.AddComponent<Text>();
            startTxt.text = "Start Recording";
            startTxt.alignment = TextAnchor.MiddleCenter;
            startTxt.color = Color.white;
            RectTransform startTxtRect = startText.GetComponent<RectTransform>();
            startTxtRect.anchorMin = Vector2.zero;
            startTxtRect.anchorMax = Vector2.one;
            startTxtRect.offsetMin = Vector2.zero;
            startTxtRect.offsetMax = Vector2.zero;
            
            startButton = startBtnComp;
            
            // Create stop button
            GameObject stopBtn = new GameObject("StopButton");
            stopBtn.transform.SetParent(panel.transform, false);
            RectTransform stopRect = stopBtn.AddComponent<RectTransform>();
            stopRect.anchoredPosition = new Vector2(100, -70);
            stopRect.sizeDelta = new Vector2(180, 30);
            
            Button stopBtnComp = stopBtn.AddComponent<Button>();
            Image stopBtnImage = stopBtn.AddComponent<Image>();
            stopBtnImage.color = Color.red;
            
            GameObject stopText = new GameObject("Text");
            stopText.transform.SetParent(stopBtn.transform, false);
            Text stopTxt = stopText.AddComponent<Text>();
            stopTxt.text = "Stop Recording";
            stopTxt.alignment = TextAnchor.MiddleCenter;
            stopTxt.color = Color.white;
            RectTransform stopTxtRect = stopText.GetComponent<RectTransform>();
            stopTxtRect.anchorMin = Vector2.zero;
            stopTxtRect.anchorMax = Vector2.one;
            stopTxtRect.offsetMin = Vector2.zero;
            stopTxtRect.offsetMax = Vector2.zero;
            
            stopButton = stopBtnComp;
            
            // Create status text
            GameObject statusObj = new GameObject("StatusText");
            statusObj.transform.SetParent(panel.transform, false);
            RectTransform statusRect = statusObj.AddComponent<RectTransform>();
            statusRect.anchoredPosition = new Vector2(100, -110);
            statusRect.sizeDelta = new Vector2(180, 20);
            
            Text statusTxtComp = statusObj.AddComponent<Text>();
            statusTxtComp.text = "Ready";
            statusTxtComp.alignment = TextAnchor.MiddleCenter;
            statusTxtComp.color = Color.white;
            
            statusText = statusTxtComp;
            
            // Create waypoint count text
            GameObject countObj = new GameObject("WaypointCount");
            countObj.transform.SetParent(panel.transform, false);
            RectTransform countRect = countObj.AddComponent<RectTransform>();
            countRect.anchoredPosition = new Vector2(100, -130);
            countRect.sizeDelta = new Vector2(180, 20);
            
            Text countTxtComp = countObj.AddComponent<Text>();
            countTxtComp.text = "Waypoints: 0";
            countTxtComp.alignment = TextAnchor.MiddleCenter;
            countTxtComp.color = Color.white;
            
            waypointCountText = countTxtComp;
            
            Debug.Log("[DirectRecordingUI] UI created successfully");
        }
    }
}