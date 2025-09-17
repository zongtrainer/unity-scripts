using UnityEngine;
using System.Collections.Generic;

namespace SmartTeaching.Core
{
    /// <summary>
    /// ArticulationBody의 드라이브 설정을 모니터링하고 업데이트하는 컴포넌트
    /// Motion_Tracking 프로젝트의 설정값을 적용하여 부드러운 모션 제어
    /// </summary>
    public class ArticulationDriveChecker : MonoBehaviour
    {
        [Header("Target Robot")]
        [Tooltip("로봇의 루트 ArticulationBody")]
        public ArticulationBody robotRoot;
        
        [Header("Drive Settings (Motion_Tracking Optimized)")]
        [Tooltip("관절 강성 (Motion_Tracking: 20000)")]
        public float driveStiffness = 20000f;
        
        [Tooltip("관절 댐핑 (Motion_Tracking: 200)")]
        public float driveDamping = 200f;
        
        [Tooltip("최대 힘 제한 (Motion_Tracking: 100000)")]
        public float driveForceLimit = 100000f;
        
        [Header("Apply Settings")]
        [Tooltip("시작 시 자동으로 설정 적용")]
        public bool applyOnStart = true;
        
        [Tooltip("매 FixedUpdate마다 설정 강제 적용")]
        public bool enforceEveryFixedUpdate = false;
        
        [Header("Jacobian IK Settings")]
        [Tooltip("JacobianIK 컴포넌트 자동 찾기")]
        public bool autoFindJacobianIK = true;
        
        [Tooltip("JacobianIK 설정 동기화")]
        public bool syncJacobianSettings = true;
        
        private JacobianIK jacobianIK;
        private List<ArticulationBody> joints = new List<ArticulationBody>();
        
        [Header("Debug")]
        public bool showDebugInfo = true;
        
        // Motion_Tracking 프로젝트의 최적 설정값
        private readonly float MOTION_TRACKING_STIFFNESS = 20000f;
        private readonly float MOTION_TRACKING_DAMPING = 200f;
        private readonly float MOTION_TRACKING_FORCE_LIMIT = 100000f;
        
        // JacobianIK 최적 설정값
        private readonly float JACOBIAN_DAMPING = 0.15f;
        private readonly float JACOBIAN_POS_GAIN = 0.8f;
        private readonly float JACOBIAN_ROT_GAIN = 0.4f;
        private readonly int JACOBIAN_ITERATIONS = 16;
        private readonly float JACOBIAN_STEP = 0.5f;
        
        void Start()
        {
            if (robotRoot == null)
            {
                // 로봇 루트 자동 찾기
                GameObject robotObj = GameObject.Find("rb10_1300e");
                if (robotObj != null)
                {
                    robotRoot = robotObj.GetComponent<ArticulationBody>();
                }
            }
            
            if (robotRoot != null)
            {
                CollectJoints();
                
                if (applyOnStart)
                {
                    ApplyDriveSettings();
                }
            }
            
            if (autoFindJacobianIK)
            {
                // Unity 2023 이상에서 권장되는 새로운 API 사용
                jacobianIK = FindFirstObjectByType<JacobianIK>();
                if (jacobianIK != null && syncJacobianSettings)
                {
                    SyncJacobianIKSettings();
                }
            }
            
            if (showDebugInfo)
            {
                LogCurrentSettings();
            }
        }
        
        void FixedUpdate()
        {
            if (enforceEveryFixedUpdate && joints.Count > 0)
            {
                ApplyDriveSettings();
            }
        }
        
        /// <summary>
        /// 로봇의 모든 관절 수집
        /// </summary>
        void CollectJoints()
        {
            joints.Clear();
            
            if (robotRoot == null) return;
            
            // 재귀적으로 모든 ArticulationBody 수집
            CollectJointsRecursive(robotRoot);
            
            Debug.Log($"[ArticulationDriveChecker] {joints.Count}개의 관절 발견");
        }
        
        void CollectJointsRecursive(ArticulationBody ab)
        {
            if (ab != null && ab.jointType == ArticulationJointType.RevoluteJoint)
            {
                joints.Add(ab);
            }
            
            foreach (Transform child in ab.transform)
            {
                ArticulationBody childAB = child.GetComponent<ArticulationBody>();
                if (childAB != null)
                {
                    CollectJointsRecursive(childAB);
                }
            }
        }
        
