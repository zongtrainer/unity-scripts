using UnityEngine;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Setup helper for configuring the Hybrid IK rotation mapping system
    /// </summary>
    public class HybridIKRotationSetup : MonoBehaviour
    {
        [Header("Quick Setup")]
        public bool autoSetup = true;
        public bool useNewRotationController = true;
        public bool disableOldControllers = true;
        
        [Header("Component References")]
        public RB10HybridIKRotationController rotationController;
        public RB10HybridIKController hybridIKController;
        public RB10TransformDirectController oldDirectController;
        
        [Header("Target Configuration")]
        public Transform targetTransform;
        public Vector3 initialTargetRotation = new Vector3(0f, 45f, 180f);
        
        [Header("Joint References")]
        public Transform link4;
        public Transform link6;
        public ArticulationBody link4AB;
        public ArticulationBody link6AB;
        
        void Start()
        {
            if (autoSetup)
            {
                PerformSetup();
            }
        }
        
        [ContextMenu("Perform Setup")]
        public void PerformSetup()
        {
            Debug.Log("[HybridIKSetup] Starting setup process...");
            
            // Find or create TargetTransform
            SetupTargetTransform();
            
            // Find robot joints
            FindRobotJoints();
            
            // Add Joint Protector FIRST to prevent other scripts from changing joints
            SetupJointProtector();
            
            // Setup rotation controller
            if (useNewRotationController)
            {
                SetupNewRotationController();
            }
            
            // Configure Hybrid IK Controller
            ConfigureHybridIKController();
            
            // Disable old controllers if requested
            if (disableOldControllers)
            {
                DisableOldControllers();
            }
            
            // Configure ArticulationBodies for better response
            ConfigureArticulationBodies();
            
            Debug.Log("[HybridIKSetup] Setup complete!");
            LogSetupStatus();
        }
        
        void SetupTargetTransform()
        {
            if (targetTransform == null)
            {
                GameObject targetObj = GameObject.Find("TargetTransform");
                if (targetObj == null)
                {
                    targetObj = new GameObject("TargetTransform");
                    Debug.Log("[HybridIKSetup] Created new TargetTransform");
                }
                targetTransform = targetObj.transform;
            }
            
            // Set initial rotation
            targetTransform.rotation = Quaternion.Euler(initialTargetRotation);
            Debug.Log($"[HybridIKSetup] TargetTransform set to: {targetTransform.eulerAngles}");
        }
        
        void SetupJointProtector()
        {
            // Find or add Joint Protector component
            ArticulationJointProtector protector = GetComponent<ArticulationJointProtector>();
            if (protector == null)
            {
                protector = gameObject.AddComponent<ArticulationJointProtector>();
                Debug.Log("[HybridIKSetup] Added ArticulationJointProtector");
            }
            
            // Configure protector
            protector.autoFindJoints = true;
            protector.continuousProtection = true;
            protector.autoFix = true;
            protector.checkInterval = 0.1f;
            protector.debugMode = true;
            
            // Set high drive values
            protector.driveStiffness = 10000000f;
            protector.driveDamping = 1000000f;
            protector.driveForceLimit = float.MaxValue;
            
            // Add specific joints if we have them
            if (link4AB != null)
            {
                protector.AddProtectedJoint(link4AB);
            }
            if (link6AB != null)
            {
                protector.AddProtectedJoint(link6AB);
            }
            
            // Force protect all joints immediately
            protector.FindAndProtectJoints();
            
            Debug.Log("[HybridIKSetup] Joint Protector configured to prevent Fixed joint changes");
        }
        
        void FindRobotJoints()
        {
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot == null) robot = GameObject.Find("RB10");
            if (robot == null) robot = GameObject.Find("Robot");
            
            if (robot != null)
            {
                // Find link4
                if (link4 == null)
                    link4 = FindDeepChild(robot.transform, "link4");
                
                // Find link6
                if (link6 == null)
                    link6 = FindDeepChild(robot.transform, "link6");
                
                // Get ArticulationBodies
                if (link4 != null)
                {
                    link4AB = link4.GetComponent<ArticulationBody>();
                    Debug.Log($"[HybridIKSetup] Found link4: {link4.name}, AB: {link4AB != null}");
                }
                
                if (link6 != null)
                {
                    link6AB = link6.GetComponent<ArticulationBody>();
                    Debug.Log($"[HybridIKSetup] Found link6: {link6.name}, AB: {link6AB != null}");
                }
            }
            else
            {
                Debug.LogError("[HybridIKSetup] Robot not found!");
            }
        }
        
        void SetupNewRotationController()
        {
            // Find or add the new rotation controller
            if (rotationController == null)
            {
                rotationController = GetComponent<RB10HybridIKRotationController>();
                if (rotationController == null)
                {
                    rotationController = gameObject.AddComponent<RB10HybridIKRotationController>();
                    Debug.Log("[HybridIKSetup] Added RB10HybridIKRotationController");
                }
            }
            
            // Configure the rotation controller
            rotationController.targetTransform = targetTransform;
            rotationController.link4Transform = link4;
            rotationController.link6Transform = link6;
            rotationController.link4ArticulationBody = link4AB;
            rotationController.link6ArticulationBody = link6AB;
            rotationController.xBaseline = initialTargetRotation.x;
            rotationController.yBaseline = initialTargetRotation.y;
            rotationController.controlMode = RB10HybridIKRotationController.ControlMode.Hybrid;
            rotationController.enableControl = true;
            rotationController.invertLink4X = true;
            
            Debug.Log("[HybridIKSetup] Configured RB10HybridIKRotationController");
        }
        
        void ConfigureHybridIKController()
        {
            // Find the Hybrid IK Controller
            if (hybridIKController == null)
            {
                hybridIKController = GetComponent<RB10HybridIKController>();
                if (hybridIKController == null)
                {
                    hybridIKController = FindObjectOfType<RB10HybridIKController>();
                }
            }
            
            if (hybridIKController != null)
            {
                // Update drive settings for better response
                hybridIKController.driveStiffness = 10000000f;
                hybridIKController.driveDamping = 1000000f;
                hybridIKController.driveForceLimit = float.MaxValue;
                hybridIKController.smoothingFactor = 0.5f;
                hybridIKController.enableIK = true;
                
                Debug.Log("[HybridIKSetup] Updated RB10HybridIKController settings");
            }
            else
            {
                Debug.LogWarning("[HybridIKSetup] RB10HybridIKController not found");
            }
        }
        
        void DisableOldControllers()
        {
            // Find and disable old direct controller
            if (oldDirectController == null)
            {
                oldDirectController = GetComponent<RB10TransformDirectController>();
                if (oldDirectController == null)
                {
                    oldDirectController = FindObjectOfType<RB10TransformDirectController>();
                }
            }
            
            if (oldDirectController != null)
            {
                oldDirectController.enabled = false;
                Debug.Log("[HybridIKSetup] Disabled RB10TransformDirectController");
            }
            
            // Disable any other conflicting controllers
            HybridIKController[] oldControllers = FindObjectsOfType<HybridIKController>();
            foreach (var controller in oldControllers)
            {
                if (controller != hybridIKController)
                {
                    controller.enabled = false;
                    Debug.Log($"[HybridIKSetup] Disabled {controller.name}");
                }
            }
        }
        
        void ConfigureArticulationBodies()
        {
            // Configure link4 ArticulationBody for optimal response
            if (link4AB != null)
            {
                // Ensure it's a revolute joint
                if (link4AB.jointType == ArticulationJointType.FixedJoint)
                {
                    link4AB.jointType = ArticulationJointType.RevoluteJoint;
                    link4AB.anchorRotation = Quaternion.identity;
                    Debug.Log("[HybridIKSetup] Changed link4 from Fixed to Revolute joint");
                }
                
                // Configure drive
                var drive = link4AB.xDrive;
                drive.stiffness = 10000000f;
                drive.damping = 1000000f;
                drive.forceLimit = float.MaxValue;
                drive.driveType = ArticulationDriveType.Target;
                link4AB.xDrive = drive;
                
                // Set solver iterations
                link4AB.solverIterations = 20;
                link4AB.solverVelocityIterations = 10;
                
                Debug.Log("[HybridIKSetup] Configured link4 ArticulationBody");
            }
            
            // Configure link6 ArticulationBody for optimal response
            if (link6AB != null)
            {
                // Ensure it's a revolute joint
                if (link6AB.jointType == ArticulationJointType.FixedJoint)
                {
                    link6AB.jointType = ArticulationJointType.RevoluteJoint;
                    link6AB.anchorRotation = Quaternion.identity;
                    Debug.Log("[HybridIKSetup] Changed link6 from Fixed to Revolute joint");
                }
                
                // Configure drive
                var drive = link6AB.xDrive;
                drive.stiffness = 10000000f;
                drive.damping = 1000000f;
                drive.forceLimit = float.MaxValue;
                drive.driveType = ArticulationDriveType.Target;
                link6AB.xDrive = drive;
                
                // Set solver iterations
                link6AB.solverIterations = 20;
                link6AB.solverVelocityIterations = 10;
                
                Debug.Log("[HybridIKSetup] Configured link6 ArticulationBody");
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
        
        [ContextMenu("Log Setup Status")]
        public void LogSetupStatus()
        {
            Debug.Log("=== Hybrid IK Rotation Setup Status ===");
            Debug.Log($"Target Transform: {(targetTransform != null ? "Found" : "Missing")}");
            Debug.Log($"Link4: {(link4 != null ? "Found" : "Missing")} (AB: {(link4AB != null ? "Yes" : "No")})");
            Debug.Log($"Link6: {(link6 != null ? "Found" : "Missing")} (AB: {(link6AB != null ? "Yes" : "No")})");
            Debug.Log($"Rotation Controller: {(rotationController != null && rotationController.enabled ? "Active" : "Inactive")}");
            Debug.Log($"Hybrid IK Controller: {(hybridIKController != null && hybridIKController.enabled ? "Active" : "Inactive")}");
            Debug.Log("=======================================");
        }
        
        [ContextMenu("Test Rotation")]
        public void TestRotation()
        {
            if (targetTransform == null)
            {
                Debug.LogError("[HybridIKSetup] Target transform not found!");
                return;
            }
            
            Debug.Log("[HybridIKSetup] Starting rotation test...");
            
            // Test X rotation
            targetTransform.rotation = Quaternion.Euler(30f, initialTargetRotation.y, initialTargetRotation.z);
            Debug.Log($"Set target X to 30° - Link4 should rotate");
            
            // Wait and test Y rotation
            Invoke("TestYRotation", 2f);
        }
        
        void TestYRotation()
        {
            targetTransform.rotation = Quaternion.Euler(initialTargetRotation.x, 75f, initialTargetRotation.z);
            Debug.Log($"Set target Y to 75° - Link6 should rotate");
            
            // Reset after test
            Invoke("ResetRotation", 2f);
        }
        
        void ResetRotation()
        {
            targetTransform.rotation = Quaternion.Euler(initialTargetRotation);
            Debug.Log("[HybridIKSetup] Reset to initial rotation");
        }
    }
    
}

#if UNITY_EDITOR
namespace SmartTeaching.Robot
{
    [UnityEditor.CustomEditor(typeof(HybridIKRotationSetup))]
    public class HybridIKRotationSetupEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            
            HybridIKRotationSetup setup = (HybridIKRotationSetup)target;
            
            UnityEditor.EditorGUILayout.Space();
            UnityEditor.EditorGUILayout.LabelField("Setup Actions", UnityEditor.EditorStyles.boldLabel);
            
            if (UnityEngine.GUILayout.Button("Perform Complete Setup"))
            {
                setup.PerformSetup();
            }
            
            if (UnityEngine.GUILayout.Button("Test Rotation Mapping"))
            {
                setup.TestRotation();
            }
            
            if (UnityEngine.GUILayout.Button("Log Status"))
            {
                setup.LogSetupStatus();
            }
        }
    }
}
#endif