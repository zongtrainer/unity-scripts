using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Dual verification system that tracks both FK (joint angles) and IK (TCP position)
    /// to ensure motion accuracy and detect discrepancies
    /// </summary>
    public class DualVerificationSystem : MonoBehaviour
    {
        [Header("Verification Settings")]
        [Tooltip("Maximum allowed difference between FK and IK TCP positions (mm)")]
        public float tcpPositionThreshold = 5.0f; // 5mm threshold
        
        [Tooltip("Maximum allowed difference in joint angles (degrees)")]
        public float jointAngleThreshold = 0.5f; // 0.5 degree threshold
        
        [Tooltip("Enable automatic correction when discrepancies detected")]
        public bool enableAutoCorrection = false;
        
        [Header("Robot References")]
        private List<ArticulationBody> jointBodies;
        private Transform tcpTransform;
        private JointCalibration calibrationSystem;
        
        [Header("Verification Data")]
        private VerificationResult lastVerification;
        private Queue<VerificationResult> verificationHistory;
        public int historySize = 100;
        
        [Header("Statistics")]
        public int totalVerifications = 0;
        public int passedVerifications = 0;
        public int failedVerifications = 0;
        public float successRate = 0.0f;
        
        // Events for external monitoring
        public delegate void VerificationFailedDelegate(VerificationResult result);
        public event VerificationFailedDelegate OnVerificationFailed;
        
        public delegate void VerificationPassedDelegate(VerificationResult result);
        public event VerificationPassedDelegate OnVerificationPassed;
        
        /// <summary>
        /// Structure to hold verification results
        /// </summary>
        [System.Serializable]
        public class VerificationResult
        {
            public DateTime timestamp;
            public bool passed;
            
            // FK Data
            public float[] recordedJointAngles;
            public float[] actualJointAngles;
            public float[] jointAngleDifferences;
            
            // IK/TCP Data
            public Vector3 expectedTCPPosition;
            public Vector3 actualTCPPosition;
            public float tcpPositionError;
            
            public Vector3 expectedTCPRotation;
            public Vector3 actualTCPRotation;
            public float tcpRotationError;
            
            // Error metrics
            public float maxJointError;
            public int worstJointIndex;
            public string errorMessage;
            
            public VerificationResult()
            {
                timestamp = DateTime.Now;
                recordedJointAngles = new float[6];
                actualJointAngles = new float[6];
                jointAngleDifferences = new float[6];
            }
        }
        
        void Awake()
        {
            verificationHistory = new Queue<VerificationResult>(historySize);
        }
        
        void Start()
        {
            InitializeReferences();
        }
        
        void InitializeReferences()
        {
            // Find calibration system
            #if UNITY_2023_1_OR_NEWER
            calibrationSystem = FindFirstObjectByType<JointCalibration>();
            #else
            calibrationSystem = FindObjectOfType<JointCalibration>();
            #endif
            if (calibrationSystem == null)
            {
                Debug.LogWarning("[DualVerification] JointCalibration system not found. Creating one...");
                GameObject calibrationObj = new GameObject("JointCalibration");
                calibrationSystem = calibrationObj.AddComponent<JointCalibration>();
            }
            
            // Initialize robot references
            GameObject robot = null;
            string[] robotNames = { "rb10_1300e", "RB10-1300e", "Robot", "UR5" };
            foreach (var robotName in robotNames)
            {
                robot = GameObject.Find(robotName);
                if (robot != null) break;
            }
            
            if (robot != null)
            {
                // Find TCP
                if (tcpTransform == null)
                {
                    Transform tcp = robot.transform.Find("tcp");
                    if (tcp == null) tcp = robot.transform.Find("TCP");
                    if (tcp == null) tcp = robot.transform.Find("link6/tcp");
                    if (tcp == null) tcp = robot.transform.Find("link6/TCP");
                    
                    if (tcp != null)
                    {
                        tcpTransform = tcp;
                        Debug.Log($"[DualVerification] TCP found at: {robot.name}/{tcp.name}");
                    }
                }
                
                // Find joint bodies
                jointBodies = new List<ArticulationBody>();
                for (int i = 1; i <= 6; i++)
                {
                    Transform link = FindDeepChild(robot.transform, $"link{i}");
                    if (link == null)
                        link = FindDeepChild(robot.transform, $"joint{i}");
                    
                    if (link != null)
                    {
                        ArticulationBody ab = link.GetComponent<ArticulationBody>();
                        if (ab != null)
                        {
                            jointBodies.Add(ab);
                        }
                    }
                }
                
                Debug.Log($"[DualVerification] Initialized with {jointBodies.Count} joint bodies");
            }
            else
            {
                Debug.LogError("[DualVerification] Robot not found!");
            }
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
        /// Perform dual verification of FK and IK values
        /// </summary>
        public VerificationResult VerifyMotion(float[] targetJointAngles, Vector3? expectedTCPPos = null, Vector3? expectedTCPRot = null)
        {
            var result = new VerificationResult();
            
            // Store target angles
            if (targetJointAngles != null && targetJointAngles.Length == 6)
            {
                Array.Copy(targetJointAngles, result.recordedJointAngles, 6);
            }
            
            // Get actual joint angles
            GetCurrentJointAngles(result.actualJointAngles);
            
            // Calculate joint angle differences
            for (int i = 0; i < 6; i++)
            {
                result.jointAngleDifferences[i] = result.actualJointAngles[i] - result.recordedJointAngles[i];
                float absError = Mathf.Abs(result.jointAngleDifferences[i]);
                
                if (absError > result.maxJointError)
                {
                    result.maxJointError = absError;
                    result.worstJointIndex = i;
                }
            }
            
            // Get actual TCP position and rotation
            if (tcpTransform != null)
            {
                result.actualTCPPosition = tcpTransform.position * 1000f; // Convert to mm
                result.actualTCPRotation = tcpTransform.rotation.eulerAngles;
                
                // If expected TCP position provided, calculate error
                if (expectedTCPPos.HasValue)
                {
                    result.expectedTCPPosition = expectedTCPPos.Value;
                    result.tcpPositionError = Vector3.Distance(result.actualTCPPosition, result.expectedTCPPosition);
                }
                
                if (expectedTCPRot.HasValue)
                {
                    result.expectedTCPRotation = expectedTCPRot.Value;
                    result.tcpRotationError = CalculateRotationError(result.actualTCPRotation, result.expectedTCPRotation);
                }
            }
            
            // Determine if verification passed
            result.passed = EvaluateVerification(result);
            
            // Update statistics
            UpdateStatistics(result);
            
            // Store in history
            AddToHistory(result);
            
            // Trigger events
            if (result.passed)
            {
                OnVerificationPassed?.Invoke(result);
            }
            else
            {
                OnVerificationFailed?.Invoke(result);
                
                if (enableAutoCorrection)
                {
                    ApplyCorrection(result);
                }
            }
            
            lastVerification = result;
            return result;
        }
        
        /// <summary>
        /// Get current joint angles from robot
        /// </summary>
        private void GetCurrentJointAngles(float[] angles)
        {
            for (int i = 0; i < 6; i++)
            {
                if (i < jointBodies.Count && jointBodies[i] != null)
                {
                    // Use xDrive.target for more accurate reading
                    angles[i] = jointBodies[i].xDrive.target;
                }
                else
                {
                    angles[i] = 0f;
                }
            }
        }
        
        /// <summary>
        /// Evaluate if verification passed based on thresholds
        /// </summary>
        private bool EvaluateVerification(VerificationResult result)
        {
            // Check joint angle threshold
            if (result.maxJointError > jointAngleThreshold)
            {
                result.errorMessage = $"Joint {result.worstJointIndex + 1} error ({result.maxJointError:F4}°) exceeds threshold ({jointAngleThreshold}°)";
                return false;
            }
            
            // Check TCP position threshold if available
            if (result.expectedTCPPosition != Vector3.zero && result.tcpPositionError > tcpPositionThreshold)
            {
                result.errorMessage = $"TCP position error ({result.tcpPositionError:F2}mm) exceeds threshold ({tcpPositionThreshold}mm)";
                return false;
            }
            
            result.errorMessage = "Verification passed";
            return true;
        }
        
        /// <summary>
        /// Calculate rotation error between two euler angles
        /// </summary>
        private float CalculateRotationError(Vector3 actual, Vector3 expected)
        {
            Quaternion actualQuat = Quaternion.Euler(actual);
            Quaternion expectedQuat = Quaternion.Euler(expected);
            return Quaternion.Angle(actualQuat, expectedQuat);
        }
        
        /// <summary>
        /// Apply correction when verification fails
        /// </summary>
        private void ApplyCorrection(VerificationResult result)
        {
            if (calibrationSystem == null) return;
            
            // Update calibration based on errors
            calibrationSystem.UpdateCalibrationFromFeedback(result.recordedJointAngles, result.actualJointAngles);
            
            Debug.LogWarning($"[DualVerification] Auto-correction applied for {result.errorMessage}");
        }
        
        /// <summary>
        /// Update verification statistics
        /// </summary>
        private void UpdateStatistics(VerificationResult result)
        {
            totalVerifications++;
            
            if (result.passed)
                passedVerifications++;
            else
                failedVerifications++;
            
            successRate = (float)passedVerifications / totalVerifications * 100f;
        }
        
        /// <summary>
        /// Add result to history
        /// </summary>
        private void AddToHistory(VerificationResult result)
        {
            verificationHistory.Enqueue(result);
            
            while (verificationHistory.Count > historySize)
            {
                verificationHistory.Dequeue();
            }
        }
        
        /// <summary>
        /// Get verification statistics as string
        /// </summary>
        public string GetStatisticsReport()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine("=== Dual Verification Statistics ===");
            sb.AppendLine($"Total Verifications: {totalVerifications}");
            sb.AppendLine($"Passed: {passedVerifications}");
            sb.AppendLine($"Failed: {failedVerifications}");
            sb.AppendLine($"Success Rate: {successRate:F2}%");
            
            if (lastVerification != null)
            {
                sb.AppendLine("\n=== Last Verification ===");
                sb.AppendLine($"Time: {lastVerification.timestamp:HH:mm:ss}");
                sb.AppendLine($"Result: {(lastVerification.passed ? "PASSED" : "FAILED")}");
                sb.AppendLine($"Max Joint Error: J{lastVerification.worstJointIndex + 1} = {lastVerification.maxJointError:F4}°");
                
                if (lastVerification.tcpPositionError > 0)
                {
                    sb.AppendLine($"TCP Position Error: {lastVerification.tcpPositionError:F2}mm");
                }
                
                sb.AppendLine($"Message: {lastVerification.errorMessage}");
            }
            
            return sb.ToString();
        }
        
        /// <summary>
        /// Export verification history to CSV format
        /// </summary>
        public string ExportHistoryToCSV()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine("Timestamp,Passed,MaxJointError,WorstJoint,TCPPosError,Message");
            
            foreach (var result in verificationHistory)
            {
                sb.AppendLine($"{result.timestamp:yyyy-MM-dd HH:mm:ss}," +
                            $"{result.passed}," +
                            $"{result.maxJointError:F4}," +
                            $"J{result.worstJointIndex + 1}," +
                            $"{result.tcpPositionError:F2}," +
                            $"\"{result.errorMessage}\"");
            }
            
            return sb.ToString();
        }
        
        /// <summary>
        /// Clear all verification history and reset statistics
        /// </summary>
        public void ResetStatistics()
        {
            verificationHistory.Clear();
            totalVerifications = 0;
            passedVerifications = 0;
            failedVerifications = 0;
            successRate = 0.0f;
            lastVerification = null;
            
            Debug.Log("[DualVerification] Statistics reset");
        }
    }
}