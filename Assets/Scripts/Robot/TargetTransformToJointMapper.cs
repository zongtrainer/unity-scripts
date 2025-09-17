using UnityEngine;
using System.Collections.Generic;

namespace SmartTeaching.Motion
{
    /// <summary>
    /// Maps TargetTransform rotation to link4 and link6 joint angles
    /// X-axis rotation controls link4 (joint index 3)
    /// Y-axis rotation controls link6 (joint index 5)
    /// </summary>
    public class TargetTransformToJointMapper : MonoBehaviour
    {
        [Header("Target Configuration")]
        [Tooltip("The target transform that will control the joints")]
        public Transform targetTransform;
        
        [Header("Robot Configuration")]
        [Tooltip("The robot's ArticulationBody components")]
        public ArticulationBody[] jointBodies;
        
        [Tooltip("Link4 ArticulationBody (Joint 4)")]
        public ArticulationBody link4Body;
        
        [Tooltip("Link6 ArticulationBody (Joint 6)")]
        public ArticulationBody link6Body;
        
        [Header("Mapping Settings")]
        [Tooltip("Enable/disable the rotation mapping")]
        public bool enableMapping = true;
        
        [Tooltip("Scale factor for X-axis to link4 mapping")]
        [Range(0.1f, 2f)]
        public float xAxisToLink4Scale = 1f;
        
        [Tooltip("Scale factor for Y-axis to link6 mapping")]
        [Range(0.1f, 2f)]
        public float yAxisToLink6Scale = 1f;
        
        [Tooltip("Invert X-axis rotation")]
        public bool invertXAxis = false;
        
        [Tooltip("Invert Y-axis rotation")]
        public bool invertYAxis = false;
        
        [Header("Joint Limits")]
        [Tooltip("Link4 rotation limits")]
        public Vector2 link4Limits = new Vector2(-360f, 360f);
        
        [Tooltip("Link6 rotation limits")]
        public Vector2 link6Limits = new Vector2(-360f, 360f);
        
        [Header("Debug")]
        public bool debugLogging = false;
        public bool showGizmos = true;
        
        // Current mapped angles
        private float currentLink4Angle = 0f;
        private float currentLink6Angle = 0f;
        
        // Previous rotation for delta calculation
        private Vector3 previousTargetRotation;
        
        void Start()
        {
            // Auto-find components if not assigned
            if (targetTransform == null)
            {
                GameObject targetObj = GameObject.Find("TargetTransform");
                if (targetObj != null)
                {
                    targetTransform = targetObj.transform;
                    Debug.Log($"[TargetTransformToJointMapper] Auto-found TargetTransform: {targetTransform.name}");
                }
            }
            
            // Find robot joints if not assigned
            if (jointBodies == null || jointBodies.Length == 0)
            {
                GameObject robot = GameObject.Find("rb10_1300e");
                if (robot != null)
                {
                    jointBodies = robot.GetComponentsInChildren<ArticulationBody>();
                    Debug.Log($"[TargetTransformToJointMapper] Found {jointBodies.Length} joint bodies");
                }
            }
            
            // Find specific joints if not assigned
            if (link4Body == null && jointBodies != null && jointBodies.Length > 3)
            {
                link4Body = jointBodies[3]; // Joint 4 (index 3)
            }
            
            if (link6Body == null && jointBodies != null && jointBodies.Length > 5)
            {
                link6Body = jointBodies[5]; // Joint 6 (index 5)
            }
            
            // Initialize previous rotation
            if (targetTransform != null)
            {
                previousTargetRotation = targetTransform.rotation.eulerAngles;
            }
            
            // Disable link6 fixed angle in all recorders
            DisableLink6FixedAngle();
        }
        
