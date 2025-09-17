using UnityEngine;
using Unity.Robotics.ROSTCPConnector;

namespace SmartTeaching.Communication
{
    /// <summary>
    /// Configuration script for ROS2 TCP connection
    /// This ensures proper connection setup to the smart1 Docker container
    /// </summary>
    public class ROS2ConnectionConfig : MonoBehaviour
    {
        [Header("Docker Container Connection")]
        [Tooltip("IP address of the machine running the smart1 Docker container")]
        [SerializeField] private string dockerHostIP = "localhost";
        
        [Tooltip("Port exposed by the Docker container for ROS-TCP-Endpoint")]
        [SerializeField] private int rosTcpPort = 10000;
        
        [Header("Connection Settings")]
        [SerializeField] private int maxReconnectAttempts = 10;
        
        [Header("Topic Configuration")]
        [Tooltip("List of topics to automatically subscribe to on connection")]
        [SerializeField] private string[] autoSubscribeTopics = new string[]
        {
            "/camera/depth/color/points",
            "/camera/color/image_raw",
            "/robot_pose",
            "/odom",
            "/scan",
            "/cmd_vel"
        };
        
        [Header("Status")]
        [SerializeField] private bool isConnected = false;
        [SerializeField] private string connectionStatus = "Not Connected";
        [SerializeField] private int reconnectAttempts = 0;
        
        private ROSConnection rosConnection;
        private ROS2SubscriptionManager subscriptionManager;
        
        private void Awake()
        {
            // Configure ROS connection before any subscriptions
            ConfigureROSConnection();
        }
        
        private void Start()
        {
            // Get subscription manager
            subscriptionManager = ROS2SubscriptionManager.Instance;
            
            // Start connection monitoring
            InvokeRepeating(nameof(MonitorConnection), 1f, 1f);
            
            // Auto-subscribe to configured topics
            if (autoSubscribeTopics != null && autoSubscribeTopics.Length > 0)
            {
                AutoSubscribeToTopics();
            }
        }
        
        private void ConfigureROSConnection()
        {
            Debug.Log($"[ROS2ConnectionConfig] Configuring ROS connection to {dockerHostIP}:{rosTcpPort}");
            
            // Get or create the ROS connection instance
            rosConnection = ROSConnection.GetOrCreateInstance();
            
            // Configure connection parameters
            rosConnection.RosIPAddress = dockerHostIP;
            rosConnection.RosPort = rosTcpPort;
            
            // Set connection to start automatically
            rosConnection.ConnectOnStart = true;
            
            connectionStatus = "Configured, Connecting...";
            
            Debug.Log("[ROS2ConnectionConfig] ROS connection configured successfully");
        }
        
        
        private void AutoSubscribeToTopics()
        {
            Debug.Log($"[ROS2ConnectionConfig] Auto-subscribing to {autoSubscribeTopics.Length} topics");
            
            foreach (string topic in autoSubscribeTopics)
            {
                if (string.IsNullOrEmpty(topic)) continue;
                
                // Determine topic type based on naming convention
                if (topic.Contains("points") || topic.Contains("cloud"))
                {
                    subscriptionManager.SubscribeToPointCloud(topic);
                }
                else if (topic.Contains("image"))
                {
                    if (topic.Contains("compressed"))
                        subscriptionManager.SubscribeToCompressedImage(topic);
                    else
                        subscriptionManager.SubscribeToImage(topic);
                }
                else if (topic.Contains("pose"))
                {
                    subscriptionManager.SubscribeToPose(topic);
                }
                else if (topic.Contains("odom"))
                {
                    subscriptionManager.SubscribeToOdometry(topic);
                }
                else if (topic.Contains("scan"))
                {
                    subscriptionManager.SubscribeToLaserScan(topic);
                }
                else if (topic.Contains("cmd_vel") || topic.Contains("twist"))
                {
                    subscriptionManager.SubscribeToTwist(topic);
                }
                else if (topic.Contains("map"))
                {
                    subscriptionManager.SubscribeToMap(topic);
                }
                else if (topic.Contains("path") || topic.Contains("plan"))
                {
                    subscriptionManager.SubscribeToPath(topic);
                }
                else
                {
                    // Default to string subscription for unknown types
                    subscriptionManager.SubscribeToString(topic);
                }
                
                Debug.Log($"[ROS2ConnectionConfig] Auto-subscribed to: {topic}");
            }
        }
        
        
        private void MonitorConnection()
        {
            if (rosConnection != null)
            {
                bool currentlyConnected = rosConnection.HasConnectionThread;
                if (currentlyConnected != isConnected)
                {
                    isConnected = currentlyConnected;
                    connectionStatus = currentlyConnected ? "Connected" : "Connection Lost";
                    
                    if (currentlyConnected)
                    {
                        Debug.Log($"[ROS2ConnectionConfig] Successfully connected to ROS at {dockerHostIP}:{rosTcpPort}");
                        reconnectAttempts = 0;
                    }
                    else
                    {
                        Debug.LogWarning("[ROS2ConnectionConfig] Connection to ROS lost, attempting to reconnect...");
                        AttemptReconnection();
                    }
                }
            }
        }
        
