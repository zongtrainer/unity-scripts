using UnityEngine;
using System.Collections;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Direct Transform controller that bypasses ArticulationBody completely
    /// This ensures immediate visual updates by directly manipulating Transform
    /// </summary>
    public class RB10TransformDirectController : MonoBehaviour
    {
        [Header("=== CRITICAL SETTINGS ===")]
        [Tooltip("MUST BE TRUE to work")]
        public bool bypassArticulationBody = true;
        
        [Header("=== Target Settings ===")]
        public Transform targetTransform;
        public float yBaseline = 45f;
        public float xBaseline = 0f;
        
        [Header("=== Joint Transforms ===")]
        public Transform link4Transform;
        public Transform link6Transform;
        
        [Header("=== Control Settings ===")]
        public bool enableControl = true;
        [Range(1f, 3f)]
        public float rotationMultiplier = 2f;
        public bool invertX = true;
        
        [Header("=== Debug Info ===")]
        [SerializeField] private bool initialized = false;
        [SerializeField] private float currentLink4Angle;
        [SerializeField] private float currentLink6Angle;
        [SerializeField] private float targetLink4Angle;
        [SerializeField] private float targetLink6Angle;
        
        // Cached components
        private ArticulationBody link4AB;
        private ArticulationBody link6AB;
        private bool hasArticulationBodies = false;
        
        void Start()
        {
            StartCoroutine(DelayedInitialize());
        }
        
        IEnumerator DelayedInitialize()
        {
            // Wait one frame for physics to initialize
            yield return null;
            Initialize();
        }
        
        void Initialize()
        {
            Debug.Log("[RB10Transform] === INITIALIZING TRANSFORM DIRECT CONTROLLER ===");
            
            // Find target
            if (targetTransform == null)
            {
                GameObject targetObj = GameObject.Find("TargetTransform");
                if (targetObj != null)
                {
                    targetTransform = targetObj.transform;
                    Debug.Log($"[RB10Transform] Found TargetTransform at {targetTransform.position}");
                }
                else
                {
                    Debug.LogError("[RB10Transform] TargetTransform not found!");
                    enabled = false;
                    return;
                }
            }
            
            // Find joints
            if (link4Transform == null || link6Transform == null)
            {
                FindJoints();
            }
            
            if (link4Transform == null || link6Transform == null)
            {
                Debug.LogError("[RB10Transform] Could not find link4 or link6!");
                enabled = false;
                return;
            }
            
            // Check for ArticulationBodies
            link4AB = link4Transform.GetComponent<ArticulationBody>();
            link6AB = link6Transform.GetComponent<ArticulationBody>();
            
            if (link4AB != null || link6AB != null)
            {
                hasArticulationBodies = true;
                Debug.LogWarning("[RB10Transform] ArticulationBodies found - will attempt to bypass");
                
                if (bypassArticulationBody)
                {
                    DisableArticulationBodyControl();
                }
            }
            
            initialized = true;
            Debug.Log("[RB10Transform] === INITIALIZATION COMPLETE ===");
        }
        
        void FindJoints()
        {
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot == null) robot = GameObject.Find("RB10");
            
            if (robot != null)
            {
                link4Transform = FindDeepChild(robot.transform, "link4");
                link6Transform = FindDeepChild(robot.transform, "link6");
                
                if (link4Transform != null)
                    Debug.Log($"[RB10Transform] Found link4 at {link4Transform.position}");
                if (link6Transform != null)
                    Debug.Log($"[RB10Transform] Found link6 at {link6Transform.position}");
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
        
        void DisableArticulationBodyControl()
        {
            // REMOVED: No longer changing to FixedJoint
            // This was causing issues with other systems
            Debug.LogWarning("[RB10Transform] DisableArticulationBodyControl called but NOT changing to FixedJoint");
            Debug.LogWarning("[RB10Transform] Use Hybrid mode in RB10HybridIKRotationController instead");
            
            // Instead of changing to Fixed, we'll just note that we're bypassing
            if (link4AB != null)
            {
                Debug.Log("[RB10Transform] Will bypass ArticulationBody physics for link4 (keeping as RevoluteJoint)");
            }
            
            if (link6AB != null)
            {
                Debug.Log("[RB10Transform] Will bypass ArticulationBody physics for link6 (keeping as RevoluteJoint)");
            }
        }
        
        void LateUpdate()
        {
            // Use LateUpdate to ensure we override any other scripts
            if (!initialized || !enableControl || targetTransform == null)
                return;
            
            ApplyDirectRotation();
        }
        
        void ApplyDirectRotation()
        {
            // Calculate target angles
            Vector3 targetEuler = targetTransform.eulerAngles;
            float normalizedX = NormalizeAngle(targetEuler.x);
            float normalizedY = NormalizeAngle(targetEuler.y);
            
            float deltaX = (normalizedX - xBaseline) * rotationMultiplier;
            float deltaY = (normalizedY - yBaseline) * rotationMultiplier;
            
            // Apply to link4 (X-axis with inversion)
            if (link4Transform != null)
            {
                targetLink4Angle = invertX ? -deltaX : deltaX;
                
                // DIRECT TRANSFORM MANIPULATION
                Vector3 link4Euler = link4Transform.localEulerAngles;
                link4Euler.x = targetLink4Angle;
                link4Transform.localEulerAngles = link4Euler;
                
                currentLink4Angle = link4Transform.localEulerAngles.x;
                
                // Try to sync ArticulationBody if it exists
                if (link4AB != null && !bypassArticulationBody)
                {
                    SyncArticulationBody(link4AB, targetLink4Angle);
                }
            }
            
            // Apply to link6 (Y-axis from 45° baseline)
            if (link6Transform != null)
            {
                targetLink6Angle = deltaY;
                
                // DIRECT TRANSFORM MANIPULATION
                Vector3 link6Euler = link6Transform.localEulerAngles;
                link6Euler.x = targetLink6Angle;
                link6Transform.localEulerAngles = link6Euler;
                
                currentLink6Angle = link6Transform.localEulerAngles.x;
                
                // Try to sync ArticulationBody if it exists
                if (link6AB != null && !bypassArticulationBody)
                {
                    SyncArticulationBody(link6AB, targetLink6Angle);
                }
            }
            
            // Debug output
            if (Time.frameCount % 30 == 0) // Log every 30 frames
            {
                Debug.Log($"[RB10Transform] Target: X={normalizedX:F1}° Y={normalizedY:F1}° | " +
                         $"Applied: L4={targetLink4Angle:F1}° L6={targetLink6Angle:F1}° | " +
                         $"Actual: L4={currentLink4Angle:F1}° L6={currentLink6Angle:F1}°");
            }
        }
        
        void SyncArticulationBody(ArticulationBody ab, float targetAngle)
        {
            // Attempt to sync ArticulationBody with Transform
            if (ab.jointType == ArticulationJointType.RevoluteJoint)
            {
                float radians = targetAngle * Mathf.Deg2Rad;
                ab.jointPosition = new ArticulationReducedSpace(radians);
                
                var drive = ab.xDrive;
                drive.target = targetAngle;
                ab.xDrive = drive;
            }
        }
        
        float NormalizeAngle(float angle)
        {
            while (angle > 180f) angle -= 360f;
            while (angle < -180f) angle += 360f;
            return angle;
        }
        
        // Manual control for testing
        [Header("=== MANUAL TEST ===")]
        public bool testMode = false;
        [Range(-90f, 90f)]
        public float manualLink4 = 0f;
        [Range(-90f, 90f)]
        public float manualLink6 = 0f;
        
        void OnValidate()
        {
            if (testMode && Application.isPlaying && initialized)
            {
                if (link4Transform != null)
                {
                    Vector3 euler = link4Transform.localEulerAngles;
                    euler.x = manualLink4;
                    link4Transform.localEulerAngles = euler;
                }
                
                if (link6Transform != null)
                {
                    Vector3 euler = link6Transform.localEulerAngles;
                    euler.x = manualLink6;
                    link6Transform.localEulerAngles = euler;
                }
                
                Debug.Log($"[RB10Transform] TEST MODE - L4: {manualLink4}° L6: {manualLink6}°");
            }
        }
        
        [ContextMenu("Force Initialize")]
        public void ForceInitialize()
        {
            Initialize();
        }
        
        [ContextMenu("Log Current State")]
        public void LogCurrentState()
        {
            Debug.Log("=== RB10 Transform Direct Controller State ===");
            Debug.Log($"Initialized: {initialized}");
            Debug.Log($"Control Enabled: {enableControl}");
            Debug.Log($"Bypass ArticulationBody: {bypassArticulationBody}");
            Debug.Log($"Has ArticulationBodies: {hasArticulationBodies}");
            
            if (link4Transform != null)
            {
                Debug.Log($"Link4 Transform.localEulerAngles: {link4Transform.localEulerAngles}");
                Debug.Log($"Link4 Target Angle: {targetLink4Angle}°");
            }
            
            if (link6Transform != null)
            {
                Debug.Log($"Link6 Transform.localEulerAngles: {link6Transform.localEulerAngles}");
                Debug.Log($"Link6 Target Angle: {targetLink6Angle}°");
            }
            
            if (targetTransform != null)
            {
                Debug.Log($"Target Transform.eulerAngles: {targetTransform.eulerAngles}");
            }
            
            Debug.Log("==========================================");
        }
        
        [ContextMenu("Toggle ArticulationBody Bypass")]
        public void ToggleBypass()
        {
            bypassArticulationBody = !bypassArticulationBody;
            Debug.Log($"[RB10Transform] ArticulationBody bypass: {bypassArticulationBody}");
            
            if (bypassArticulationBody && hasArticulationBodies)
            {
                DisableArticulationBodyControl();
            }
        }
    }
}