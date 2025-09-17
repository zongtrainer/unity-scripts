using UnityEngine;
using SmartTeaching.Communication;
using RosMessageTypes.Sensor;
using RosMessageTypes.Geometry;
using RosMessageTypes.Nav;
using RosMessageTypes.Std;
using System.Collections.Generic;

namespace SmartTeaching.Examples
{
    /// <summary>
    /// Example script showing how to use ROS2SubscriptionManager
    /// This demonstrates subscribing to various ROS2 topics from the smart1 Docker container
    /// </summary>
    public class ROS2SubscriptionExample : MonoBehaviour
    {
        [Header("Visualization")]
        [SerializeField] private GameObject robotModel;
        [SerializeField] private GameObject pointCloudContainer;
        [SerializeField] private LineRenderer pathRenderer;
        [SerializeField] private Material pointCloudMaterial;
        
        [Header("Settings")]
        [SerializeField] private bool visualizePointCloud = true;
        [SerializeField] private bool visualizeRobotPose = true;
        [SerializeField] private bool visualizePath = true;
        [SerializeField] private int maxPointsToRender = 10000;
        
        [Header("Status")]
        [SerializeField] private int pointCloudMessagesReceived = 0;
        [SerializeField] private int poseMessagesReceived = 0;
        [SerializeField] private int pathMessagesReceived = 0;
        [SerializeField] private string lastStatusMessage = "";
        
        private ROS2SubscriptionManager subscriptionManager;
        private ParticleSystem pointCloudParticles;
        private ParticleSystem.Particle[] particles;
        
        private void Start()
        {
            // Get the subscription manager instance
            subscriptionManager = ROS2SubscriptionManager.Instance;
            
            // Subscribe to events
            SubscribeToEvents();
            
            // Initialize visualization components
            InitializeVisualization();
            
            // Add custom topic subscriptions if needed
            AddCustomSubscriptions();
            
            Debug.Log("[ROS2SubscriptionExample] Initialized and ready to receive ROS2 messages");
        }
        
        private void SubscribeToEvents()
        {
            // Subscribe to point cloud messages
            subscriptionManager.OnPointCloudReceived += HandlePointCloud;
            
            // Subscribe to pose messages
            subscriptionManager.OnPoseReceived += HandlePose;
            
            // Subscribe to path messages
            subscriptionManager.OnPathReceived += HandlePath;
            
            // Subscribe to odometry messages
            subscriptionManager.OnOdometryReceived += HandleOdometry;
            
            // Subscribe to laser scan messages
            subscriptionManager.OnLaserScanReceived += HandleLaserScan;
            
            // Subscribe to string messages (status)
            subscriptionManager.OnStringReceived += HandleStringMessage;
            
            Debug.Log("[ROS2SubscriptionExample] Subscribed to ROS2 message events");
        }
        
        private void AddCustomSubscriptions()
        {
            // Example: Add custom topic subscriptions
            // These should match the topics published by your smart1 Docker container
            
            // Robot arm joint states
            subscriptionManager.SubscribeToString("/robot/joint_states");
            
            // Custom sensor data
            subscriptionManager.SubscribeToPointCloud("/custom/sensor/points");
            
            // Robot commands feedback
            subscriptionManager.SubscribeToString("/robot/command_feedback");
        }
        
        private void InitializeVisualization()
        {
            // Initialize point cloud visualization
            if (pointCloudContainer == null)
            {
                pointCloudContainer = new GameObject("PointCloudVisualization");
            }
            
            // Create particle system for point cloud
            GameObject particleGO = new GameObject("PointCloudParticles");
            particleGO.transform.SetParent(pointCloudContainer.transform);
            pointCloudParticles = particleGO.AddComponent<ParticleSystem>();
            
            var main = pointCloudParticles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = maxPointsToRender;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = Mathf.Infinity;
            
            var emission = pointCloudParticles.emission;
            emission.enabled = false;
            
            var shape = pointCloudParticles.shape;
            shape.enabled = false;
            
            var renderer = pointCloudParticles.GetComponent<ParticleSystemRenderer>();
            renderer.material = pointCloudMaterial ?? CreateDefaultPointMaterial();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            
            particles = new ParticleSystem.Particle[maxPointsToRender];
            
            // Initialize path renderer
            if (pathRenderer == null)
            {
                GameObject pathGO = new GameObject("PathRenderer");
                pathRenderer = pathGO.AddComponent<LineRenderer>();
                pathRenderer.startWidth = 0.05f;
                pathRenderer.endWidth = 0.05f;
                pathRenderer.material = new Material(Shader.Find("Sprites/Default"));
                pathRenderer.startColor = Color.green;
                pathRenderer.endColor = Color.yellow;
            }
        }
        