        private void AttemptReconnection()
        {
            if (rosConnection != null && reconnectAttempts < maxReconnectAttempts)
            {
                reconnectAttempts++;
                // Unity's ROS-TCP-Connector handles reconnection automatically
                // We just need to ensure the connection parameters are still set
                rosConnection.RosIPAddress = dockerHostIP;
                rosConnection.RosPort = rosTcpPort;
                connectionStatus = $"Reconnecting... (Attempt {reconnectAttempts}/{maxReconnectAttempts})";
            }
            else if (reconnectAttempts >= maxReconnectAttempts)
            {
                connectionStatus = "Max reconnection attempts reached";
                Debug.LogError("[ROS2ConnectionConfig] Failed to reconnect after maximum attempts");
            }
        }
        
        public void UpdateConnectionSettings(string newIP, int newPort)
        {
            dockerHostIP = newIP;
            rosTcpPort = newPort;
            
            if (rosConnection != null)
            {
                rosConnection.RosIPAddress = dockerHostIP;
                rosConnection.RosPort = rosTcpPort;
                
                Debug.Log($"[ROS2ConnectionConfig] Updated connection settings to {dockerHostIP}:{rosTcpPort}");
                
                // Force reconnection with new settings
                rosConnection.Disconnect();
                rosConnection.Connect();
            }
        }
        
        public void AddTopicSubscription(string topicName)
        {
            // Add to auto-subscribe list
            var newList = new string[autoSubscribeTopics.Length + 1];
            autoSubscribeTopics.CopyTo(newList, 0);
            newList[autoSubscribeTopics.Length] = topicName;
            autoSubscribeTopics = newList;
            
            // Subscribe immediately if connected
            if (isConnected && subscriptionManager != null)
            {
                subscriptionManager.SubscribeToString(topicName);
            }
        }
        
        private void OnDestroy()
        {
            // Clean up
        }
        
        private void OnGUI()
        {
            if (!Application.isEditor) return;
            
            int y = 550;
            int lineHeight = 20;
            
            GUI.Box(new Rect(10, y, 350, 100), "ROS2 Connection Configuration");
            y += 25;
            
            GUI.Label(new Rect(20, y, 330, lineHeight), 
                $"Docker Host: {dockerHostIP}:{rosTcpPort}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, 330, lineHeight), 
                $"Status: {connectionStatus}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, 330, lineHeight), 
                $"Auto-Subscribe Topics: {autoSubscribeTopics.Length}");
        }
        
        #region Public Properties
        
        public bool IsConnected => isConnected;
        public string ConnectionStatus => connectionStatus;
        public string DockerHostIP => dockerHostIP;
        public int ROSTcpPort => rosTcpPort;
        
        #endregion
    }
}