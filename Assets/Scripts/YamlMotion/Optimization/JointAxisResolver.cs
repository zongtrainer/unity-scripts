using UnityEngine;

namespace SmartTeaching.Motion.Yaml.Optimization
{
    /// <summary>
    /// ArticulationBody의 관절 축 방향을 결정하는 컴포넌트
    /// 각 관절의 회전 축과 방향을 정확하게 계산
    /// </summary>
    public class JointAxisResolver : MonoBehaviour
    {
        [Header("Axis Detection Settings")]
        [Tooltip("축 검출을 위한 테스트 각도")]
        public float testAngle = 10f;
        
        [Tooltip("축 검출 정밀도")]
        public float axisDetectionThreshold = 0.95f;
        
        /// <summary>
        /// ArticulationBody로부터 관절 축 방향 결정
        /// </summary>
        public Vector3 DetermineJointAxis(ArticulationBody joint)
        {
            if (joint == null || joint.jointType != ArticulationJointType.RevoluteJoint)
            {
                Debug.LogWarning("[JointAxisResolver] Invalid joint for axis determination");
                return Vector3.zero;
            }
            
            // ArticulationBody의 anchor rotation을 기반으로 축 결정
            Vector3 localAxis = GetLocalAxisFromAnchor(joint);
            
            // 부모 좌표계로 변환
            if (joint.transform.parent != null)
            {
                localAxis = joint.transform.parent.InverseTransformDirection(
                    joint.transform.TransformDirection(localAxis)
                );
            }
            
            // 축 정규화 및 정렬
            localAxis = AlignAxisToCardinal(localAxis);
            
            return localAxis;
        }
        
        /// <summary>
        /// Anchor rotation으로부터 로컬 축 추출
        /// </summary>
        Vector3 GetLocalAxisFromAnchor(ArticulationBody joint)
        {
            // ArticulationBody의 anchorRotation은 관절 축의 방향을 나타냄
            Quaternion anchorRot = joint.anchorRotation;
            
            // Revolute joint는 일반적으로 X축 회전
            // 하지만 URDF 임포트 설정에 따라 다를 수 있음
            Vector3[] testAxes = {
                Vector3.right,   // X축
                Vector3.up,      // Y축
                Vector3.forward  // Z축
            };
            
            Vector3 bestAxis = Vector3.right;
            float bestScore = 0f;
            
            foreach (var axis in testAxes)
            {
                Vector3 rotatedAxis = anchorRot * axis;
                
                // 회전된 축이 원래 축과 얼마나 평행한지 확인
                float alignmentScore = Mathf.Abs(Vector3.Dot(rotatedAxis, axis));
                
                if (alignmentScore > bestScore)
                {
                    bestScore = alignmentScore;
                    bestAxis = rotatedAxis;
                }
            }
            
            // Joint limits 고려
            if (joint.xDrive.lowerLimit != 0 || joint.xDrive.upperLimit != 0)
            {
                // Limits가 설정되어 있으면 이를 기반으로 축 방향 확인
                return ValidateAxisWithLimits(joint, bestAxis);
            }
            
            return bestAxis;
        }
        
        /// <summary>
        /// Joint limits를 사용하여 축 방향 검증
        /// </summary>
        Vector3 ValidateAxisWithLimits(ArticulationBody joint, Vector3 proposedAxis)
        {
            var drive = joint.xDrive;
            
            // Limits가 대칭이면 축 방향이 올바름
            bool isSymmetric = Mathf.Abs(drive.lowerLimit + drive.upperLimit) < 1f;
            
            if (!isSymmetric)
            {
                // 비대칭 limits는 축 방향 조정이 필요할 수 있음
                float centerAngle = (drive.lowerLimit + drive.upperLimit) / 2f;
                if (Mathf.Abs(centerAngle) > 90f)
                {
                    // 축 방향 반전
                    proposedAxis = -proposedAxis;
                }
            }
            
            return proposedAxis;
        }
        
