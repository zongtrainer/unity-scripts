using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using Unity.Robotics.ROSTCPConnector.ROSGeometry;
using RosMessageTypes.Sensor;
using RosMessageTypes.Geometry;
using RosMessageTypes.Std;
using RosMessageTypes.Nav;
using System;
using System.Collections.Generic;

namespace SmartTeaching.Communication
{
    /// <summary>
    /// Centralized ROS2 subscription manager for Unity project
    /// Handles all ROS2 topic subscriptions from smart1 Docker container
    /// </summary>
    public class ROS2SubscriptionManager : MonoBehaviour
    {
        [Header("ROS Connection Settings")]
        [SerializeField] private string rosIPAddress = "localhost";
        [SerializeField] private int rosPort = 10000;
        
        [Header("Topic Subscriptions")]
        [SerializeField] private List<TopicSubscription> activeSubscriptions = new List<TopicSubscription>();
        
        [Header("Status")]
        [SerializeField] private bool isConnected = false;
        [SerializeField] private float lastMessageTime = 0f;
        [SerializeField] private int totalMessagesReceived = 0;
        
        // Singleton instance
        private static ROS2SubscriptionManager instance;
        public static ROS2SubscriptionManager Instance
        {
            get
            {
                if (instance == null)
                {
                    #if UNITY_2023_1_OR_NEWER
                    instance = FindFirstObjectByType<ROS2SubscriptionManager>();
                    #else
                    instance = FindObjectOfType<ROS2SubscriptionManager>();
                    #endif
                    if (instance == null)
                    {
                        GameObject go = new GameObject("ROS2SubscriptionManager");
                        instance = go.AddComponent<ROS2SubscriptionManager>();
                    }
                }
                return instance;
            }
        }
        
        // ROS Connection
        private ROSConnection ros;
        
        // Events for different message types
        public event Action<PointCloud2Msg> OnPointCloudReceived;
        public event Action<CompressedImageMsg> OnCompressedImageReceived;
        public event Action<ImageMsg> OnImageReceived;
        public event Action<PoseStampedMsg> OnPoseReceived;
        public event Action<TwistMsg> OnTwistReceived;
        public event Action<OdometryMsg> OnOdometryReceived;
        public event Action<LaserScanMsg> OnLaserScanReceived;
        public event Action<OccupancyGridMsg> OnMapReceived;
        public event Action<PathMsg> OnPathReceived;
        public event Action<StringMsg> OnStringReceived;
        
        // Message processing statistics
        private Dictionary<string, int> messageCountByTopic = new Dictionary<string, int>();
        private Dictionary<string, float> lastMessageTimeByTopic = new Dictionary<string, float>();
        
        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        
        private void Start()
        {
            InitializeROSConnection();
            SetupDefaultSubscriptions();
        }
        
        private void InitializeROSConnection()
        {
            Debug.Log($"[ROS2SubscriptionManager] Initializing ROS connection to {rosIPAddress}:{rosPort}");
            
            // Get or create ROS connection instance
            ros = ROSConnection.GetOrCreateInstance();
            
            // Configure connection settings
            ros.RosIPAddress = rosIPAddress;
            ros.RosPort = rosPort;
            ros.ConnectOnStart = true;
            
            // Start connection check
            InvokeRepeating(nameof(CheckConnectionStatus), 1f, 2f);
        }
        
        private void SetupDefaultSubscriptions()
        {
            // Add default subscriptions based on common ROS2 topics
            // These can be customized based on your docker container's publishers
            
            // Point cloud topics
            SubscribeToPointCloud("/camera/depth/color/points");
            SubscribeToPointCloud("/velodyne_points");
            SubscribeToPointCloud("/livox/points");
            
            // Image topics
            SubscribeToCompressedImage("/camera/color/image_raw/compressed");
            SubscribeToCompressedImage("/camera/depth/image_rect_raw/compressedDepth");
            
            // Robot state topics
            SubscribeToPose("/robot_pose");
            SubscribeToPose("/amcl_pose");
            SubscribeToOdometry("/odom");
            
            // Navigation topics
            SubscribeToPath("/move_base/NavfnROS/plan");
            SubscribeToPath("/move_base/DWAPlannerROS/local_plan");
            SubscribeToMap("/map");
            
            // Sensor topics
            SubscribeToLaserScan("/scan");
            
            // Command topics
            SubscribeToTwist("/cmd_vel");
            
            // Status topics
            SubscribeToString("/system_status");
        }
        
