using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// 로봇 관절의 수동 Transform 오프셋 보정
    /// link5의 Y축 반전 처리 (논리적 90° → Transform -90°)
    /// </summary>
    public class ManualTransformOffsetCalibrator : MonoBehaviour
    {
        [System.Serializable]
        public class JointOffset
        {
            public string jointName;
            public Vector3 rotationOffset; // X, Y, Z 회전 오프셋 (도)
            public bool invertY = false;   // link5 Y축 반전 플래그

            public JointOffset(string name, float x, float y, float z, bool invertY = false)
            {
                this.jointName = name;
                this.rotationOffset = new Vector3(x, y, z);
                this.invertY = invertY;
            }
        }

        [Header("Joint Configuration")]
        [SerializeField] private ArticulationBody[] jointBodies = new ArticulationBody[6];

        [Header("Manual Offset Settings")]
        [SerializeField] private List<JointOffset> jointOffsets = new List<JointOffset>();

        [Header("Debug Settings")]
        [SerializeField] private bool debugMode = true;
        [SerializeField] private bool applyOffsetsOnStart = true;

        private Dictionary<int, JointOffset> offsetLookup = new Dictionary<int, JointOffset>();

        void Awake()
        {
            InitializeOffsets();
        }

        void Start()
        {
            if (applyOffsetsOnStart)
            {
                ApplyOffsets();
            }
        }

        /// <summary>
        /// 기본 오프셋 설정 초기화
        /// </summary>
        private void InitializeOffsets()
        {
            // 오프셋이 비어있으면 기본값 설정
            if (jointOffsets.Count == 0)
            {
                jointOffsets.Add(new JointOffset("link1", 0, 45, 0));      // Y축 45°
                jointOffsets.Add(new JointOffset("link2", 0, -45, 0));     // Y축 -45°
                jointOffsets.Add(new JointOffset("link3", 100, 0, 0));     // X축 100°
                jointOffsets.Add(new JointOffset("link4", 35, 0, 0));      // X축 35°
                jointOffsets.Add(new JointOffset("link5", 0, 90, 0, true)); // Y축 90° (반전)
                jointOffsets.Add(new JointOffset("link6", 0, 0, 0));       // 오프셋 없음
            }

            // 룩업 딕셔너리 구성
            offsetLookup.Clear();
            for (int i = 0; i < jointOffsets.Count && i < jointBodies.Length; i++)
            {
                if (jointBodies[i] != null)
                {
                    offsetLookup[i] = jointOffsets[i];
                }
            }
        }

        /// <summary>
        /// 모든 관절에 오프셋 적용
        /// </summary>
        public void ApplyOffsets()
        {
            for (int i = 0; i < jointBodies.Length; i++)
            {
                if (jointBodies[i] != null && offsetLookup.ContainsKey(i))
                {
                    ApplyOffsetToJoint(i);
                }
            }

            if (debugMode)
            {
                Debug.Log("ManualTransformOffsetCalibrator: 모든 관절에 오프셋 적용 완료");
            }
        }

        /// <summary>
        /// 특정 관절에 오프셋 적용
        /// </summary>
        private void ApplyOffsetToJoint(int jointIndex)
        {
            var joint = jointBodies[jointIndex];
            var offset = offsetLookup[jointIndex];

            if (joint == null || offset == null) return;

            var drive = joint.xDrive;
            float targetAngle = drive.target;

            // 오프셋 적용 (활성 축만)
            if (Mathf.Abs(offset.rotationOffset.x) > 0.01f)
            {
                targetAngle += offset.rotationOffset.x;
            }
            else if (Mathf.Abs(offset.rotationOffset.y) > 0.01f)
            {
                targetAngle += offset.rotationOffset.y;
            }
            else if (Mathf.Abs(offset.rotationOffset.z) > 0.01f)
            {
                targetAngle += offset.rotationOffset.z;
            }

            drive.target = targetAngle;
            joint.xDrive = drive;

            if (debugMode)
            {
                Debug.Log($"{offset.jointName}: 오프셋 {offset.rotationOffset} 적용 (invertY: {offset.invertY})");
            }
        }

        /// <summary>
        /// 논리적 각도를 Transform 각도로 변환 (실제 로봇 데이터 기반)
        /// </summary>
        public float ConvertToTransformAngle(int jointIndex, float logicalAngle)
        {
            // 논리적 각도를 그대로 Transform 각도로 사용
            float transformAngle = logicalAngle;
            
            // Joint 5만 특별 처리 (Y축 반전)
            if (jointIndex == 4)
            {
                // Joint 5: Y축 반전 적용
                transformAngle = -logicalAngle;
                
                if (debugMode)
                {
                    Debug.Log($"Joint5 변환: 논리적 {logicalAngle:F4}° → Transform {transformAngle:F4}°");
                }
            }
            else
            {
                if (debugMode)
                {
                    Debug.Log($"Joint{jointIndex + 1} 변환: 논리적 {logicalAngle:F4}° → Transform {transformAngle:F4}° (직접 변환)");
                }
            }

            return transformAngle;
        }

        /// <summary>
        /// Transform 각도를 논리적 각도로 역변환 (실제 로봇 데이터 기반)
        /// 현재 Transform 값에서 논리적 각도로 직접 변환
        /// </summary>
        public float ConvertToLogicalAngle(int jointIndex, float transformAngle)
        {
            // Transform 각도를 그대로 논리적 각도로 사용
            // 실제 로봇의 Transform 값이 곧 우리가 원하는 각도 값
            float logicalAngle = transformAngle;
            
            // Joint 5만 특별 처리 (Y축 반전)
            if (jointIndex == 4)
            {
                // Joint 5: Y축 반전 적용
                // Transform에서 음수 값이면 실제로는 양수
                logicalAngle = -transformAngle;
                
                if (debugMode)
                {
                    Debug.Log($"Joint5 Y축 반전: Transform {transformAngle:F4}° → Logical {logicalAngle:F4}°");
                }
            }
            else
            {
                // 다른 관절은 그대로 사용
                if (debugMode && Mathf.Abs(transformAngle) > 0.01f)
                {
                    Debug.Log($"Joint{jointIndex + 1}: Transform {transformAngle:F4}° → Logical {logicalAngle:F4}° (직접 변환)");
                }
            }

            return logicalAngle;
        }

        /// <summary>
        /// 논리적 각도 배열로 관절 설정 (Transform 각도로 변환하여 적용)
        /// </summary>
        public void SetCorrectedJointAngles(float[] logicalAngles)
        {
            if (logicalAngles.Length != jointBodies.Length)
            {
                Debug.LogError($"각도 배열 길이 불일치. 예상: {jointBodies.Length}, 실제: {logicalAngles.Length}");
                return;
            }

            for (int i = 0; i < jointBodies.Length; i++)
            {
                if (jointBodies[i] != null)
                {
                    float transformAngle = ConvertToTransformAngle(i, logicalAngles[i]);

                    var drive = jointBodies[i].xDrive;
                    drive.target = transformAngle;
                    jointBodies[i].xDrive = drive;

                    if (debugMode)
                    {
                        string jointName = offsetLookup.ContainsKey(i) ? offsetLookup[i].jointName : $"Joint{i}";
                        Debug.Log($"{jointName}: 논리적 {logicalAngles[i]}° → Transform {transformAngle}°");
                    }
                }
            }
        }

        /// <summary>
        /// 특정 관절의 현재 각도 읽기 (논리적 각도로 반환)
        /// </summary>
        public float GetCorrectedAngle(int jointIndex)
        {
            if (jointIndex < 0 || jointIndex >= jointBodies.Length || jointBodies[jointIndex] == null)
                return 0;

            float transformAngle = jointBodies[jointIndex].xDrive.target;
            return ConvertToLogicalAngle(jointIndex, transformAngle);
        }

        /// <summary>
        /// 모든 관절 각도 읽기 (논리적 각도로 반환)
        /// </summary>
        public float[] GetAllCorrectedAngles()
        {
            float[] angles = new float[jointBodies.Length];

            for (int i = 0; i < jointBodies.Length; i++)
            {
                angles[i] = GetCorrectedAngle(i);
            }

            return angles;
        }

        /// <summary>
        /// Link5 변환 테스트
        /// </summary>
        [ContextMenu("Link5 변환 테스트")]
        public void TestLink5Conversion()
        {
            Debug.Log("=== Link5 Y축 반전 테스트 ===");

            // 논리적 90° → Transform -90° 테스트
            float logical90 = 90f;
            float transform90 = ConvertToTransformAngle(4, logical90);
            Debug.Log($"테스트 1: 논리적 {logical90}° → Transform {transform90}° (예상: -90°)");

            // Transform -90° → 논리적 90° 테스트
            float transformMinus90 = -90f;
            float logicalResult = ConvertToLogicalAngle(4, transformMinus90);
            Debug.Log($"테스트 2: Transform {transformMinus90}° → 논리적 {logicalResult}° (예상: 90°)");

            // 실제 적용 테스트
            float[] testAngles = {0, 0, 0, 0, 90, 0};
            SetCorrectedJointAngles(testAngles);

            // 읽기 테스트
            float[] readAngles = GetAllCorrectedAngles();
            Debug.Log($"테스트 3: Link5에 논리적 90° 설정 후 읽기: {readAngles[4]}°");

            // 실제 Transform 값 확인
            if (jointBodies[4] != null)
            {
                float actualTransform = jointBodies[4].xDrive.target;
                Debug.Log($"테스트 4: ArticulationBody의 실제 Transform 값: {actualTransform}°");
            }

            Debug.Log("=== 테스트 완료 ===");
        }

        void OnValidate()
        {
            // Inspector에서 배열 크기 조정 시 오프셋 리스트도 조정
            while (jointOffsets.Count < 6)
            {
                jointOffsets.Add(new JointOffset($"link{jointOffsets.Count + 1}", 0, 0, 0));
            }
        }
    }
}