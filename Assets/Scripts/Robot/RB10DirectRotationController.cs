using UnityEngine;
using System.Collections.Generic;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Simplified direct rotation controller for RB10 robot wrist joints
    /// This bypasses all IK systems and directly controls link4 and link6 rotations
    /// </summary>
    public class RB10DirectRotationController : MonoBehaviour
    {
        [Header("=== DIAGNOSTICS ===")]
        [SerializeField] private bool enableDiagnostics = true;
        [SerializeField] private bool verboseLogging = true;
        
        [Header("=== TARGET CONFIGURATION ===")]
        [Tooltip("The TargetTransform object to track")]
        public Transform targetTransform;
        
        [Tooltip("Y-axis baseline (default 45 degrees)")]
        public float yAxisBaseline = 45f;
        
        [Tooltip("X-axis baseline (default 0 degrees)")]
        public float xAxisBaseline = 0f;
        
        [Header("=== JOINT REFERENCES ===")]
        [Tooltip("Direct reference to link4 transform")]
        public Transform link4Transform;
        
        [Tooltip("Direct reference to link6 transform")]
        public Transform link6Transform;
        
        [Tooltip("Alternative: Find by name")]
        public bool autoFindJoints = true;
        
        [Header("=== CONTROL SETTINGS ===")]
        [Tooltip("Enable rotation control")]
        public bool enableControl = true;
        
        [Tooltip("Rotation multiplier")]
        [Range(0.5f, 5.0f)]
        public float rotationMultiplier = 2.0f;
        
        [Tooltip("Apply X-axis inversion for link4")]
        public bool invertLink4 = true;
        
        [Header("=== TEST MODE ===")]
        [Tooltip("Enable manual test mode")]
        public bool testMode = false;
        
        [Tooltip("Manual link4 rotation")]
        [Range(-180f, 180f)]
        public float manualLink4Rotation = 0f;
        
        [Tooltip("Manual link6 rotation")]
        [Range(-180f, 180f)]
        public float manualLink6Rotation = 0f;
        
        [Header("=== RUNTIME STATUS ===")]
        [SerializeField] private bool isInitialized = false;
        [SerializeField] private Vector3 currentTargetEuler;
        [SerializeField] private float currentDeltaX;
        [SerializeField] private float currentDeltaY;
        [SerializeField] private float appliedLink4Rotation;
        [SerializeField] private float appliedLink6Rotation;
        
        // Private tracking
        private Vector3 initialTargetEuler;
        private bool initialCaptured = false;
        private ArticulationBody link4ArticulationBody;
        private ArticulationBody link6ArticulationBody;
        
        void Start()
        {
            DiagnosticLog("=== RB10DirectRotationController Starting ===", true);
            Initialize();
        }
        
        void Initialize()
        {
            isInitialized = false;
            
            // Step 1: Find target transform
            if (targetTransform == null)
            {
                targetTransform = GameObject.Find("TargetTransform")?.transform;
                if (targetTransform == null)
                {
                    DiagnosticLog("ERROR: TargetTransform not found!", true);
                    enabled = false;
                    return;
                }
                DiagnosticLog($"Found TargetTransform at {targetTransform.position}", true);
            }
            
            // Step 2: Find joint transforms
            if (autoFindJoints || link4Transform == null || link6Transform == null)
            {
                FindJointTransforms();
            }
            
            if (link4Transform == null || link6Transform == null)
            {
                DiagnosticLog("ERROR: Could not find link4 or link6 transforms!", true);
                enabled = false;
                return;
            }
            
            // Step 3: Get ArticulationBodies (optional)
            link4ArticulationBody = link4Transform.GetComponent<ArticulationBody>();
            link6ArticulationBody = link6Transform.GetComponent<ArticulationBody>();
            
            if (link4ArticulationBody != null)
                DiagnosticLog("Found ArticulationBody on link4", true);
            if (link6ArticulationBody != null)
                DiagnosticLog("Found ArticulationBody on link6", true);
            
            // Step 4: Capture initial rotation
            CaptureInitialRotation();
            
            isInitialized = true;
            DiagnosticLog("=== Initialization Complete ===", true);
        }
        
        void FindJointTransforms()
        {
            DiagnosticLog("Searching for joint transforms...", true);
            
            // Try to find rb10 root
            GameObject robotRoot = GameObject.Find("rb10_1300e");
            if (robotRoot == null) robotRoot = GameObject.Find("RB10");
            if (robotRoot == null) robotRoot = GameObject.Find("Robot");
            
            if (robotRoot != null)
            {
                DiagnosticLog($"Found robot root: {robotRoot.name}", true);
                
                // Find link4
                link4Transform = FindDeepChild(robotRoot.transform, "link4");
                if (link4Transform != null)
                    DiagnosticLog($"Found link4 at {link4Transform.position}", true);
                else
                    DiagnosticLog("WARNING: link4 not found in hierarchy", true);
                
                // Find link6
                link6Transform = FindDeepChild(robotRoot.transform, "link6");
                if (link6Transform != null)
                    DiagnosticLog($"Found link6 at {link6Transform.position}", true);
                else
                    DiagnosticLog("WARNING: link6 not found in hierarchy", true);
            }
            else
            {
                DiagnosticLog("ERROR: Could not find robot root object", true);
            }
        }
        
        Transform FindDeepChild(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name.ToLower() == name.ToLower())
                    return child;
                
                Transform result = FindDeepChild(child, name);
                if (result != null)
                    return result;
            }
            return null;
        }
        
        void CaptureInitialRotation()
        {
            if (targetTransform != null)
            {
                initialTargetEuler = targetTransform.rotation.eulerAngles;
                initialCaptured = true;
                
                // Update baselines
                xAxisBaseline = NormalizeAngle(initialTargetEuler.x);
                yAxisBaseline = NormalizeAngle(initialTargetEuler.y);
                
                DiagnosticLog($"Captured initial rotation - X: {xAxisBaseline:F1}°, Y: {yAxisBaseline:F1}°", true);
            }
        }
        
        void Update()
        {
            // Handle test mode
            if (testMode && isInitialized)
            {
                ApplyTestRotations();
                return;
            }
            
            // Normal operation
            if (enableControl && isInitialized && targetTransform != null)
            {
                UpdateRotations();
            }
        }
        
        void UpdateRotations()
        {
            // Get current target rotation
            currentTargetEuler = targetTransform.rotation.eulerAngles;
            
            // Calculate deltas
            float normalizedX = NormalizeAngle(currentTargetEuler.x);
            float normalizedY = NormalizeAngle(currentTargetEuler.y);
            
            currentDeltaX = normalizedX - xAxisBaseline;
            currentDeltaY = normalizedY - yAxisBaseline;
            
            // Apply multiplier
            float scaledDeltaX = currentDeltaX * rotationMultiplier;
            float scaledDeltaY = currentDeltaY * rotationMultiplier;
            
            // Calculate target rotations
            float link4Target = invertLink4 ? -scaledDeltaX : scaledDeltaX;
            float link6Target = scaledDeltaY;
            
            // Apply rotations
            ApplyRotationToJoint(link4Transform, link4Target, "link4");
            ApplyRotationToJoint(link6Transform, link6Target, "link6");
            
            // Store applied values
            appliedLink4Rotation = link4Target;
            appliedLink6Rotation = link6Target;
            
            if (verboseLogging)
            {
                DiagnosticLog($"Target: X={normalizedX:F1}° Y={normalizedY:F1}° | " +
                             $"Delta: ΔX={currentDeltaX:F1}° ΔY={currentDeltaY:F1}° | " +
                             $"Applied: L4={link4Target:F1}° L6={link6Target:F1}°", false);
            }
        }
        
        void ApplyRotationToJoint(Transform joint, float targetAngle, string jointName)
        {
            if (joint == null)
            {
                DiagnosticLog($"WARNING: {jointName} transform is null!", true);
                return;
            }
            
            // Get ArticulationBody component
            ArticulationBody ab = joint.GetComponent<ArticulationBody>();
            
            if (ab != null && ab.jointType == ArticulationJointType.RevoluteJoint)
            {
                // METHOD: Directly set ArticulationBody joint position
                // This bypasses the physics simulation and immediately sets the position
                
                // Convert to radians (ArticulationBody uses radians)
                float targetRadians = targetAngle * Mathf.Deg2Rad;
                
                // Create ArticulationReducedSpace with the target position
                ArticulationReducedSpace targetPosition = new ArticulationReducedSpace(targetRadians);
                
                // Directly set the joint position - this immediately moves the joint
                ab.jointPosition = targetPosition;
                
                // Also update the drive for consistency
                var drive = ab.xDrive;
                drive.stiffness = float.MaxValue; // Maximum stiffness
                drive.damping = 10000f;
                drive.target = targetAngle;
                ab.xDrive = drive;
                
                // Force the drive target as well
                ab.SetDriveTarget(ArticulationDriveAxis.X, targetAngle);
                
                DiagnosticLog($"Applied {targetAngle:F1}° ({targetRadians:F3} rad) to {jointName} via ArticulationBody", false);
            }
            else
            {
                // Fallback: If no ArticulationBody, use Transform directly
                Vector3 currentEuler = joint.localEulerAngles;
                currentEuler.x = targetAngle;
                joint.localEulerAngles = currentEuler;
                
                DiagnosticLog($"Applied {targetAngle:F1}° to {jointName} via Transform (no ArticulationBody)", false);
            }
        }
        
        void ApplyTestRotations()
        {
            DiagnosticLog("TEST MODE: Applying manual rotations", false);
            
            ApplyRotationToJoint(link4Transform, manualLink4Rotation, "link4");
            ApplyRotationToJoint(link6Transform, manualLink6Rotation, "link6");
            
            appliedLink4Rotation = manualLink4Rotation;
            appliedLink6Rotation = manualLink6Rotation;
        }
        
        float NormalizeAngle(float angle)
        {
            while (angle > 180f) angle -= 360f;
            while (angle < -180f) angle += 360f;
            return angle;
        }
        
        void DiagnosticLog(string message, bool forceLog)
        {
            if (enableDiagnostics && (forceLog || verboseLogging))
            {
                Debug.Log($"[RB10Direct] {message}");
            }
        }
        
        // Context Menu Functions for Testing
        [ContextMenu("Reinitialize")]
        public void Reinitialize()
        {
            DiagnosticLog("=== MANUAL REINITIALIZATION ===", true);
            Initialize();
        }
        
        [ContextMenu("Capture Current as Baseline")]
        public void CaptureCurrentAsBaseline()
        {
            CaptureInitialRotation();
            DiagnosticLog($"New baseline set - X: {xAxisBaseline:F1}°, Y: {yAxisBaseline:F1}°", true);
        }
        
        [ContextMenu("Set Y Baseline to 45")]
        public void SetYBaselineTo45()
        {
            yAxisBaseline = 45f;
            xAxisBaseline = 0f;
            DiagnosticLog("Baseline set to X=0°, Y=45°", true);
        }
        
        [ContextMenu("Test Link4 +30 degrees")]
        public void TestLink4Plus30()
        {
            if (link4Transform != null)
            {
                ApplyRotationToJoint(link4Transform, 30f, "link4");
                DiagnosticLog("TEST: Applied +30° to link4", true);
            }
        }
        
        [ContextMenu("Test Link6 +30 degrees")]
        public void TestLink6Plus30()
        {
            if (link6Transform != null)
            {
                ApplyRotationToJoint(link6Transform, 30f, "link6");
                DiagnosticLog("TEST: Applied +30° to link6", true);
            }
        }
        
        [ContextMenu("Reset Both Joints to Zero")]
        public void ResetJointsToZero()
        {
            if (link4Transform != null)
                ApplyRotationToJoint(link4Transform, 0f, "link4");
            if (link6Transform != null)
                ApplyRotationToJoint(link6Transform, 0f, "link6");
            DiagnosticLog("Reset both joints to 0°", true);
        }
        
        [ContextMenu("Log Current Status")]
        public void LogCurrentStatus()
        {
            Debug.Log("=== RB10 Direct Rotation Controller Status ===");
            Debug.Log($"Initialized: {isInitialized}");
            Debug.Log($"Control Enabled: {enableControl}");
            Debug.Log($"Test Mode: {testMode}");
            Debug.Log($"Target Transform: {(targetTransform != null ? targetTransform.name : "NULL")}");
            Debug.Log($"Link4 Transform: {(link4Transform != null ? link4Transform.name : "NULL")}");
            Debug.Log($"Link6 Transform: {(link6Transform != null ? link6Transform.name : "NULL")}");
            Debug.Log($"Baselines - X: {xAxisBaseline:F1}°, Y: {yAxisBaseline:F1}°");
            Debug.Log($"Current Target Euler: {currentTargetEuler}");
            Debug.Log($"Current Deltas - X: {currentDeltaX:F1}°, Y: {currentDeltaY:F1}°");
            Debug.Log($"Applied Rotations - Link4: {appliedLink4Rotation:F1}°, Link6: {appliedLink6Rotation:F1}°");
            
            if (link4Transform != null)
                Debug.Log($"Link4 Actual Rotation: {link4Transform.localEulerAngles}");
            if (link6Transform != null)
                Debug.Log($"Link6 Actual Rotation: {link6Transform.localEulerAngles}");
            
            Debug.Log("===========================================");
        }
        
        void OnDrawGizmos()
        {
            if (!isInitialized) return;
            
            // Draw target position
            if (targetTransform != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(targetTransform.position, 0.05f);
                Gizmos.DrawRay(targetTransform.position, targetTransform.forward * 0.2f);
            }
            
            // Draw joint positions
            if (link4Transform != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(link4Transform.position, 0.03f);
                Gizmos.DrawRay(link4Transform.position, link4Transform.right * 0.15f);
            }
            
            if (link6Transform != null)
            {
                Gizmos.color = Color.blue;
                Gizmos.DrawWireSphere(link6Transform.position, 0.03f);
                Gizmos.DrawRay(link6Transform.position, link6Transform.right * 0.15f);
            }
        }
    }
}