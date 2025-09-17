using UnityEngine;
using System.Collections.Generic;

namespace SmartTeaching.Motion.Yaml.Recording
{
    /// <summary>
    /// Transform rotation을 직접 읽어서 joint 각도를 얻는 리더
    /// ArticulationBody가 작동하지 않을 때 사용
    /// </summary>
    public class TransformBasedJointReader : MonoBehaviour
    {
        [Header("Joint Configuration")]
        public Transform jointTransform;
        public int jointIndex = -1;
        public string jointName;
        
        [Header("Rotation Axis")]
        [Tooltip("Which axis this joint rotates around")]
        public RotationAxis rotationAxis = RotationAxis.X;
        
        [Header("Current Values")]
        public float currentAngleDegrees;
        public Vector3 localEulerAngles;
        
        [Header("Angle Correction")]
        [Tooltip("Apply angle offset for calibration")]
        public float angleOffset = 0f;
        [Tooltip("Invert angle sign")]
        public bool invertAngle = false;
        
        public enum RotationAxis
        {
            X,  // Most joints rotate around X
            Y,  // Base joint typically rotates around Y
            Z   // Rarely used
        }
        
        void Awake()
        {
            if (jointTransform == null)
                jointTransform = transform;
                
            jointName = gameObject.name;
            
            // Auto-detect joint index from name
            if (jointName.Contains("link"))
            {
                string numberPart = System.Text.RegularExpressions.Regex.Match(jointName, @"\d+").Value;
                if (int.TryParse(numberPart, out int index))
                {
                    jointIndex = index - 1; // Convert to 0-based index
                    
                    // Auto-configure rotation axis based on joint
                    ConfigureRotationAxis(index);
                }
            }
        }
        
        void ConfigureRotationAxis(int linkNumber)
        {
            // RB10_1300e robot joint configuration
            switch (linkNumber)
            {
                case 1: // Link1 - Base rotation
                    rotationAxis = RotationAxis.Y;
                    invertAngle = true; // Base Y axis is often inverted
                    break;
                case 2: // Link2 - Shoulder
                    rotationAxis = RotationAxis.X;
                    break;
                case 3: // Link3 - Elbow
                    rotationAxis = RotationAxis.X;
                    break;
                case 4: // Link4 - Wrist 1
                    rotationAxis = RotationAxis.X;
                    break;
                case 5: // Link5 - Wrist 2
                    rotationAxis = RotationAxis.Y;
                    invertAngle = true; // Wrist Y axis inverted
                    break;
                case 6: // Link6 - Wrist 3
                    rotationAxis = RotationAxis.X;
                    break;
                default:
                    rotationAxis = RotationAxis.X;
                    break;
            }
        }
        
        /// <summary>
        /// Get joint angle from Transform rotation
        /// </summary>
        public float GetJointAngle()
        {
            if (jointTransform == null) return 0f;
            
            // Get local rotation
            localEulerAngles = jointTransform.localRotation.eulerAngles;
            
            // Extract angle based on rotation axis
            float angle = 0f;
            switch (rotationAxis)
            {
                case RotationAxis.X:
                    angle = localEulerAngles.x;
                    break;
                case RotationAxis.Y:
                    angle = localEulerAngles.y;
                    break;
                case RotationAxis.Z:
                    angle = localEulerAngles.z;
                    break;
            }
            
            // Normalize to -180 to 180 range
            if (angle > 180f)
                angle -= 360f;
            
            // Apply corrections
            if (invertAngle)
                angle = -angle;
                
            angle += angleOffset;
            
            // Special handling for Link3 (90+ degree issue)
            if (jointIndex == 2) // Link3
            {
                angle = FixLink3Angle(angle);
            }
            
            currentAngleDegrees = angle;
            return angle;
        }
        
        /// <summary>
        /// Fix Link3 angle using Y,Z rotation check
        /// </summary>
        float FixLink3Angle(float angle)
        {
            float yRot = localEulerAngles.y;
            float zRot = localEulerAngles.z;
            
            // Normalize
            if (yRot > 180f) yRot -= 360f;
            if (zRot > 180f) zRot -= 360f;
            
            // Check if we're over 90 degrees
            bool isOver90 = (Mathf.Abs(yRot - 180f) < 30f || Mathf.Abs(yRot + 180f) < 30f) &&
                           (Mathf.Abs(zRot - 180f) < 30f || Mathf.Abs(zRot + 180f) < 30f);
            
            if (isOver90 && angle < 90f && angle > 0f)
            {
                // Angle is inverted, correct it
                return 180f - angle;
            }
            
            return angle;
        }
        
        /// <summary>
        /// Validate if angle is reasonable
        /// </summary>
        public bool IsValidAngle(float angle)
        {
            return !float.IsNaN(angle) && 
                   !float.IsInfinity(angle) && 
                   Mathf.Abs(angle) < 360f;
        }
        
        void Update()
        {
            // Continuously update angle for monitoring
            GetJointAngle();
        }
        
        /// <summary>
        /// Force calibration based on current position
        /// </summary>
        [ContextMenu("Calibrate Offset")]
        public void CalibrateOffset()
        {
            float currentAngle = GetJointAngle();
            angleOffset = -currentAngle; // Set offset to make current position 0
            Debug.Log($"[TransformBasedJointReader] {jointName} calibrated with offset: {angleOffset:F2}°");
        }
    }
}