        #region Subscription Methods
        
        public void SubscribeToPointCloud(string topicName)
        {
            if (string.IsNullOrEmpty(topicName)) return;
            
            try
            {
                ros.Subscribe<PointCloud2Msg>(topicName, (msg) =>
                {
                    ProcessMessage(topicName, "PointCloud2");
                    OnPointCloudReceived?.Invoke(msg);
                });
                
                AddSubscription(topicName, "sensor_msgs/PointCloud2");
                Debug.Log($"[ROS2SubscriptionManager] Subscribed to PointCloud2: {topicName}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[ROS2SubscriptionManager] Failed to subscribe to {topicName}: {e.Message}");
            }
        }
        
        public void SubscribeToCompressedImage(string topicName)
        {
            if (string.IsNullOrEmpty(topicName)) return;
            
            try
            {
                ros.Subscribe<CompressedImageMsg>(topicName, (msg) =>
                {
                    ProcessMessage(topicName, "CompressedImage");
                    OnCompressedImageReceived?.Invoke(msg);
                });
                
                AddSubscription(topicName, "sensor_msgs/CompressedImage");
                Debug.Log($"[ROS2SubscriptionManager] Subscribed to CompressedImage: {topicName}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[ROS2SubscriptionManager] Failed to subscribe to {topicName}: {e.Message}");
            }
        }
        
        public void SubscribeToImage(string topicName)
        {
            if (string.IsNullOrEmpty(topicName)) return;
            
            try
            {
                ros.Subscribe<ImageMsg>(topicName, (msg) =>
                {
                    ProcessMessage(topicName, "Image");
                    OnImageReceived?.Invoke(msg);
                });
                
                AddSubscription(topicName, "sensor_msgs/Image");
                Debug.Log($"[ROS2SubscriptionManager] Subscribed to Image: {topicName}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[ROS2SubscriptionManager] Failed to subscribe to {topicName}: {e.Message}");
            }
        }
        
        public void SubscribeToPose(string topicName)
        {
            if (string.IsNullOrEmpty(topicName)) return;
            
            try
            {
                ros.Subscribe<PoseStampedMsg>(topicName, (msg) =>
                {
                    ProcessMessage(topicName, "PoseStamped");
                    OnPoseReceived?.Invoke(msg);
                });
                
                AddSubscription(topicName, "geometry_msgs/PoseStamped");
                Debug.Log($"[ROS2SubscriptionManager] Subscribed to PoseStamped: {topicName}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[ROS2SubscriptionManager] Failed to subscribe to {topicName}: {e.Message}");
            }
        }
        
        public void SubscribeToTwist(string topicName)
        {
            if (string.IsNullOrEmpty(topicName)) return;
            
            try
            {
                ros.Subscribe<TwistMsg>(topicName, (msg) =>
                {
                    ProcessMessage(topicName, "Twist");
                    OnTwistReceived?.Invoke(msg);
                });
                
                AddSubscription(topicName, "geometry_msgs/Twist");
                Debug.Log($"[ROS2SubscriptionManager] Subscribed to Twist: {topicName}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[ROS2SubscriptionManager] Failed to subscribe to {topicName}: {e.Message}");
            }
        }
        
        public void SubscribeToOdometry(string topicName)
        {
            if (string.IsNullOrEmpty(topicName)) return;
            
            try
            {
                ros.Subscribe<OdometryMsg>(topicName, (msg) =>
                {
                    ProcessMessage(topicName, "Odometry");
                    OnOdometryReceived?.Invoke(msg);
                });
                
                AddSubscription(topicName, "nav_msgs/Odometry");
                Debug.Log($"[ROS2SubscriptionManager] Subscribed to Odometry: {topicName}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[ROS2SubscriptionManager] Failed to subscribe to {topicName}: {e.Message}");
            }
        }
        
