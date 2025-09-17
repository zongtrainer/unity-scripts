using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using SmartTeaching.Motion.Yaml;

namespace SmartTeaching.RobotMotion
{
    /// <summary>
    /// Transform 오프셋을 고려한 향상된 모션 레코딩 매니저
    /// </summary>
    public class EnhancedMotionRecordingManager : MonoBehaviour
    {
        #region Fields
        [Header("Robot References")]
        [SerializeField] private List<ArticulationBody> jointBodies;
        [SerializeField] private Transform tcpTransform;
        
        [Header("Recording Settings")]
        [SerializeField] private float recordingRate = 30f; // Hz
        [SerializeField] private bool useTransformOffsets = true;
        [SerializeField] private bool recordAbsoluteAngles = true;
        
        [Header("Calibration")]
        [SerializeField] private ManualTransformOffsetCalibrator offsetCalibrator;
        
        // Recording state
        private bool isRecording = false;
        private float recordingTimer = 0f;
        private float lastRecordTime = 0f;
        
        // Session data
        private RecordingSession currentSession;
        private string sessionSavePath; // 메인 스레드에서 미리 캐시
        
        // Transform offset data
        private float[] cachedOffsets = new float[6];
        private bool offsetsCaptured = false;
        
        #endregion
        
        #region Properties
        public bool IsRecording => isRecording;
        public RecordingSession CurrentSession => currentSession;
        public event Action<RecordingState> OnRecordingStateChanged;
        public event Action<RecordingSession> OnRecordingStopped;
        #endregion
        
        #region Unity Callbacks
        void Awake()
        {
            InitializeReferences();
            CacheSessionPath(); // 메인 스레드에서 경로 미리 캐시
        }
        
        void Start()
        {
            if (useTransformOffsets)
            {
                CaptureInitialOffsets();
            }
        }
        
        void FixedUpdate()
        {
            if (isRecording)
            {
                UpdateRecording();
            }
        }
        #endregion
        
        #region Initialization
        private void InitializeReferences()
        {
            // ManualTransformOffsetCalibrator 찾기
            if (offsetCalibrator == null)
            {
                offsetCalibrator = GetComponent<ManualTransformOffsetCalibrator>();
                if (offsetCalibrator == null)
                {
                    offsetCalibrator = gameObject.AddComponent<ManualTransformOffsetCalibrator>();
                    Debug.Log("[EnhancedRecording] Added ManualTransformOffsetCalibrator component");
                }
            }
            
            // Joint bodies 찾기
            if (jointBodies == null || jointBodies.Count == 0)
            {
                jointBodies = GetComponentsInChildren<ArticulationBody>()
                    .Where(ab => ab.jointType == ArticulationJointType.RevoluteJoint)
                    .Take(6)
                    .ToList();
            }
            
            // TCP Transform 찾기
            if (tcpTransform == null)
            {
                var tcp = GameObject.Find("TCP") ?? GameObject.Find("EndEffector");
                if (tcp != null)
                {
                    tcpTransform = tcp.transform;
                }
            }
        }
        
        private void CacheSessionPath()
        {
            // 메인 스레드에서 persistentDataPath 캐시
            sessionSavePath = Application.persistentDataPath + "/RecordingSessions";
            
            // 디렉토리 생성 (메인 스레드에서)
            if (!System.IO.Directory.Exists(sessionSavePath))
            {
                System.IO.Directory.CreateDirectory(sessionSavePath);
            }
        }
        
        private void CaptureInitialOffsets()
        {
            if (offsetCalibrator != null)
            {
                // ManualTransformOffsetCalibrator에서 오프셋 가져오기
                for (int i = 0; i < 6; i++)
                {
                    // 현재 Transform 각도를 논리적 각도로 변환
                    float currentTransform = jointBodies[i].xDrive.target;
                    float logicalAngle = offsetCalibrator.ConvertToLogicalAngle(i, currentTransform);
                    cachedOffsets[i] = currentTransform - logicalAngle; // 오프셋 계산
                }
                offsetsCaptured = true;
                Debug.Log($"[EnhancedRecording] Captured offsets: {string.Join(", ", cachedOffsets.Select(o => o.ToString("F2")))}");
            }
            else
            {
                Debug.LogWarning("[EnhancedRecording] No offset calibrator found, using zero offsets");
                cachedOffsets = new float[6];
            }
        }
        #endregion
        
        #region Recording Control
        public void StartRecording(string sessionName = null)
        {
            if (isRecording) return;
            
            currentSession = new RecordingSession
            {
                sessionId = Guid.NewGuid().ToString(),
                sessionName = sessionName ?? $"Recording_{DateTime.Now:yyyyMMdd_HHmmss}",
                startTime = DateTime.Now,
                frames = new List<RecordingFrame>(),
                metadata = new Dictionary<string, string>
                {
                    ["RecordingMode"] = recordAbsoluteAngles ? "Absolute" : "Relative",
                    ["UseOffsets"] = useTransformOffsets.ToString(),
                    ["RecordingRate"] = recordingRate.ToString(),
                    ["UnityVersion"] = Application.unityVersion
                }
            };
            
            // 오프셋 정보 메타데이터에 추가
            if (useTransformOffsets && offsetsCaptured)
            {
                for (int i = 0; i < 6; i++)
                {
                    currentSession.metadata[$"Joint{i}_Offset"] = cachedOffsets[i].ToString("F3");
                }
            }
            
            isRecording = true;
            recordingTimer = 0f;
            lastRecordTime = 0f;
            
            OnRecordingStateChanged?.Invoke(RecordingState.Recording);
            Debug.Log($"[EnhancedRecording] Started recording: {currentSession.sessionName}");
        }
        
