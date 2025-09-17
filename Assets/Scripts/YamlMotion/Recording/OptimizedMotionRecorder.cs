using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using System.Reflection;
using System.Linq;
using SmartTeaching.Motion.Yaml.Optimization;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Transform 기반 절대 각도 계산 최적화가 적용된 향상된 모션 레코더
    /// 초기 회전값 오프셋을 정밀하게 보정하여 정확한 FK 기록
    /// </summary>
    public class OptimizedMotionRecorder : MotionRecorder
    {
        [Header("Optimization Components")]
        private TransformBasedFKCalculator fkCalculator;
        private bool useOptimizedFK = true;
        
        [Header("Recording Mode")]
        public RecordingMode recordingMode = RecordingMode.Optimized;
        
        public enum RecordingMode
        {
            Legacy,          // 기존 xDrive.target 방식
            Optimized,       // Transform 기반 최적화
            Dual,           // 두 방식 모두 기록
            Comparison      // 비교 모드 (디버그용)
        }
        
        [Header("Calibration Settings")]
        public bool autoCalibrate = true;
        public bool loadSavedCalibration = true;
        
        [Header("Validation")]
        public bool enableValidation = true;
        public float validationInterval = 1f;
        private float lastValidationTime = 0f;
        
        [Header("Debug Info")]
        public bool showDebugInfo = false;
        public new float[] lastRecordedAngles;
        public float[] lastOptimizedAngles;
        public float[] angleDifferences;
        
        protected override void Awake()
        {
            base.Awake();
            InitializeOptimization();
        }
        
        protected override void Start()
        {
            base.Start();
            
            if (autoCalibrate)
            {
                StartCoroutine(PerformAutoCalibration());
            }
        }
        
        void InitializeOptimization()
        {
            // Transform 기반 FK 계산기 찾기 또는 생성
            fkCalculator = GetComponent<TransformBasedFKCalculator>();
            if (fkCalculator == null && useOptimizedFK)
            {
                fkCalculator = gameObject.AddComponent<TransformBasedFKCalculator>();
                Debug.Log("[OptimizedMotionRecorder] Created TransformBasedFKCalculator component");
            }
            
            // 저장된 캘리브레이션 로드
            if (loadSavedCalibration && fkCalculator != null)
            {
                fkCalculator.LoadCalibrationData();
            }
        }
        
        IEnumerator PerformAutoCalibration()
        {
            yield return new WaitForSeconds(0.5f); // 시스템 초기화 대기
            
            if (fkCalculator != null)
            {
                Debug.Log("[OptimizedMotionRecorder] Starting auto-calibration...");
                
                // 모든 관절을 0도로 설정
                SetAllJointsToZero();
                yield return new WaitForSeconds(1f);
                
                // 캘리브레이션 수행
                fkCalculator.PerformInitialCalibration();
                
                // 캘리브레이션 저장
                if (fkCalculator.jointCalibrationData.All(j => j.isCalibrated))
                {
                    fkCalculator.SaveCalibrationData();
                    Debug.Log("[OptimizedMotionRecorder] Calibration completed and saved");
                }
                else
                {
                    Debug.LogWarning("[OptimizedMotionRecorder] Some joints failed to calibrate");
                }
            }
        }
        
        void SetAllJointsToZero()
        {
            foreach (var joint in jointBodies)
            {
                if (joint != null)
                {
                    var drive = joint.xDrive;
                    drive.target = 0f;
                    joint.xDrive = drive;
                }
            }
        }
        
        protected override float[] GetCurrentJointAngles()
        {
            float[] angles = null;
            
            switch (recordingMode)
            {
                case RecordingMode.Legacy:
                    angles = GetLegacyJointAngles();
                    break;
                    
                case RecordingMode.Optimized:
                    angles = GetOptimizedJointAngles();
                    break;
                    
                case RecordingMode.Dual:
                    // 최적화된 각도를 기본으로 사용
                    angles = GetOptimizedJointAngles();
                    lastRecordedAngles = GetLegacyJointAngles();
                    break;
                    
                case RecordingMode.Comparison:
                    angles = GetOptimizedJointAngles();
                    CompareAngles();
                    break;
            }
            
            // 디버그 정보 저장
            if (showDebugInfo && angles != null)
            {
                lastOptimizedAngles = (float[])angles.Clone();
                UpdateAngleDifferences();
            }
            
            // 주기적 검증
            if (enableValidation && Time.time - lastValidationTime > validationInterval)
            {
                ValidateAngles(angles);
                lastValidationTime = Time.time;
            }
            
            return angles;
        }
        
        float[] GetLegacyJointAngles()
        {
            // 기존 방식: xDrive.target 직접 읽기
            float[] angles = new float[6];
            
            for (int i = 0; i < 6; i++)
            {
                if (i < jointBodies.Count && jointBodies[i] != null)
                {
                    angles[i] = jointBodies[i].xDrive.target;
                }
            }
            
            return angles;
        }
        
        float[] GetOptimizedJointAngles()
        {
            if (fkCalculator == null)
            {
                Debug.LogWarning("[OptimizedMotionRecorder] FK Calculator not available, falling back to legacy");
                return GetLegacyJointAngles();
            }
            
            // Transform 기반 절대 각도 계산
            float[] angles = fkCalculator.CalculateAbsoluteAngles();
            
            if (angles == null || angles.Length != 6)
            {
                Debug.LogError("[OptimizedMotionRecorder] Invalid angles from FK Calculator");
                return GetLegacyJointAngles();
            }
            
            return angles;
        }
        
        void CompareAngles()
        {
            if (fkCalculator == null) return;
            
            float[] legacyAngles = GetLegacyJointAngles();
            float[] optimizedAngles = fkCalculator.CalculateAbsoluteAngles();
            
            angleDifferences = new float[6];
            
            for (int i = 0; i < 6; i++)
            {
                angleDifferences[i] = optimizedAngles[i] - legacyAngles[i];
                
                if (Mathf.Abs(angleDifferences[i]) > 1f)
                {
                    Debug.Log($"[OptimizedMotionRecorder] Joint {i+1} difference: {angleDifferences[i]:F2}° " +
                             $"(Legacy: {legacyAngles[i]:F2}°, Optimized: {optimizedAngles[i]:F2}°)");
                }
            }
        }
        
        void UpdateAngleDifferences()
        {
            if (lastRecordedAngles != null && lastOptimizedAngles != null)
            {
                angleDifferences = new float[6];
                for (int i = 0; i < 6; i++)
                {
                    angleDifferences[i] = lastOptimizedAngles[i] - lastRecordedAngles[i];
                }
            }
        }
        
        void ValidateAngles(float[] angles)
        {
            if (angles == null || angles.Length != 6) return;
            
            // 범위 검증
            for (int i = 0; i < angles.Length; i++)
            {
                if (Mathf.Abs(angles[i]) > 360f)
                {
                    Debug.LogWarning($"[OptimizedMotionRecorder] Joint {i+1} angle out of range: {angles[i]:F2}°");
                }
            }
            
            // 연속성 검증 (급격한 변화 감지)
            if (lastOptimizedAngles != null)
            {
                for (int i = 0; i < angles.Length; i++)
                {
                    float delta = Mathf.Abs(angles[i] - lastOptimizedAngles[i]);
                    if (delta > 90f) // 90도 이상의 급격한 변화
                    {
                        Debug.LogWarning($"[OptimizedMotionRecorder] Joint {i+1} sudden change: {delta:F2}°");
                    }
                }
            }
        }
        
        protected override void CaptureWaypoint()
        {
            var waypoint = new EnhancedWaypoint
            {
                Id = waypointIdCounter++,
                Speed = 40.0f,
                BlendRadius = blendRadiusThreshold
            };
            
            // FK 좌표 기록
            if (recordFKCoordinates && jointBodies != null && jointBodies.Count == 6)
            {
                float[] jointAngles = GetCurrentJointAngles();
                waypoint.SetJointAngles(jointAngles);
                waypoint.Type = "joint";
                
                // Dual 모드인 경우 추가 데이터 저장
                if (recordingMode == RecordingMode.Dual)
                {
                    waypoint.LegacyAngles = lastRecordedAngles;
                    waypoint.OptimizedAngles = lastOptimizedAngles;
                    waypoint.CalibrationOffsets = GetCalibrationOffsets();
                }
                
                // TCP 위치도 기록 (시각화용)
                if (tcpTransform != null)
                {
                    RecordTCPPose(waypoint);
                }
            }
            else if (tcpTransform != null)
            {
                // IK 모드
                RecordTCPPose(waypoint);
                waypoint.Type = "cartesian";
            }
            
            recordedWaypoints.Add(waypoint);
            recordedWaypointCount = recordedWaypoints.Count;
            
            // 디버그 로깅
            if (showDebugInfo)
            {
                string angleStr = string.Join(", ", waypoint.JointAngles.Select(a => a.ToString("F2")));
                Debug.Log($"[OptimizedMotionRecorder] Waypoint {waypoint.Id}: [{angleStr}]");
            }
        }
        
        void RecordTCPPose(Waypoint waypoint)
        {
            Vector3 unityPos = tcpTransform.position;
            Vector3 robotPos = new Vector3(
                unityPos.x * 1000f,  // mm
                unityPos.z * 1000f,  
                unityPos.y * 1000f
            );
            
            Vector3 euler = tcpTransform.rotation.eulerAngles;
            
            waypoint.Pose = new PoseData
            {
                Position = new PositionData(robotPos.x, robotPos.y, robotPos.z),
                Orientation = new OrientationData(euler.x, euler.y, euler.z)
            };
        }
        
        float[] GetCalibrationOffsets()
        {
            if (fkCalculator == null) return new float[6];
            
            return fkCalculator.jointCalibrationData
                .Select(j => j.calibratedOffset)
                .ToArray();
        }
        
        public override YamlMotionData ConvertToYaml(string motionName)
        {
            var yamlData = base.ConvertToYaml(motionName);
            
            // 최적화 정보 추가
            if (yamlData.Motions.Count > 0)
            {
                var motion = yamlData.Motions[0];
                
                // 메타데이터에 최적화 정보 추가
                motion.Metadata = new Dictionary<string, object>
                {
                    ["recording_mode"] = recordingMode.ToString(),
                    ["optimized"] = useOptimizedFK,
                    ["calibration_applied"] = fkCalculator != null && 
                                            fkCalculator.jointCalibrationData.All(j => j.isCalibrated)
                };
                
                if (fkCalculator != null)
                {
                    motion.Metadata["calibration_offsets"] = GetCalibrationOffsets();
                }
            }
            
            return yamlData;
        }
        
        /// <summary>
        /// 캘리브레이션 리셋
        /// </summary>
        public void ResetCalibration()
        {
            if (fkCalculator != null)
            {
                fkCalculator.PerformInitialCalibration();
                Debug.Log("[OptimizedMotionRecorder] Calibration reset");
            }
        }
        
        /// <summary>
        /// 성능 리포트 생성
        /// </summary>
        public string GeneratePerformanceReport()
        {
            if (fkCalculator == null) return "FK Calculator not available";
            
            var optimizer = fkCalculator.GetComponent<PerformanceOptimizer>();
            if (optimizer != null)
            {
                return optimizer.GeneratePerformanceReport();
            }
            
            return "Performance optimizer not available";
        }
        
        void OnDrawGizmosSelected()
        {
            if (!showDebugInfo || fkCalculator == null) return;
            
            // 캘리브레이션 상태 시각화
            foreach (var jointData in fkCalculator.jointCalibrationData)
            {
                if (jointData.jointTransform != null)
                {
                    Color color = jointData.isCalibrated ? Color.green : Color.red;
                    Gizmos.color = color;
                    Gizmos.DrawWireSphere(jointData.jointTransform.position, 0.02f);
                }
            }
        }
    }
}