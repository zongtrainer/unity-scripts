using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SmartTeaching.Motion.Yaml.Optimization
{
    /// <summary>
    /// Transform 기반 절대 각도 계산을 위한 최적화된 FK 계산기
    /// Unity Transform의 초기 회전값과 ArticulationBody의 xDrive 시스템 간의 
    /// 불일치를 해결하기 위한 정밀한 각도 계산 시스템
    /// </summary>
    public class TransformBasedFKCalculator : MonoBehaviour
    {
        [System.Serializable]
        public class JointCalibrationData
        {
            public string jointName;
            public int jointIndex;
            public ArticulationBody articulationBody;
            public Transform jointTransform;
            
            // 초기 Transform 정보
            public Quaternion initialLocalRotation;
            public Vector3 initialLocalEulerAngles;
            
            // ArticulationBody 정보
            public float initialXDriveTarget;
            public Quaternion anchorRotation;
            public Quaternion parentAnchorRotation;
            
            // 계산된 오프셋
            public float calibratedOffset;
            public Vector3 jointAxis;
            public bool isCalibrated;
            
            // 캐시된 데이터
            public Quaternion cachedWorldRotation;
            public float cachedAbsoluteAngle;
            public bool cacheValid;
        }
        
        [Header("Robot Configuration")]
        public GameObject robotRoot;
        public List<ArticulationBody> jointBodies = new List<ArticulationBody>();
        
        [Header("Calibration Data")]
        public List<JointCalibrationData> jointCalibrationData = new List<JointCalibrationData>();
        
        [Header("Optimization Settings")]
        [Tooltip("정밀도와 성능 사이의 균형")]
        public bool enableCaching = true;
        public float cacheValidationInterval = 0.016f; // 60 FPS
        private float lastCacheUpdate = 0f;
        
        [Header("Accuracy Settings")]
        [Tooltip("각도 계산 정밀도 (도)")]
        public float anglePrecision = 0.01f;
        [Tooltip("영점 보정 임계값 (도)")]
        public float zeroThreshold = 0.1f;
        
        [Header("Debug Visualization")]
        public bool showDebugInfo = true;
        public bool visualizeJointAxes = false;
        
        private JointAxisResolver axisResolver;
        private QuaternionToAngleExtractor angleExtractor;
        private CalibrationValidator validator;
        private PerformanceOptimizer optimizer;
        
        void Awake()
        {
            InitializeComponents();
        }
        
        void Start()
        {
            if (robotRoot == null)
            {
                FindRobotRoot();
            }
            
            InitializeJointReferences();
            PerformInitialCalibration();
        }
        
        void InitializeComponents()
        {
            axisResolver = gameObject.AddComponent<JointAxisResolver>();
            angleExtractor = gameObject.AddComponent<QuaternionToAngleExtractor>();
            validator = gameObject.AddComponent<CalibrationValidator>();
            optimizer = gameObject.AddComponent<PerformanceOptimizer>();
        }
        
        void FindRobotRoot()
        {
            string[] robotNames = { "rb10_1300e", "RB10-1300e", "Robot", "UR5", "UR10" };
            foreach (var robotName in robotNames)
            {
                robotRoot = GameObject.Find(robotName);
                if (robotRoot != null)
                {
                    Debug.Log($"[TransformBasedFKCalculator] Found robot root: {robotName}");
                    break;
                }
            }
            
            if (robotRoot == null)
            {
                Debug.LogError("[TransformBasedFKCalculator] Robot root not found!");
            }
        }
        
        void InitializeJointReferences()
        {
            jointBodies.Clear();
            jointCalibrationData.Clear();
            
            if (robotRoot == null) return;
            
            for (int i = 1; i <= 6; i++)
            {
                Transform jointTransform = FindJointTransform(robotRoot.transform, i);
                if (jointTransform != null)
                {
                    ArticulationBody artBody = jointTransform.GetComponent<ArticulationBody>();
                    if (artBody != null && artBody.jointType == ArticulationJointType.RevoluteJoint)
                    {
                        jointBodies.Add(artBody);
                        
                        var calibData = new JointCalibrationData
                        {
                            jointName = $"Joint{i}",
                            jointIndex = i - 1,
                            articulationBody = artBody,
                            jointTransform = jointTransform,
                            initialLocalRotation = jointTransform.localRotation,
                            initialLocalEulerAngles = jointTransform.localEulerAngles,
                            initialXDriveTarget = artBody.xDrive.target,
                            anchorRotation = artBody.anchorRotation,
                            parentAnchorRotation = artBody.parentAnchorRotation,
                            isCalibrated = false
                        };
                        
                        jointCalibrationData.Add(calibData);
                    }
                }
            }
            
            Debug.Log($"[TransformBasedFKCalculator] Initialized {jointBodies.Count} joints");
        }
        
        Transform FindJointTransform(Transform parent, int jointNumber)
        {
            // 여러 명명 규칙 시도
            string[] patterns = { $"link{jointNumber}", $"joint{jointNumber}", $"Joint{jointNumber}", $"Link{jointNumber}" };
            
            foreach (string pattern in patterns)
            {
                Transform found = FindDeepChild(parent, pattern);
                if (found != null) return found;
            }
            
            return null;
        }
        
        Transform FindDeepChild(Transform parent, string name)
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
        
        /// <summary>
        /// 초기 캘리브레이션 수행
        /// </summary>
        public void PerformInitialCalibration()
        {
            Debug.Log("[TransformBasedFKCalculator] Starting initial calibration...");
            
            foreach (var jointData in jointCalibrationData)
            {
                // 관절 축 결정
                jointData.jointAxis = axisResolver.DetermineJointAxis(jointData.articulationBody);
                
                // 초기 오프셋 계산
                jointData.calibratedOffset = CalculateInitialOffset(jointData);
                
                jointData.isCalibrated = true;
                
                Debug.Log($"[TransformBasedFKCalculator] {jointData.jointName} calibrated: " +
                         $"Offset={jointData.calibratedOffset:F2}°, Axis={jointData.jointAxis}");
            }
            
            // 검증
            bool validationResult = validator.ValidateCalibration(jointCalibrationData);
            if (!validationResult)
            {
                Debug.LogWarning("[TransformBasedFKCalculator] Calibration validation failed. Manual adjustment may be needed.");
            }
        }
        
        float CalculateInitialOffset(JointCalibrationData jointData)
        {
            // Transform의 로컬 회전을 관절 축에 투영
            float transformAngle = angleExtractor.ExtractAngleFromRotation(
                jointData.initialLocalRotation, 
                jointData.jointAxis
            );
            
            // xDrive의 초기값 추가
            float totalOffset = transformAngle + jointData.initialXDriveTarget;
            
            // 앵커 회전 고려
            if (jointData.anchorRotation != Quaternion.identity)
            {
                float anchorAngle = angleExtractor.ExtractAngleFromRotation(
                    jointData.anchorRotation,
                    jointData.jointAxis
                );
                totalOffset += anchorAngle;
            }
            
            return totalOffset;
        }
        
        /// <summary>
        /// Transform 기반 절대 각도 계산 (최적화된 버전)
        /// </summary>
        public float[] CalculateAbsoluteAngles()
        {
            // 캐시 유효성 검사
            if (enableCaching && Time.time - lastCacheUpdate < cacheValidationInterval)
            {
                bool allCacheValid = jointCalibrationData.All(j => j.cacheValid);
                if (allCacheValid)
                {
                    return jointCalibrationData.Select(j => j.cachedAbsoluteAngle).ToArray();
                }
            }
            
            float[] absoluteAngles = new float[jointCalibrationData.Count];
            
            for (int i = 0; i < jointCalibrationData.Count; i++)
            {
                var jointData = jointCalibrationData[i];
                
                if (!jointData.isCalibrated)
                {
                    Debug.LogWarning($"[TransformBasedFKCalculator] {jointData.jointName} not calibrated!");
                    absoluteAngles[i] = 0f;
                    continue;
                }
                
                // Transform 기반 절대 각도 계산
                absoluteAngles[i] = CalculateJointAbsoluteAngle(jointData);
                
                // 캐시 업데이트
                if (enableCaching)
                {
                    jointData.cachedAbsoluteAngle = absoluteAngles[i];
                    jointData.cachedWorldRotation = jointData.jointTransform.rotation;
                    jointData.cacheValid = true;
                }
            }
            
            lastCacheUpdate = Time.time;
            
            // 성능 최적화
            if (optimizer != null)
            {
                optimizer.OptimizeCalculation(absoluteAngles, jointCalibrationData);
            }
            
            return absoluteAngles;
        }
        
        float CalculateJointAbsoluteAngle(JointCalibrationData jointData)
        {
            // 월드 공간에서의 회전 가져오기
            Quaternion worldRotation = jointData.jointTransform.rotation;
            
            // 부모의 월드 회전 가져오기
            Quaternion parentWorldRotation = Quaternion.identity;
            if (jointData.jointTransform.parent != null)
            {
                parentWorldRotation = jointData.jointTransform.parent.rotation;
            }
            
            // 부모 기준 상대 회전 계산
            Quaternion relativeRotation = Quaternion.Inverse(parentWorldRotation) * worldRotation;
            
            // 관절 축에 대한 각도 추출
            float rawAngle = angleExtractor.ExtractAngleFromRotation(relativeRotation, jointData.jointAxis);
            
            // 캘리브레이션 오프셋 적용
            float absoluteAngle = rawAngle - jointData.calibratedOffset;
            
            // 영점 보정
            if (Mathf.Abs(absoluteAngle) < zeroThreshold)
            {
                absoluteAngle = 0f;
            }
            
            // 정밀도 적용
            absoluteAngle = Mathf.Round(absoluteAngle / anglePrecision) * anglePrecision;
            
            // 각도 정규화 (-180 ~ 180)
            while (absoluteAngle > 180f) absoluteAngle -= 360f;
            while (absoluteAngle < -180f) absoluteAngle += 360f;
            
            return absoluteAngle;
        }
        
        /// <summary>
        /// xDrive 기반 각도와 Transform 기반 각도의 차이 계산
        /// </summary>
        public float[] GetAngleDifferences()
        {
            float[] absoluteAngles = CalculateAbsoluteAngles();
            float[] differences = new float[jointCalibrationData.Count];
            
            for (int i = 0; i < jointCalibrationData.Count; i++)
            {
                float xDriveAngle = jointCalibrationData[i].articulationBody.xDrive.target;
                differences[i] = absoluteAngles[i] - xDriveAngle;
            }
            
            return differences;
        }
        
        /// <summary>
        /// 현재 캘리브레이션 데이터를 PlayerPrefs에 저장
        /// </summary>
        public void SaveCalibrationData()
        {
            for (int i = 0; i < jointCalibrationData.Count; i++)
            {
                var data = jointCalibrationData[i];
                string prefix = $"TransformFK_Joint{i}_";
                
                PlayerPrefs.SetFloat(prefix + "Offset", data.calibratedOffset);
                PlayerPrefs.SetFloat(prefix + "AxisX", data.jointAxis.x);
                PlayerPrefs.SetFloat(prefix + "AxisY", data.jointAxis.y);
                PlayerPrefs.SetFloat(prefix + "AxisZ", data.jointAxis.z);
            }
            
            PlayerPrefs.Save();
            Debug.Log("[TransformBasedFKCalculator] Calibration data saved");
        }
        
        /// <summary>
        /// PlayerPrefs에서 캘리브레이션 데이터 로드
        /// </summary>
        public void LoadCalibrationData()
        {
            for (int i = 0; i < jointCalibrationData.Count; i++)
            {
                var data = jointCalibrationData[i];
                string prefix = $"TransformFK_Joint{i}_";
                
                if (PlayerPrefs.HasKey(prefix + "Offset"))
                {
                    data.calibratedOffset = PlayerPrefs.GetFloat(prefix + "Offset");
                    data.jointAxis = new Vector3(
                        PlayerPrefs.GetFloat(prefix + "AxisX"),
                        PlayerPrefs.GetFloat(prefix + "AxisY"),
                        PlayerPrefs.GetFloat(prefix + "AxisZ")
                    );
                    data.isCalibrated = true;
                    
                    Debug.Log($"[TransformBasedFKCalculator] Loaded calibration for {data.jointName}");
                }
            }
        }
        
        /// <summary>
        /// 캐시 무효화
        /// </summary>
        public void InvalidateCache()
        {
            foreach (var jointData in jointCalibrationData)
            {
                jointData.cacheValid = false;
            }
        }
        
        void OnDrawGizmos()
        {
            if (!showDebugInfo) return;
            
            foreach (var jointData in jointCalibrationData)
            {
                if (jointData.jointTransform != null && jointData.isCalibrated)
                {
                    if (visualizeJointAxes)
                    {
                        // 관절 축 시각화
                        Gizmos.color = Color.yellow;
                        Vector3 worldAxis = jointData.jointTransform.TransformDirection(jointData.jointAxis);
                        Gizmos.DrawRay(jointData.jointTransform.position, worldAxis * 0.1f);
                    }
                }
            }
        }
    }
}