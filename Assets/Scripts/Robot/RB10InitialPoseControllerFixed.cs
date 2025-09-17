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
    /// Fixed version of RB10-1300E robot initial pose controller
    /// Properly handles ArticulationBody hierarchy and joint mapping
    /// No URDF dependencies - works directly with ArticulationBody components
    /// </summary>
    [ExecuteInEditMode]
    public class RB10InitialPoseControllerFixed : MonoBehaviour
    {
        [Header("Robot Configuration")]
        [SerializeField] private GameObject robotObject;
        [SerializeField] private bool autoFindRobot = true;
        
        [Header("Initial Joint Angles (degrees)")]
        [SerializeField] private float joint1_Base = 45f;      // Base joint - 45도
        [SerializeField] private float joint2_Shoulder = 0f;   // Shoulder joint - 0도
        [SerializeField] private float joint3_Elbow = 90f;     // Elbow joint - 90도
        [SerializeField] private float joint4_Wrist1 = 0f;     // Wrist1 joint - 0도
        [SerializeField] private float joint5_Wrist2 = 90f;    // Wrist2 joint - 90도
        [SerializeField] private float joint6_Wrist3 = 0f;     // Wrist3 joint - 0도
        
        [Header("Application Settings")]
        [SerializeField] private bool applyOnStart = true;
        [SerializeField] private bool applyInEditMode = true;  // Apply in edit mode too
        [SerializeField] private float startDelay = 0.5f;      // Delay before applying pose
        
        [Header("Joint Control Settings")]
        [SerializeField] private float jointStiffness = 25000f;  // Increased to override IK controller
        [SerializeField] private float jointDamping = 250f;      // Increased for stability
        [SerializeField] private float jointForceLimit = 150000f; // Increased to ensure control
        [SerializeField] private float jointMaxSpeed = 2f;       // radians per second
        
        [Header("IK Controller Coordination")]
        [SerializeField] private bool disableIKOnStart = true;  // Disable IK controller initially
        [SerializeField] private float ikEnableDelay = 2f;      // Delay before re-enabling IK
        
        [Header("Debug Settings")]
        [SerializeField] private bool debugMode = true;
        [SerializeField] private bool showCurrentAngles = true;
        
        [Header("Status")]
        [SerializeField] private bool isInitialized = false;
        [SerializeField] private int articulationCount = 0;
        [SerializeField] private List<string> jointNamesFound = new List<string>();
        [SerializeField] private float[] currentJointAngles = new float[6];
        [SerializeField] private float[] targetJointAngles = new float[6];
        
        private ArticulationBody rootArticulation;
        private List<ArticulationBody> jointArticulations = new List<ArticulationBody>();
        private bool poseApplied = false;
        private OptimizedRB10IKController ikController;
        
        void Awake()
        {
            if (autoFindRobot && robotObject == null)
            {
                robotObject = gameObject;
            }
            
            // Set target angles
            targetJointAngles = new float[] 
            { 
                joint1_Base, 
                joint2_Shoulder, 
                joint3_Elbow, 
                joint4_Wrist1, 
                joint5_Wrist2, 
                joint6_Wrist3 
            };
            
            // Find IK controller for coordination
            ikController = robotObject.GetComponent<OptimizedRB10IKController>();
            
            // In Edit mode, apply pose immediately if enabled
            if (!Application.isPlaying && applyInEditMode)
            {
                ApplyInitialPoseInEditMode();
            }
        }
        
        void Start()
        {
            // Disable IK controller initially if requested
            if (disableIKOnStart && ikController != null)
            {
                ikController.enabled = false;
                Debug.Log("[RB10InitialPoseFixed] Temporarily disabled IK controller");
            }
            
            if (applyOnStart)
            {
                if (startDelay > 0)
                {
                    StartCoroutine(ApplyPoseWithDelay());
                }
                else
                {
                    ApplyInitialPose();
                }
                
                // Re-enable IK controller after delay
                if (disableIKOnStart && ikController != null)
                {
                    StartCoroutine(EnableIKAfterDelay());
                }
            }
        }
        
        IEnumerator ApplyPoseWithDelay()
        {
            Debug.Log($"[RB10InitialPoseFixed] Waiting {startDelay} seconds before applying pose...");
            yield return new WaitForSeconds(startDelay);
            ApplyInitialPose();
        }
        
        IEnumerator EnableIKAfterDelay()
        {
            yield return new WaitForSeconds(ikEnableDelay);
            if (ikController != null)
            {
                ikController.enabled = true;
                Debug.Log("[RB10InitialPoseFixed] Re-enabled IK controller");
            }
        }
        
        /// <summary>
        /// Apply initial pose in Edit mode
        /// </summary>
        void ApplyInitialPoseInEditMode()
        {
            if (!Application.isPlaying)
            {
                FindArticulationBodies();
                if (jointArticulations.Count > 0)
                {
                    SetJointTargetsEditMode();
                    Debug.Log("[RB10InitialPoseFixed] Applied pose in Edit mode");
                }
            }
        }
        
        /// <summary>
        /// Main method to apply initial pose
        /// </summary>
        [ContextMenu("Apply Initial Pose")]
        public void ApplyInitialPose()
        {
            if (!ValidateSetup())
            {
                Debug.LogError("[RB10InitialPoseFixed] Setup validation failed!");
                return;
            }
            
            FindArticulationBodies();
            
            if (jointArticulations.Count == 0)
            {
                Debug.LogError("[RB10InitialPoseFixed] No joint articulations found!");
                return;
            }
            
            SetJointTargets();
            poseApplied = true;
            
            Debug.Log($"[RB10InitialPoseFixed] Initial pose applied to {jointArticulations.Count} joints!");
        }
        
        /// <summary>
        /// Validate robot setup
        /// </summary>
        bool ValidateSetup()
        {
            if (robotObject == null)
            {
                robotObject = gameObject;
            }
            
            // The robot should have ArticulationBody components
            ArticulationBody[] bodies = robotObject.GetComponentsInChildren<ArticulationBody>();
            if (bodies == null || bodies.Length == 0)
            {
                Debug.LogWarning("[RB10InitialPoseFixed] No ArticulationBody components found in robot");
                return false;
            }
            
            Debug.Log($"[RB10InitialPoseFixed] Found {bodies.Length} ArticulationBody components");
            
            return robotObject != null;
        }
        
        /// <summary>
        /// Find and organize ArticulationBody components
        /// </summary>
        void FindArticulationBodies()
        {
            jointArticulations.Clear();
            jointNamesFound.Clear();
            
            // Get all ArticulationBody components
            ArticulationBody[] allBodies = robotObject.GetComponentsInChildren<ArticulationBody>();
            articulationCount = allBodies.Length;
            
            Debug.Log($"[RB10InitialPoseFixed] Found {articulationCount} ArticulationBody components");
            
            // Find root
            foreach (var body in allBodies)
            {
                if (body.isRoot)
                {
                    rootArticulation = body;
                    Debug.Log($"[RB10InitialPoseFixed] Root: {body.name}");
                    continue;
                }
                
                // Check if it's a movable joint
                if (body.jointType == ArticulationJointType.RevoluteJoint || 
                    body.jointType == ArticulationJointType.SphericalJoint)
                {
                    jointArticulations.Add(body);
                    jointNamesFound.Add(body.name);
                    
                    if (debugMode)
                    {
                        Debug.Log($"[RB10InitialPoseFixed] Joint {jointArticulations.Count}: {body.name} (Type: {body.jointType})");
                    }
                }
            }
            
            Debug.Log($"[RB10InitialPoseFixed] Found {jointArticulations.Count} movable joints");
            
            // Sort joints by their hierarchy depth to ensure correct order
            jointArticulations = jointArticulations.OrderBy(j => GetDepth(j.transform)).ToList();
            
            isInitialized = jointArticulations.Count > 0;
        }
        
        /// <summary>
        /// Get hierarchy depth of a transform
        /// </summary>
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
        
        /// <summary>
        /// Set joint target angles
        /// </summary>
        void SetJointTargets()
        {
            for (int i = 0; i < Mathf.Min(jointArticulations.Count, targetJointAngles.Length); i++)
            {
                ArticulationBody joint = jointArticulations[i];
                float targetAngleDeg = targetJointAngles[i];
                float targetAngleRad = targetAngleDeg * Mathf.Deg2Rad;
                
                // Get current drive
                ArticulationDrive drive = joint.xDrive;
                
                // Configure drive parameters
                drive.stiffness = jointStiffness;
                drive.damping = jointDamping;
                drive.forceLimit = jointForceLimit;
                
                // Set target position
                drive.target = targetAngleDeg;  // Unity uses degrees for drive targets
                
                // Set drive mode
                drive.driveType = ArticulationDriveType.Target;
                
                // Apply the drive
                joint.xDrive = drive;
                
                // Also try setting joint position directly for immediate effect
                if (Application.isPlaying)
                {
                    joint.SetDriveTarget(ArticulationDriveAxis.X, targetAngleDeg);
                }
                
                if (debugMode)
                {
                    Debug.Log($"[RB10InitialPoseFixed] Set {joint.name} target to {targetAngleDeg}°");
                }
            }
        }
        
        /// <summary>
        /// Set joint targets in Edit mode (directly set joint position)
        /// </summary>
        void SetJointTargetsEditMode()
        {
            #if UNITY_EDITOR
            for (int i = 0; i < Mathf.Min(jointArticulations.Count, targetJointAngles.Length); i++)
            {
                ArticulationBody joint = jointArticulations[i];
                float targetAngleDeg = targetJointAngles[i];
                
                // Configure drive for Edit mode
                ArticulationDrive drive = joint.xDrive;
                drive.stiffness = jointStiffness;
                drive.damping = jointDamping;
                drive.forceLimit = jointForceLimit;
                drive.target = targetAngleDeg;
                drive.driveType = ArticulationDriveType.Target;
                joint.xDrive = drive;
                
                // Set the joint position directly in Edit mode
                if (!Application.isPlaying)
                {
                    // This requires using Unity Editor API
                    UnityEditor.EditorUtility.SetDirty(joint);
                }
                
                if (debugMode)
                {
                    Debug.Log($"[RB10InitialPoseFixed] Set {joint.name} to {targetAngleDeg}° in Edit mode");
                }
            }
            #endif
        }
        
        /// <summary>
        /// Update current joint angles
        /// </summary>
        void UpdateCurrentAngles()
        {
            for (int i = 0; i < Mathf.Min(jointArticulations.Count, currentJointAngles.Length); i++)
            {
                if (jointArticulations[i] != null)
                {
                    // Get joint position (returns radians)
                    float angleRad = jointArticulations[i].jointPosition[0];
                    currentJointAngles[i] = angleRad * Mathf.Rad2Deg;
                }
            }
        }
        
        void Update()
        {
            if (isInitialized && showCurrentAngles)
            {
                UpdateCurrentAngles();
            }
        }
        
        /// <summary>
        /// Force immediate pose update
        /// </summary>
        [ContextMenu("Force Update Pose")]
        public void ForceUpdatePose()
        {
            if (!isInitialized)
            {
                ApplyInitialPose();
                return;
            }
            
            // Re-apply targets
            SetJointTargets();
            
            // Force physics update
            if (Application.isPlaying)
            {
                Physics.SyncTransforms();
            }
            
            Debug.Log("[RB10InitialPoseFixed] Forced pose update");
        }
        
        /// <summary>
        /// Reset to zero pose
        /// </summary>
        [ContextMenu("Reset to Zero")]
        public void ResetToZero()
        {
            targetJointAngles = new float[] { 0, 0, 0, 0, 0, 0 };
            joint1_Base = 0;
            joint2_Shoulder = 0;
            joint3_Elbow = 0;
            joint4_Wrist1 = 0;
            joint5_Wrist2 = 0;
            joint6_Wrist3 = 0;
            
            if (isInitialized)
            {
                SetJointTargets();
            }
        }
        
        /// <summary>
        /// Apply default pose
        /// </summary>
        [ContextMenu("Apply Default Pose")]
        public void ApplyDefaultPose()
        {
            joint1_Base = 45f;
            joint2_Shoulder = 0f;
            joint3_Elbow = 90f;
            joint4_Wrist1 = 0f;
            joint5_Wrist2 = 90f;
            joint6_Wrist3 = 0f;
            
            targetJointAngles = new float[] 
            { 
                joint1_Base, 
                joint2_Shoulder, 
                joint3_Elbow, 
                joint4_Wrist1, 
                joint5_Wrist2, 
                joint6_Wrist3 
            };
            
            if (isInitialized)
            {
                SetJointTargets();
            }
            else
            {
                ApplyInitialPose();
            }
        }
        
        void OnGUI()
        {
            if (!showCurrentAngles || !isInitialized) return;
            
            int startY = 10;
            int boxHeight = 180;
            
            // Adjust position if other UI elements exist
            if (GameObject.Find("RobotPhysicsController") != null)
            {
                startY = 200;
            }
            
            GUI.Box(new Rect(10, startY, 300, boxHeight), "RB10 Joint Status (Fixed)");
            
            GUI.Label(new Rect(20, startY + 25, 280, 20), 
                $"Status: {(poseApplied ? "Pose Applied" : "Not Applied")}");
            
            GUI.Label(new Rect(20, startY + 45, 280, 20), 
                $"Joints Found: {jointArticulations.Count}");
            
            for (int i = 0; i < Mathf.Min(6, currentJointAngles.Length); i++)
            {
                string jointName = i < jointNamesFound.Count ? jointNamesFound[i] : $"Joint {i + 1}";
                GUI.Label(new Rect(20, startY + 70 + i * 18, 280, 20), 
                    $"{jointName}: {currentJointAngles[i]:F1}° → {targetJointAngles[i]:F1}°");
            }
        }
        
        /// <summary>
        /// Called in editor when values change
        /// </summary>
        void OnValidate()
        {
            targetJointAngles = new float[] 
            { 
                joint1_Base, 
                joint2_Shoulder, 
                joint3_Elbow, 
                joint4_Wrist1, 
                joint5_Wrist2, 
                joint6_Wrist3 
            };
            
            if (applyInEditMode && Application.isEditor && !Application.isPlaying)
            {
                // Apply pose in next frame to avoid issues during OnValidate
                UnityEditor.EditorApplication.delayCall += () =>
                {
                    if (this != null)
                    {
                        ApplyInitialPoseInEditMode();
                    }
                };
            }
        }
    }
}