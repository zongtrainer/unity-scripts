using UnityEngine;
using System;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Collections.Concurrent;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SmartTeaching.Core
{
    public class UnityTCPClient : MonoBehaviour
    {
        [Header("Connection Settings")]
        [SerializeField] private string serverIP = "127.0.0.1";
        [SerializeField] private int serverPort = 10000;
        [SerializeField] private bool autoConnect = true;
        [SerializeField] private float reconnectDelay = 5f;
        
        [Header("Status")]
        [SerializeField] private bool isConnected = false;
        [SerializeField] private int receivedPointClouds = 0;
        [SerializeField] private int receivedJointStates = 0;
        
        private TcpClient tcpClient;
        private NetworkStream stream;
        private Thread receiveThread;
        private bool shouldReconnect = true;
        private float lastReconnectTime;
        
        // Message queues
        private ConcurrentQueue<string> messageQueue = new ConcurrentQueue<string>();
        
        // Events
        public event Action<JObject> OnPointCloudReceived;
        public event Action<JObject> OnJointStateReceived;
        public event Action<JObject> OnRGBImageReceived;
        public event Action<JObject> OnDepthImageReceived;
        public event Action<bool> OnConnectionStatusChanged;
        
        void Start()
        {
            if (autoConnect)
            {
                ConnectToServer();
            }
        }
        
        void Update()
        {
            // Process received messages
            while (messageQueue.TryDequeue(out string message))
            {
                ProcessMessage(message);
            }
            
            // Auto-reconnect if disconnected
            if (!isConnected && shouldReconnect && Time.time - lastReconnectTime > reconnectDelay)
            {
                lastReconnectTime = Time.time;
                ConnectToServer();
            }
        }
        
        public void ConnectToServer()
        {
            try
            {
                Debug.Log($"[UnityTCPClient] Connecting to {serverIP}:{serverPort}...");
                
                tcpClient = new TcpClient();
                tcpClient.Connect(serverIP, serverPort);
                stream = tcpClient.GetStream();
                
                isConnected = true;
                OnConnectionStatusChanged?.Invoke(true);
                
                // Start receive thread
                receiveThread = new Thread(ReceiveData);
                receiveThread.Start();
                
                // Send initial ping
                SendCommand("ping", null);
                
                Debug.Log($"[UnityTCPClient] Connected successfully!");
            }
            catch (Exception e)
            {
                Debug.LogError($"[UnityTCPClient] Connection failed: {e.Message}");
                isConnected = false;
                OnConnectionStatusChanged?.Invoke(false);
            }
        }
        
        void ReceiveData()
        {
            byte[] buffer = new byte[65536]; // 64KB buffer
            StringBuilder messageBuilder = new StringBuilder();
            
            while (isConnected && stream != null)
            {
                try
                {
                    int bytesRead = stream.Read(buffer, 0, buffer.Length);
                    
                    if (bytesRead > 0)
                    {
                        string data = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                        messageBuilder.Append(data);
                        
                        // Process complete messages (delimited by newline)
                        string fullData = messageBuilder.ToString();
                        string[] messages = fullData.Split('\n');
                        
                        // Keep the last incomplete message in the builder
                        messageBuilder.Clear();
                        if (!fullData.EndsWith("\n") && messages.Length > 0)
                        {
                            messageBuilder.Append(messages[messages.Length - 1]);
                            Array.Resize(ref messages, messages.Length - 1);
                        }
                        
                        // Queue complete messages for processing
                        foreach (string msg in messages)
                        {
                            if (!string.IsNullOrWhiteSpace(msg))
                            {
                                messageQueue.Enqueue(msg);
                            }
                        }
                    }
                    else
                    {
                        // Connection closed
                        break;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"[UnityTCPClient] Receive error: {e.Message}");
                    break;
                }
                
                Thread.Sleep(10);
            }
            
            // Disconnected
            isConnected = false;
            UnityMainThreadDispatcher.Enqueue(() => OnConnectionStatusChanged?.Invoke(false));
        }
        
        void ProcessMessage(string message)
        {
            try
            {
                JObject json = JObject.Parse(message);
                string messageType = json["type"]?.ToString();
                
                switch (messageType)
                {
                    case "pointcloud":
                        receivedPointClouds++;
                        OnPointCloudReceived?.Invoke(json);
                        break;
                        
                    case "joint_state":
                        receivedJointStates++;
                        OnJointStateReceived?.Invoke(json);
                        break;
                        
                    case "rgb_image":
                        OnRGBImageReceived?.Invoke(json);
                        break;
                        
                    case "depth_image":
                        OnDepthImageReceived?.Invoke(json);
                        break;
                        
                    case "pong":
                        Debug.Log($"[UnityTCPClient] Received pong at {json["timestamp"]}");
                        break;
                        
                    default:
                        Debug.LogWarning($"[UnityTCPClient] Unknown message type: {messageType}");
                        break;
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[UnityTCPClient] Error processing message: {e.Message}");
            }
        }
        
        public void SendCommand(string type, object data)
        {
            if (!isConnected || stream == null) return;
            
            try
            {
                var message = new
                {
                    type = type,
                    data = data,
                    timestamp = Time.time
                };
                
                string json = JsonConvert.SerializeObject(message) + "\n";
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush();
            }
            catch (Exception e)
            {
                Debug.LogError($"[UnityTCPClient] Send error: {e.Message}");
                isConnected = false;
            }
        }
        
        public void SendTargetPose(Vector3 position, Quaternion rotation)
        {
            var poseData = new
            {
                x = position.x,
                y = position.y,
                z = position.z,
                qx = rotation.x,
                qy = rotation.y,
                qz = rotation.z,
                qw = rotation.w
            };
            
            SendCommand("target_pose", poseData);
        }
        
        public void SendTrajectory(float[] jointPositions, float duration)
        {
            var trajectoryData = new
            {
                positions = jointPositions,
                duration = duration
            };
            
            SendCommand("trajectory", trajectoryData);
        }
        
        void OnDestroy()
        {
            shouldReconnect = false;
            Disconnect();
        }
        
        void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                Disconnect();
            }
            else if (autoConnect)
            {
                ConnectToServer();
            }
        }
        
        public void Disconnect()
        {
            isConnected = false;
            
            try
            {
                if (stream != null)
                {
                    stream.Close();
                    stream = null;
                }
                
                if (tcpClient != null)
                {
                    tcpClient.Close();
                    tcpClient = null;
                }
                
                if (receiveThread != null && receiveThread.IsAlive)
                {
                    receiveThread.Join(1000);
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[UnityTCPClient] Disconnect error: {e.Message}");
            }
        }
        
        void OnGUI()
        {
            // Status display
            int y = 10;
            int lineHeight = 20;
            
            GUI.Box(new Rect(10, y, 300, 120), "TCP Bridge Status");
            y += 25;
            
            GUI.Label(new Rect(20, y, 280, lineHeight), 
                $"Connection: {(isConnected ? "Connected" : "Disconnected")}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, 280, lineHeight), 
                $"Server: {serverIP}:{serverPort}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, 280, lineHeight), 
                $"Point Clouds: {receivedPointClouds}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, 280, lineHeight), 
                $"Joint States: {receivedJointStates}");
        }
    }
    
    // Helper class for executing callbacks on the main thread
    public class UnityMainThreadDispatcher : MonoBehaviour
    {
        private static readonly Queue<Action> actions = new Queue<Action>();
        private static UnityMainThreadDispatcher instance;
        
        void Awake()
        {
            if (instance == null)
            {
                instance = this;
                DontDestroyOnLoad(gameObject);
            }
        }
        
        void Update()
        {
            lock (actions)
            {
                while (actions.Count > 0)
                {
                    actions.Dequeue()?.Invoke();
                }
            }
        }
        
        public static void Enqueue(Action action)
        {
            lock (actions)
            {
                actions.Enqueue(action);
            }
            
            // Create instance if needed
            if (instance == null)
            {
                GameObject go = new GameObject("UnityMainThreadDispatcher");
                instance = go.AddComponent<UnityMainThreadDispatcher>();
            }
        }
    }
}