        private Material CreateDefaultPointMaterial()
        {
            Material mat = new Material(Shader.Find("Sprites/Default"));
            mat.color = Color.cyan;
            return mat;
        }
        
        #region Message Handlers
        
        private void HandlePointCloud(PointCloud2Msg msg)
        {
            pointCloudMessagesReceived++;
            
            if (!visualizePointCloud) return;
            
            // Parse and visualize point cloud
            List<Vector3> points = ParsePointCloud(msg);
            UpdatePointCloudVisualization(points);
            
            Debug.Log($"[ROS2SubscriptionExample] Received PointCloud2 with {points.Count} points");
        }
        
        private void HandlePose(PoseStampedMsg msg)
        {
            poseMessagesReceived++;
            
            if (!visualizeRobotPose || robotModel == null) return;
            
            // Convert ROS pose to Unity pose
            Vector3 position = ROS2SubscriptionManager.ROSToUnity(
                new Vector3((float)msg.pose.position.x, 
                           (float)msg.pose.position.y, 
                           (float)msg.pose.position.z));
            
            Quaternion rotation = ROS2SubscriptionManager.ROSToUnity(
                new Quaternion((float)msg.pose.orientation.x,
                              (float)msg.pose.orientation.y,
                              (float)msg.pose.orientation.z,
                              (float)msg.pose.orientation.w));
            
            // Update robot model position
            robotModel.transform.position = position;
            robotModel.transform.rotation = rotation;
            
            Debug.Log($"[ROS2SubscriptionExample] Updated robot pose: {position}");
        }
        
        private void HandlePath(PathMsg msg)
        {
            pathMessagesReceived++;
            
            if (!visualizePath || pathRenderer == null) return;
            
            // Convert path to Unity coordinates
            Vector3[] pathPoints = new Vector3[msg.poses.Length];
            for (int i = 0; i < msg.poses.Length; i++)
            {
                pathPoints[i] = ROS2SubscriptionManager.ROSToUnity(
                    new Vector3((float)msg.poses[i].pose.position.x,
                               (float)msg.poses[i].pose.position.y,
                               (float)msg.poses[i].pose.position.z));
            }
            
            // Update line renderer
            pathRenderer.positionCount = pathPoints.Length;
            pathRenderer.SetPositions(pathPoints);
            
            Debug.Log($"[ROS2SubscriptionExample] Received path with {pathPoints.Length} waypoints");
        }
        
        private void HandleOdometry(OdometryMsg msg)
        {
            // Extract position and velocity information
            Vector3 position = ROS2SubscriptionManager.ROSToUnity(
                new Vector3((float)msg.pose.pose.position.x,
                           (float)msg.pose.pose.position.y,
                           (float)msg.pose.pose.position.z));
            
            Vector3 linearVelocity = ROS2SubscriptionManager.ROSToUnity(
                new Vector3((float)msg.twist.twist.linear.x,
                           (float)msg.twist.twist.linear.y,
                           (float)msg.twist.twist.linear.z));
            
            // Use odometry data as needed
            Debug.Log($"[ROS2SubscriptionExample] Odometry - Pos: {position}, Vel: {linearVelocity.magnitude:F2} m/s");
        }
        
        private void HandleLaserScan(LaserScanMsg msg)
        {
            // Process laser scan data
            int numPoints = msg.ranges.Length;
            float angleMin = msg.angle_min;
            float angleIncrement = msg.angle_increment;
            
            List<Vector3> scanPoints = new List<Vector3>();
            for (int i = 0; i < numPoints; i++)
            {
                float range = msg.ranges[i];
                if (range > msg.range_min && range < msg.range_max)
                {
                    float angle = angleMin + i * angleIncrement;
                    float x = range * Mathf.Cos(angle);
                    float y = range * Mathf.Sin(angle);
                    scanPoints.Add(ROS2SubscriptionManager.ROSToUnity(new Vector3(x, y, 0)));
                }
            }
            
            Debug.Log($"[ROS2SubscriptionExample] Laser scan with {scanPoints.Count} valid points");
        }
        
