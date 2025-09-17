using System.Collections.Generic;
using UnityEngine;
using System.Linq;

namespace SmartTeaching.Motion.Yaml.Recording
{
    /// <summary>
    /// Advanced joint position reader that uses multiple methods to ensure accurate reading
    /// This class solves the issue of ArticulationBody joint positions reading as 0
    /// </summary>
    [RequireComponent(typeof(ArticulationBody))]
    public class AdvancedJointReader : MonoBehaviour
    {
        [Header("Joint Information")]
        public ArticulationBody articulationBody;
        public int jointIndex = -1;
        public string jointName;
        
        [Header("Current Values")]
        public float currentAngleDegrees;
        public float xDriveTarget;
        public float transformAngle;
        public bool isValidReading;
        
        [Header("Reading Methods")]
        public bool useGetJointPositions = true;
        public bool useGetDriveTargets = true;
        public bool useTransform = false;
        
        [Header("Cached Values")]
        public float lastValidAngle;
        public float cacheTimestamp;
        
        private List<float> positionBuffer = new List<float>();
        private List<float> velocityBuffer = new List<float>();
        private List<float> forceBuffer = new List<float>();
        
        void Awake()
        {
            articulationBody = GetComponent<ArticulationBody>();
            jointName = gameObject.name;
            
            // Determine joint index from name
            if (jointName.Contains("link"))
            {
                string numberPart = System.Text.RegularExpressions.Regex.Match(jointName, @"\d+").Value;
                if (int.TryParse(numberPart, out int index))
                {
                    jointIndex = index - 1; // Convert to 0-based index
                }
            }
        }
        
        void Start()
        {
            // Ensure physics is synced
            Physics.SyncTransforms();
            
            // Initial read
            UpdateJointReading();
        }
        
        void FixedUpdate()
        {
            UpdateJointReading();
        }
        
        /// <summary>
        /// Get the current joint angle using the most reliable method available
        /// </summary>
        public float GetJointAngle()
        {
            UpdateJointReading();
            return currentAngleDegrees;
        }
        
        /// <summary>
        /// Update joint reading using multiple methods
        /// </summary>
        void UpdateJointReading()
        {
            if (articulationBody == null) return;
            
            float angle = 0f;
            bool gotValidReading = false;
            
            // Method 1: GetJointPositions (BEST METHOD)
            if (useGetJointPositions && !gotValidReading)
            {
                try
                {
                    positionBuffer.Clear();
                    articulationBody.GetJointPositions(positionBuffer);
                    
                    if (positionBuffer.Count > 0)
                    {
                        float radians = positionBuffer[0];
                        angle = radians * Mathf.Rad2Deg;
                        
                        // Fix for Link3: Direct angle without any correction
                        // Unity's ArticulationBody already provides the correct angle
                        if (jointName.ToLower().Contains("link3"))
                        {
                            // Use the angle directly without any 90-degree correction
                            // The ArticulationBody's reported angle is already correct
                        }
                        
                        if (IsValidAngle(angle))
                        {
                            gotValidReading = true;
                        }
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[AdvancedJointReader] {jointName} GetJointPositions error: {e.Message}");
                }
            }
            
            // Method 2: GetDriveTargets
            if (useGetDriveTargets && !gotValidReading)
            {
                try
                {
                    List<float> driveTargets = new List<float>();
                    articulationBody.GetDriveTargets(driveTargets);
                    
                    if (driveTargets.Count > 0)
                    {
                        angle = driveTargets[0];
                        xDriveTarget = angle;
                        
                        if (IsValidAngle(angle))
                        {
                            gotValidReading = true;
                        }
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[AdvancedJointReader] {jointName} GetDriveTargets error: {e.Message}");
                }
            }
            
            // Method 3: xDrive.target directly
            if (!gotValidReading)
            {
                try
                {
                    angle = articulationBody.xDrive.target;
                    xDriveTarget = angle;
                    
                    if (IsValidAngle(angle))
                    {
                        gotValidReading = true;
                    }
                }
                catch { }
            }
            
            // Method 4: Transform (least reliable)
            if (useTransform && !gotValidReading)
            {
                try
                {
                    Vector3 euler = transform.localRotation.eulerAngles;
                    
                    // Select axis based on joint type
                    switch (jointIndex)
                    {
                        case 0: // Joint 1 - Y axis
                        case 4: // Joint 5 - Y axis
                            angle = euler.y;
                            break;
                        default: // Other joints - X axis
                            angle = euler.x;
                            break;
                    }
                    
                    // Normalize angle
                    if (angle > 180f) angle -= 360f;
                    
                    transformAngle = angle;
                    
                    if (IsValidAngle(angle))
                    {
                        gotValidReading = true;
                    }
                }
                catch { }
            }
            
            // Update current values
            if (gotValidReading)
            {
                currentAngleDegrees = angle;
                lastValidAngle = angle;
                cacheTimestamp = Time.time;
                isValidReading = true;
            }
            else if (Mathf.Abs(lastValidAngle) > 0.001f)
            {
                // Use cached value if no valid reading
                currentAngleDegrees = lastValidAngle;
                isValidReading = false;
                Debug.LogWarning($"[AdvancedJointReader] {jointName} using cached value: {lastValidAngle:F2}°");
            }
            else
            {
                currentAngleDegrees = 0f;
                isValidReading = false;
            }
        }
        
        /// <summary>
        /// Check if angle is valid
        /// </summary>
        bool IsValidAngle(float angle)
        {
            return !float.IsNaN(angle) && 
                   !float.IsInfinity(angle) && 
                   Mathf.Abs(angle) < 360f;
        }
        
        /// <summary>
        /// Force read the current joint position
        /// </summary>
        [ContextMenu("Force Read Joint")]
        public void ForceReadJoint()
        {
            Physics.SyncTransforms();
            UpdateJointReading();
            
            Debug.Log($"[AdvancedJointReader] {jointName}:");
            Debug.Log($"  Current Angle: {currentAngleDegrees:F2}°");
            Debug.Log($"  xDrive Target: {xDriveTarget:F2}°");
            Debug.Log($"  Transform Angle: {transformAngle:F2}°");
            Debug.Log($"  Is Valid: {isValidReading}");
        }
        
        /// <summary>
        /// Set joint to a specific angle
        /// </summary>
        [ContextMenu("Set Test Angle")]
        public void SetTestAngle()
        {
            SetJointAngle(45f);
        }
        
        public void SetJointAngle(float angleDegrees)
        {
            if (articulationBody == null) return;
            
            var drive = articulationBody.xDrive;
            drive.target = angleDegrees;
            articulationBody.xDrive = drive;
            
            Debug.Log($"[AdvancedJointReader] {jointName} set to {angleDegrees}°");
        }
    }
}