        public void SubscribeToLaserScan(string topicName)
        {
            if (string.IsNullOrEmpty(topicName)) return;
            
            try
            {
                ros.Subscribe<LaserScanMsg>(topicName, (msg) =>
                {
                    ProcessMessage(topicName, "LaserScan");
                    OnLaserScanReceived?.Invoke(msg);
                });
                
                AddSubscription(topicName, "sensor_msgs/LaserScan");
                Debug.Log($"[ROS2SubscriptionManager] Subscribed to LaserScan: {topicName}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[ROS2SubscriptionManager] Failed to subscribe to {topicName}: {e.Message}");
            }
        }
        
        public void SubscribeToMap(string topicName)
        {
            if (string.IsNullOrEmpty(topicName)) return;
            
            try
            {
                ros.Subscribe<OccupancyGridMsg>(topicName, (msg) =>
                {
                    ProcessMessage(topicName, "OccupancyGrid");
                    OnMapReceived?.Invoke(msg);
                });
                
                AddSubscription(topicName, "nav_msgs/OccupancyGrid");
                Debug.Log($"[ROS2SubscriptionManager] Subscribed to OccupancyGrid: {topicName}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[ROS2SubscriptionManager] Failed to subscribe to {topicName}: {e.Message}");
            }
        }
        
        public void SubscribeToPath(string topicName)
        {
            if (string.IsNullOrEmpty(topicName)) return;
            
            try
            {
                ros.Subscribe<PathMsg>(topicName, (msg) =>
                {
                    ProcessMessage(topicName, "Path");
                    OnPathReceived?.Invoke(msg);
                });
                
                AddSubscription(topicName, "nav_msgs/Path");
                Debug.Log($"[ROS2SubscriptionManager] Subscribed to Path: {topicName}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[ROS2SubscriptionManager] Failed to subscribe to {topicName}: {e.Message}");
            }
        }
        
        public void SubscribeToString(string topicName)
        {
            if (string.IsNullOrEmpty(topicName)) return;
            
            try
            {
                ros.Subscribe<StringMsg>(topicName, (msg) =>
                {
                    ProcessMessage(topicName, "String");
                    OnStringReceived?.Invoke(msg);
                });
                
                AddSubscription(topicName, "std_msgs/String");
                Debug.Log($"[ROS2SubscriptionManager] Subscribed to String: {topicName}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[ROS2SubscriptionManager] Failed to subscribe to {topicName}: {e.Message}");
            }
        }
        
        #endregion
        
        #region Unsubscribe Methods
        
        public void UnsubscribeFromTopic(string topicName)
        {
            if (string.IsNullOrEmpty(topicName)) return;
            
            try
            {
                ros.Unsubscribe(topicName);
                RemoveSubscription(topicName);
                Debug.Log($"[ROS2SubscriptionManager] Unsubscribed from: {topicName}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[ROS2SubscriptionManager] Failed to unsubscribe from {topicName}: {e.Message}");
            }
        }
        
        public void UnsubscribeAll()
        {
            foreach (var sub in activeSubscriptions)
            {
                try
                {
                    ros.Unsubscribe(sub.topicName);
                }
                catch { }
            }
            activeSubscriptions.Clear();
            messageCountByTopic.Clear();
            lastMessageTimeByTopic.Clear();
            Debug.Log("[ROS2SubscriptionManager] Unsubscribed from all topics");
        }
        
        #endregion
        
        #region Helper Methods
        
