using UnityEngine;
using System.Collections.Generic;
using System.Collections;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Synchronizes _Axis objects with link transforms and ensures physics simulation reflects rotation values
    /// Handles the mapping between TargetTransform rotation and _Axis(4,5,6) objects
    /// </summary>
    public class AxisTransformSynchronizer : MonoBehaviour
    {
        [System.Serializable]
        public class AxisLinkPair
        {
            public string linkName;
            public Transform linkTransform;
            public Transform axisTransform;
            public ArticulationBody articulationBody;
            
            [Header("Debug Info")]
            public Vector3 currentRotation;
            public Vector3 targetRotation;
            public bool isRotationJoint; // true for link4,5,6
        }
        
        [Header("Robot Configuration")]
        [Tooltip("Robot root GameObject")]
        public GameObject robotRoot;
        
        [Header("Target Settings")]
        [Tooltip("Target transform to follow")]
        public Transform targetTransform;
        
        [Tooltip("Initial rotation baseline")]
        public Vector3 rotationBaseline = new Vector3(0f, 45f, 0f);
        
        [Header("Axis-Link Pairs")]
        [Tooltip("Mapping between links and their _Axis objects")]
        public List<AxisLinkPair> axisLinkPairs = new List<AxisLinkPair>();
        
        [Header("Synchronization Settings")]
        [Tooltip("Enable synchronization")]
        public bool enableSync = true;
        
        [Tooltip("Sync mode for transform updates")]
        public SyncMode syncMode = SyncMode.Bidirectional;
        
        public enum SyncMode
        {
            LinkToAxis,      // Link transforms drive _Axis objects
            AxisToLink,      // _Axis objects drive link transforms
            Bidirectional,   // Keep both in sync
            TargetDriven     // Target drives everything
        }
        
        [Header("Rotation Mapping for Link 4,5,6")]
        [Tooltip("Map TargetTransform X to Link4")]
        public bool mapXToLink4 = true;
        [Tooltip("Map TargetTransform Z to Link5")]
        public bool mapZToLink5 = true;
        [Tooltip("Map TargetTransform Y to Link6")]
        public bool mapYToLink6 = true;
        
        [Tooltip("Invert rotation mappings")]
        public bool invertLink4 = false;
        public bool invertLink5 = false;
        public bool invertLink6 = false;
        
        [Header("Physics Update Settings")]
        [Tooltip("Force ArticulationBody updates")]
        public bool forcePhysicsUpdate = true;
        
        [Tooltip("Drive settings for physics")]
        public float driveStiffness = 10000000f;
        public float driveDamping = 1000000f;
        public float driveForceLimit = float.MaxValue;
        
        [Header("Update Timing")]
        [Tooltip("Update in FixedUpdate for physics")]
        public bool updateInFixedUpdate = true;
        
        [Tooltip("Update in LateUpdate for visuals")]
        public bool updateInLateUpdate = true;
        
        [Header("Debug")]
        public bool enableDebugLog = false;
        public bool visualizeConnections = true;
        
        // Private members
        private bool isInitialized = false;
        private Vector3 targetRotationDelta;
        private Dictionary<string, AxisLinkPair> pairLookup;
        
        void Start()
        {
            StartCoroutine(InitializeWithDelay());
        }
        
        IEnumerator InitializeWithDelay()
        {
            // Wait for physics to initialize
            yield return new WaitForFixedUpdate();
            yield return null;
            
            Initialize();
        }
        
        void Initialize()
        {
            Debug.Log("[AxisSynchronizer] Starting initialization...");
            
            // Find robot root if not assigned
            if (robotRoot == null)
            {
                robotRoot = GameObject.Find("rb10_1300e");
                if (robotRoot == null) robotRoot = GameObject.Find("RB10");
                if (robotRoot == null) robotRoot = GameObject.Find("Robot");
                
                if (robotRoot == null)
                {
                    Debug.LogError("[AxisSynchronizer] Robot root not found!");
                    enabled = false;
                    return;
                }
            }
            
            // Find target if not assigned
            if (targetTransform == null)
            {
                GameObject targetObj = GameObject.Find("TargetTransform");
                if (targetObj != null)
                {
                    targetTransform = targetObj.transform;
                    Debug.Log("[AxisSynchronizer] Found TargetTransform");
                }
            }
            
            // Auto-discover axis-link pairs if empty
            if (axisLinkPairs.Count == 0)
            {
                AutoDiscoverAxisLinkPairs();
            }
            
            // Build lookup dictionary
            BuildLookupDictionary();
            
            // Configure ArticulationBodies
            ConfigureArticulationBodies();
            
            isInitialized = true;
            Debug.Log($"[AxisSynchronizer] Initialized with {axisLinkPairs.Count} axis-link pairs");
        }
        
        void AutoDiscoverAxisLinkPairs()
        {
            Debug.Log("[AxisSynchronizer] Auto-discovering axis-link pairs...");
            axisLinkPairs.Clear();
            
            for (int i = 1; i <= 6; i++)
            {
                var pair = new AxisLinkPair();
                pair.linkName = $"link{i}";
                
                // Find link transform
                pair.linkTransform = FindDeepChild(robotRoot.transform, $"link{i}");
                
                // Find _Axis transform - try multiple naming conventions
                if (pair.linkTransform != null)
                {
                    // Look for _Axis child
                    pair.axisTransform = FindDeepChild(pair.linkTransform, $"_Axis ({i})");
                    if (pair.axisTransform == null)
                        pair.axisTransform = FindDeepChild(pair.linkTransform, $"_Axis({i})");
                    if (pair.axisTransform == null)
                        pair.axisTransform = FindDeepChild(pair.linkTransform, $"_Axis{i}");
                    if (pair.axisTransform == null)
                        pair.axisTransform = FindDeepChild(pair.linkTransform, $"Axis ({i})");
                    if (pair.axisTransform == null)
                        pair.axisTransform = FindDeepChild(pair.linkTransform, $"Axis{i}");
                    
                    // If still not found, look globally
                    if (pair.axisTransform == null)
                    {
                        GameObject axisObj = GameObject.Find($"_Axis ({i})");
                        if (axisObj != null)
                            pair.axisTransform = axisObj.transform;
                    }
                }
                
                // Get ArticulationBody
                if (pair.linkTransform != null)
                {
                    pair.articulationBody = pair.linkTransform.GetComponent<ArticulationBody>();
                }
                
                // Mark rotation joints
                pair.isRotationJoint = (i >= 4 && i <= 6);
                
                if (pair.linkTransform != null)
                {
                    axisLinkPairs.Add(pair);
                    Debug.Log($"[AxisSynchronizer] Found pair: {pair.linkName}, " +
                             $"Link: {(pair.linkTransform != null ? "✓" : "✗")}, " +
                             $"Axis: {(pair.axisTransform != null ? "✓" : "✗")}, " +
                             $"ArticulationBody: {(pair.articulationBody != null ? "✓" : "✗")}");
                }
            }
        }
        
        void BuildLookupDictionary()
        {
            pairLookup = new Dictionary<string, AxisLinkPair>();
            foreach (var pair in axisLinkPairs)
            {
                if (!string.IsNullOrEmpty(pair.linkName))
                {
                    pairLookup[pair.linkName] = pair;
                }
            }
        }
        
        void ConfigureArticulationBodies()
        {
            foreach (var pair in axisLinkPairs)
            {
                if (pair.articulationBody != null)
                {
                    // Configure drive settings
                    var drive = pair.articulationBody.xDrive;
                    drive.stiffness = driveStiffness;
                    drive.damping = driveDamping;
                    drive.forceLimit = driveForceLimit;
                    drive.driveType = ArticulationDriveType.Target;
                    pair.articulationBody.xDrive = drive;
                    
                    // Also configure Y and Z drives for spherical joints
                    if (pair.articulationBody.jointType == ArticulationJointType.SphericalJoint)
                    {
                        pair.articulationBody.yDrive = drive;
                        pair.articulationBody.zDrive = drive;
                    }
                    
                    // Increase solver iterations
                    pair.articulationBody.solverIterations = 30;
                    pair.articulationBody.solverVelocityIterations = 15;
                    
                    Debug.Log($"[AxisSynchronizer] Configured ArticulationBody for {pair.linkName}");
                }
            }
        }
        
        void Update()
        {
            if (!isInitialized || !enableSync) return;
            
            // Calculate target rotation delta
            if (targetTransform != null)
            {
                Vector3 currentRotation = targetTransform.eulerAngles;
                targetRotationDelta = new Vector3(
                    NormalizeAngle(currentRotation.x - rotationBaseline.x),
                    NormalizeAngle(currentRotation.y - rotationBaseline.y),
                    NormalizeAngle(currentRotation.z - rotationBaseline.z)
                );
            }
            
            if (!updateInFixedUpdate)
            {
                PerformSynchronization();
            }
        }
        
        void FixedUpdate()
        {
            if (!isInitialized || !enableSync) return;
            
            if (updateInFixedUpdate)
            {
                PerformSynchronization();
                
                if (forcePhysicsUpdate)
                {
                    ForcePhysicsUpdate();
                }
            }
        }
        
        void LateUpdate()
        {
            if (!isInitialized || !enableSync) return;
            
            if (updateInLateUpdate)
            {
                // Final visual synchronization
                SynchronizeVisualTransforms();
            }
        }
        
        void PerformSynchronization()
        {
            switch (syncMode)
            {
                case SyncMode.LinkToAxis:
                    SyncLinkToAxis();
                    break;
                case SyncMode.AxisToLink:
                    SyncAxisToLink();
                    break;
                case SyncMode.Bidirectional:
                    SyncBidirectional();
                    break;
                case SyncMode.TargetDriven:
                    SyncFromTarget();
                    break;
            }
        }
        
        void SyncLinkToAxis()
        {
            foreach (var pair in axisLinkPairs)
            {
                if (pair.linkTransform != null && pair.axisTransform != null)
                {
                    // Copy rotation from link to axis
                    pair.axisTransform.localRotation = pair.linkTransform.localRotation;
                    pair.currentRotation = pair.linkTransform.localEulerAngles;
                }
            }
        }
        
        void SyncAxisToLink()
        {
            foreach (var pair in axisLinkPairs)
            {
                if (pair.linkTransform != null && pair.axisTransform != null)
                {
                    // Copy rotation from axis to link
                    pair.linkTransform.localRotation = pair.axisTransform.localRotation;
                    pair.currentRotation = pair.axisTransform.localEulerAngles;
                    
                    // Update ArticulationBody if present
                    if (pair.articulationBody != null)
                    {
                        UpdateArticulationBody(pair);
                    }
                }
            }
        }
        
        void SyncBidirectional()
        {
            foreach (var pair in axisLinkPairs)
            {
                if (pair.linkTransform != null && pair.axisTransform != null)
                {
                    // For rotation joints (4,5,6), apply target rotation
                    if (pair.isRotationJoint)
                    {
                        ApplyTargetRotationToPair(pair);
                    }
                    
                    // Ensure both transforms match
                    if (Vector3.Distance(pair.linkTransform.localEulerAngles, pair.axisTransform.localEulerAngles) > 0.01f)
                    {
                        // Prefer link transform as source of truth
                        pair.axisTransform.localRotation = pair.linkTransform.localRotation;
                    }
                    
                    pair.currentRotation = pair.linkTransform.localEulerAngles;
                }
            }
        }
        
        void SyncFromTarget()
        {
            if (targetTransform == null) return;
            
            // Apply target rotation to link4,5,6
            ApplyTargetRotationToRotationJoints();
            
            // Sync all pairs
            foreach (var pair in axisLinkPairs)
            {
                if (pair.linkTransform != null && pair.axisTransform != null)
                {
                    // Ensure axis matches link
                    pair.axisTransform.localRotation = pair.linkTransform.localRotation;
                    pair.currentRotation = pair.linkTransform.localEulerAngles;
                    
                    // Update physics
                    if (pair.articulationBody != null)
                    {
                        UpdateArticulationBody(pair);
                    }
                }
            }
        }
        
        void ApplyTargetRotationToRotationJoints()
        {
            // Apply to Link4 (X rotation)
            if (mapXToLink4 && pairLookup.ContainsKey("link4"))
            {
                var pair = pairLookup["link4"];
                float targetAngle = invertLink4 ? -targetRotationDelta.x : targetRotationDelta.x;
                ApplyRotationToPair(pair, targetAngle, 0); // X-axis
            }
            
            // Apply to Link5 (Z rotation)
            if (mapZToLink5 && pairLookup.ContainsKey("link5"))
            {
                var pair = pairLookup["link5"];
                float targetAngle = invertLink5 ? -targetRotationDelta.z : targetRotationDelta.z;
                ApplyRotationToPair(pair, targetAngle, 2); // Z-axis
            }
            
            // Apply to Link6 (Y rotation)
            if (mapYToLink6 && pairLookup.ContainsKey("link6"))
            {
                var pair = pairLookup["link6"];
                float targetAngle = invertLink6 ? -targetRotationDelta.y : targetRotationDelta.y;
                ApplyRotationToPair(pair, targetAngle, 1); // Y-axis
            }
        }
        
        void ApplyTargetRotationToPair(AxisLinkPair pair)
        {
            if (pair.linkName == "link4" && mapXToLink4)
            {
                float targetAngle = invertLink4 ? -targetRotationDelta.x : targetRotationDelta.x;
                ApplyRotationToPair(pair, targetAngle, 0);
            }
            else if (pair.linkName == "link5" && mapZToLink5)
            {
                float targetAngle = invertLink5 ? -targetRotationDelta.z : targetRotationDelta.z;
                ApplyRotationToPair(pair, targetAngle, 0); // Link5 typically rotates on its X axis
            }
            else if (pair.linkName == "link6" && mapYToLink6)
            {
                float targetAngle = invertLink6 ? -targetRotationDelta.y : targetRotationDelta.y;
                ApplyRotationToPair(pair, targetAngle, 0); // Link6 typically rotates on its X axis
            }
        }
        
        void ApplyRotationToPair(AxisLinkPair pair, float angle, int axis)
        {
            if (pair.linkTransform != null)
            {
                Vector3 euler = pair.linkTransform.localEulerAngles;
                
                // Apply to the correct axis
                if (axis == 0) euler.x = angle;
                else if (axis == 1) euler.y = angle;
                else if (axis == 2) euler.z = angle;
                
                pair.linkTransform.localEulerAngles = euler;
                pair.targetRotation = euler;
                
                // Sync to axis
                if (pair.axisTransform != null)
                {
                    pair.axisTransform.localEulerAngles = euler;
                }
                
                // Update ArticulationBody
                if (pair.articulationBody != null)
                {
                    UpdateArticulationBodyWithAngle(pair, angle);
                }
            }
        }
        
        void UpdateArticulationBody(AxisLinkPair pair)
        {
            if (pair.articulationBody == null) return;
            
            // Get current rotation angle based on joint axis
            float angle = GetJointAngleFromTransform(pair.linkTransform);
            UpdateArticulationBodyWithAngle(pair, angle);
        }
        
        void UpdateArticulationBodyWithAngle(AxisLinkPair pair, float angle)
        {
            if (pair.articulationBody == null) return;
            
            // Set drive target
            pair.articulationBody.SetDriveTarget(ArticulationDriveAxis.X, angle);
            
            // Update drive
            var drive = pair.articulationBody.xDrive;
            drive.target = angle;
            pair.articulationBody.xDrive = drive;
            
            // Force joint position update
            if (forcePhysicsUpdate)
            {
                float radians = angle * Mathf.Deg2Rad;
                pair.articulationBody.jointPosition = new ArticulationReducedSpace(radians);
                pair.articulationBody.WakeUp();
            }
        }
        
        void ForcePhysicsUpdate()
        {
            foreach (var pair in axisLinkPairs)
            {
                if (pair.articulationBody != null)
                {
                    // Force ArticulationBody to update
                    pair.articulationBody.WakeUp();
                    
                    // Ensure collision detection is active
                    pair.articulationBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                }
            }
        }
        
        void SynchronizeVisualTransforms()
        {
            // Final pass to ensure visual consistency
            foreach (var pair in axisLinkPairs)
            {
                if (pair.linkTransform != null && pair.axisTransform != null)
                {
                    // Ensure axis visually matches link
                    if (Vector3.Distance(pair.axisTransform.localEulerAngles, pair.linkTransform.localEulerAngles) > 0.01f)
                    {
                        pair.axisTransform.localRotation = pair.linkTransform.localRotation;
                    }
                }
            }
        }
        
        float GetJointAngleFromTransform(Transform transform)
        {
            if (transform == null) return 0f;
            
            // For revolute joints, typically use X-axis rotation
            return NormalizeAngle(transform.localEulerAngles.x);
        }
        
        Transform FindDeepChild(Transform parent, string name)
        {
            // Direct child search
            Transform child = parent.Find(name);
            if (child != null) return child;
            
            // Deep search
            foreach (Transform t in parent)
            {
                if (t.name == name || t.name.ToLower() == name.ToLower())
                    return t;
                
                Transform result = FindDeepChild(t, name);
                if (result != null)
                    return result;
            }
            return null;
        }
        
        float NormalizeAngle(float angle)
        {
            while (angle > 180f) angle -= 360f;
            while (angle < -180f) angle += 360f;
            return angle;
        }
        
        void OnDrawGizmos()
        {
            if (!visualizeConnections) return;
            
            foreach (var pair in axisLinkPairs)
            {
                // Draw connection between link and axis
                if (pair.linkTransform != null && pair.axisTransform != null)
                {
                    Gizmos.color = pair.isRotationJoint ? Color.yellow : Color.cyan;
                    Gizmos.DrawLine(pair.linkTransform.position, pair.axisTransform.position);
                    
                    // Draw spheres at positions
                    Gizmos.color = Color.green;
                    Gizmos.DrawWireSphere(pair.linkTransform.position, 0.02f);
                    
                    Gizmos.color = Color.blue;
                    Gizmos.DrawWireSphere(pair.axisTransform.position, 0.015f);
                }
                
                // Highlight rotation joints
                if (pair.isRotationJoint && pair.linkTransform != null)
                {
                    Gizmos.color = new Color(1f, 0.5f, 0f, 0.5f);
                    Gizmos.DrawWireSphere(pair.linkTransform.position, 0.04f);
                }
            }
            
            // Draw target
            if (targetTransform != null)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawWireSphere(targetTransform.position, 0.05f);
                
                // Draw rotation axes
                Gizmos.color = Color.red;
                Gizmos.DrawRay(targetTransform.position, targetTransform.right * 0.2f);
                Gizmos.color = Color.green;
                Gizmos.DrawRay(targetTransform.position, targetTransform.up * 0.2f);
                Gizmos.color = Color.blue;
                Gizmos.DrawRay(targetTransform.position, targetTransform.forward * 0.2f);
            }
        }
        
        [ContextMenu("Re-discover Axis-Link Pairs")]
        public void RediscoverPairs()
        {
            AutoDiscoverAxisLinkPairs();
            BuildLookupDictionary();
            Debug.Log($"[AxisSynchronizer] Re-discovered {axisLinkPairs.Count} pairs");
        }
        
        [ContextMenu("Log Current State")]
        public void LogCurrentState()
        {
            Debug.Log("=== Axis Transform Synchronizer State ===");
            Debug.Log($"Initialized: {isInitialized}");
            Debug.Log($"Sync Mode: {syncMode}");
            Debug.Log($"Target Rotation Delta: {targetRotationDelta}");
            
            Debug.Log("\n=== Axis-Link Pairs ===");
            foreach (var pair in axisLinkPairs)
            {
                Debug.Log($"{pair.linkName}:");
                Debug.Log($"  Link Transform: {(pair.linkTransform != null ? "Present" : "Missing")}");
                Debug.Log($"  Axis Transform: {(pair.axisTransform != null ? "Present" : "Missing")}");
                Debug.Log($"  ArticulationBody: {(pair.articulationBody != null ? "Present" : "Missing")}");
                Debug.Log($"  Current Rotation: {pair.currentRotation}");
                Debug.Log($"  Target Rotation: {pair.targetRotation}");
                Debug.Log($"  Is Rotation Joint: {pair.isRotationJoint}");
                
                if (pair.linkTransform != null && pair.axisTransform != null)
                {
                    float diff = Vector3.Distance(pair.linkTransform.localEulerAngles, pair.axisTransform.localEulerAngles);
                    Debug.Log($"  Sync Difference: {diff:F3}°");
                }
            }
            Debug.Log("=====================================");
        }
        
        [ContextMenu("Force Sync Now")]
        public void ForceSyncNow()
        {
            PerformSynchronization();
            ForcePhysicsUpdate();
            SynchronizeVisualTransforms();
            Debug.Log("[AxisSynchronizer] Forced synchronization complete");
        }
        
        [ContextMenu("Test Rotation Mapping")]
        public void TestRotationMapping()
        {
            if (!isInitialized || targetTransform == null)
            {
                Debug.LogError("Not initialized or target not found!");
                return;
            }
            
            Debug.Log("=== Testing Rotation Mapping ===");
            
            // Test X -> Link4
            targetTransform.rotation = Quaternion.Euler(30f, rotationBaseline.y, rotationBaseline.z);
            targetRotationDelta = new Vector3(30f, 0f, 0f);
            ApplyTargetRotationToRotationJoints();
            Debug.Log($"Test 1 - X=30°: Link4 should rotate");
            
            // Test Y -> Link6
            targetTransform.rotation = Quaternion.Euler(rotationBaseline.x, 75f, rotationBaseline.z);
            targetRotationDelta = new Vector3(0f, 30f, 0f);
            ApplyTargetRotationToRotationJoints();
            Debug.Log($"Test 2 - Y=75°: Link6 should rotate");
            
            // Test Z -> Link5
            targetTransform.rotation = Quaternion.Euler(rotationBaseline.x, rotationBaseline.y, 45f);
            targetRotationDelta = new Vector3(0f, 0f, 45f);
            ApplyTargetRotationToRotationJoints();
            Debug.Log($"Test 3 - Z=45°: Link5 should rotate");
            
            // Reset
            targetTransform.rotation = Quaternion.Euler(rotationBaseline);
            Debug.Log("=== Test Complete ===");
        }
    }
}