        void DisableLink6FixedAngle()
        {
            // Find and disable link6 fixed angle in all motion recorders
            var recorders = FindObjectsOfType<MonoBehaviour>();
            
            foreach (var recorder in recorders)
            {
                System.Type type = recorder.GetType();
                
                // Check for MotionRecorder and its derived classes
                if (type.Name.Contains("MotionRecorder") || type.Name.Contains("UltimateMotionRecorder"))
                {
                    // Use reflection to set forceLink6Angle to false
                    var forceLink6Field = type.GetField("forceLink6Angle", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                    
                    if (forceLink6Field != null)
                    {
                        forceLink6Field.SetValue(recorder, false);
                        Debug.Log($"[TargetTransformToJointMapper] Disabled forceLink6Angle in {type.Name}");
                    }
                }
            }
        }
        
        void Update()
        {
            if (!enableMapping || targetTransform == null)
                return;
            
            // Get current target rotation
            Vector3 currentRotation = targetTransform.rotation.eulerAngles;
            
            // Map X-axis rotation to link4
            if (link4Body != null)
            {
                float xRotation = currentRotation.x;
                
                // Handle angle wrapping (0-360 to -180 to 180)
                if (xRotation > 180f) xRotation -= 360f;
                
                // Apply scale and inversion
                float link4Angle = xRotation * xAxisToLink4Scale;
                if (invertXAxis) link4Angle = -link4Angle;
                
                // Clamp to limits
                link4Angle = Mathf.Clamp(link4Angle, link4Limits.x, link4Limits.y);
                
                // Apply to joint
                ApplyAngleToJoint(link4Body, link4Angle);
                currentLink4Angle = link4Angle;
                
                if (debugLogging && Mathf.Abs(xRotation - previousTargetRotation.x) > 0.1f)
                {
                    Debug.Log($"[TargetTransformToJointMapper] X-axis {xRotation:F2}° → Link4: {link4Angle:F2}°");
                }
            }
            
            // Map Y-axis rotation to link6
            if (link6Body != null)
            {
                float yRotation = currentRotation.y;
                
                // Handle angle wrapping
                if (yRotation > 180f) yRotation -= 360f;
                
                // Apply scale and inversion
                float link6Angle = yRotation * yAxisToLink6Scale;
                if (invertYAxis) link6Angle = -link6Angle;
                
                // Clamp to limits
                link6Angle = Mathf.Clamp(link6Angle, link6Limits.x, link6Limits.y);
                
                // Apply to joint
                ApplyAngleToJoint(link6Body, link6Angle);
                currentLink6Angle = link6Angle;
                
                if (debugLogging && Mathf.Abs(yRotation - previousTargetRotation.y) > 0.1f)
                {
                    Debug.Log($"[TargetTransformToJointMapper] Y-axis {yRotation:F2}° → Link6: {link6Angle:F2}°");
                }
            }
            
            // Update previous rotation
            previousTargetRotation = currentRotation;
        }
        
        void ApplyAngleToJoint(ArticulationBody joint, float angleDegrees)
        {
            if (joint == null) return;
            
            // Convert to radians
            float angleRadians = angleDegrees * Mathf.Deg2Rad;
            
            // Get current joint drive
            var drive = joint.xDrive;
            
            // Set target position
            drive.target = angleDegrees;
            
            // Apply back to joint
            joint.xDrive = drive;
            
            // Alternative method using SetDriveTarget
            List<float> targets = new List<float> { angleRadians };
            joint.SetDriveTargets(targets);
        }
        
        public float GetCurrentLink4Angle()
        {
            return currentLink4Angle;
        }
        
        public float GetCurrentLink6Angle()
        {
            return currentLink6Angle;
        }
        
        void OnDrawGizmos()
        {
            if (!showGizmos || targetTransform == null)
                return;
            
            // Draw target transform orientation
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(targetTransform.position, 0.05f);
            
            // Draw X-axis (red) - controls link4
            Gizmos.color = Color.red;
            Gizmos.DrawRay(targetTransform.position, targetTransform.right * 0.2f);
            
            // Draw Y-axis (green) - controls link6
            Gizmos.color = Color.green;
            Gizmos.DrawRay(targetTransform.position, targetTransform.up * 0.2f);
            
            // Draw Z-axis (blue)
            Gizmos.color = Color.blue;
            Gizmos.DrawRay(targetTransform.position, targetTransform.forward * 0.2f);
            
            // Show current angles as text
            #if UNITY_EDITOR
            UnityEditor.Handles.Label(targetTransform.position + Vector3.up * 0.1f,
                $"L4: {currentLink4Angle:F1}°\nL6: {currentLink6Angle:F1}°");
            #endif
        }
        
        [ContextMenu("Test Rotation Mapping")]
        void TestRotationMapping()
        {
            if (targetTransform == null)
            {
                Debug.LogError("[TargetTransformToJointMapper] TargetTransform not set!");
                return;
            }
            
            Vector3 rotation = targetTransform.rotation.eulerAngles;
            Debug.Log($"[TargetTransformToJointMapper] Target Rotation: X={rotation.x:F2}°, Y={rotation.y:F2}°, Z={rotation.z:F2}°");
            Debug.Log($"[TargetTransformToJointMapper] Mapped Angles: Link4={currentLink4Angle:F2}°, Link6={currentLink6Angle:F2}°");
        }
    }
}