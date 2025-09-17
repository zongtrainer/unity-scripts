using System;
using System.Collections;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SmartTeaching.Communication
{
    /// <summary>
    /// Improved TCP client with better error handling and point cloud processing
    /// </summary>
    public class ImprovedTCPClient : MonoBehaviour
    {
        [Header("Connection Settings")]
        [SerializeField] private string serverIP = "localhost";
        [SerializeField] private int serverPort = 10000;
        [SerializeField] private float reconnectDelay = 3f;
        [SerializeField] private bool autoReconnect = true;
        [SerializeField] private bool debugMode = true;
        
        [Header("Point Cloud Visualization")]
        [SerializeField] private GameObject pointPrefab;
        [SerializeField] private Transform pointCloudParent;
        [SerializeField] private int maxPoints = 1000;
        [SerializeField] private float pointSize = 0.1f;
        
        private TcpClient client;
        private NetworkStream stream;
        private Thread receiveThread;
        private bool isConnected = false;
        private bool shouldReconnect = true;
        
        // Events
        public event Action<bool> OnConnectionChanged;
        public event Action<Vector3[], Color[]> OnPointCloudReceived;
        public event Action<Vector3, Quaternion> OnRobotPoseReceived;
        
        // Message queue for main thread
        private Queue<string> messageQueue = new Queue<string>();
        private readonly object queueLock = new object();
        
        // Point cloud visualization
        private List<GameObject> pointObjects = new List<GameObject>();
        private Queue<GameObject> pointPool = new Queue<GameObject>();
        
        private void Start()
        {
            // Create point cloud parent if not assigned
            if (pointCloudParent == null)
            {
                pointCloudParent = new GameObject("PointCloudParent").transform;
            }
            
            // Create point prefab if not assigned
            if (pointPrefab == null)
            {
                CreateDefaultPointPrefab();
            }
            
            // Initialize point pool
            InitializePointPool();
            
            // Start connection
            StartCoroutine(ConnectionLoop());
            
            DebugLog("ImprovedTCPClient initialized");
        }
        
        private void CreateDefaultPointPrefab()
        {
            pointPrefab = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            pointPrefab.transform.localScale = Vector3.one * pointSize;
            
            // Remove collider for performance
            DestroyImmediate(pointPrefab.GetComponent<Collider>());
            
            // Add material
            var renderer = pointPrefab.GetComponent<Renderer>();
            renderer.material = new Material(Shader.Find("Standard"));
            
            pointPrefab.SetActive(false);
            DebugLog("Created default point prefab");
        }
        
        private void InitializePointPool()
        {
            for (int i = 0; i < maxPoints; i++)
            {
                GameObject point = Instantiate(pointPrefab, pointCloudParent);
                point.SetActive(false);
                pointPool.Enqueue(point);
            }
            DebugLog($"Initialized point pool with {maxPoints} points");
        }
        
        private IEnumerator ConnectionLoop()
        {
            while (shouldReconnect)
            {
                if (!isConnected)
                {
                    DebugLog("Attempting to connect...");
                    ConnectToServer();
                    
                    if (!isConnected && autoReconnect)
                    {
                        DebugLog($"Connection failed, retrying in {reconnectDelay} seconds");
                        yield return new WaitForSeconds(reconnectDelay);
                    }
                }
                else
                {
                    yield return new WaitForSeconds(1f); // Check connection status
                }
            }
        }
        
        private void Update()
        {
            // Process messages on main thread
            lock (queueLock)
            {
                while (messageQueue.Count > 0)
                {
                    string message = messageQueue.Dequeue();
                    ProcessMessage(message);
                }
            }
        }
        
        public void ConnectToServer()
        {
            try
            {
                client = new TcpClient();
                client.ReceiveTimeout = 5000; // 5 second timeout
                client.SendTimeout = 5000;
                
                client.Connect(serverIP, serverPort);
                stream = client.GetStream();
                isConnected = true;
                
                DebugLog($"Connected to {serverIP}:{serverPort}");
                OnConnectionChanged?.Invoke(true);
                
                // Start receive thread
                receiveThread = new Thread(ReceiveData);
                receiveThread.IsBackground = true;
                receiveThread.Start();
                
                // Send initial status request
                SendStatusRequest();
            }
            catch (Exception e)
            {
                DebugLog($"Connection failed: {e.Message}", true);
                isConnected = false;
                OnConnectionChanged?.Invoke(false);
            }
        }
        
        private void ReceiveData()
        {
            byte[] lengthBuffer = new byte[4];
            
            while (isConnected && stream != null)
            {
                try
                {
                    // Read message length (4 bytes, big-endian)
                    int bytesRead = 0;
                    while (bytesRead < 4)
                    {
                        int read = stream.Read(lengthBuffer, bytesRead, 4 - bytesRead);
                        if (read == 0)
                        {
                            DebugLog("Server closed connection");
                            break;
                        }
                        bytesRead += read;
                    }
                    
                    if (bytesRead == 0) break;
                    
                    // Convert to big-endian
                    if (BitConverter.IsLittleEndian)
                        Array.Reverse(lengthBuffer);
                    
                    int messageLength = BitConverter.ToInt32(lengthBuffer, 0);
                    
                    if (messageLength <= 0 || messageLength > 1024 * 1024) // Max 1MB
                    {
                        DebugLog($"Invalid message length: {messageLength}", true);
                        break;
                    }
                    
                    // Read message data
                    byte[] dataBuffer = new byte[messageLength];
                    int totalRead = 0;
                    
                    while (totalRead < messageLength)
                    {
                        int read = stream.Read(dataBuffer, totalRead, messageLength - totalRead);
                        if (read == 0) break;
                        totalRead += read;
                    }
                    
                    if (totalRead != messageLength)
                    {
                        DebugLog($"Incomplete message received: {totalRead}/{messageLength}", true);
                        break;
                    }
                    
                    // Convert to string and queue for main thread
                    string message = Encoding.UTF8.GetString(dataBuffer);
                    
                    lock (queueLock)
                    {
                        messageQueue.Enqueue(message);
                    }
                }
                catch (Exception e)
                {
                    DebugLog($"Receive error: {e.Message}", true);
                    break;
                }
            }
            
            Disconnect();
        }
        
        private void ProcessMessage(string jsonMessage)
        {
            try
            {
                var message = JsonConvert.DeserializeObject<Dictionary<string, object>>(jsonMessage);
                
                if (!message.ContainsKey("type"))
                {
                    DebugLog("Message missing 'type' field", true);
                    return;
                }
                
                string msgType = message["type"].ToString();
                DebugLog($"Processing message type: {msgType}");
                
                switch (msgType)
                {
                    case "pointcloud":
                        ProcessPointCloud(message);
                        break;
                        
                    case "robot_pose":
                        ProcessRobotPose(message);
                        break;
                        
                    case "status":
                        ProcessStatus(message);
                        break;
                        
                    default:
                        DebugLog($"Unknown message type: {msgType}");
                        break;
                }
            }
            catch (Exception e)
            {
                DebugLog($"Message processing error: {e.Message}", true);
            }
        }
        
        private void ProcessPointCloud(Dictionary<string, object> message)
        {
            try
            {
                if (!message.ContainsKey("points"))
                {
                    DebugLog("PointCloud message missing 'points'", true);
                    return;
                }
                
                var pointsData = message["points"] as JArray;
                
                if (pointsData == null || pointsData.Count == 0)
                {
                    DebugLog("No points in message");
                    return;
                }
                
                List<Vector3> points = new List<Vector3>();
                List<Color> colors = new List<Color>();
                
                int pointCount = Mathf.Min(pointsData.Count, maxPoints);
                
                for (int i = 0; i < pointCount; i++)
                {
                    var point = pointsData[i] as JArray;
                    if (point != null && point.Count >= 6)
                    {
                        float x = point[0].Value<float>();
                        float y = point[1].Value<float>();
                        float z = point[2].Value<float>();
                        float r = point[3].Value<float>() / 255f;
                        float g = point[4].Value<float>() / 255f;
                        float b = point[5].Value<float>() / 255f;
                        
                        // ROS to Unity coordinate conversion
                        Vector3 unityPos = new Vector3(-y, z, x);
                        Color unityColor = new Color(r, g, b, 1f);
                        
                        points.Add(unityPos);
                        colors.Add(unityColor);
                    }
                }
                
                DebugLog($"Received {points.Count} points from Docker");
                
                // Update visualization
                UpdatePointCloudVisualization(points.ToArray(), colors.ToArray());
                
                // Trigger event
                OnPointCloudReceived?.Invoke(points.ToArray(), colors.ToArray());
            }
            catch (Exception e)
            {
                DebugLog($"PointCloud processing error: {e.Message}", true);
            }
        }
        
        private void UpdatePointCloudVisualization(Vector3[] points, Color[] colors)
        {
            // Return all current points to pool
            foreach (var point in pointObjects)
            {
                point.SetActive(false);
                pointPool.Enqueue(point);
            }
            pointObjects.Clear();
            
            // Create new visualization
            for (int i = 0; i < points.Length && i < maxPoints; i++)
            {
                GameObject pointObj = GetPointFromPool();
                if (pointObj != null)
                {
                    pointObj.transform.position = points[i];
                    pointObj.GetComponent<Renderer>().material.color = colors[i];
                    pointObj.SetActive(true);
                    pointObjects.Add(pointObj);
                }
            }
            
            DebugLog($"Updated point cloud visualization with {pointObjects.Count} points");
        }
        
        private GameObject GetPointFromPool()
        {
            if (pointPool.Count > 0)
            {
                return pointPool.Dequeue();
            }
            else
            {
                // Pool exhausted, create new point
                GameObject newPoint = Instantiate(pointPrefab, pointCloudParent);
                return newPoint;
            }
        }
        
        private void ProcessRobotPose(Dictionary<string, object> message)
        {
            try
            {
                var position = message["position"] as JObject;
                var orientation = message["orientation"] as JObject;
                
                if (position != null && orientation != null)
                {
                    Vector3 pos = new Vector3(
                        position["x"].Value<float>(),
                        position["y"].Value<float>(),
                        position["z"].Value<float>()
                    );
                    
                    Quaternion rot = new Quaternion(
                        orientation["x"].Value<float>(),
                        orientation["y"].Value<float>(),
                        orientation["z"].Value<float>(),
                        orientation["w"].Value<float>()
                    );
                    
                    DebugLog($"Robot pose: {pos}, {rot.eulerAngles}");
                    OnRobotPoseReceived?.Invoke(pos, rot);
                }
            }
            catch (Exception e)
            {
                DebugLog($"RobotPose processing error: {e.Message}", true);
            }
        }
        
        private void ProcessStatus(Dictionary<string, object> message)
        {
            string status = message.ContainsKey("data") ? message["data"].ToString() : "unknown";
            DebugLog($"Docker status: {status}");
        }
        
        private void SendStatusRequest()
        {
            var statusRequest = new Dictionary<string, object>
            {
                ["type"] = "status_request",
                ["timestamp"] = DateTime.UtcNow.ToString("O")
            };
            
            SendMessage(statusRequest);
        }
        
        public void SendMessage(Dictionary<string, object> message)
        {
            if (!isConnected || stream == null) 
            {
                DebugLog("Cannot send message: not connected", true);
                return;
            }
            
            try
            {
                string json = JsonConvert.SerializeObject(message);
                byte[] data = Encoding.UTF8.GetBytes(json);
                
                // Send length (big-endian)
                byte[] lengthBytes = BitConverter.GetBytes(data.Length);
                if (BitConverter.IsLittleEndian)
                    Array.Reverse(lengthBytes);
                
                stream.Write(lengthBytes, 0, 4);
                stream.Write(data, 0, data.Length);
                stream.Flush();
                
                DebugLog($"Sent message: {message["type"]}");
            }
            catch (Exception e)
            {
                DebugLog($"Send error: {e.Message}", true);
                Disconnect();
            }
        }
        
        public void SendRobotCommand(float[] jointAngles)
        {
            var message = new Dictionary<string, object>
            {
                ["type"] = "robot_command",
                ["joints"] = jointAngles,
                ["timestamp"] = DateTime.UtcNow.ToString("O")
            };
            
            SendMessage(message);
        }
        
        public void Disconnect()
        {
            isConnected = false;
            
            try
            {
                stream?.Close();
                client?.Close();
            }
            catch { }
            
            stream = null;
            client = null;
            
            OnConnectionChanged?.Invoke(false);
            DebugLog("Disconnected from server");
        }
        
        private void DebugLog(string message, bool isError = false)
        {
            if (!debugMode) return;
            
            string timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
            string logMessage = $"[{timestamp}] [ImprovedTCP] {message}";
            
            if (isError)
                Debug.LogError(logMessage);
            else
                Debug.Log(logMessage);
        }
        
        private void OnDestroy()
        {
            shouldReconnect = false;
            Disconnect();
            
            if (receiveThread != null && receiveThread.IsAlive)
            {
                receiveThread.Abort();
            }
        }
        
        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
                Disconnect();
            else if (autoReconnect)
                StartCoroutine(ConnectionLoop());
        }
        
        // Public methods for UI
        public bool IsConnected => isConnected;
        public int PointCount => pointObjects.Count;
        public string ConnectionInfo => $"{serverIP}:{serverPort}";
    }
}