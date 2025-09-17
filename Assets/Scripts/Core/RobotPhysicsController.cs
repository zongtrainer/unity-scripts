using UnityEngine;
using System.Collections.Generic;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Controls robot physics to prevent falling and maintain stable position
    /// Handles robot placement on work surface
    /// </summary>
    public class RobotPhysicsController : MonoBehaviour
    {
        [Header("Robot Configuration")]
        [SerializeField] private string robotObjectName = "rb10_1300e";
        [SerializeField] private string workSurfaceName = "25032_001A v0";
        [SerializeField] private GameObject robot;
        [SerializeField] private GameObject workSurface;
        
        [Header("Physics Settings")]
        [SerializeField] private bool disableGravity = true;
        [SerializeField] private bool freezePosition = true;  // Changed to true to prevent falling
        [SerializeField] private bool useKinematic = true;
        [SerializeField] private bool adjustMass = true;
        [SerializeField] private float robotMass = 100f;
        [SerializeField] private float drag = 10f;
        [SerializeField] private float angularDrag = 10f;
        
        [Header("Position Settings")]
        [SerializeField] private bool maintainPosition = true;
        [SerializeField] private Vector3 initialPosition;
        [SerializeField] private Quaternion initialRotation;
        [SerializeField] private float positionOffset = 0.05f; // Height offset above surface
        
        [Header("Collision Settings")]
        [SerializeField] private bool ensureColliders = true;
        [SerializeField] private bool addBaseCollider = true;
        [SerializeField] private Vector3 baseColliderSize = new Vector3(1f, 0.1f, 1f);
        
        [Header("Joint Settings")]
        [SerializeField] private bool lockJoints = false;  // Allow joints to move for pose control
        [SerializeField] private bool addFixedJoint = false;  // Don't fix robot to surface, allow joint movement
        
        [Header("Status")]
        [SerializeField] private bool isConfigured = false;
        [SerializeField] private int rigidBodiesFound = 0;
        [SerializeField] private int collidersFound = 0;
        
        private List<Rigidbody> robotRigidbodies = new List<Rigidbody>();
        private List<ArticulationBody> articulationBodies = new List<ArticulationBody>();
        private FixedJoint fixedJoint;
        
        void Awake()
        {
            // Find objects early
            FindObjects();
            
            // Configure physics immediately
            if (robot != null)
            {
                ConfigureRobotPhysics();
            }
        }
        
        void Start()
        {
            Debug.Log("[RobotPhysicsController] Initializing robot physics...");
            
            // Find objects if not found in Awake
            if (robot == null || workSurface == null)
            {
                FindObjects();
            }
            
            // Configure robot physics
            if (robot != null)
            {
                ConfigureRobotPhysics();
                
                // Position robot on work surface
                if (workSurface != null)
                {
                    PositionRobotOnSurface();
                }
                
                // Store initial position
                initialPosition = robot.transform.position;
                initialRotation = robot.transform.rotation;
                
                // Apply initial pose if RB10InitialPoseController exists
                ApplyInitialPose();
            }
            else
            {
                Debug.LogError("[RobotPhysicsController] Robot object not found!");
            }
        }
        
        void FindObjects()
        {
            // Find robot
            if (robot == null)
            {
                robot = GameObject.Find(robotObjectName);
                if (robot == null)
                {
                    // Try variations
                    robot = GameObject.Find("rb10_1300e");
                    if (robot == null)
                        robot = GameObject.Find("rb10-1300e");
                    if (robot == null)
                        robot = GameObject.Find("RB10_1300E");
                }
                
                if (robot != null)
                {
                    Debug.Log($"[RobotPhysicsController] Found robot: {robot.name}");
                }
            }
            
            // Find work surface
            if (workSurface == null)
            {
                workSurface = GameObject.Find(workSurfaceName);
                if (workSurface == null)
                {
                    // Try variations
                    workSurface = GameObject.Find("25032_001A v0");
                    if (workSurface == null)
                        workSurface = GameObject.Find("25032_001A");
                    if (workSurface == null)
                        workSurface = GameObject.Find("WorkSurface");
                    if (workSurface == null)
                        workSurface = GameObject.Find("Table");
                }
                
                if (workSurface != null)
                {
                    Debug.Log($"[RobotPhysicsController] Found work surface: {workSurface.name}");
                }
            }
        }
        
        void ConfigureRobotPhysics()
        {
            // Get all Rigidbody components
            robotRigidbodies.Clear();
            robotRigidbodies.AddRange(robot.GetComponentsInChildren<Rigidbody>());
            rigidBodiesFound = robotRigidbodies.Count;
            
            Debug.Log($"[RobotPhysicsController] Found {rigidBodiesFound} Rigidbody components");
            
            // Configure each Rigidbody - especially important for link1 and below
            for (int i = 0; i < robotRigidbodies.Count; i++)
            {
                Rigidbody rb = robotRigidbodies[i];
                
                // Always disable gravity to prevent falling
                rb.useGravity = false;
                
                // Check if this is a link component
                bool isLink = rb.name.ToLower().Contains("link");
                
                if (useKinematic || isLink)
                {
                    // Make all links kinematic to prevent physics-based movement
                    rb.isKinematic = true;
                }
                else
                {
                    rb.isKinematic = false;
                    
                    if (adjustMass)
                    {
                        rb.mass = robotMass / Mathf.Max(1, robotRigidbodies.Count);
                    }
                    
                    rb.linearDamping = drag;
                    rb.angularDamping = angularDrag;
                    
                    // Always freeze position for links to prevent falling
                    if (freezePosition || isLink)
                    {
                        rb.constraints = RigidbodyConstraints.FreezePosition | RigidbodyConstraints.FreezeRotation;
                    }
                }
            }
            
            // Check for ArticulationBody components (newer Unity robot systems)
            articulationBodies.Clear();
            articulationBodies.AddRange(robot.GetComponentsInChildren<ArticulationBody>());
            
            if (articulationBodies.Count > 0)
            {
                Debug.Log($"[RobotPhysicsController] Found {articulationBodies.Count} ArticulationBody components");
                
                foreach (ArticulationBody ab in articulationBodies)
                {
                    // Always disable gravity for articulation bodies
                    ab.useGravity = false;
                    
                    if (ab.isRoot)
                    {
                        // Configure root body - make it immovable
                        ab.immovable = true;
                        
                        if (adjustMass)
                        {
                            // Set mass directly
                            ab.mass = robotMass;
                        }
                        
                        ab.linearDamping = drag;
                        ab.angularDamping = angularDrag;
                        
                        // Keep root fixed but allow child joints to move
                        // Don't change joint type if it's already configured for movement
                    }
                    else
                    {
                        // For non-root links, ensure they don't fall
                        ab.linearDamping = drag;
                        ab.angularDamping = angularDrag;
                        
                        // Only lock joints if explicitly requested
                        if (lockJoints)
                        {
                            // IMPORTANT: Never change link4 or link6 to Fixed!
                            string linkName = ab.name.ToLower();
                            if (linkName.Contains("link4") || linkName.Contains("link6"))
                            {
                                Debug.LogWarning($"[RobotPhysicsController] Skipping lock for {ab.name} - these joints must remain movable!");
                            }
                            else
                            {
                                // Lock joint movement (not recommended for pose control)
                                ab.jointType = ArticulationJointType.FixedJoint;
                            }
                        }
                        // Otherwise, keep the joint type as is (revolute or prismatic)
                    }
                }
            }
            
            // Ensure colliders exist
            if (ensureColliders)
            {
                EnsureColliders();
            }
            
            // Add base collider if needed
            if (addBaseCollider)
            {
                AddBaseCollider();
            }
            
            isConfigured = true;
            Debug.Log("[RobotPhysicsController] Robot physics configured");
        }
        
        void EnsureColliders()
        {
            Collider[] colliders = robot.GetComponentsInChildren<Collider>();
            collidersFound = colliders.Length;
            
            Debug.Log($"[RobotPhysicsController] Found {collidersFound} colliders");
            
            if (collidersFound == 0)
            {
                // Add a box collider to the root
                BoxCollider rootCollider = robot.AddComponent<BoxCollider>();
                rootCollider.size = baseColliderSize;
                rootCollider.center = new Vector3(0, baseColliderSize.y / 2, 0);
                Debug.Log("[RobotPhysicsController] Added root collider");
            }
        }
        
        void AddBaseCollider()
        {
            // Find or create base link
            Transform baseLink = robot.transform.Find("base_link");
            if (baseLink == null)
            {
                baseLink = robot.transform.Find("base");
            }
            if (baseLink == null)
            {
                baseLink = robot.transform;
            }
            
            // Check if base already has collider
            BoxCollider existingCollider = baseLink.GetComponent<BoxCollider>();
            if (existingCollider == null)
            {
                BoxCollider baseCollider = baseLink.gameObject.AddComponent<BoxCollider>();
                baseCollider.size = baseColliderSize;
                baseCollider.center = new Vector3(0, baseColliderSize.y / 2, 0);
                Debug.Log("[RobotPhysicsController] Added base collider");
            }
        }
        
        void PositionRobotOnSurface()
        {
            if (workSurface == null) return;
            
            // Get surface bounds
            Renderer surfaceRenderer = workSurface.GetComponent<Renderer>();
            Collider surfaceCollider = workSurface.GetComponent<Collider>();
            
            float surfaceTop = workSurface.transform.position.y;
            
            if (surfaceRenderer != null)
            {
                surfaceTop = surfaceRenderer.bounds.max.y;
            }
            else if (surfaceCollider != null)
            {
                surfaceTop = surfaceCollider.bounds.max.y;
            }
            
            // Position robot on surface
            Vector3 robotPosition = robot.transform.position;
            robotPosition.y = surfaceTop + positionOffset;
            robot.transform.position = robotPosition;
            
            Debug.Log($"[RobotPhysicsController] Positioned robot at height: {robotPosition.y}");
            
            // Add fixed joint if requested
            if (addFixedJoint && !useKinematic)
            {
                AddFixedJointToSurface();
            }
        }
        
        void AddFixedJointToSurface()
        {
            if (workSurface == null) return;
            
            // Get or add Rigidbody to work surface
            Rigidbody surfaceRb = workSurface.GetComponent<Rigidbody>();
            if (surfaceRb == null)
            {
                surfaceRb = workSurface.AddComponent<Rigidbody>();
                surfaceRb.isKinematic = true;
            }
            
            // Add fixed joint to robot base
            if (robotRigidbodies.Count > 0)
            {
                Rigidbody robotBase = robotRigidbodies[0];
                fixedJoint = robotBase.gameObject.AddComponent<FixedJoint>();
                fixedJoint.connectedBody = surfaceRb;
                Debug.Log("[RobotPhysicsController] Added fixed joint to surface");
            }
        }
        
        void FixedUpdate()
        {
            // Maintain position if needed
            if (maintainPosition && robot != null && isConfigured)
            {
                // Check if robot has moved significantly
                float distance = Vector3.Distance(robot.transform.position, initialPosition);
                if (distance > 0.1f)
                {
                    // Reset position
                    robot.transform.position = initialPosition;
                    robot.transform.rotation = initialRotation;
                    
                    // Reset velocities
                    foreach (Rigidbody rb in robotRigidbodies)
                    {
                        if (!rb.isKinematic)
                        {
                            rb.linearVelocity = Vector3.zero;
                            rb.angularVelocity = Vector3.zero;
                        }
                    }
                }
            }
        }
        
        void ApplyInitialPose()
        {
            // Check if RB10InitialPoseController exists on robot
            var poseController = robot.GetComponent<SmartTeaching.Robot.RB10InitialPoseController>();
            
            if (poseController == null)
            {
                // Try to add the component
                poseController = robot.AddComponent<SmartTeaching.Robot.RB10InitialPoseController>();
                Debug.Log("[RobotPhysicsController] Added RB10InitialPoseController to robot");
            }
            
            // Wait a frame for physics to settle before applying pose
            StartCoroutine(ApplyPoseDelayed(poseController));
        }
        
        System.Collections.IEnumerator ApplyPoseDelayed(SmartTeaching.Robot.RB10InitialPoseController poseController)
        {
            yield return new WaitForFixedUpdate();
            yield return new WaitForSeconds(0.5f); // Give physics time to stabilize
            
            if (poseController != null)
            {
                poseController.InitializeRobotPose();
                Debug.Log("[RobotPhysicsController] Initial pose applied");
            }
        }
        
        void OnGUI()
        {
            if (!isConfigured) return;
            
            int y = 470;
            GUI.Box(new Rect(10, y, 350, 120), "Robot Physics Controller");
            y += 25;
            
            GUI.Label(new Rect(20, y, 330, 20), 
                $"Robot: {(robot != null ? robot.name : "Not Found")}");
            y += 20;
            
            GUI.Label(new Rect(20, y, 330, 20), 
                $"Surface: {(workSurface != null ? workSurface.name : "Not Found")}");
            y += 20;
            
            GUI.Label(new Rect(20, y, 330, 20), 
                $"Rigidbodies: {rigidBodiesFound}, Colliders: {collidersFound}");
            y += 20;
            
            GUI.Label(new Rect(20, y, 330, 20), 
                $"Physics: {(useKinematic ? "Kinematic" : "Dynamic")}, Gravity: {!disableGravity}");
        }
        
        // Public methods for runtime control
        public void EnableGravity()
        {
            disableGravity = false;
            foreach (Rigidbody rb in robotRigidbodies)
            {
                rb.useGravity = true;
            }
        }
        
        public void DisableGravity()
        {
            disableGravity = true;
            foreach (Rigidbody rb in robotRigidbodies)
            {
                rb.useGravity = false;
            }
        }
        
        public void SetKinematic(bool kinematic)
        {
            useKinematic = kinematic;
            foreach (Rigidbody rb in robotRigidbodies)
            {
                rb.isKinematic = kinematic;
            }
        }
        
        public void ResetPosition()
        {
            if (robot != null)
            {
                robot.transform.position = initialPosition;
                robot.transform.rotation = initialRotation;
            }
        }
    }
}