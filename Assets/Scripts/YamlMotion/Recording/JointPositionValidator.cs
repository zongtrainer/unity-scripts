using UnityEngine;
using System.Collections.Generic;
using System.Linq;

namespace SmartTeaching.Motion.Yaml.Recording
{
    /// <summary>
    /// Validates that joint positions can be properly read from ArticulationBody components
    /// </summary>
    [ExecuteAlways]
    public class JointPositionValidator : MonoBehaviour
    {
        [Header("Robot References")]
        public ArticulationBody[] jointBodies = new ArticulationBody[6];
        
        [Header("Validation Results")]
        public bool[] canReadJointPositions = new bool[6];
        public float[] currentJointAngles = new float[6];
        public string[] errorMessages = new string[6];
        
        [Header("Settings")]
        public bool autoValidate = true;
        public float validationInterval = 0.5f;
        
        private float lastValidationTime;
        
        void OnEnable()
        {
            FindJointBodies();
            ValidateAllJoints();
        }
        
        void Update()
        {
            if (autoValidate && Time.time - lastValidationTime > validationInterval)
            {
                ValidateAllJoints();
                lastValidationTime = Time.time;
            }
        }
        
        [ContextMenu("Find Joint Bodies")]
        public void FindJointBodies()
        {
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot == null)
            {
                Debug.LogError("[JointPositionValidator] Robot not found!");
                return;
            }
            
            for (int i = 1; i <= 6; i++)
            {
                Transform linkTransform = FindDeepChild(robot.transform, $"link{i}");
                if (linkTransform != null)
                {
                    jointBodies[i-1] = linkTransform.GetComponent<ArticulationBody>();
                    if (jointBodies[i-1] == null)
                    {
                        Debug.LogWarning($"[JointPositionValidator] link{i} found but no ArticulationBody!");
                    }
                }
            }
            
            Debug.Log($"[JointPositionValidator] Found {jointBodies.Count(j => j != null)} joint bodies");
        }
        
        [ContextMenu("Validate All Joints")]
        public void ValidateAllJoints()
        {
            for (int i = 0; i < 6; i++)
            {
                if (jointBodies[i] != null)
                {
                    ValidateJoint(i);
                }
                else
                {
                    canReadJointPositions[i] = false;
                    currentJointAngles[i] = 0f;
                    errorMessages[i] = "Joint body is null";
                }
            }
        }
        
        void ValidateJoint(int index)
        {
            ArticulationBody joint = jointBodies[index];
            
            // Method 1: GetJointPositions (CORRECT WAY)
            try
            {
                List<float> positions = new List<float>();
                joint.GetJointPositions(positions);
                
                if (positions.Count > 0)
                {
                    float angleRad = positions[0];
                    float angleDeg = angleRad * Mathf.Rad2Deg;
                    
                    if (!float.IsNaN(angleDeg) && !float.IsInfinity(angleDeg))
                    {
                        currentJointAngles[index] = angleDeg;
                        canReadJointPositions[index] = true;
                        errorMessages[index] = "OK - GetJointPositions works";
                        return;
                    }
                    else
                    {
                        errorMessages[index] = "GetJointPositions returns NaN/Inf";
                    }
                }
                else
                {
                    errorMessages[index] = "GetJointPositions returns empty";
                }
            }
            catch (System.Exception e)
            {
                errorMessages[index] = $"GetJointPositions error: {e.Message}";
            }
            
            // Method 2: Try xDrive.target as fallback
            try
            {
                float target = joint.xDrive.target;
                if (!float.IsNaN(target) && !float.IsInfinity(target))
                {
                    currentJointAngles[index] = target;
                    canReadJointPositions[index] = false; // Mark as fallback
                    errorMessages[index] = $"Using xDrive.target fallback: {target:F2}°";
                }
            }
            catch
            {
                canReadJointPositions[index] = false;
                currentJointAngles[index] = 0f;
            }
        }
        
        [ContextMenu("Force Set Joint Positions")]
        public void ForceSetJointPositions()
        {
            // Test setting joint positions to non-zero values
            float[] testAngles = { 45f, -30f, 60f, 25f, 90f, 0f };
            
            for (int i = 0; i < 6 && i < jointBodies.Length; i++)
            {
                if (jointBodies[i] != null)
                {
                    try
                    {
                        // Set using xDrive.target
                        var drive = jointBodies[i].xDrive;
                        drive.target = testAngles[i];
                        jointBodies[i].xDrive = drive;
                        
                        Debug.Log($"[JointPositionValidator] Set joint {i+1} to {testAngles[i]}°");
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogError($"[JointPositionValidator] Failed to set joint {i+1}: {e.Message}");
                    }
                }
            }
            
            // Re-validate after setting
            ValidateAllJoints();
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
        
        [ContextMenu("Print Validation Report")]
        public void PrintValidationReport()
        {
            Debug.Log("==== Joint Position Validation Report ====");
            for (int i = 0; i < 6; i++)
            {
                string status = canReadJointPositions[i] ? "✓ OK" : "✗ FAIL";
                Debug.Log($"Joint {i+1}: {status} | Angle: {currentJointAngles[i]:F2}° | {errorMessages[i]}");
            }
            
            int validCount = canReadJointPositions.Count(v => v);
            Debug.Log($"Summary: {validCount}/6 joints can be read properly");
            
            if (validCount < 6)
            {
                Debug.LogWarning("SOLUTION: Use GetJointPositions() API instead of directly accessing jointPosition[0]");
            }
        }
    }
}