        /// <summary>
        /// 축을 가장 가까운 기본 축(cardinal axis)으로 정렬
        /// </summary>
        Vector3 AlignAxisToCardinal(Vector3 axis)
        {
            Vector3[] cardinalAxes = {
                Vector3.right, -Vector3.right,
                Vector3.up, -Vector3.up,
                Vector3.forward, -Vector3.forward
            };
            
            Vector3 bestAxis = axis;
            float bestDot = 0f;
            
            foreach (var cardinal in cardinalAxes)
            {
                float dot = Vector3.Dot(axis.normalized, cardinal);
                if (Mathf.Abs(dot) > Mathf.Abs(bestDot))
                {
                    bestDot = dot;
                    bestAxis = cardinal * Mathf.Sign(dot);
                }
            }
            
            // 임계값 확인
            if (Mathf.Abs(bestDot) < axisDetectionThreshold)
            {
                Debug.LogWarning($"[JointAxisResolver] Axis alignment confidence low: {bestDot:F3}");
                return axis.normalized;
            }
            
            return bestAxis;
        }
        
        /// <summary>
        /// 동적 축 검출 (런타임에 관절을 움직여서 축 확인)
        /// </summary>
        public Vector3 DetectAxisDynamically(ArticulationBody joint)
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[JointAxisResolver] Dynamic detection requires play mode");
                return DetermineJointAxis(joint);
            }
            
            // 원래 위치 저장
            float originalTarget = joint.xDrive.target;
            Vector3 originalPosition = joint.transform.position;
            Quaternion originalRotation = joint.transform.rotation;
            
            // 양방향 테스트
            var drive = joint.xDrive;
            drive.target = originalTarget + testAngle;
            joint.xDrive = drive;
            
            // 물리 업데이트 대기
            Physics.SyncTransforms();
            
            Vector3 positiveDelta = joint.transform.position - originalPosition;
            Quaternion positiveRotDelta = joint.transform.rotation * Quaternion.Inverse(originalRotation);
            
            // 음방향 테스트
            drive.target = originalTarget - testAngle;
            joint.xDrive = drive;
            
            Physics.SyncTransforms();
            
            Vector3 negativeDelta = joint.transform.position - originalPosition;
            Quaternion negativeRotDelta = joint.transform.rotation * Quaternion.Inverse(originalRotation);
            
            // 원위치 복구
            drive.target = originalTarget;
            joint.xDrive = drive;
            
            // 회전 축 계산
            positiveRotDelta.ToAngleAxis(out float angle1, out Vector3 axis1);
            negativeRotDelta.ToAngleAxis(out float angle2, out Vector3 axis2);
            
            // 두 축의 평균 (방향 고려)
            Vector3 detectedAxis = (axis1 - axis2).normalized;
            
            return AlignAxisToCardinal(detectedAxis);
        }
        
        /// <summary>
        /// 관절 타입별 기본 축 반환
        /// </summary>
        public Vector3 GetDefaultAxisForJointType(ArticulationBody joint, int jointIndex)
        {
            // 로봇 타입별 기본 축 설정
            // RB10-1300e의 일반적인 축 구성
            switch (jointIndex)
            {
                case 0: // Joint 1: Base rotation (Y축)
                    return Vector3.up;
                case 1: // Joint 2: Shoulder (X축)
                case 2: // Joint 3: Elbow (X축)
                    return Vector3.right;
                case 3: // Joint 4: Wrist 1 (Y축)
                    return Vector3.up;
                case 4: // Joint 5: Wrist 2 (X축)
                    return Vector3.right;
                case 5: // Joint 6: Wrist 3 (Y축)
                    return Vector3.up;
                default:
                    return Vector3.right;
            }
        }
        
        /// <summary>
        /// 축 방향 시각화 (디버그용)
        /// </summary>
        public void VisualizeAxis(Transform jointTransform, Vector3 axis, Color color)
        {
            if (jointTransform == null) return;
            
            Debug.DrawRay(jointTransform.position, 
                         jointTransform.TransformDirection(axis) * 0.2f, 
                         color, 
                         2f);
        }
    }
}