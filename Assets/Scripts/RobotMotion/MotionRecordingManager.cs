using UnityEngine;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;

namespace SmartTeaching.RobotMotion
{
    public class MotionRecordingManager : MonoBehaviour
    {
        #region Singleton Pattern
        private static MotionRecordingManager _instance;
        public static MotionRecordingManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<MotionRecordingManager>();
                    if (_instance == null)
                    {
                        GameObject go = new GameObject("MotionRecordingManager");
                        _instance = go.AddComponent<MotionRecordingManager>();
                    }
                }
                return _instance;
            }
        }
        #endregion

        #region Public Properties
        public RecordingState CurrentState { get; private set; } = RecordingState.Idle;
        public RecordingSession CurrentSession { get; private set; }
        
        private float _recordingFPS = 10f;
        public float RecordingFPS 
        { 
            get { return _recordingFPS; }
            set 
            { 
                _recordingFPS = value;
                frameInterval = 1f / _recordingFPS;
                Debug.Log($"[MotionRecordingManager] Frame interval updated to {frameInterval:F3}s ({_recordingFPS} FPS)");
            }
        }
        
        public bool AutoKeyframeReduction { get; set; } = true;
        public float KeyframeThreshold { get; set; } = 0.01f;
        
        // Link6 Override Settings
        public bool ForceLink6Angle { get; set; } = true;
        public float Link6FixedAngle { get; set; } = 180f;
        #endregion

        #region Events
        public event Action<RecordingState> OnRecordingStateChanged;
        public event Action<RecordingSession> OnRecordingStarted;
        public event Action<RecordingSession> OnRecordingStopped;
        public event Action<RecordingFrame> OnFrameRecorded;
        #endregion

        #region Private Fields
        private GameObject robotRoot;
        private List<ArticulationBody> jointBodies;
        private Transform tcpTransform;
        private float recordingTimer = 0f;
        private float frameInterval;
        private RecordingFrame lastFrame;
        private Queue<RecordingFrame> frameBuffer;
        private const int BUFFER_SIZE = 1800;
        #endregion

        #region Unity Lifecycle
        void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            DontDestroyOnLoad(gameObject);
            
            // Initialize frame interval using the property setter for proper update
            RecordingFPS = _recordingFPS;  // This will set frameInterval correctly
            frameBuffer = new Queue<RecordingFrame>(BUFFER_SIZE);
        }

        void Start()
        {
            InitializeRobotReferences();
        }

        void Update()
        {
            HandleKeyboardInput();
            
            if (CurrentState == RecordingState.Recording)
            {
                UpdateRecording();
            }
        }
        #endregion

        #region Public Methods
        public void StartRecording(string sessionName = null)
        {
            if (CurrentState != RecordingState.Idle)
            {
                Debug.LogWarning("Cannot start recording: Already in progress");
                return;
            }

            CurrentSession = new RecordingSession
            {
                sessionId = GenerateSessionId(),
                sessionName = sessionName ?? $"Recording_{DateTime.Now:HHmmss}",
                startTime = DateTime.Now,
                frames = new List<RecordingFrame>(),
                frameRate = (int)_recordingFPS  // Use current FPS setting
            };

            CurrentState = RecordingState.Recording;
            recordingTimer = 0f;
            frameBuffer.Clear();
            
            OnRecordingStateChanged?.Invoke(CurrentState);
            OnRecordingStarted?.Invoke(CurrentSession);
            
            Debug.Log($"[Recording] Started session: {CurrentSession.sessionId}");
        }

        public void StopRecording()
        {
            if (CurrentState != RecordingState.Recording && CurrentState != RecordingState.Paused)
            {
                Debug.LogWarning("No active recording to stop");
                return;
            }

            ProcessFrameBuffer();
            
            CurrentSession.duration = recordingTimer;
            CurrentSession.endTime = DateTime.Now;
            
            CurrentState = RecordingState.Idle;
            
            OnRecordingStateChanged?.Invoke(CurrentState);
            OnRecordingStopped?.Invoke(CurrentSession);
            
            Debug.Log($"[Recording] Stopped. Duration: {CurrentSession.duration:F2}s, Frames: {CurrentSession.frames.Count}");
            
            _ = SaveSessionAsync(CurrentSession);
        }

        public void PauseRecording()
        {
            if (CurrentState == RecordingState.Recording)
            {
                CurrentState = RecordingState.Paused;
                OnRecordingStateChanged?.Invoke(CurrentState);
            }
        }

        public void ResumeRecording()
        {
            if (CurrentState == RecordingState.Paused)
            {
                CurrentState = RecordingState.Recording;
                OnRecordingStateChanged?.Invoke(CurrentState);
            }
        }

        public void CancelRecording()
        {
            CurrentState = RecordingState.Idle;
            CurrentSession = null;
            frameBuffer.Clear();
            OnRecordingStateChanged?.Invoke(CurrentState);
            Debug.Log("[Recording] Cancelled");
        }

        public float GetRecordingTime()
        {
            return CurrentState != RecordingState.Idle ? recordingTimer : 0f;
        }

        public int GetFrameCount()
        {
            return CurrentSession?.frames?.Count ?? 0;
        }
        #endregion

        #region Private Methods
        private void InitializeRobotReferences()
        {
            robotRoot = GameObject.Find("rb10_1300e");
            if (robotRoot == null)
            {
                robotRoot = GameObject.Find("RB10-1300e");
            }
            if (robotRoot == null)
            {
                robotRoot = GameObject.Find("Robot");
            }
            
            if (robotRoot == null)
            {
                Debug.LogWarning("[Recording] Robot root not found! Creating placeholder.");
                robotRoot = new GameObject("Robot");
            }

            jointBodies = new List<ArticulationBody>();
            for (int i = 1; i <= 6; i++)
            {
                Transform link = FindDeepChild(robotRoot.transform, $"link{i}");
                if (link == null)
                    link = FindDeepChild(robotRoot.transform, $"joint{i}");
                
                if (link != null)
                {
                    ArticulationBody ab = link.GetComponent<ArticulationBody>();
                    if (ab != null)
                    {
                        jointBodies.Add(ab);
                    }
                }
            }

            tcpTransform = FindDeepChild(robotRoot.transform, "tcp");
            if (tcpTransform == null)
            {
                tcpTransform = FindDeepChild(robotRoot.transform, "link6");
            }
            if (tcpTransform == null && robotRoot != null)
            {
                tcpTransform = robotRoot.transform;
            }

            Debug.Log($"[Recording] Initialized with {jointBodies.Count} joints");
        }

        private void HandleKeyboardInput()
        {
            if (Input.GetKeyDown(KeyCode.N))
            {
                StartRecording();
            }
            
            if (Input.GetKeyDown(KeyCode.M))
            {
                StopRecording();
            }
            
            if (Input.GetKeyDown(KeyCode.Space))
            {
                if (CurrentState == RecordingState.Recording)
                    PauseRecording();
                else if (CurrentState == RecordingState.Paused)
                    ResumeRecording();
            }
            
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (CurrentState != RecordingState.Idle)
                    CancelRecording();
            }
        }

        private void UpdateRecording()
        {
            recordingTimer += Time.deltaTime;
            
            if (recordingTimer >= CurrentSession.frames.Count * frameInterval)
            {
                RecordFrame();
            }
        }

        private void RecordFrame()
        {
            var frame = new RecordingFrame
            {
                timestamp = recordingTimer,
                jointAngles = GetCurrentJointAngles(),
                tcpPosition = tcpTransform != null ? tcpTransform.position : Vector3.zero,
                tcpRotation = tcpTransform != null ? tcpTransform.rotation : Quaternion.identity,
                metadata = new Dictionary<string, float>
                {
                    ["velocity"] = CalculateVelocity(),
                    ["acceleration"] = CalculateAcceleration()
                }
            };

            if (AutoKeyframeReduction && lastFrame != null)
            {
                if (!IsSignificantChange(frame, lastFrame))
                {
                    return;
                }
            }

            frameBuffer.Enqueue(frame);
            if (frameBuffer.Count > BUFFER_SIZE)
            {
                frameBuffer.Dequeue();
            }

            CurrentSession.frames.Add(frame);
            lastFrame = frame;
            
            OnFrameRecorded?.Invoke(frame);
        }

        private float[] GetCurrentJointAngles()
        {
            float[] angles = new float[6];
            
            for (int i = 0; i < 6; i++)
            {
                if (i < jointBodies.Count && jointBodies[i] != null)
                {
                    if (jointBodies[i].jointType == ArticulationJointType.RevoluteJoint)
                    {
                        angles[i] = jointBodies[i].jointPosition[0] * Mathf.Rad2Deg;
                        
                        // Joint 6 (index 5) 고정 각도 적용
                        if (i == 5 && ForceLink6Angle)
                        {
                            angles[i] = Link6FixedAngle;
                            Debug.Log($"[Recording] Joint 6 forced to fixed angle: {Link6FixedAngle:F2}°");
                        }
                    }
                }
                else
                {
                    // 연결되지 않은 조인트의 경우에도 Joint 6 고정 처리
                    if (i == 5 && ForceLink6Angle)
                    {
                        angles[i] = Link6FixedAngle;
                    }
                    else
                    {
                        angles[i] = UnityEngine.Random.Range(-45f, 45f);
                    }
                }
            }
            
            return angles;
        }

        private bool IsSignificantChange(RecordingFrame current, RecordingFrame last)
        {
            for (int i = 0; i < current.jointAngles.Length; i++)
            {
                float change = Mathf.Abs(current.jointAngles[i] - last.jointAngles[i]);
                if (change > KeyframeThreshold)
                {
                    return true;
                }
            }

            float posChange = Vector3.Distance(current.tcpPosition, last.tcpPosition);
            if (posChange > 0.001f)
            {
                return true;
            }

            return false;
        }

        private void ProcessFrameBuffer()
        {
            if (CurrentSession != null && CurrentSession.frames.Count > 0)
            {
                SmoothJointAngles(CurrentSession.frames);
                OptimizeKeyframes(CurrentSession.frames);
            }
        }

        private void SmoothJointAngles(List<RecordingFrame> frames)
        {
            if (frames.Count < 3) return;

            int windowSize = 3;
            for (int i = 1; i < frames.Count - 1; i++)
            {
                for (int j = 0; j < frames[i].jointAngles.Length; j++)
                {
                    float sum = 0;
                    int count = 0;
                    
                    for (int k = Math.Max(0, i - windowSize/2); 
                         k <= Math.Min(frames.Count - 1, i + windowSize/2); 
                         k++)
                    {
                        sum += frames[k].jointAngles[j];
                        count++;
                    }
                    
                    frames[i].jointAngles[j] = sum / count;
                }
            }
        }

        private void OptimizeKeyframes(List<RecordingFrame> frames)
        {
            // Simplified optimization - remove frames with minimal change
            var optimized = new List<RecordingFrame>();
            RecordingFrame lastAdded = null;
            
            foreach (var frame in frames)
            {
                if (lastAdded == null || IsSignificantChange(frame, lastAdded))
                {
                    optimized.Add(frame);
                    lastAdded = frame;
                }
            }
            
            CurrentSession.frames = optimized;
        }

        private float CalculateVelocity()
        {
            if (lastFrame == null || tcpTransform == null)
                return 0f;
            
            float deltaTime = recordingTimer - lastFrame.timestamp;
            if (deltaTime <= 0) return 0f;
            
            float distance = Vector3.Distance(tcpTransform.position, lastFrame.tcpPosition);
            return distance / deltaTime;
        }

        private float CalculateAcceleration()
        {
            return 0f;
        }

        private async Task SaveSessionAsync(RecordingSession session)
        {
            try
            {
                // 메인 스레드에서 경로 가져오기
                string path = GetSessionFilePath(session.sessionId);
                string json = JsonUtility.ToJson(session, true);
                
                // 파일 쓰기만 백그라운드에서 수행
                await Task.Run(() =>
                {
                    System.IO.File.WriteAllText(path, json);
                });
                
                Debug.Log($"[Recording] Session saved to: {path}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[Recording] Failed to save session: {e.Message}");
            }
        }

        private string GetSessionFilePath(string sessionId)
        {
            // Application.persistentDataPath는 메인 스레드에서만 호출
            string dir = Application.persistentDataPath + "/RecordingSessions";
            if (!System.IO.Directory.Exists(dir))
            {
                System.IO.Directory.CreateDirectory(dir);
            }
            return $"{dir}/{sessionId}.json";
        }

        private string GenerateSessionId()
        {
            return $"REC_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString().Substring(0, 8)}";
        }

        private Transform FindDeepChild(Transform parent, string name)
        {
            if (parent == null) return null;
            
            foreach (Transform child in parent)
            {
                if (child.name.ToLower().Contains(name.ToLower()))
                    return child;
                
                Transform result = FindDeepChild(child, name);
                if (result != null)
                    return result;
            }
            return null;
        }
        #endregion

        #region Data Classes
        public enum RecordingState
        {
            Idle,
            Recording,
            Paused
        }

        [Serializable]
        public class RecordingSession
        {
            public string sessionId;
            public string sessionName;
            public DateTime startTime;
            public DateTime endTime;
            public List<RecordingFrame> frames;
            public float duration;
            public int frameRate;
        }

        [Serializable]
        public class RecordingFrame
        {
            public float timestamp;
            public float[] jointAngles;
            public Vector3 tcpPosition;
            public Quaternion tcpRotation;
            public Dictionary<string, float> metadata;
        }
        #endregion
    }
}