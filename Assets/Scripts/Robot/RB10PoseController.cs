using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Advanced RB10-1300E robot pose controller with direct joint manipulation
    /// Supports both Edit and Play mode pose setting
    /// Version 1.0
    /// </summary>
    [ExecuteInEditMode]
    public class RB10PoseController : MonoBehaviour
    {
        [Header("Robot Configuration")]
        [SerializeField] private bool autoFindRobot = true;
        
        [Header("Target Joint Angles (degrees)")]
        [Range(-180, 180)]
        [SerializeField] private float joint1_Base = 45f;
        [Range(-130, 130)]
        [SerializeField] private float joint2_Shoulder = 0f;
        [Range(-162, 162)]
        [SerializeField] private float joint3_Elbow = 90f;
        [Range(-180, 180)]
        [SerializeField] private float joint4_Wrist1 = 0f;
        [Range(-180, 180)]
        [SerializeField] private float joint5_Wrist2 = 90f;
        [Range(-180, 180)]
        [SerializeField] private float joint6_Wrist3 = 0f;
        
        [Header("Pose Application Settings")]
        [SerializeField] private bool applyPoseInEditMode = true;
        [SerializeField] private bool applyPoseOnStart = true;
        [SerializeField] private bool maintainEditPoseInPlayMode = true;
        [SerializeField] private float applicationDelay = 0.1f;
        
        [Header("Physics Settings")]
        [SerializeField] private float driveStiffness = 50000f;
        [SerializeField] private float driveDamping = 500f;
        [SerializeField] private float driveForceLimit = 300000f;
        [SerializeField] private bool useDirectPositioning = true;  // Use TeleportRoot for immediate positioning
        
        [Header("Controller Management")]
        [SerializeField] private bool disableOtherControllers = true;
        [SerializeField] private float reEnableControllersDelay = 3f;
        
        [Header("Debug")]
        [SerializeField] private bool debugMode = true;
        [SerializeField] private bool showCurrentAngles = true;
        
        // Private fields
        private ArticulationBody rootBody;
        private List<ArticulationBody> jointBodies = new List<ArticulationBody>();
        private float[] targetAngles;
        private float[] currentAngles = new float[6];
        private float[] editModeAngles = new float[6];  // Store angles from Edit mode
        private bool isInitialized = false;
        private List<MonoBehaviour> disabledControllers = new List<MonoBehaviour>();
        
        void Awake()
        {
            if (autoFindRobot && rootBody == null)
            {
                rootBody = GetComponent<ArticulationBody>();
                if (rootBody == null)
                {
                    rootBody = GetComponentInChildren<ArticulationBody>();
                }
            }
            
            UpdateTargetAngles();
        }
        
        void Start()
        {
            if (!Application.isPlaying) return;
            
            // Disable other controllers if requested
            if (disableOtherControllers)
            {
                DisableOtherControllers();
            }
            
            if (applyPoseOnStart)
            {
                if (maintainEditPoseInPlayMode)
                {
                    // Use the angles that were set in Edit mode
                    StartCoroutine(ApplyPoseWithDelay(editModeAngles));
                }
                else
                {
                    // Use the configured target angles
                    StartCoroutine(ApplyPoseWithDelay(targetAngles));
                }
            }
        }
        
        void OnEnable()
        {
            if (!Application.isPlaying && applyPoseInEditMode)
            {
                #if UNITY_EDITOR
                EditorApplication.delayCall += ApplyPoseInEditMode;
                #endif
            }
        }
        
        void OnValidate()
        {
            UpdateTargetAngles();
            
            if (!Application.isPlaying && applyPoseInEditMode)
            {
                #if UNITY_EDITOR
                EditorApplication.delayCall += ApplyPoseInEditMode;
                #endif
            }
        }
        
        void UpdateTargetAngles()
        {
            targetAngles = new float[] 
            { 
                joint1_Base, 
                joint2_Shoulder, 
                joint3_Elbow, 
                joint4_Wrist1, 
                joint5_Wrist2, 
                joint6_Wrist3 
            };
            
            // Store as edit mode angles if in edit mode
            if (!Application.isPlaying)
            {
                editModeAngles = (float[])targetAngles.Clone();
            }
        }
        
        void InitializeJoints()
        {
            if (isInitialized) return;
            
            jointBodies.Clear();
            
            if (rootBody == null)
            {
                rootBody = GetComponent<ArticulationBody>();
                if (rootBody == null)
                {
                    rootBody = GetComponentInChildren<ArticulationBody>();
                }
            }
            
            if (rootBody == null)
            {
                Debug.LogError("[RB10PoseController] No ArticulationBody found!");
                return;
            }
            
            // Get all ArticulationBodies in hierarchy
            ArticulationBody[] allBodies = GetComponentsInChildren<ArticulationBody>();
            
            // Filter to get only joint bodies (not root)
            foreach (var body in allBodies)
            {
                if (body != rootBody && body.jointType == ArticulationJointType.RevoluteJoint)
                {
                    jointBodies.Add(body);
                }
            }
            
            // Sort by hierarchy depth to ensure correct order
            jointBodies = jointBodies.OrderBy(b => GetDepth(b.transform)).ToList();
            
            if (debugMode)
            {
                Debug.Log($"[RB10PoseController] Found {jointBodies.Count} joint bodies");
                for (int i = 0; i < jointBodies.Count; i++)
                {
                    Debug.Log($"  Joint {i + 1}: {jointBodies[i].name}");
                }
            }
            
            isInitialized = true;
        }
        
        int GetDepth(Transform t)
        {
            int depth = 0;
            while (t.parent != null)
            {
                depth++;
                t = t.parent;
            }
            return depth;
        }
        
        IEnumerator ApplyPoseWithDelay(float[] angles)
        {
            yield return new WaitForSeconds(applicationDelay);
            ApplyPose(angles);
            
            // Re-enable other controllers after delay
            if (disableOtherControllers && disabledControllers.Count > 0)
            {
                yield return new WaitForSeconds(reEnableControllersDelay);
                ReEnableControllers();
            }
        }
        
        public void ApplyPose(float[] angles)
        {
            InitializeJoints();
            
            if (jointBodies.Count == 0)
            {
                Debug.LogWarning("[RB10PoseController] No joint bodies found!");
                return;
            }
            
            if (useDirectPositioning && Application.isPlaying)
            {
                // Use TeleportRoot for immediate positioning
                ApplyPoseDirectly(angles);
            }
            else
            {
                // Use drive targets for gradual movement
                ApplyPoseWithDrives(angles);
            }
            
            if (debugMode)
            {
                Debug.Log($"[RB10PoseController] Applied pose: [{string.Join(", ", angles.Select(a => a.ToString("F1")))}]");
            }
        }
        
        void ApplyPoseDirectly(float[] angles)
        {
            // Create position list for all joints
            List<float> positions = new List<float>();
            
            for (int i = 0; i < Mathf.Min(jointBodies.Count, angles.Length); i++)
            {
                positions.Add(angles[i] * Mathf.Deg2Rad);  // Convert to radians
            }
            
            // Teleport the root with all joint positions
            if (rootBody != null)
            {
                rootBody.TeleportRoot(rootBody.transform.position, rootBody.transform.rotation);
                
                // Set joint positions directly
                for (int i = 0; i < Mathf.Min(jointBodies.Count, angles.Length); i++)
                {
                    ArticulationBody joint = jointBodies[i];
                    
                    // Set joint position
                    ArticulationReducedSpace jointPosition = new ArticulationReducedSpace(angles[i] * Mathf.Deg2Rad);
                    joint.jointPosition = jointPosition;
                    
                    // Also set drive target for consistency
                    ArticulationDrive drive = joint.xDrive;
                    drive.stiffness = driveStiffness;
                    drive.damping = driveDamping;
                    drive.forceLimit = driveForceLimit;
                    drive.target = angles[i];
                    joint.xDrive = drive;
                }
            }
        }
        
        void ApplyPoseWithDrives(float[] angles)
        {
            for (int i = 0; i < Mathf.Min(jointBodies.Count, angles.Length); i++)
            {
                ArticulationBody joint = jointBodies[i];
                
                ArticulationDrive drive = joint.xDrive;
                drive.stiffness = driveStiffness;
                drive.damping = driveDamping;
                drive.forceLimit = driveForceLimit;
                drive.target = angles[i];
                drive.driveType = ArticulationDriveType.Target;
                joint.xDrive = drive;
                
                if (Application.isPlaying)
                {
                    joint.SetDriveTarget(ArticulationDriveAxis.X, angles[i]);
                }
            }
        }
        
        void ApplyPoseInEditMode()
        {
            #if UNITY_EDITOR
            if (Application.isPlaying) return;
            
            InitializeJoints();
            
            if (jointBodies.Count == 0) return;
            
            // In Edit mode, we can only set drive targets
            ApplyPoseWithDrives(targetAngles);
            
            // Mark the scene as dirty so changes are saved
            foreach (var joint in jointBodies)
            {
                EditorUtility.SetDirty(joint);
            }
            
            if (debugMode)
            {
                Debug.Log($"[RB10PoseController] Applied pose in Edit mode");
            }
            #endif
        }
        
        void DisableOtherControllers()
        {
            disabledControllers.Clear();
            
            // Find and disable other controllers
            var ikController = GetComponent<OptimizedRB10IKController>();
            if (ikController != null && ikController.enabled)
            {
                ikController.enabled = false;
                disabledControllers.Add(ikController);
                Debug.Log("[RB10PoseController] Disabled OptimizedRB10IKController");
            }
            
            // Disable URDF Controller
            var urdfController = GetComponent("Unity.Robotics.UrdfImporter.Control._Controller") as MonoBehaviour;
            if (urdfController != null && urdfController.enabled)
            {
                urdfController.enabled = false;
                disabledControllers.Add(urdfController);
                Debug.Log("[RB10PoseController] Disabled URDF Controller");
            }
            
            // Disable any RB10InitialPoseControllerFixed
            var oldController = GetComponent<RB10InitialPoseControllerFixed>();
            if (oldController != null && oldController.enabled)
            {
                oldController.enabled = false;
                disabledControllers.Add(oldController);
                Debug.Log("[RB10PoseController] Disabled RB10InitialPoseControllerFixed");
            }
        }
        
        void ReEnableControllers()
        {
            foreach (var controller in disabledControllers)
            {
                if (controller != null)
                {
                    controller.enabled = true;
                    Debug.Log($"[RB10PoseController] Re-enabled {controller.GetType().Name}");
                }
            }
            disabledControllers.Clear();
        }
        
        void Update()
        {
            if (showCurrentAngles && isInitialized)
            {
                UpdateCurrentAngles();
            }
        }
        
        void UpdateCurrentAngles()
        {
            for (int i = 0; i < Mathf.Min(jointBodies.Count, currentAngles.Length); i++)
            {
                if (jointBodies[i] != null)
                {
                    currentAngles[i] = jointBodies[i].jointPosition[0] * Mathf.Rad2Deg;
                }
            }
        }
        
        [ContextMenu("Apply Target Pose")]
        public void ApplyTargetPose()
        {
            UpdateTargetAngles();
            ApplyPose(targetAngles);
        }
        
        [ContextMenu("Reset to Zero")]
        public void ResetToZero()
        {
            float[] zeroAngles = new float[] { 0, 0, 0, 0, 0, 0 };
            ApplyPose(zeroAngles);
        }
        
        void OnGUI()
        {
            if (!showCurrentAngles || !isInitialized) return;
            
            GUI.Box(new Rect(10, 10, 280, 180), "RB10 Pose Controller");
            
            string mode = Application.isPlaying ? "Play Mode" : "Edit Mode";
            GUI.Label(new Rect(20, 35, 260, 20), $"Mode: {mode}");
            
            for (int i = 0; i < Mathf.Min(6, currentAngles.Length); i++)
            {
                string jointName = i < jointBodies.Count ? jointBodies[i].name : $"Joint {i + 1}";
                float target = Application.isPlaying && maintainEditPoseInPlayMode ? editModeAngles[i] : targetAngles[i];
                GUI.Label(new Rect(20, 60 + i * 20, 260, 20), 
                    $"{jointName}: {currentAngles[i]:F1}° → {target:F1}°");
            }
        }
    }
}