        private void ProcessMessage(string topicName, string messageType)
        {
            lastMessageTime = Time.time;
            totalMessagesReceived++;
            
            if (!messageCountByTopic.ContainsKey(topicName))
                messageCountByTopic[topicName] = 0;
            messageCountByTopic[topicName]++;
            
            lastMessageTimeByTopic[topicName] = Time.time;
            
            if (Time.frameCount % 100 == 0) // Log every 100 frames
            {
                Debug.Log($"[ROS2SubscriptionManager] Received {messageType} on {topicName}. Total: {messageCountByTopic[topicName]}");
            }
        }
        
        private void AddSubscription(string topicName, string messageType)
        {
            var existing = activeSubscriptions.Find(s => s.topicName == topicName);
            if (existing == null)
            {
                activeSubscriptions.Add(new TopicSubscription
                {
                    topicName = topicName,
                    messageType = messageType,
                    isActive = true
                });
            }
        }
        
        private void RemoveSubscription(string topicName)
        {
            activeSubscriptions.RemoveAll(s => s.topicName == topicName);
        }
        
        private void CheckConnectionStatus()
        {
            if (ros != null && ros.HasConnectionThread)
            {
                if (!isConnected)
                {
                    isConnected = true;
                    Debug.Log("[ROS2SubscriptionManager] ROS connection established");
                }
            }
            else
            {
                if (isConnected)
                {
                    isConnected = false;
                    Debug.LogWarning("[ROS2SubscriptionManager] ROS connection lost");
                }
            }
        }
        
        #endregion
        
        #region Coordinate Transformation Utilities
        
        /// <summary>
        /// Convert ROS coordinate system to Unity coordinate system
        /// ROS: X-forward, Y-left, Z-up
        /// Unity: X-right, Y-up, Z-forward
        /// </summary>
        public static Vector3 ROSToUnity(Vector3 rosVector)
        {
            return new Vector3(-rosVector.y, rosVector.z, rosVector.x);
        }
        
        /// <summary>
        /// Convert Unity coordinate system to ROS coordinate system
        /// </summary>
        public static Vector3 UnityToROS(Vector3 unityVector)
        {
            return new Vector3(unityVector.z, -unityVector.x, unityVector.y);
        }
        
        /// <summary>
        /// Convert ROS quaternion to Unity quaternion
        /// </summary>
        public static Quaternion ROSToUnity(Quaternion rosQuat)
        {
            return new Quaternion(-rosQuat.y, rosQuat.z, rosQuat.x, rosQuat.w);
        }
        
        /// <summary>
        /// Convert Unity quaternion to ROS quaternion
        /// </summary>
        public static Quaternion UnityToROS(Quaternion unityQuat)
        {
            return new Quaternion(unityQuat.z, -unityQuat.x, unityQuat.y, unityQuat.w);
        }
        
        #endregion
        
        private void OnDestroy()
        {
            UnsubscribeAll();
        }
        
        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                // Pause subscriptions
                isConnected = false;
            }
            else
            {
                // Resume subscriptions
                CheckConnectionStatus();
            }
        }
        
        #region Debug GUI
        
        private void OnGUI()
        {
            if (!Application.isEditor) return;
            
            int y = 10;
            int lineHeight = 20;
            int width = 400;
            
            GUI.Box(new Rect(10, y, width, 100 + activeSubscriptions.Count * lineHeight), "ROS2 Subscription Manager");
            y += 25;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                $"Connection: {(isConnected ? "Connected" : "Disconnected")} to {rosIPAddress}:{rosPort}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                $"Total Messages: {totalMessagesReceived}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                $"Active Subscriptions: {activeSubscriptions.Count}");
            y += lineHeight;
            
            foreach (var sub in activeSubscriptions)
            {
                int count = messageCountByTopic.ContainsKey(sub.topicName) ? messageCountByTopic[sub.topicName] : 0;
                GUI.Label(new Rect(30, y, width - 30, lineHeight), 
                    $"• {sub.topicName} [{sub.messageType}]: {count} msgs");
                y += lineHeight;
            }
        }
        
        #endregion
        
        [Serializable]
        public class TopicSubscription
        {
            public string topicName;
            public string messageType;
            public bool isActive;
        }
    }
}