        private void HandleStringMessage(StringMsg msg)
        {
            lastStatusMessage = msg.data;
            Debug.Log($"[ROS2SubscriptionExample] Status message: {msg.data}");
        }
        
        #endregion
        
        #region Helper Methods
        
        private List<Vector3> ParsePointCloud(PointCloud2Msg msg)
        {
            List<Vector3> points = new List<Vector3>();
            
            // Find field offsets
            int xOffset = -1, yOffset = -1, zOffset = -1;
            foreach (var field in msg.fields)
            {
                if (field.name == "x") xOffset = (int)field.offset;
                else if (field.name == "y") yOffset = (int)field.offset;
                else if (field.name == "z") zOffset = (int)field.offset;
            }
            
            if (xOffset == -1 || yOffset == -1 || zOffset == -1)
            {
                Debug.LogWarning("[ROS2SubscriptionExample] Point cloud missing x, y, or z fields");
                return points;
            }
            
            // Parse points
            int pointStep = (int)msg.point_step;
            int numPoints = (int)(msg.width * msg.height);
            
            for (int i = 0; i < numPoints && points.Count < maxPointsToRender; i++)
            {
                int offset = i * pointStep;
                if (offset + pointStep > msg.data.Length) break;
                
                float x = System.BitConverter.ToSingle(msg.data, offset + xOffset);
                float y = System.BitConverter.ToSingle(msg.data, offset + yOffset);
                float z = System.BitConverter.ToSingle(msg.data, offset + zOffset);
                
                // Skip invalid points
                if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z)) continue;
                if (float.IsInfinity(x) || float.IsInfinity(y) || float.IsInfinity(z)) continue;
                
                // Convert to Unity coordinates
                Vector3 point = ROS2SubscriptionManager.ROSToUnity(new Vector3(x, y, z));
                points.Add(point);
            }
            
            return points;
        }
        
        private void UpdatePointCloudVisualization(List<Vector3> points)
        {
            if (pointCloudParticles == null || points.Count == 0) return;
            
            int particleCount = Mathf.Min(points.Count, maxPointsToRender);
            
            for (int i = 0; i < particleCount; i++)
            {
                particles[i].position = points[i];
                particles[i].startColor = GetColorFromHeight(points[i].y);
                particles[i].startSize = 0.01f;
                particles[i].remainingLifetime = 1000f;
            }
            
            pointCloudParticles.SetParticles(particles, particleCount);
        }
        
        private Color GetColorFromHeight(float height)
        {
            // Create a height-based color gradient
            float normalizedHeight = Mathf.Clamp01((height + 1f) / 3f);
            return Color.Lerp(Color.blue, Color.red, normalizedHeight);
        }
        
        #endregion
        
        private void OnDestroy()
        {
            // Unsubscribe from events
            if (subscriptionManager != null)
            {
                subscriptionManager.OnPointCloudReceived -= HandlePointCloud;
                subscriptionManager.OnPoseReceived -= HandlePose;
                subscriptionManager.OnPathReceived -= HandlePath;
                subscriptionManager.OnOdometryReceived -= HandleOdometry;
                subscriptionManager.OnLaserScanReceived -= HandleLaserScan;
                subscriptionManager.OnStringReceived -= HandleStringMessage;
            }
        }
        
        private void OnGUI()
        {
            int y = 400;
            int lineHeight = 20;
            
            GUI.Box(new Rect(10, y, 350, 120), "ROS2 Subscription Example");
            y += 25;
            
            GUI.Label(new Rect(20, y, 330, lineHeight), 
                $"PointCloud Messages: {pointCloudMessagesReceived}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, 330, lineHeight), 
                $"Pose Messages: {poseMessagesReceived}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, 330, lineHeight), 
                $"Path Messages: {pathMessagesReceived}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, 330, lineHeight), 
                $"Last Status: {lastStatusMessage}");
        }
    }
}