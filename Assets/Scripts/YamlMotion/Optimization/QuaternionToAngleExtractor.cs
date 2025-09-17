using UnityEngine;

namespace SmartTeaching.Motion.Yaml.Optimization
{
    /// <summary>
    /// Quaternion 회전에서 특정 축에 대한 각도를 정밀하게 추출하는 유틸리티
    /// </summary>
    public class QuaternionToAngleExtractor : MonoBehaviour
    {
        [Header("Extraction Settings")]
        [Tooltip("각도 추출 방법")]
        public ExtractionMethod extractionMethod = ExtractionMethod.ProjectionBased;
        
        [Tooltip("작은 각도 임계값 (라디안)")]
        public float smallAngleThreshold = 0.001f;
        
        public enum ExtractionMethod
        {
            ProjectionBased,    // 투영 기반 (가장 정확)
            AngleAxisBased,     // Unity의 ToAngleAxis 사용
            EulerBased,         // Euler 각도 분해 (덜 정확)
            MatrixBased        // 회전 행렬 분해
        }
        
        /// <summary>
        /// Quaternion에서 특정 축에 대한 회전 각도 추출
        /// </summary>
        public float ExtractAngleFromRotation(Quaternion rotation, Vector3 axis)
        {
            if (axis.sqrMagnitude < 0.99f || axis.sqrMagnitude > 1.01f)
            {
                axis = axis.normalized;
            }
            
            switch (extractionMethod)
            {
                case ExtractionMethod.ProjectionBased:
                    return ExtractAngleUsingProjection(rotation, axis);
                    
                case ExtractionMethod.AngleAxisBased:
                    return ExtractAngleUsingAngleAxis(rotation, axis);
                    
                case ExtractionMethod.EulerBased:
                    return ExtractAngleUsingEuler(rotation, axis);
                    
                case ExtractionMethod.MatrixBased:
                    return ExtractAngleUsingMatrix(rotation, axis);
                    
                default:
                    return ExtractAngleUsingProjection(rotation, axis);
            }
        }
        
        /// <summary>
        /// 투영 기반 각도 추출 (가장 정밀)
        /// </summary>
        float ExtractAngleUsingProjection(Quaternion rotation, Vector3 axis)
        {
            // Quaternion을 축-각도 표현으로 분해
            rotation.ToAngleAxis(out float totalAngle, out Vector3 rotationAxis);
            
            // 작은 회전 처리
            if (Mathf.Abs(totalAngle) < smallAngleThreshold)
            {
                return 0f;
            }
            
            // 회전 축을 정규화
            rotationAxis = rotationAxis.normalized;
            
            // 지정된 축과 실제 회전 축 사이의 정렬도 계산
            float alignment = Vector3.Dot(rotationAxis, axis.normalized);
            
            // 완벽하게 정렬된 경우
            if (Mathf.Abs(alignment) > 0.999f)
            {
                return totalAngle * Mathf.Sign(alignment);
            }
            
            // 부분적으로 정렬된 경우 - 투영된 각도 계산
            // 회전을 지정된 축 주위의 회전과 직교 회전으로 분해
            Quaternion axisRotation = ProjectRotationOntoAxis(rotation, axis);
            
            // 투영된 회전에서 각도 추출
            axisRotation.ToAngleAxis(out float projectedAngle, out Vector3 projAxis);
            
            // 축 방향 고려
            float axisAlignment = Vector3.Dot(projAxis.normalized, axis.normalized);
            return projectedAngle * Mathf.Sign(axisAlignment);
        }
        
        /// <summary>
        /// Unity의 ToAngleAxis를 사용한 각도 추출
        /// </summary>
        float ExtractAngleUsingAngleAxis(Quaternion rotation, Vector3 axis)
        {
            rotation.ToAngleAxis(out float angle, out Vector3 rotAxis);
            
            // 축 정렬 확인
            float dot = Vector3.Dot(rotAxis.normalized, axis.normalized);
            
            // 같은 방향이면 양수, 반대 방향이면 음수
            if (Mathf.Abs(dot) > 0.95f)
            {
                return angle * Mathf.Sign(dot);
            }
            
            // 축이 다른 경우, 투영
            float projectedAngle = angle * dot;
            return projectedAngle;
        }
        
        /// <summary>
        /// Euler 각도를 사용한 추출 (덜 정확하지만 빠름)
        /// </summary>
        float ExtractAngleUsingEuler(Quaternion rotation, Vector3 axis)
        {
            Vector3 euler = rotation.eulerAngles;
            
            // 축에 따른 Euler 각도 선택
            if (Vector3.Dot(axis, Vector3.right) > 0.9f)
            {
                return NormalizeAngle(euler.x);
            }
            else if (Vector3.Dot(axis, Vector3.up) > 0.9f)
            {
                return NormalizeAngle(euler.y);
            }
            else if (Vector3.Dot(axis, Vector3.forward) > 0.9f)
            {
                return NormalizeAngle(euler.z);
            }
            
            // 임의 축의 경우 투영 방법으로 폴백
            return ExtractAngleUsingProjection(rotation, axis);
        }
        
