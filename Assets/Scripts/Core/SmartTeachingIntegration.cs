using System.Collections;
using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using Unity.Robotics.ROSTCPConnector.MessageGeneration;
using PointCloud2Msg = Unity.Robotics.ROSTCPConnector.MessageGeneration.PointCloud2Msg;
using ImageMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.ImageMsg;
using JointStateMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.JointStateMsg;
using JointTrajectoryMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.JointTrajectoryMsg;
using JointTrajectoryPointMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.JointTrajectoryPointMsg;
using DurationMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.DurationMsg;
using StringMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.StringMsg;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Main integration script for Smart Teaching System
    /// Handles communication between Unity and ROS2
    /// </summary>
    public class SmartTeachingIntegration : MonoBehaviour
    {
        [Header("ROS Connection Settings")]
        [SerializeField] private string rosIP = "127.0.0.1";
        [SerializeField] private int rosPort = 10000;
        
        [Header("Topic Names")]
        [SerializeField] private string pointCloudTopic = "/camera/depth/color/points";
        [SerializeField] private string rgbImageTopic = "/camera/color/image_raw";
        [SerializeField] private string depthImageTopic = "/camera/depth/image_rect_raw";
        [SerializeField] private string jointStateTopic = "/rb10_1300/joint_states";
        [SerializeField] private string robotCommandTopic = "/rb10_1300/commanded_trajectory";
        [SerializeField] private string statusTopic = "/unity_bridge/status";
        
        [Header("Visualization")]
        [SerializeField] private GameObject pointCloudPrefab;
        [SerializeField] private Material pointCloudMaterial;
        [SerializeField] private float pointSize = 0.02f;
        [SerializeField] private int maxPoints = 100000;
        
        [Header("Status")]
        [SerializeField] private bool isConnected = false;
        [SerializeField] private int pointCloudCount = 0;
        [SerializeField] private int jointStateCount = 0;
        [SerializeField] private float lastMessageTime = 0f;
        
        private ROSConnection ros;
        private GameObject pointCloudObject;
        private new ParticleSystem particleSystem;
        private ParticleSystem.Particle[] particles;
        
        void Start()
        {
            InitializeROSConnection();
            SetupVisualization();
            StartCoroutine(StatusPublisher());
        }
        
        void InitializeROSConnection()
        {
            // Get or create ROS connection instance
            ros = ROSConnection.GetOrCreateInstance();
            ros.RosIPAddress = rosIP;
            ros.RosPort = rosPort;
            
            Debug.Log($"[SmartTeaching] Initializing ROS connection to {rosIP}:{rosPort}");
            
            // Subscribe to topics
            SubscribeToTopics();
        }
        
        void SubscribeToTopics()
        {
            // Point Cloud subscription
            ros.Subscribe<PointCloud2Msg>(pointCloudTopic, OnPointCloudReceived);
            
            // RGB Image subscription
            ros.Subscribe<ImageMsg>(rgbImageTopic, OnRGBImageReceived);
            
            // Depth Image subscription
            ros.Subscribe<ImageMsg>(depthImageTopic, OnDepthImageReceived);
            
            // Joint State subscription
            ros.Subscribe<JointStateMsg>(jointStateTopic, OnJointStateReceived);
            
            Debug.Log("[SmartTeaching] Subscribed to all ROS topics");
        }
        
        void SetupVisualization()
        {
            // Create point cloud visualization object
            if (pointCloudPrefab != null)
            {
                pointCloudObject = Instantiate(pointCloudPrefab);
            }
            else
            {
                pointCloudObject = new GameObject("PointCloud");
                particleSystem = pointCloudObject.AddComponent<ParticleSystem>();
                ConfigureParticleSystem();
            }
            
            particles = new ParticleSystem.Particle[maxPoints];
        }
        
        void ConfigureParticleSystem()
        {
            if (particleSystem != null)
            {
                var main = particleSystem.main;
                main.startSize = pointSize;
                main.startLifetime = Mathf.Infinity;
                main.maxParticles = maxPoints;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                
                var emission = particleSystem.emission;
                emission.enabled = false;
                
                var shape = particleSystem.shape;
                shape.enabled = false;
                
                var renderer = particleSystem.GetComponent<ParticleSystemRenderer>();
                if (pointCloudMaterial != null)
                {
                    renderer.material = pointCloudMaterial;
                }
            }
        }
        
        void OnPointCloudReceived(PointCloud2Msg msg)
        {
            isConnected = true;
            lastMessageTime = Time.time;
            pointCloudCount++;
            
            // Process point cloud data
            int numPoints = (int)(msg.width * msg.height);
            Debug.Log($"[SmartTeaching] Received PointCloud2: {numPoints} points, Frame {pointCloudCount}");
            
            // Update visualization
            if (particleSystem != null && numPoints > 0)
            {
                UpdatePointCloudVisualization(msg);
            }
        }
        
        void UpdatePointCloudVisualization(PointCloud2Msg msg)
        {
            // This is a simplified visualization
            // In production, you would parse the actual point cloud data
            int numPoints = Mathf.Min((int)(msg.width * msg.height), maxPoints);
            
            for (int i = 0; i < numPoints; i++)
            {
                // Generate random points for demonstration
                // Replace with actual point cloud parsing
                particles[i].position = new Vector3(
                    Random.Range(-5f, 5f),
                    Random.Range(0f, 3f),
                    Random.Range(-5f, 5f)
                );
                particles[i].startColor = Color.white;
                particles[i].startSize = pointSize;
            }
            
            particleSystem.SetParticles(particles, numPoints);
        }
        
        void OnRGBImageReceived(ImageMsg msg)
        {
            Debug.Log($"[SmartTeaching] Received RGB image: {msg.width}x{msg.height}");
        }
        
        void OnDepthImageReceived(ImageMsg msg)
        {
            Debug.Log($"[SmartTeaching] Received depth image: {msg.width}x{msg.height}");
        }
        
        void OnJointStateReceived(JointStateMsg msg)
        {
            jointStateCount++;
            
            if (msg.name != null && msg.name.Length > 0)
            {
                Debug.Log($"[SmartTeaching] Received joint states: {msg.name.Length} joints");
                
                // Display joint positions
                for (int i = 0; i < msg.name.Length && i < msg.position.Length; i++)
                {
                    Debug.Log($"  Joint {msg.name[i]}: {msg.position[i]:F3} rad");
                }
            }
        }
        
        IEnumerator StatusPublisher()
        {
            yield return new WaitForSeconds(2f);
            
            while (true)
            {
                // Publish status message
                var statusMsg = new StringMsg
                {
                    data = $"Unity running - PointClouds: {pointCloudCount}, JointStates: {jointStateCount}, Time: {Time.time:F1}s"
                };
                
                ros.Publish(statusTopic, statusMsg);
                
                yield return new WaitForSeconds(5f);
            }
        }
        
        public void SendRobotCommand(float[] jointPositions)
        {
            if (jointPositions == null || jointPositions.Length != 6)
            {
                Debug.LogWarning("[SmartTeaching] Invalid joint positions");
                return;
            }
            
            var trajectory = new JointTrajectoryMsg
            {
                joint_names = new string[] { "joint1", "joint2", "joint3", "joint4", "joint5", "joint6" },
                points = new JointTrajectoryPointMsg[]
                {
                    new JointTrajectoryPointMsg
                    {
                        positions = System.Array.ConvertAll(jointPositions, x => (double)x),
                        velocities = new double[6],
                        accelerations = new double[6],
                        effort = new double[6],
                        time_from_start = new DurationMsg { sec = 1, nanosec = 0 }
                    }
                }
            };
            
            ros.Publish(robotCommandTopic, trajectory);
            Debug.Log("[SmartTeaching] Sent robot command");
        }
        
        void OnGUI()
        {
            // Display status on screen
            int y = 10;
            int lineHeight = 25;
            
            GUI.Label(new Rect(10, y, 400, lineHeight), $"ROS Connection: {(isConnected ? "Connected" : "Disconnected")}");
            y += lineHeight;
            
            GUI.Label(new Rect(10, y, 400, lineHeight), $"ROS Address: {rosIP}:{rosPort}");
            y += lineHeight;
            
            GUI.Label(new Rect(10, y, 400, lineHeight), $"Point Clouds Received: {pointCloudCount}");
            y += lineHeight;
            
            GUI.Label(new Rect(10, y, 400, lineHeight), $"Joint States Received: {jointStateCount}");
            y += lineHeight;
            
            if (isConnected && Time.time - lastMessageTime > 5f)
            {
                GUI.Label(new Rect(10, y, 400, lineHeight), "WARNING: No messages received recently");
            }
        }
        
        void OnDestroy()
        {
            if (ros != null)
            {
                ros.Disconnect();
            }
            
            if (pointCloudObject != null)
            {
                Destroy(pointCloudObject);
            }
        }
    }
}