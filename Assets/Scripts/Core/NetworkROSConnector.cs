using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using System.Collections;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Network-aware ROS connector that properly configures the connection
    /// for Docker-host communication
    /// </summary>
    public class NetworkROSConnector : MonoBehaviour
    {
        [Header("Network Configuration")]
        [SerializeField] private string rosHost = "127.0.0.1"; // Change to localhost for local Docker
        [SerializeField] private int rosPort = 10000;
        
        [Header("Connection Status")]
        [SerializeField] private bool isConnected = false;
        [SerializeField] private string connectionStatus = "Not connected";
        [SerializeField] private float connectionAttempts = 0;
        
        private ROSConnection ros;
        
        void Awake()
        {
            // Ensure this runs before other ROS components
            InitializeROSConnection();
        }
        
        void InitializeROSConnection()
        {
            Debug.Log($"[NetworkROSConnector] Initializing ROS connection to {rosHost}:{rosPort}");
            
            // Get the ROSConnection instance
            ros = ROSConnection.GetOrCreateInstance();
            
            // Configure the connection for Docker environment
            // Since Docker is running on the same host, use localhost
            ros.RosIPAddress = rosHost;
            ros.RosPort = rosPort;
            
            // Apply settings immediately
            ros.Connect();
            
            // Start connection monitoring
            StartCoroutine(MonitorConnection());
            
            Debug.Log($"[NetworkROSConnector] ROS Connection configured: {ros.RosIPAddress}:{ros.RosPort}");
        }
        
        IEnumerator MonitorConnection()
        {
            while (true)
            {
                connectionAttempts++;
                
                // Check if we have a connection thread
                if (ros != null && ros.HasConnectionThread)
                {
                    if (!isConnected)
                    {
                        isConnected = true;
                        connectionStatus = $"Connected to {rosHost}:{rosPort}";
                        Debug.Log($"[NetworkROSConnector] Successfully connected to ROS at {rosHost}:{rosPort}");
                        
                        // Log available topics after connection
                        LogConnectionDetails();
                    }
                }
                else
                {
                    if (isConnected)
                    {
                        isConnected = false;
                        connectionStatus = "Connection lost";
                        Debug.LogWarning("[NetworkROSConnector] Lost connection to ROS");
                    }
                    else
                    {
                        connectionStatus = $"Attempting connection... (attempt {connectionAttempts})";
                        Debug.Log($"[NetworkROSConnector] Waiting for connection... (attempt {connectionAttempts})");
                    }
                    
                    // Retry connection
                    if (connectionAttempts % 5 == 0) // Every 5 attempts
                    {
                        Debug.Log("[NetworkROSConnector] Retrying connection...");
                        ros.Connect();
                    }
                }
                
                yield return new WaitForSeconds(2f);
            }
        }
        
        void LogConnectionDetails()
        {
            Debug.Log("[NetworkROSConnector] === Connection Details ===");
            Debug.Log($"  ROS IP: {ros.RosIPAddress}");
            Debug.Log($"  ROS Port: {ros.RosPort}");
            Debug.Log($"  Has Connection Thread: {ros.HasConnectionThread}");
            Debug.Log($"  Show HUD: {ros.ShowHud}");
            Debug.Log("==========================");
        }
        
        void OnGUI()
        {
            // Display connection status
            int y = 10;
            GUI.Box(new Rect(10, y, 300, 80), "ROS Network Connection");
            y += 25;
            
            GUI.Label(new Rect(20, y, 280, 20), connectionStatus);
            y += 20;
            
            GUI.Label(new Rect(20, y, 280, 20), $"Host: {rosHost}:{rosPort}");
            y += 20;
            
            if (!isConnected)
            {
                if (GUI.Button(new Rect(20, y, 100, 20), "Retry"))
                {
                    ros.Connect();
                    connectionAttempts = 0;
                }
            }
        }
        
        public bool IsConnected => isConnected;
        
        void OnApplicationQuit()
        {
            if (ros != null)
            {
                ros.Disconnect();
            }
        }
    }
}