        /// <summary>
        /// Motion_Tracking 프로젝트의 드라이브 설정 적용
        /// </summary>
        public void ApplyDriveSettings()
        {
            foreach (var joint in joints)
            {
                if (joint == null || joint.jointType != ArticulationJointType.RevoluteJoint)
                    continue;
                
                // xDrive 설정 (revolute joint는 xDrive만 사용)
                var drive = joint.xDrive;
                drive.stiffness = driveStiffness;
                drive.damping = driveDamping;
                drive.forceLimit = driveForceLimit;
                drive.driveType = ArticulationDriveType.Force;
                joint.xDrive = drive;
            }
            
            if (showDebugInfo)
            {
                Debug.Log($"[ArticulationDriveChecker] 드라이브 설정 적용: Stiffness={driveStiffness}, Damping={driveDamping}, ForceLimit={driveForceLimit}");
            }
        }
        
        /// <summary>
        /// JacobianIK 설정을 Motion_Tracking 값으로 동기화
        /// </summary>
        public void SyncJacobianIKSettings()
        {
            if (jacobianIK == null) return;
            
            // Motion_Tracking 프로젝트의 최적 설정 적용
            jacobianIK.damping = JACOBIAN_DAMPING;
            jacobianIK.posGain = JACOBIAN_POS_GAIN;
            jacobianIK.rotGain = JACOBIAN_ROT_GAIN;
            jacobianIK.iterations = JACOBIAN_ITERATIONS;
            jacobianIK.step = JACOBIAN_STEP;
            
            // 추가 최적화 설정
            jacobianIK.maxDegPerIter = 5f;
            jacobianIK.positionTolerance = 0.001f;
            jacobianIK.rotationToleranceDeg = 0.5f;
            
            if (showDebugInfo)
            {
                Debug.Log($"[ArticulationDriveChecker] JacobianIK 설정 동기화 완료");
            }
        }
        
        /// <summary>
        /// Motion_Tracking 최적 설정으로 리셋
        /// </summary>
        [ContextMenu("Reset to Motion_Tracking Settings")]
        public void ResetToMotionTrackingSettings()
        {
            driveStiffness = MOTION_TRACKING_STIFFNESS;
            driveDamping = MOTION_TRACKING_DAMPING;
            driveForceLimit = MOTION_TRACKING_FORCE_LIMIT;
            
            ApplyDriveSettings();
            
            if (jacobianIK != null && syncJacobianSettings)
            {
                SyncJacobianIKSettings();
            }
        }
        
        /// <summary>
        /// 현재 설정 로그 출력
        /// </summary>
        void LogCurrentSettings()
        {
            Debug.Log("========== ArticulationDrive Settings ==========");
            Debug.Log($"Stiffness: {driveStiffness} (Motion_Tracking: {MOTION_TRACKING_STIFFNESS})");
            Debug.Log($"Damping: {driveDamping} (Motion_Tracking: {MOTION_TRACKING_DAMPING})");
            Debug.Log($"ForceLimit: {driveForceLimit} (Motion_Tracking: {MOTION_TRACKING_FORCE_LIMIT})");
            
            if (jacobianIK != null)
            {
                Debug.Log("========== JacobianIK Settings ==========");
                Debug.Log($"Damping: {jacobianIK.damping} (Motion_Tracking: {JACOBIAN_DAMPING})");
                Debug.Log($"PosGain: {jacobianIK.posGain} (Motion_Tracking: {JACOBIAN_POS_GAIN})");
                Debug.Log($"RotGain: {jacobianIK.rotGain} (Motion_Tracking: {JACOBIAN_ROT_GAIN})");
            }
        }
        
        /// <summary>
        /// 개별 관절 설정 (디버깅용)
        /// </summary>
        public void SetJointDrive(int jointIndex, float stiffness, float damping, float forceLimit)
        {
            if (jointIndex < 0 || jointIndex >= joints.Count)
            {
                Debug.LogError($"Invalid joint index: {jointIndex}");
                return;
            }
            
            var joint = joints[jointIndex];
            var drive = joint.xDrive;
            drive.stiffness = stiffness;
            drive.damping = damping;
            drive.forceLimit = forceLimit;
            joint.xDrive = drive;
        }
        
        /// <summary>
        /// 모든 관절의 현재 설정 가져오기
        /// </summary>
        public void GetCurrentDriveSettings()
        {
            Debug.Log("========== Current Joint Drive Settings ==========");
            for (int i = 0; i < joints.Count; i++)
            {
                var joint = joints[i];
                var drive = joint.xDrive;
                Debug.Log($"Joint {i} ({joint.name}): Stiffness={drive.stiffness}, Damping={drive.damping}, ForceLimit={drive.forceLimit}");
            }
        }
    }
}