        /// <summary>
        /// 회전 행렬을 사용한 각도 추출
        /// </summary>
        float ExtractAngleUsingMatrix(Quaternion rotation, Vector3 axis)
        {
            // Quaternion을 회전 행렬로 변환
            Matrix4x4 rotMatrix = Matrix4x4.Rotate(rotation);
            
            // 참조 벡터 (축에 수직인 벡터) 생성
            Vector3 perpVector = GetPerpendicularVector(axis);
            
            // 참조 벡터를 회전
            Vector3 rotatedVector = rotMatrix.MultiplyVector(perpVector);
            
            // 축 주위의 회전 각도 계산
            Vector3 projectedOriginal = Vector3.ProjectOnPlane(perpVector, axis).normalized;
            Vector3 projectedRotated = Vector3.ProjectOnPlane(rotatedVector, axis).normalized;
            
            // 두 벡터 사이의 각도
            float angle = Vector3.SignedAngle(projectedOriginal, projectedRotated, axis);
            
            return angle;
        }
        
        /// <summary>
        /// 회전을 특정 축에 투영
        /// </summary>
        Quaternion ProjectRotationOntoAxis(Quaternion rotation, Vector3 axis)
        {
            // Quaternion을 축-각도로 분해
            rotation.ToAngleAxis(out float angle, out Vector3 rotAxis);
            
            // 회전 축을 지정된 축에 투영
            float projection = Vector3.Dot(rotAxis.normalized, axis.normalized);
            
            // 투영된 각도
            float projectedAngle = angle * projection;
            
            // 새로운 Quaternion 생성
            return Quaternion.AngleAxis(projectedAngle, axis);
        }
        
        /// <summary>
        /// 주어진 축에 수직인 벡터 생성
        /// </summary>
        Vector3 GetPerpendicularVector(Vector3 axis)
        {
            axis = axis.normalized;
            
            // 축이 Y축과 평행하지 않으면 Y축과 외적
            if (Mathf.Abs(Vector3.Dot(axis, Vector3.up)) < 0.9f)
            {
                return Vector3.Cross(axis, Vector3.up).normalized;
            }
            // Y축과 평행하면 X축과 외적
            else
            {
                return Vector3.Cross(axis, Vector3.right).normalized;
            }
        }
        
        /// <summary>
        /// 각도를 -180 ~ 180 범위로 정규화
        /// </summary>
        float NormalizeAngle(float angle)
        {
            while (angle > 180f) angle -= 360f;
            while (angle < -180f) angle += 360f;
            return angle;
        }
        
        /// <summary>
        /// 두 Quaternion 사이의 특정 축 주위 각도 차이
        /// </summary>
        public float GetAngleDifference(Quaternion from, Quaternion to, Vector3 axis)
        {
            // 상대 회전 계산
            Quaternion relative = Quaternion.Inverse(from) * to;
            
            // 축에 대한 각도 추출
            return ExtractAngleFromRotation(relative, axis);
        }
        
        /// <summary>
        /// 복합 회전을 축별로 분해
        /// </summary>
        public Vector3 DecomposeRotation(Quaternion rotation, Vector3[] axes)
        {
            Vector3 angles = Vector3.zero;
            
            if (axes.Length >= 1)
                angles.x = ExtractAngleFromRotation(rotation, axes[0]);
            
            if (axes.Length >= 2)
                angles.y = ExtractAngleFromRotation(rotation, axes[1]);
            
            if (axes.Length >= 3)
                angles.z = ExtractAngleFromRotation(rotation, axes[2]);
            
            return angles;
        }
        
        /// <summary>
        /// 정밀도 테스트 (디버그용)
        /// </summary>
        public void TestExtractionAccuracy(Quaternion rotation, Vector3 axis, float expectedAngle)
        {
            float extractedAngle = ExtractAngleFromRotation(rotation, axis);
            float error = Mathf.Abs(extractedAngle - expectedAngle);
            
            if (error > 0.1f)
            {
                Debug.LogWarning($"[QuaternionExtractor] Large error detected: {error:F3}° " +
                               $"(Expected: {expectedAngle:F2}°, Got: {extractedAngle:F2}°)");
            }
            else
            {
                Debug.Log($"[QuaternionExtractor] Extraction accurate: Error = {error:F4}°");
            }
        }
    }
}