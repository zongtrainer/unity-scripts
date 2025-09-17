using System.Collections;
using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using Unity.Robotics.ROSTCPConnector.MessageGeneration;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Debug script to test point cloud visualization
    /// </summary>
    public class PointCloudDebugger : MonoBehaviour
    {
        [Header("ROS Connection")]
        [SerializeField] private string rosIP = "127.0.0.1";
        [SerializeField] private int rosPort = 10000;
        
        [Header("Topics")]
        [SerializeField] private string pointCloudTopic = "/camera/depth/color/points";
        [SerializeField] private string testTopic = "/unity_debug/test";
        
        [Header("Visualization")]
        [SerializeField] private GameObject pointPrefab;
        [SerializeField] private float pointSize = 0.01f;
        [SerializeField] private Color pointColor = Color.white;
        
        [Header("Debug Info")]
        [SerializeField] private bool isConnected = false;
        [SerializeField] private int messagesReceived = 0;
        [SerializeField] private float lastMessageTime = 0f;
        [SerializeField] private bool generateTestPoints = false;
        
        private ROSConnection ros;
        private GameObject pointCloudContainer;
        private GameObject[] pointObjects;
        private const int MAX_POINTS = 10000;
        
        void Start()
        {
            InitializeROS();
            SetupVisualization();
            
            if (generateTestPoints)
            {
                StartCoroutine(GenerateTestPointCloud());
            }
        }
        
        void InitializeROS()
        {
            // Get or create ROS connection
            ros = ROSConnection.GetOrCreateInstance();
            ros.RosIPAddress = rosIP;
            ros.RosPort = rosPort;
            
            Debug.Log($"[PointCloudDebugger] Connecting to ROS at {rosIP}:{rosPort}");
            
            // Subscribe to point cloud topic
            ros.Subscribe<PointCloud2Msg>(pointCloudTopic, OnPointCloudReceived);
            
            // Test connection with a simple publisher
            StartCoroutine(PublishTestMessages());
        }
        
        void SetupVisualization()
        {
            // Create container for point cloud
            pointCloudContainer = new GameObject("PointCloudDebug");
            pointCloudContainer.transform.parent = transform;
            
            // Pre-create point objects
            pointObjects = new GameObject[MAX_POINTS];
            
            if (pointPrefab == null)
            {
                // Create simple sphere prefab
                for (int i = 0; i < MAX_POINTS; i++)
                {
                    GameObject point = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    point.transform.parent = pointCloudContainer.transform;
                    point.transform.localScale = Vector3.one * pointSize;
                    
                    // Set material color
                    var renderer = point.GetComponent<Renderer>();
                    if (renderer != null)
                    {
                        renderer.material.color = pointColor;
                    }
                    
                    // Remove collider for performance
                    var collider = point.GetComponent<Collider>();
                    if (collider != null)
                    {
                        Destroy(collider);
                    }
                    
                    point.SetActive(false);
                    pointObjects[i] = point;
                }
            }
            
            Debug.Log($"[PointCloudDebugger] Created {MAX_POINTS} point objects for visualization");
        }
        
        void OnPointCloudReceived(PointCloud2Msg msg)
        {
            isConnected = true;
            messagesReceived++;
            lastMessageTime = Time.time;
            
            int numPoints = (int)(msg.width * msg.height);
            Debug.Log($"[PointCloudDebugger] Received PointCloud2: {numPoints} points (Frame {messagesReceived})");
            
            // Log message details
            Debug.Log($"  - Width: {msg.width}, Height: {msg.height}");
            Debug.Log($"  - Point Step: {msg.point_step}, Row Step: {msg.row_step}");
            Debug.Log($"  - Data Length: {msg.data?.Length ?? 0} bytes");
            Debug.Log($"  - Is Dense: {msg.is_dense}");
            
            if (msg.fields != null)
            {
                Debug.Log($"  - Fields: {msg.fields.Length}");
                foreach (var field in msg.fields)
                {
                    Debug.Log($"    * {field.name}: offset={field.offset}, datatype={field.datatype}, count={field.count}");
                }
            }
            
            // Try to visualize the point cloud
            if (msg.data != null && msg.data.Length > 0)
            {
                VisualizePointCloud(msg);
            }
            else
            {
                Debug.LogWarning("[PointCloudDebugger] Point cloud data is empty!");
            }
        }
        
        void VisualizePointCloud(PointCloud2Msg msg)
        {
            int numPoints = Mathf.Min((int)(msg.width * msg.height), MAX_POINTS);
            
            if (numPoints == 0 || msg.point_step == 0)
            {
                Debug.LogWarning("[PointCloudDebugger] Invalid point cloud dimensions");
                return;
            }
            
            // Parse point cloud data (assuming XYZ format)
            int pointIndex = 0;
            
            for (int i = 0; i < msg.data.Length && pointIndex < numPoints; i += (int)msg.point_step)
            {
                if (i + 12 <= msg.data.Length) // Need at least 12 bytes for XYZ (3 floats)
                {
                    // Extract XYZ coordinates (assuming little-endian float32)
                    float x = System.BitConverter.ToSingle(msg.data, i);
                    float y = System.BitConverter.ToSingle(msg.data, i + 4);
                    float z = System.BitConverter.ToSingle(msg.data, i + 8);
                    
                    // Convert from ROS to Unity coordinate system
                    Vector3 position = new Vector3(-y, z, x);
                    
                    // Filter out invalid points
                    if (!float.IsNaN(x) && !float.IsNaN(y) && !float.IsNaN(z) && 
                        !float.IsInfinity(x) && !float.IsInfinity(y) && !float.IsInfinity(z))
                    {
                        if (pointObjects[pointIndex] != null)
                        {
                            pointObjects[pointIndex].transform.position = position;
                            pointObjects[pointIndex].SetActive(true);
                        }
                        pointIndex++;
                    }
                }
            }
            
            // Hide unused points
            for (int i = pointIndex; i < MAX_POINTS; i++)
            {
                if (pointObjects[i] != null)
                {
                    pointObjects[i].SetActive(false);
                }
            }
            
            Debug.Log($"[PointCloudDebugger] Visualized {pointIndex} points");
        }
        
        IEnumerator GenerateTestPointCloud()
        {
            yield return new WaitForSeconds(1f);
            
            Debug.Log("[PointCloudDebugger] Generating test point cloud...");
            
            // Generate a simple test point cloud
            int testPoints = 1000;
            for (int i = 0; i < testPoints && i < MAX_POINTS; i++)
            {
                float angle = (float)i / testPoints * Mathf.PI * 2;
                float radius = 2f + Mathf.Sin(angle * 5) * 0.5f;
                float height = Mathf.Sin(angle * 3) * 0.5f;
                
                Vector3 position = new Vector3(
                    Mathf.Cos(angle) * radius,
                    height,
                    Mathf.Sin(angle) * radius
                );
                
                if (pointObjects[i] != null)
                {
                    pointObjects[i].transform.position = position;
                    pointObjects[i].SetActive(true);
                }
            }
            
            Debug.Log($"[PointCloudDebugger] Generated {testPoints} test points");
        }
        
        IEnumerator PublishTestMessages()
        {
            yield return new WaitForSeconds(2f);
            
            while (true)
            {
                if (ros != null)
                {
                    var testMsg = new StringMsg
                    {
                        data = $"Unity PointCloudDebugger connected at {System.DateTime.Now}"
                    };
                    
                    ros.Publish(testTopic, testMsg);
                }
                
                yield return new WaitForSeconds(5f);
            }
        }
        
        void OnGUI()
        {
            // Display debug info
            int y = 10;
            int lineHeight = 25;
            
            GUI.Label(new Rect(10, y, 500, lineHeight), $"[PointCloud Debug] ROS: {rosIP}:{rosPort}");
            y += lineHeight;
            
            GUI.Label(new Rect(10, y, 500, lineHeight), $"Connection: {(isConnected ? "Connected" : "Disconnected")}");
            y += lineHeight;
            
            GUI.Label(new Rect(10, y, 500, lineHeight), $"Messages Received: {messagesReceived}");
            y += lineHeight;
            
            if (lastMessageTime > 0)
            {
                float timeSinceLastMessage = Time.time - lastMessageTime;
                GUI.Label(new Rect(10, y, 500, lineHeight), $"Last Message: {timeSinceLastMessage:F1}s ago");
                y += lineHeight;
            }
            
            GUI.Label(new Rect(10, y, 500, lineHeight), $"Topic: {pointCloudTopic}");
        }
        
        void OnDestroy()
        {
            if (ros != null)
            {
                ros.Disconnect();
            }
            
            if (pointCloudContainer != null)
            {
                Destroy(pointCloudContainer);
            }
        }
    }
}