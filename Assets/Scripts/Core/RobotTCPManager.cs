using UnityEngine;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Manages the Tool Center Point (TCP) for the rb10_1300e robot
    /// Creates and maintains TCP reference point for point cloud attachment
    /// </summary>
    public class RobotTCPManager : MonoBehaviour
    {
        [Header("Robot Configuration")]
        [SerializeField] private string robotName = "rb10_1300e";
        [SerializeField] private GameObject robotObject;
        [SerializeField] private Transform link6Transform;
        [SerializeField] private Transform tcpTransform;
        
        [Header("TCP Settings")]
        [SerializeField] private Vector3 tcpOffset = new Vector3(0, 0, 0.15f);  // Offset from link6 to TCP
        [SerializeField] private Vector3 tcpRotation = Vector3.zero;
        [SerializeField] private bool createTCPIfMissing = true;
        [SerializeField] private bool showTCPGizmo = true;
        [SerializeField] private Color tcpGizmoColor = Color.yellow;
        [SerializeField] private float tcpGizmoSize = 0.05f;
        
        [Header("Status")]
        [SerializeField] private bool tcpFound = false;
        [SerializeField] private bool tcpCreated = false;
        
        void Awake()
        {
            FindRobotComponents();
            EnsureTCPExists();
        }
        
        void Start()
        {
            Debug.Log("[RobotTCPManager] Initializing TCP manager...");
            
            if (robotObject == null)
            {
                FindRobotComponents();
            }
            
            if (tcpTransform == null && createTCPIfMissing)
            {
                CreateTCP();
            }
            
            if (tcpTransform != null)
            {
                Debug.Log($"[RobotTCPManager] TCP ready at: {GetPath(tcpTransform)}");
            }
        }
        
        void FindRobotComponents()
        {
            // Find robot object
            if (robotObject == null)
            {
                robotObject = GameObject.Find(robotName);
                if (robotObject == null)
                {
                    robotObject = GameObject.Find("rb10_1300e");
                    if (robotObject == null)
                        robotObject = GameObject.Find("rb10-1300e");
                    if (robotObject == null)
                        robotObject = GameObject.Find("RB10_1300E");
                }
            }
            
            if (robotObject != null)
            {
                Debug.Log($"[RobotTCPManager] Found robot: {robotObject.name}");
                
                // Find link6
                Transform[] allTransforms = robotObject.GetComponentsInChildren<Transform>();
                foreach (Transform t in allTransforms)
                {
                    if (t.name.ToLower().Contains("link6") || 
                        t.name.ToLower().Contains("link_6"))
                    {
                        link6Transform = t;
                        Debug.Log($"[RobotTCPManager] Found link6: {t.name}");
                        break;
                    }
                }
                
                // Find existing TCP
                foreach (Transform t in allTransforms)
                {
                    if (t.name.ToLower() == "tcp" || 
                        t.name.ToLower().Contains("tool_center_point"))
                    {
                        tcpTransform = t;
                        tcpFound = true;
                        Debug.Log($"[RobotTCPManager] Found existing TCP: {t.name}");
                        break;
                    }
                }
            }
            else
            {
                Debug.LogWarning($"[RobotTCPManager] Robot '{robotName}' not found!");
            }
        }
        
        void EnsureTCPExists()
        {
            if (tcpTransform == null && link6Transform != null && createTCPIfMissing)
            {
                CreateTCP();
            }
        }
        
        void CreateTCP()
        {
            if (link6Transform == null)
            {
                Debug.LogError("[RobotTCPManager] Cannot create TCP - link6 not found!");
                return;
            }
            
            // Create TCP GameObject as child of link6
            GameObject tcpObject = new GameObject("tcp");
            tcpObject.transform.SetParent(link6Transform);
            tcpObject.transform.localPosition = tcpOffset;
            tcpObject.transform.localEulerAngles = tcpRotation;
            
            tcpTransform = tcpObject.transform;
            tcpCreated = true;
            
            Debug.Log($"[RobotTCPManager] Created TCP at link6 + offset({tcpOffset})");
            
            // Add a visual marker component (optional)
            if (showTCPGizmo)
            {
                AddTCPVisualMarker(tcpObject);
            }
        }
        
        void AddTCPVisualMarker(GameObject tcpObject)
        {
            // Add a small sphere as visual indicator
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = "TCP_Marker";
            marker.transform.SetParent(tcpObject.transform);
            marker.transform.localPosition = Vector3.zero;
            marker.transform.localScale = Vector3.one * tcpGizmoSize;
            
            // Configure marker appearance
            MeshRenderer renderer = marker.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.material.color = tcpGizmoColor;
                
                // Try to make it unlit
                Shader unlitShader = Shader.Find("Unlit/Color");
                if (unlitShader != null)
                {
                    renderer.material.shader = unlitShader;
                }
            }
            
            // Remove collider to prevent interference
            Collider collider = marker.GetComponent<Collider>();
            if (collider != null)
            {
                Destroy(collider);
            }
            
            Debug.Log("[RobotTCPManager] Added visual TCP marker");
        }
        
        string GetPath(Transform transform)
        {
            string path = transform.name;
            while (transform.parent != null)
            {
                transform = transform.parent;
                path = transform.name + "/" + path;
            }
            return path;
        }
        
        void OnDrawGizmos()
        {
            if (!showTCPGizmo || tcpTransform == null) return;
            
            // Draw TCP position
            Gizmos.color = tcpGizmoColor;
            Gizmos.DrawWireSphere(tcpTransform.position, tcpGizmoSize);
            
            // Draw axes
            Gizmos.color = Color.red;
            Gizmos.DrawRay(tcpTransform.position, tcpTransform.right * tcpGizmoSize * 2);
            Gizmos.color = Color.green;
            Gizmos.DrawRay(tcpTransform.position, tcpTransform.up * tcpGizmoSize * 2);
            Gizmos.color = Color.blue;
            Gizmos.DrawRay(tcpTransform.position, tcpTransform.forward * tcpGizmoSize * 2);
        }
        
        void OnGUI()
        {
            if (tcpTransform == null) return;
            
            int y = 600;
            GUI.Box(new Rect(10, y, 350, 80), "Robot TCP Manager");
            y += 25;
            
            GUI.Label(new Rect(20, y, 330, 20), 
                $"TCP Status: {(tcpFound ? "Found" : (tcpCreated ? "Created" : "Missing"))}");
            y += 20;
            
            GUI.Label(new Rect(20, y, 330, 20), 
                $"TCP Path: {(tcpTransform != null ? tcpTransform.name : "None")}");
        }
        
        // Public methods
        public Transform GetTCP()
        {
            return tcpTransform;
        }
        
        public bool IsTCPReady()
        {
            return tcpTransform != null;
        }
        
        public void SetTCPOffset(Vector3 offset)
        {
            tcpOffset = offset;
            if (tcpTransform != null && link6Transform != null)
            {
                tcpTransform.localPosition = tcpOffset;
            }
        }
    }
}