        public void StopRecording()
        {
            if (!isRecording) return;
            
            isRecording = false;
            
            if (currentSession != null)
            {
                currentSession.endTime = DateTime.Now;
                currentSession.duration = (float)(currentSession.endTime - currentSession.startTime).TotalSeconds;
                
                OnRecordingStopped?.Invoke(currentSession);
                
                // 비동기 저장 (경로는 이미 캐시됨)
                _ = SaveSessionAsync(currentSession);
                
                Debug.Log($"[EnhancedRecording] Stopped. Duration: {currentSession.duration:F2}s, Frames: {currentSession.frames.Count}");
            }
            
            OnRecordingStateChanged?.Invoke(RecordingState.Stopped);
        }
        #endregion
        
        #region Recording Update
        private void UpdateRecording()
        {
            recordingTimer += Time.fixedDeltaTime;
            
            float recordInterval = 1f / recordingRate;
            if (recordingTimer - lastRecordTime >= recordInterval)
            {
                CaptureFrame();
                lastRecordTime = recordingTimer;
            }
        }
        
        private void CaptureFrame()
        {
            var frame = new RecordingFrame
            {
                timestamp = recordingTimer,
                jointAngles = GetCurrentJointAngles(false), // 상대 각도 (xDrive)
                absoluteAngles = recordAbsoluteAngles ? GetCurrentJointAngles(true) : null, // 절대 각도
                tcpPosition = tcpTransform != null ? tcpTransform.position : Vector3.zero,
                tcpRotation = tcpTransform != null ? tcpTransform.rotation : Quaternion.identity,
                jointVelocities = GetJointVelocities(),
                metadata = new Dictionary<string, object>()
            };
            
            // Transform 정보 추가 (디버깅용)
            if (recordAbsoluteAngles)
            {
                for (int i = 0; i < jointBodies.Count && i < 6; i++)
                {
                    if (jointBodies[i] != null)
                    {
                        frame.metadata[$"J{i}_Transform"] = jointBodies[i].transform.localEulerAngles.ToString("F2");
                    }
                }
            }
            
            currentSession.frames.Add(frame);
        }
        
        private float[] GetCurrentJointAngles(bool absolute)
        {
            float[] angles = new float[6];
            
            for (int i = 0; i < 6 && i < jointBodies.Count; i++)
            {
                if (jointBodies[i] != null)
                {
                    if (absolute)
                    {
                        // 절대 각도 계산 (Transform 기반)
                        if (offsetCalibrator != null)
                        {
                            // ManualTransformOffsetCalibrator의 논리적 각도 사용
                            angles[i] = offsetCalibrator.GetCorrectedAngle(i);
                        }
                        else
                        {
                            // Fallback: xDrive에서 오프셋 제거
                            float xDriveAngle = jointBodies[i].xDrive.target;
                            angles[i] = xDriveAngle - (useTransformOffsets ? cachedOffsets[i] : 0);
                        }
                    }
                    else
                    {
                        // 상대 각도 (xDrive.target 직접 사용)
                        angles[i] = jointBodies[i].xDrive.target;
                    }
                }
            }
            
            return angles;
        }
        
        private float[] GetJointVelocities()
        {
            float[] velocities = new float[6];
            
            for (int i = 0; i < 6 && i < jointBodies.Count; i++)
            {
                if (jointBodies[i] != null)
                {
                    velocities[i] = jointBodies[i].jointVelocity[0] * Mathf.Rad2Deg;
                }
            }
            
            return velocities;
        }
        #endregion
        
        #region Saving
        private async Task SaveSessionAsync(RecordingSession session)
        {
            try
            {
                // 메인 스레드에서 캐시한 경로 사용
                string filePath = $"{sessionSavePath}/{session.sessionId}.json";
                
                // JSON 직렬화는 백그라운드에서 수행 가능
                await Task.Run(() =>
                {
                    string json = JsonUtility.ToJson(session, true);
                    System.IO.File.WriteAllText(filePath, json);
                });
                
                // 로깅은 메인 스레드로 돌아온 후
                Debug.Log($"[EnhancedRecording] Session saved to: {filePath}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[EnhancedRecording] Failed to save session: {e.Message}");
            }
        }
        #endregion
        
        #region Data Classes
        public enum RecordingState
        {
            Stopped,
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
            public float duration;
            public List<RecordingFrame> frames;
            public Dictionary<string, string> metadata;
        }
        
        [Serializable]
        public class RecordingFrame
        {
            public float timestamp;
            public float[] jointAngles;        // 상대 각도 (xDrive)
            public float[] absoluteAngles;     // 절대 각도 (Transform 보정)
            public Vector3 tcpPosition;
            public Quaternion tcpRotation;
            public float[] jointVelocities;
            public Dictionary<string, object> metadata;
        }
        #endregion
    }
}