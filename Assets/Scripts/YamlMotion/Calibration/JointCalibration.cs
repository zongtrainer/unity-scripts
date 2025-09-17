using System;
using UnityEngine;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Joint calibration system to handle offsets and scale factors between Unity and robot
    /// </summary>
    [System.Serializable]
    public class JointCalibrationData
    {
        [Header("Joint Calibration Parameters")]
        [Tooltip("Offset angles to add to each joint (degrees)")]
        public float[] offsetAngles = new float[6] { 0, 0, 0, 0, 0, 0 };
        
        [Tooltip("Scale factors to multiply each joint angle")]
        public float[] scaleFactors = new float[6] { 1, 1, 1, 1, 1, 1 };
        
        [Tooltip("Invert direction for each joint")]
        public bool[] invertDirection = new bool[6] { false, false, false, false, false, false };
        
        /// <summary>
        /// Apply calibration to a single joint angle
        /// </summary>
        public float ApplyCalibration(float angle, int jointIndex)
        {
            if (jointIndex < 0 || jointIndex >= 6)
            {
                Debug.LogError($"[JointCalibration] Invalid joint index: {jointIndex}");
                return angle;
            }
            
            // Apply scale factor first, then offset
            float calibrated = angle * scaleFactors[jointIndex] + offsetAngles[jointIndex];
            
            // Apply inversion if needed
            if (invertDirection[jointIndex]) 
            {
                calibrated = -calibrated;
            }
            
            return calibrated;
        }
        
        /// <summary>
        /// Apply calibration to all joint angles
        /// </summary>
        public float[] ApplyCalibrationToAll(float[] angles)
        {
            if (angles == null || angles.Length != 6)
            {
                Debug.LogError($"[JointCalibration] Invalid angles array. Expected 6 elements, got {angles?.Length ?? 0}");
                return angles;
            }
            
            float[] calibrated = new float[6];
            for (int i = 0; i < 6; i++)
            {
                calibrated[i] = ApplyCalibration(angles[i], i);
            }
            
            return calibrated;
        }
        
        /// <summary>
        /// Reverse calibration (from robot to Unity)
        /// </summary>
        public float ReverseCalibration(float calibratedAngle, int jointIndex)
        {
            if (jointIndex < 0 || jointIndex >= 6)
            {
                Debug.LogError($"[JointCalibration] Invalid joint index: {jointIndex}");
                return calibratedAngle;
            }
            
            float angle = calibratedAngle;
            
            // Reverse inversion first
            if (invertDirection[jointIndex])
            {
                angle = -angle;
            }
            
            // Reverse offset and scale
            angle = (angle - offsetAngles[jointIndex]) / scaleFactors[jointIndex];
            
            return angle;
        }
        
        /// <summary>
        /// Reverse calibration for all joints
        /// </summary>
        public float[] ReverseCalibrationAll(float[] calibratedAngles)
        {
            if (calibratedAngles == null || calibratedAngles.Length != 6)
            {
                Debug.LogError($"[JointCalibration] Invalid angles array. Expected 6 elements, got {calibratedAngles?.Length ?? 0}");
                return calibratedAngles;
            }
            
            float[] original = new float[6];
            for (int i = 0; i < 6; i++)
            {
                original[i] = ReverseCalibration(calibratedAngles[i], i);
            }
            
            return original;
        }
    }
    
    public class JointCalibration : MonoBehaviour
    {
        [Header("Calibration Settings")]
        public JointCalibrationData calibrationData = new JointCalibrationData();
        
        [Header("Auto-Calibration")]
        [Tooltip("Enable automatic calibration based on feedback")]
        public bool enableAutoCalibration = false;
        
        [Tooltip("Threshold for considering angles as matching (degrees)")]
        public float calibrationThreshold = 0.5f;
        
        [Header("Debug")]
        public bool showDebugInfo = true;
        
        // Calibration statistics
        private int calibrationSamples = 0;
        private float[] accumulatedErrors = new float[6];
        
        void Start()
        {
            // Load calibration from PlayerPrefs if available
            LoadCalibration();
        }
        
        /// <summary>
        /// Apply calibration to joint angles before sending to robot
        /// </summary>
        public float[] CalibrateJointAngles(float[] unityAngles)
        {
            if (unityAngles == null || unityAngles.Length != 6)
            {
                Debug.LogError("[JointCalibration] Invalid input angles");
                return unityAngles;
            }
            
            float[] calibrated = calibrationData.ApplyCalibrationToAll(unityAngles);
            
            if (showDebugInfo)
            {
                string original = string.Join(", ", Array.ConvertAll(unityAngles, a => a.ToString("F4")));
                string result = string.Join(", ", Array.ConvertAll(calibrated, a => a.ToString("F4")));
                Debug.Log($"[JointCalibration] Original: [{original}] -> Calibrated: [{result}]");
            }
            
            return calibrated;
        }
        
        /// <summary>
        /// Update calibration based on feedback from robot
        /// </summary>
        public void UpdateCalibrationFromFeedback(float[] sentAngles, float[] actualAngles)
        {
            if (!enableAutoCalibration) return;
            if (sentAngles == null || actualAngles == null) return;
            if (sentAngles.Length != 6 || actualAngles.Length != 6) return;
            
            calibrationSamples++;
            
            for (int i = 0; i < 6; i++)
            {
                float error = actualAngles[i] - sentAngles[i];
                accumulatedErrors[i] += error;
                
                // Update offset if we have enough samples
                if (calibrationSamples >= 10)
                {
                    float avgError = accumulatedErrors[i] / calibrationSamples;
                    
                    if (Mathf.Abs(avgError) > calibrationThreshold)
                    {
                        // Gradually adjust offset
                        calibrationData.offsetAngles[i] += avgError * 0.1f;
                        
                        Debug.Log($"[JointCalibration] Auto-adjusted Joint {i+1} offset by {avgError * 0.1f:F4} degrees");
                    }
                }
            }
            
            // Reset accumulation after processing
            if (calibrationSamples >= 10)
            {
                calibrationSamples = 0;
                accumulatedErrors = new float[6];
                SaveCalibration();
            }
        }
        
        /// <summary>
        /// Save calibration data to PlayerPrefs
        /// </summary>
        public void SaveCalibration()
        {
            for (int i = 0; i < 6; i++)
            {
                PlayerPrefs.SetFloat($"JointCalibration_Offset_{i}", calibrationData.offsetAngles[i]);
                PlayerPrefs.SetFloat($"JointCalibration_Scale_{i}", calibrationData.scaleFactors[i]);
                PlayerPrefs.SetInt($"JointCalibration_Invert_{i}", calibrationData.invertDirection[i] ? 1 : 0);
            }
            PlayerPrefs.Save();
            
            Debug.Log("[JointCalibration] Calibration data saved");
        }
        
        /// <summary>
        /// Load calibration data from PlayerPrefs
        /// </summary>
        public void LoadCalibration()
        {
            for (int i = 0; i < 6; i++)
            {
                if (PlayerPrefs.HasKey($"JointCalibration_Offset_{i}"))
                {
                    calibrationData.offsetAngles[i] = PlayerPrefs.GetFloat($"JointCalibration_Offset_{i}");
                    calibrationData.scaleFactors[i] = PlayerPrefs.GetFloat($"JointCalibration_Scale_{i}", 1f);
                    calibrationData.invertDirection[i] = PlayerPrefs.GetInt($"JointCalibration_Invert_{i}", 0) == 1;
                }
            }
            
            Debug.Log("[JointCalibration] Calibration data loaded");
        }
        
        /// <summary>
        /// Reset calibration to defaults
        /// </summary>
        public void ResetCalibration()
        {
            calibrationData = new JointCalibrationData();
            SaveCalibration();
            Debug.Log("[JointCalibration] Calibration reset to defaults");
        }
    }
}