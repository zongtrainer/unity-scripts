using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using Unity.Robotics.ROSTCPConnector.MessageGeneration;
using PointCloud2Msg = Unity.Robotics.ROSTCPConnector.MessageGeneration.PointCloud2Msg;
using StringMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.StringMsg;
using JointStateMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.JointStateMsg;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Simple ROS2 connection test script
    /// </summary>
    public class SimpleROSConnection : MonoBehaviour
    {
        [Header("Connection Settings")]
        [SerializeField] private string rosIP = "127.0.0.1";
        [SerializeField] private int rosPort = 10000;
        
        [Header("Status")]
        [SerializeField] private bool isConnected = false;
        [SerializeField] private int messageCount = 0;
        
        private ROSConnection ros;
        
        void Start()
        {
            // Initialize ROS connection
            ros = ROSConnection.GetOrCreateInstance();
            ros.RosIPAddress = rosIP;
            ros.RosPort = rosPort;
            
            Debug.Log($"[SimpleROSConnection] Connecting to ROS at {rosIP}:{rosPort}");
            
            // Subscribe to point cloud topic
            ros.Subscribe<PointCloud2Msg>(
                "/camera/depth/color/points",
                msg => {
                    messageCount++;
                    isConnected = true;
                    Debug.Log($"[SimpleROSConnection] Received PointCloud2 - Points: {msg.width * msg.height}, Frame: {messageCount}");
                }
            );
            
            // Subscribe to robot joint states
            ros.Subscribe<JointStateMsg>(
                "/rb10_1300/joint_states",
                msg => {
                    if (msg.name != null && msg.name.Length > 0)
                    {
                        Debug.Log($"[SimpleROSConnection] Received Joint States - Joints: {msg.name.Length}");
                    }
                }
            );
            
            // Publish test message
            InvokeRepeating(nameof(PublishTestMessage), 2f, 5f);
        }
        
        void PublishTestMessage()
        {
            var msg = new StringMsg
            {
                data = $"Unity connected at {System.DateTime.Now}"
            };
            
            ros.Publish("/unity_bridge/status", msg);
            Debug.Log($"[SimpleROSConnection] Published status message");
        }
        
        void OnGUI()
        {
            // Display connection status
            GUI.Label(new Rect(10, 10, 300, 30), $"ROS Connection: {(isConnected ? "Connected" : "Disconnected")}");
            GUI.Label(new Rect(10, 40, 300, 30), $"Messages Received: {messageCount}");
            GUI.Label(new Rect(10, 70, 300, 30), $"ROS IP: {rosIP}:{rosPort}");
        }
        
        void OnDestroy()
        {
            if (ros != null)
            {
                ros.Disconnect();
            }
        }
    }
}