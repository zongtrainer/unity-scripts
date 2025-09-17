using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using RosMessageTypes.Sensor;
using System.Collections;
using System.Collections.Generic;
using System;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Attaches point cloud visualization to robot's link6
    /// This allows the point cloud to move with the robot's end effector
    /// </summary>
    public class RobotPointCloudAttacher : MonoBehaviour
    {
        [Header("Robot Configuration")]
        [SerializeField] private string robotName = "rb10_1300e";
        [SerializeField] private string targetLinkName = "tcp";  // Changed from link6 to tcp
        [SerializeField] private GameObject robotObject;
        [SerializeField] private Transform targetLink;
        
        [Header("PointCloud Offset")]
        [SerializeField] private Vector3 pointCloudOffset = new Vector3(0, 0.1f, 0.1f);
        [SerializeField] private Vector3 pointCloudRotation = new Vector3(0, 0, 0);
        [SerializeField] private float pointCloudScale = 1f;
        
        [Header("ROS Settings")]
        [SerializeField] private string rosHost = "127.0.0.1";
        [SerializeField] private int rosPort = 10000;
        [SerializeField] private string pointCloudTopic = "/camera/depth/color/points";
        
        [Header("Visualization")]
        [SerializeField] private GameObject pointCloudVisualizerPrefab;
        [SerializeField] private bool useParticleSystem = true;
        [SerializeField] private int maxPoints = 50000;
        [SerializeField] private int decimation = 3;
        [SerializeField] private float pointSize = 0.003f;
        
        [Header("Status")]
        [SerializeField] private bool isAttached = false;
        [SerializeField] private bool rosConnected = false;
        [SerializeField] private int pointsReceived = 0;
        
        private GameObject pointCloudContainer;
        private ROSConnection ros;
        private new ParticleSystem particleSystem;  // 'new' keyword to hide inherited member
        private ParticleSystem.Particle[] particles;
        
        void Start()
        {
            Debug.Log("[RobotPointCloudAttacher] Initializing...");
            
            // Find robot and link6
            FindRobotAndLink();
            
            // Create point cloud container attached to TCP
            if (targetLink != null)
            {
                CreatePointCloudContainer();
                SetupVisualization();
                StartCoroutine(ConnectToROS());
            }
            else
            {
                Debug.LogError($"[RobotPointCloudAttacher] Could not find TCP or target link: {targetLinkName}");
            }
        }
        
        void FindRobotAndLink()
        {
            // Try to find robot object if not assigned
            if (robotObject == null)
            {
                robotObject = GameObject.Find(robotName);
                if (robotObject == null)
                {
                    // Try variations
                    robotObject = GameObject.Find("rb10_1300e");
                    if (robotObject == null)
                        robotObject = GameObject.Find("rb10-1300e");
                    if (robotObject == null)
                        robotObject = GameObject.Find("RB10_1300E");
                }
            }
            
            if (robotObject != null)
            {
                Debug.Log($"[RobotPointCloudAttacher] Found robot: {robotObject.name}");
                
                // Find TCP (Tool Center Point) in the robot hierarchy
                Transform[] allTransforms = robotObject.GetComponentsInChildren<Transform>();
                foreach (Transform t in allTransforms)
                {
                    // First, try to find TCP specifically
                    if (t.name.ToLower().Contains("tcp") || 
                        t.name.ToLower().Contains("tool_center_point") ||
                        t.name.ToLower().Contains("tool_centre_point") ||
                        t.name.ToLower().Contains("end_effector") ||
                        t.name.ToLower().Contains("endeffector"))
                    {
                        targetLink = t;
                        Debug.Log($"[RobotPointCloudAttacher] Found TCP: {t.name} at path: {GetPath(t)}");
                        break;
                    }
                }
                
                // If TCP not found, try to find link6 as fallback
                if (targetLink == null)
                {
                    foreach (Transform t in allTransforms)
                    {
                        if (t.name.ToLower().Contains("link6") || 
                            t.name.ToLower().Contains("link_6"))
                        {
                            targetLink = t;
                            Debug.Log($"[RobotPointCloudAttacher] TCP not found, using link6: {t.name} at path: {GetPath(t)}");
                            break;
                        }
                    }
                }
                
                // If still not found, try to find by exact path
                if (targetLink == null)
                {
                    // Try to find TCP first
                    targetLink = robotObject.transform.Find("base_link/link1/link2/link3/link4/link5/link6/tcp");
                    if (targetLink == null)
                    {
                        targetLink = robotObject.transform.Find("tcp");
                    }
                    if (targetLink == null)
                    {
                        // Fall back to link6 if TCP not found
                        targetLink = robotObject.transform.Find("base_link/link1/link2/link3/link4/link5/link6");
                    }
                    if (targetLink == null)
                    {
                        targetLink = robotObject.transform.Find("link6");
                    }
                }
            }
            else
            {
                Debug.LogWarning($"[RobotPointCloudAttacher] Robot '{robotName}' not found!");
            }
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
        
        void CreatePointCloudContainer()
        {
            // Create container as child of TCP (or link6 if TCP not found)
            pointCloudContainer = new GameObject("PointCloudOnTCP");
            pointCloudContainer.transform.SetParent(targetLink);
            pointCloudContainer.transform.localPosition = pointCloudOffset;
            pointCloudContainer.transform.localEulerAngles = pointCloudRotation;
            pointCloudContainer.transform.localScale = Vector3.one * pointCloudScale;
            
            isAttached = true;
            Debug.Log($"[RobotPointCloudAttacher] PointCloud container attached to {targetLink.name} (TCP or end-effector)");
        }
        
        void SetupVisualization()
        {
            if (useParticleSystem)
            {
                // Create particle system for point cloud
                GameObject psObj = new GameObject("PointCloudParticles");
                psObj.transform.SetParent(pointCloudContainer.transform);
                psObj.transform.localPosition = Vector3.zero;
                
                particleSystem = psObj.AddComponent<ParticleSystem>();
                
                // Configure particle system
                var main = particleSystem.main;
                main.startLifetime = Mathf.Infinity;
                main.startSpeed = 0;
                main.maxParticles = maxPoints;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.playOnAwake = false;
                main.loop = false;
                main.startSize = pointSize;
                
                // Disable emission and shape
                var emission = particleSystem.emission;
                emission.enabled = false;
                
                var shape = particleSystem.shape;
                shape.enabled = false;
                
                // Configure renderer
                var renderer = particleSystem.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.material = CreateDefaultMaterial();
                
                // Initialize particle array
                particles = new ParticleSystem.Particle[maxPoints];
                
                Debug.Log("[RobotPointCloudAttacher] Particle system visualization setup complete");
            }
        }
        
        Material CreateDefaultMaterial()
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
                shader = Shader.Find("Unlit/Color");
            
            Material mat = new Material(shader);
            mat.color = Color.cyan;
            return mat;
        }
        
        IEnumerator ConnectToROS()
        {
            yield return new WaitForSeconds(0.5f);
            
            Debug.Log($"[RobotPointCloudAttacher] Connecting to ROS at {rosHost}:{rosPort}");
            
            ros = ROSConnection.GetOrCreateInstance();
            ros.RosIPAddress = rosHost;
            ros.RosPort = rosPort;
            ros.Connect();
            
            yield return new WaitForSeconds(1f);
            
            if (ros.HasConnectionThread)
            {
                rosConnected = true;
                Debug.Log("[RobotPointCloudAttacher] Connected to ROS");
                
                // Subscribe to point cloud topic
                ros.Subscribe<PointCloud2Msg>(pointCloudTopic, OnPointCloudReceived);
                Debug.Log($"[RobotPointCloudAttacher] Subscribed to {pointCloudTopic}");
            }
            else
            {
                Debug.LogWarning("[RobotPointCloudAttacher] Failed to connect to ROS, retrying...");
                yield return new WaitForSeconds(3f);
                StartCoroutine(ConnectToROS());
            }
        }
        
        void OnPointCloudReceived(PointCloud2Msg message)
        {
            if (!isAttached || particleSystem == null) return;
            
            try
            {
                // Parse field offsets
                int xOffset = -1, yOffset = -1, zOffset = -1, rgbOffset = -1;
                foreach (var field in message.fields)
                {
                    if (field.name == "x") xOffset = (int)field.offset;
                    else if (field.name == "y") yOffset = (int)field.offset;
                    else if (field.name == "z") zOffset = (int)field.offset;
                    else if (field.name == "rgb") rgbOffset = (int)field.offset;
                }
                
                if (xOffset == -1 || yOffset == -1 || zOffset == -1) return;
                
                // Process points
                int pointStep = (int)message.point_step;
                int totalPoints = message.height == 1 ? (int)message.width : (int)(message.width * message.height);
                byte[] data = message.data;
                
                pointsReceived = totalPoints;
                int particleIndex = 0;
                
                for (int i = 0; i < totalPoints && particleIndex < maxPoints; i += decimation)
                {
                    int offset = i * pointStep;
                    if (offset + pointStep > data.Length) break;
                    
                    // Read position
                    float x = BitConverter.ToSingle(data, offset + xOffset);
                    float y = BitConverter.ToSingle(data, offset + yOffset);
                    float z = BitConverter.ToSingle(data, offset + zOffset);
                    
                    // Validate point
                    if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z)) continue;
                    if (float.IsInfinity(x) || float.IsInfinity(y) || float.IsInfinity(z)) continue;
                    if (Math.Abs(x) > 10 || Math.Abs(y) > 10 || Math.Abs(z) > 10) continue;
                    if (x == 0 && y == 0 && z == 0) continue;
                    
                    // Convert from ROS to Unity coordinates
                    particles[particleIndex].position = new Vector3(x, -y, z);
                    
                    // Set color
                    if (rgbOffset != -1)
                    {
                        float rgbFloat = BitConverter.ToSingle(data, offset + rgbOffset);
                        uint rgb = BitConverter.ToUInt32(BitConverter.GetBytes(rgbFloat), 0);
                        
                        byte r = (byte)((rgb >> 16) & 0xFF);
                        byte g = (byte)((rgb >> 8) & 0xFF);
                        byte b = (byte)(rgb & 0xFF);
                        
                        particles[particleIndex].startColor = new Color32(r, g, b, 255);
                    }
                    else
                    {
                        // Default color based on depth
                        float depth = z;
                        float normalizedDepth = Mathf.Clamp01(depth / 5f);
                        particles[particleIndex].startColor = Color.Lerp(Color.red, Color.blue, normalizedDepth);
                    }
                    
                    particles[particleIndex].startSize = pointSize;
                    particles[particleIndex].remainingLifetime = Mathf.Infinity;
                    
                    particleIndex++;
                }
                
                // Update particle system
                particleSystem.SetParticles(particles, particleIndex);
            }
            catch (Exception e)
            {
                Debug.LogError($"[RobotPointCloudAttacher] Error processing point cloud: {e.Message}");
            }
        }
        
        void OnGUI()
        {
            if (!isAttached) return;
            
            int y = 350;
            GUI.Box(new Rect(10, y, 350, 100), "Robot PointCloud Attacher");
            y += 25;
            
            GUI.Label(new Rect(20, y, 330, 20), 
                $"Attached to: {(targetLink != null ? targetLink.name : "None")}");
            y += 20;
            
            GUI.Label(new Rect(20, y, 330, 20), 
                $"ROS: {(rosConnected ? "Connected" : "Disconnected")}");
            y += 20;
            
            GUI.Label(new Rect(20, y, 330, 20), 
                $"Points: {pointsReceived:N0}");
        }
        
        void OnDestroy()
        {
            if (ros != null && rosConnected)
            {
                ros.Unsubscribe(pointCloudTopic);
            }
        }
    }
}