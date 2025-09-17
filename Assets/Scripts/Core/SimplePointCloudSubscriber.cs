using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using Unity.Robotics.ROSTCPConnector.MessageGeneration;
using System;
using System.Collections.Generic;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Simple and direct point cloud subscriber for ROS2
    /// Minimal implementation focused on just receiving and displaying point cloud data
    /// </summary>
    public class SimplePointCloudSubscriber : MonoBehaviour
    {
        [Header("Connection")]
        [SerializeField] private string rosIP = "127.0.0.1";
        [SerializeField] private int rosPort = 10000;
        
        [Header("Topic")]
        [SerializeField] private string pointCloudTopic = "/camera/depth/color/points";
        
        [Header("Visualization")]
        [SerializeField] private float pointSize = 0.01f;
        [SerializeField] private int maxPoints = 10000;
        
        [Header("Status")]
        [SerializeField] private bool receivedData = false;
        [SerializeField] private int messageCount = 0;
        [SerializeField] private int lastPointCount = 0;
        
        private ROSConnection ros;
        private GameObject pointContainer;
        private List<GameObject> pointObjects = new List<GameObject>();
        
        void Start()
        {
            Debug.Log($"[SimplePointCloudSubscriber] Connecting to {rosIP}:{rosPort}");
            
            // Setup ROS connection
            ros = ROSConnection.GetOrCreateInstance();
            ros.RosIPAddress = rosIP;
            ros.RosPort = rosPort;
            
            // Create container for points
            pointContainer = new GameObject("PointCloudContainer");
            pointContainer.transform.SetParent(transform);
            
            // Subscribe to point cloud topic
            ros.Subscribe<PointCloud2Msg>(pointCloudTopic, ProcessPointCloud);
            
            Debug.Log($"[SimplePointCloudSubscriber] Subscribed to {pointCloudTopic}");
            
            // Start connection check
            InvokeRepeating(nameof(CheckConnection), 2f, 2f);
        }
        
        void ProcessPointCloud(PointCloud2Msg msg)
        {
            receivedData = true;
            messageCount++;
            
            Debug.Log($"[SimplePointCloudSubscriber] Message #{messageCount}:");
            Debug.Log($"  Size: {msg.width}x{msg.height}");
            Debug.Log($"  Point Step: {msg.point_step}");
            Debug.Log($"  Row Step: {msg.row_step}");
            Debug.Log($"  Data Length: {msg.data.Length} bytes");
            Debug.Log($"  Is Dense: {msg.is_dense}");
            Debug.Log($"  Is Big Endian: {msg.is_bigendian}");
            
            // Log field information
            Debug.Log($"  Fields ({msg.fields.Length}):");
            foreach (var field in msg.fields)
            {
                Debug.Log($"    - {field.name}: offset={field.offset}, datatype={field.datatype}, count={field.count}");
            }
            
            // Clear old points
            foreach (var point in pointObjects)
            {
                Destroy(point);
            }
            pointObjects.Clear();
            
            // Parse and display points
            try
            {
                DisplayPoints(msg);
            }
            catch (Exception e)
            {
                Debug.LogError($"[SimplePointCloudSubscriber] Error displaying points: {e.Message}");
            }
        }
        
        void DisplayPoints(PointCloud2Msg msg)
        {
            // Find XYZ field offsets
            int xOffset = -1, yOffset = -1, zOffset = -1;
            
            foreach (var field in msg.fields)
            {
                if (field.name == "x") xOffset = (int)field.offset;
                else if (field.name == "y") yOffset = (int)field.offset;
                else if (field.name == "z") zOffset = (int)field.offset;
            }
            
            if (xOffset < 0 || yOffset < 0 || zOffset < 0)
            {
                Debug.LogWarning("[SimplePointCloudSubscriber] XYZ fields not found in point cloud");
                return;
            }
            
            int pointStep = (int)msg.point_step;
            int totalPoints = (int)(msg.width * msg.height);
            int displayedPoints = 0;
            
            // Create simple spheres for visualization
            for (int i = 0; i < totalPoints && displayedPoints < maxPoints; i++)
            {
                int baseIndex = i * pointStep;
                
                if (baseIndex + 12 > msg.data.Length) break;
                
                // Read XYZ (assuming FLOAT32)
                float x = BitConverter.ToSingle(msg.data, baseIndex + xOffset);
                float y = BitConverter.ToSingle(msg.data, baseIndex + yOffset);
                float z = BitConverter.ToSingle(msg.data, baseIndex + zOffset);
                
                // Skip invalid points
                if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z)) continue;
                if (float.IsInfinity(x) || float.IsInfinity(y) || float.IsInfinity(z)) continue;
                if (x == 0 && y == 0 && z == 0) continue;
                
                // Transform from ROS to Unity coordinates
                // ROS: X-forward, Y-left, Z-up
                // Unity: X-right, Y-up, Z-forward
                Vector3 unityPos = new Vector3(-y, z, x);
                
                // Create a simple cube to represent the point
                GameObject point = GameObject.CreatePrimitive(PrimitiveType.Cube);
                point.transform.SetParent(pointContainer.transform);
                point.transform.localPosition = unityPos;
                point.transform.localScale = Vector3.one * pointSize;
                
                // Color based on height
                var renderer = point.GetComponent<Renderer>();
                float normalizedHeight = Mathf.Clamp01((z + 1f) / 2f);
                renderer.material.color = Color.Lerp(Color.blue, Color.red, normalizedHeight);
                
                pointObjects.Add(point);
                displayedPoints++;
            }
            
            lastPointCount = displayedPoints;
            Debug.Log($"[SimplePointCloudSubscriber] Displayed {displayedPoints} points");
        }
        
        void CheckConnection()
        {
            if (!receivedData)
            {
                Debug.LogWarning($"[SimplePointCloudSubscriber] No data received yet on {pointCloudTopic}");
                Debug.Log("Make sure:");
                Debug.Log("1. ROS-TCP-Endpoint is running: ros2 run ros_tcp_endpoint default_server_endpoint");
                Debug.Log("2. Point cloud is being published: ros2 topic echo " + pointCloudTopic);
            }
        }
        
        void OnGUI()
        {
            int y = 10;
            GUI.Box(new Rect(10, y, 400, 150), "Simple Point Cloud Subscriber");
            y += 30;
            
            GUI.Label(new Rect(20, y, 380, 20), $"ROS: {rosIP}:{rosPort}");
            y += 25;
            
            GUI.Label(new Rect(20, y, 380, 20), $"Topic: {pointCloudTopic}");
            y += 25;
            
            GUI.Label(new Rect(20, y, 380, 20), $"Status: {(receivedData ? "Receiving Data" : "Waiting...")}");
            y += 25;
            
            GUI.Label(new Rect(20, y, 380, 20), $"Messages: {messageCount}");
            y += 25;
            
            GUI.Label(new Rect(20, y, 380, 20), $"Points: {lastPointCount}");
        }
        
        void OnDestroy()
        {
            if (ros != null)
            {
                ros.Unsubscribe(pointCloudTopic);
            }
            
            foreach (var point in pointObjects)
            {
                if (point != null) Destroy(point);
            }
        }
    }
}