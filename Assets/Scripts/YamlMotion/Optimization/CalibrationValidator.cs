using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SmartTeaching.Motion.Yaml.Optimization
{
    /// <summary>
    /// Transform 기반 FK 계산의 캘리브레이션 검증 시스템
    /// 계산된 각도의 정확성과 일관성을 검증
    /// </summary>
    public class CalibrationValidator : MonoBehaviour
    {
        [Header("Validation Thresholds")]
        [Tooltip("허용 가능한 각도 오차 (도)")]
        public float angleToleranceDegrees = 0.5f;
        
        [Tooltip("허용 가능한 위치 오차 (mm)")]
        public float positionToleranceMm = 5f;
        
        [Tooltip("캘리브레이션 신뢰도 임계값")]
        public float confidenceThreshold = 0.95f;
        
        [Header("Validation Results")]
        public ValidationResult lastValidationResult;
        
        [System.Serializable]
        public class ValidationResult
        {
            public bool isValid;
            public float overallConfidence;
            public List<JointValidation> jointValidations;
            public string validationMessage;
            public float maxAngleError;
            public float averageAngleError;
            public Vector3 tcpPositionError;
            
            public ValidationResult()
            {
                jointValidations = new List<JointValidation>();
            }
        }
        
        [System.Serializable]
        public class JointValidation
        {
            public string jointName;
            public float angleError;
            public float confidence;
            public bool passed;
            public string issue;
        }
        
        /// <summary>
        /// 캘리브레이션 데이터 전체 검증
        /// </summary>
        public bool ValidateCalibration(List<TransformBasedFKCalculator.JointCalibrationData> calibrationData)
        {
            lastValidationResult = new ValidationResult();
            
            if (calibrationData == null || calibrationData.Count == 0)
            {
                lastValidationResult.isValid = false;
                lastValidationResult.validationMessage = "No calibration data to validate";
                return false;
            }
            
            // 각 관절 검증
            foreach (var jointData in calibrationData)
            {
                var validation = ValidateJoint(jointData);
                lastValidationResult.jointValidations.Add(validation);
            }
            
            // 전체 결과 계산
            CalculateOverallResult();
            
            // 로그 출력
            LogValidationResult();
            
            return lastValidationResult.isValid;
        }
        
        /// <summary>
        /// 개별 관절 검증
        /// </summary>
        JointValidation ValidateJoint(TransformBasedFKCalculator.JointCalibrationData jointData)
        {
            var validation = new JointValidation
            {
                jointName = jointData.jointName,
                passed = true
            };
            
            // 1. 캘리브레이션 상태 확인
            if (!jointData.isCalibrated)
            {
                validation.passed = false;
                validation.issue = "Not calibrated";
                validation.confidence = 0f;
                return validation;
            }
            
            // 2. 축 방향 검증
            if (jointData.jointAxis.magnitude < 0.99f || jointData.jointAxis.magnitude > 1.01f)
            {
                validation.passed = false;
                validation.issue = "Invalid axis direction";
                validation.confidence = 0f;
                return validation;
            }
            
            // 3. 오프셋 범위 검증
            if (Mathf.Abs(jointData.calibratedOffset) > 180f)
            {
                validation.passed = false;
                validation.issue = $"Offset out of range: {jointData.calibratedOffset:F2}°";
                validation.confidence = 0.5f;
                return validation;
            }
            
            // 4. xDrive와 Transform 일관성 검증
            float angleError = ValidateAngleConsistency(jointData);
            validation.angleError = angleError;
            
            if (angleError > angleToleranceDegrees)
            {
                validation.passed = false;
                validation.issue = $"Angle error too high: {angleError:F2}°";
                validation.confidence = 1f - (angleError / 180f);
            }
            else
            {
                validation.confidence = 1f - (angleError / angleToleranceDegrees);
            }
            
            return validation;
        }
        
        /// <summary>
        /// xDrive와 Transform 각도의 일관성 검증
        /// </summary>
        float ValidateAngleConsistency(TransformBasedFKCalculator.JointCalibrationData jointData)
        {
            if (jointData.articulationBody == null || jointData.jointTransform == null)
                return float.MaxValue;
            
            // xDrive 현재 값
            float xDriveAngle = jointData.articulationBody.xDrive.target;
            
            // Transform에서 계산된 각도
            QuaternionToAngleExtractor extractor = GetComponent<QuaternionToAngleExtractor>();
            if (extractor == null)
            {
                extractor = gameObject.AddComponent<QuaternionToAngleExtractor>();
            }
            
            Quaternion worldRotation = jointData.jointTransform.rotation;
            Quaternion parentWorldRotation = jointData.jointTransform.parent != null ? 
                jointData.jointTransform.parent.rotation : Quaternion.identity;
            Quaternion relativeRotation = Quaternion.Inverse(parentWorldRotation) * worldRotation;
            
            float transformAngle = extractor.ExtractAngleFromRotation(relativeRotation, jointData.jointAxis);
            
            // 오프셋 적용 후 각도
            float calibratedAngle = transformAngle - jointData.calibratedOffset;
            
            // 오차 계산
            float error = Mathf.Abs(calibratedAngle - xDriveAngle);
            
            // 각도 wrapping 고려 (360도 주기)
            if (error > 180f)
            {
                error = 360f - error;
            }
            
            return error;
        }
        
        /// <summary>
        /// 전체 검증 결과 계산
        /// </summary>
        void CalculateOverallResult()
        {
            if (lastValidationResult.jointValidations.Count == 0)
            {
                lastValidationResult.isValid = false;
                lastValidationResult.overallConfidence = 0f;
                return;
            }
            
            // 평균 신뢰도 계산
            float totalConfidence = 0f;
            float totalError = 0f;
            float maxError = 0f;
            int passedCount = 0;
            
            foreach (var validation in lastValidationResult.jointValidations)
            {
                totalConfidence += validation.confidence;
                totalError += validation.angleError;
                maxError = Mathf.Max(maxError, validation.angleError);
                
                if (validation.passed)
                    passedCount++;
            }
            
            lastValidationResult.overallConfidence = totalConfidence / lastValidationResult.jointValidations.Count;
            lastValidationResult.averageAngleError = totalError / lastValidationResult.jointValidations.Count;
            lastValidationResult.maxAngleError = maxError;
            
            // 전체 통과 여부 결정
            lastValidationResult.isValid = 
                passedCount == lastValidationResult.jointValidations.Count &&
                lastValidationResult.overallConfidence >= confidenceThreshold;
            
            // 메시지 생성
            if (lastValidationResult.isValid)
            {
                lastValidationResult.validationMessage = 
                    $"Calibration valid. Confidence: {lastValidationResult.overallConfidence:P1}";
            }
            else
            {
                lastValidationResult.validationMessage = 
                    $"Calibration failed. {passedCount}/{lastValidationResult.jointValidations.Count} joints passed. " +
                    $"Max error: {maxError:F2}°";
            }
        }
        
        /// <summary>
        /// FK 계산 결과를 실제 로봇 데이터와 비교
        /// </summary>
        public bool ValidateAgainstRealRobot(float[] calculatedAngles, float[] realRobotAngles)
        {
            if (calculatedAngles.Length != realRobotAngles.Length)
            {
                Debug.LogError("[CalibrationValidator] Angle array size mismatch");
                return false;
            }
            
            bool allPassed = true;
            
            for (int i = 0; i < calculatedAngles.Length; i++)
            {
                float error = Mathf.Abs(calculatedAngles[i] - realRobotAngles[i]);
                
                // 각도 wrapping 고려
                if (error > 180f)
                {
                    error = 360f - error;
                }
                
                if (error > angleToleranceDegrees)
                {
                    Debug.LogWarning($"[CalibrationValidator] Joint {i+1} error: {error:F2}° " +
                                   $"(Calculated: {calculatedAngles[i]:F2}°, Real: {realRobotAngles[i]:F2}°)");
                    allPassed = false;
                }
            }
            
            return allPassed;
        }
        
        /// <summary>
        /// TCP 위치 검증
        /// </summary>
        public bool ValidateTCPPosition(Vector3 calculatedTCP, Vector3 expectedTCP)
        {
            Vector3 error = calculatedTCP - expectedTCP;
            float errorMagnitudeMm = error.magnitude * 1000f; // m to mm
            
            lastValidationResult.tcpPositionError = error;
            
            bool passed = errorMagnitudeMm <= positionToleranceMm;
            
            if (!passed)
            {
                Debug.LogWarning($"[CalibrationValidator] TCP position error: {errorMagnitudeMm:F2}mm");
            }
            
            return passed;
        }
        
        /// <summary>
        /// 시간에 따른 안정성 검증
        /// </summary>
        public bool ValidateStability(List<float[]> angleHistory, float timeWindow = 1f)
        {
            if (angleHistory.Count < 2)
                return true;
            
            // 각 관절의 표준편차 계산
            int jointCount = angleHistory[0].Length;
            float[] standardDeviations = new float[jointCount];
            
            for (int joint = 0; joint < jointCount; joint++)
            {
                List<float> jointAngles = angleHistory.Select(angles => angles[joint]).ToList();
                
                float mean = jointAngles.Average();
                float variance = jointAngles.Average(angle => Mathf.Pow(angle - mean, 2));
                standardDeviations[joint] = Mathf.Sqrt(variance);
                
                if (standardDeviations[joint] > angleToleranceDegrees)
                {
                    Debug.LogWarning($"[CalibrationValidator] Joint {joint+1} unstable: σ={standardDeviations[joint]:F2}°");
                    return false;
                }
            }
            
            return true;
        }
        
        /// <summary>
        /// 검증 결과 로그 출력
        /// </summary>
        void LogValidationResult()
        {
            if (lastValidationResult == null) return;
            
            string logMessage = "[CalibrationValidator] Validation Result:\n";
            logMessage += $"Overall: {(lastValidationResult.isValid ? "PASSED" : "FAILED")}\n";
            logMessage += $"Confidence: {lastValidationResult.overallConfidence:P1}\n";
            logMessage += $"Average Error: {lastValidationResult.averageAngleError:F2}°\n";
            logMessage += $"Max Error: {lastValidationResult.maxAngleError:F2}°\n";
            
            foreach (var joint in lastValidationResult.jointValidations)
            {
                logMessage += $"  {joint.jointName}: {(joint.passed ? "✓" : "✗")} ";
                logMessage += $"Error={joint.angleError:F2}° ";
                if (!string.IsNullOrEmpty(joint.issue))
                {
                    logMessage += $"({joint.issue})";
                }
                logMessage += "\n";
            }
            
            if (lastValidationResult.isValid)
            {
                Debug.Log(logMessage);
            }
            else
            {
                Debug.LogWarning(logMessage);
            }
        }
        
        /// <summary>
        /// 검증 결과 시각화 (Editor GUI용)
        /// </summary>
        public void DrawValidationGUI()
        {
            if (lastValidationResult == null) return;
            
            // GUI 코드는 에디터 스크립트에서 구현
        }
    }
}