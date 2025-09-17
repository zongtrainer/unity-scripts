using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using System;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
using Debug = UnityEngine.Debug;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Manages ROS connection to Docker container with FastDDS configuration
    /// </summary>
    public class ROSDockerConnector : MonoBehaviour
    {
        [Header("Docker Container Settings")]
        [SerializeField] private string containerName = "smart1";
        [SerializeField] private string containerIP = "172.17.0.2"; // Default Docker network
        [SerializeField] private bool autoDetectContainerIP = true;
        
        [Header("ROS2 DDS Configuration")]
        [SerializeField] private int rosDomainId = 42; // Match container setting
        [SerializeField] private string rmwImplementation = "rmw_fastrtps_cpp";
        [SerializeField] private bool useLocalHostOnly = false;
        
        [Header("Connection Settings")]
        [SerializeField] private string rosEndpointHost = "localhost";
        [SerializeField] private int rosEndpointPort = 10000;
        [SerializeField] private float connectionTimeout = 10f;
        [SerializeField] private bool autoStartEndpoint = true;
        
        [Header("FastDDS Settings")]
        #pragma warning disable 0414
        [SerializeField] private int maxBufferSize = 4194304; // 4MB
        [SerializeField] private int sendBufferSize = 4194304;
        [SerializeField] private int receiveBufferSize = 4194304;
        #pragma warning restore 0414
        
        [Header("Debug")]
        [SerializeField] private bool verboseLogging = true;
        [SerializeField] private string connectionStatus = "Not Connected";
        [SerializeField] private bool isEndpointRunning = false;
        [SerializeField] private bool isContainerRunning = false;
        
        private ROSConnection ros;
        private Process endpointProcess;
        private float connectionStartTime;
        
        void Awake()
        {
            // Set DDS environment variables
            ConfigureDDSEnvironment();
        }
        
        void Start()
        {
            // Check Docker container status
            CheckDockerContainer();
            
            // Auto-detect container IP if needed
            if (autoDetectContainerIP)
            {
                DetectContainerIP();
            }
            
            // Start ROS TCP Endpoint if needed
            if (autoStartEndpoint)
            {
                StartROSTCPEndpoint();
            }
            
            // Configure and connect to ROS
            ConfigureROSConnection();
            
            // Start monitoring
            InvokeRepeating(nameof(MonitorConnection), 2f, 2f);
        }
        
        void ConfigureDDSEnvironment()
        {
            // Set ROS2 environment variables
            Environment.SetEnvironmentVariable("ROS_DOMAIN_ID", rosDomainId.ToString());
            Environment.SetEnvironmentVariable("RMW_IMPLEMENTATION", rmwImplementation);
            
            if (useLocalHostOnly)
            {
                Environment.SetEnvironmentVariable("ROS_LOCALHOST_ONLY", "1");
            }
            else
            {
                Environment.SetEnvironmentVariable("ROS_LOCALHOST_ONLY", "0");
            }
            
            // FastDDS specific settings
            Environment.SetEnvironmentVariable("FASTRTPS_DEFAULT_PROFILES_FILE", 
                Application.dataPath + "/StreamingAssets/fastdds.xml");
            
            // Set buffer sizes
            Environment.SetEnvironmentVariable("FASTDDS_STATISTICS", "HISTORY_LATENCY_TOPIC");
            Environment.SetEnvironmentVariable("RMW_FASTRTPS_USE_QOS_FROM_XML", "1");
            
            if (verboseLogging)
            {
                Debug.Log($"[ROSDockerConnector] DDS Environment configured:");
                Debug.Log($"  - ROS_DOMAIN_ID: {rosDomainId}");
                Debug.Log($"  - RMW_IMPLEMENTATION: {rmwImplementation}");
                Debug.Log($"  - ROS_LOCALHOST_ONLY: {useLocalHostOnly}");
            }
        }
        
        void CheckDockerContainer()
        {
            try
            {
                // Check if Docker container is running
                Process process = new Process();
                process.StartInfo.FileName = "docker";
                process.StartInfo.Arguments = $"ps --filter name={containerName} --format \"{{{{.Status}}}}\"";
                process.StartInfo.UseShellExecute = false;
                process.StartInfo.RedirectStandardOutput = true;
                process.StartInfo.CreateNoWindow = true;
                
                process.Start();
                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                
                isContainerRunning = output.Contains("Up");
                
                if (verboseLogging)
                {
                    Debug.Log($"[ROSDockerConnector] Docker container '{containerName}' status: {(isContainerRunning ? "Running" : "Not Running")}");
                }
                
                if (!isContainerRunning)
                {
                    Debug.LogWarning($"[ROSDockerConnector] Docker container '{containerName}' is not running!");
                    Debug.LogWarning("Please start the container with: docker start smart1");
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[ROSDockerConnector] Failed to check Docker container: {e.Message}");
            }
        }
        
        void DetectContainerIP()
        {
            try
            {
                Process process = new Process();
                process.StartInfo.FileName = "docker";
                process.StartInfo.Arguments = $"inspect -f '{{{{range .NetworkSettings.Networks}}}}{{{{.IPAddress}}}}{{{{end}}}}' {containerName}";
                process.StartInfo.UseShellExecute = false;
                process.StartInfo.RedirectStandardOutput = true;
                process.StartInfo.CreateNoWindow = true;
                
                process.Start();
                string output = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit();
                
                if (!string.IsNullOrEmpty(output) && output != "''")
                {
                    containerIP = output.Replace("'", "");
                    if (verboseLogging)
                    {
                        Debug.Log($"[ROSDockerConnector] Detected container IP: {containerIP}");
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ROSDockerConnector] Failed to detect container IP: {e.Message}");
            }
        }
        
        void StartROSTCPEndpoint()
        {
            try
            {
                // Check if endpoint is already running
                if (IsPortInUse(rosEndpointPort))
                {
                    isEndpointRunning = true;
                    Debug.Log($"[ROSDockerConnector] ROS TCP Endpoint already running on port {rosEndpointPort}");
                    return;
                }
                
                // Start ROS TCP Endpoint in Docker container
                string command = $"exec -d {containerName} ros2 run ros_tcp_endpoint default_server_endpoint " +
                                $"--ros-args -p ROS_IP:={containerIP} -p ROS_TCP_PORT:={rosEndpointPort}";
                
                Process process = new Process();
                process.StartInfo.FileName = "docker";
                process.StartInfo.Arguments = command;
                process.StartInfo.UseShellExecute = false;
                process.StartInfo.CreateNoWindow = true;
                
                process.Start();
                
                // Wait a moment for the endpoint to start
                System.Threading.Thread.Sleep(2000);
                
                isEndpointRunning = true;
                Debug.Log($"[ROSDockerConnector] Started ROS TCP Endpoint in container");
            }
            catch (Exception e)
            {
                Debug.LogError($"[ROSDockerConnector] Failed to start ROS TCP Endpoint: {e.Message}");
                Debug.LogError("You may need to start it manually in the Docker container:");
                Debug.LogError($"docker exec {containerName} ros2 run ros_tcp_endpoint default_server_endpoint");
            }
        }
        
        bool IsPortInUse(int port)
        {
            try
            {
                using (TcpClient tcpClient = new TcpClient())
                {
                    var result = tcpClient.BeginConnect("localhost", port, null, null);
                    bool success = result.AsyncWaitHandle.WaitOne(500);
                    if (success)
                    {
                        tcpClient.EndConnect(result);
                        return true;
                    }
                    return false;
                }
            }
            catch
            {
                return false;
            }
        }
        
        void ConfigureROSConnection()
        {
            connectionStartTime = Time.time;
            
            // Determine the host to connect to
            string hostToUse = isContainerRunning ? containerIP : rosEndpointHost;
            
            // Configure ROS-TCP connection
            ros = ROSConnection.GetOrCreateInstance();
            ros.RosIPAddress = hostToUse;
            ros.RosPort = rosEndpointPort;
            ros.ConnectOnStart = true;
            // ShowHUD property removed in newer versions - use debug logging instead
            ros.KeepaliveTime = 1f;
            ros.NetworkTimeoutSeconds = connectionTimeout;
            ros.SleepTimeSeconds = 0.001f; // 1ms for low latency
            
            connectionStatus = "Connecting...";
            
            Debug.Log($"[ROSDockerConnector] Connecting to ROS at {hostToUse}:{rosEndpointPort}");
        }
        
        void MonitorConnection()
        {
            if (ros != null && ros.HasConnectionThread)
            {
                connectionStatus = "Connected";
                
                // Log successful connection once
                if (Time.time - connectionStartTime < 5f && verboseLogging)
                {
                    Debug.Log($"[ROSDockerConnector] Successfully connected to ROS!");
                    Debug.Log($"[ROSDockerConnector] Domain ID: {rosDomainId}");
                }
            }
            else
            {
                if (Time.time - connectionStartTime > connectionTimeout)
                {
                    connectionStatus = "Connection Failed";
                    Debug.LogError("[ROSDockerConnector] Failed to connect to ROS TCP Endpoint!");
                    Debug.LogError("Please ensure:");
                    Debug.LogError("1. Docker container 'smart1' is running");
                    Debug.LogError("2. ROS TCP Endpoint is running in the container");
                    Debug.LogError("3. Network connectivity is working");
                }
                else
                {
                    connectionStatus = "Connecting...";
                }
            }
        }
        
        public void RestartConnection()
        {
            Debug.Log("[ROSDockerConnector] Restarting ROS connection...");
            
            if (ros != null)
            {
                ros.Disconnect();
            }
            
            // Re-check container
            CheckDockerContainer();
            
            // Re-detect IP
            if (autoDetectContainerIP)
            {
                DetectContainerIP();
            }
            
            // Restart endpoint if needed
            if (autoStartEndpoint && !isEndpointRunning)
            {
                StartROSTCPEndpoint();
            }
            
            // Reconnect
            ConfigureROSConnection();
        }
        
        void OnGUI()
        {
            if (!verboseLogging) return;
            
            int y = Screen.height - 150;
            int width = 400;
            
            GUI.Box(new Rect(10, y, width, 140), "ROS Docker Connection");
            y += 25;
            
            GUI.Label(new Rect(20, y, width - 20, 20), 
                $"Status: {connectionStatus}");
            y += 20;
            
            GUI.Label(new Rect(20, y, width - 20, 20), 
                $"Container: {containerName} ({(isContainerRunning ? "Running" : "Not Running")})");
            y += 20;
            
            GUI.Label(new Rect(20, y, width - 20, 20), 
                $"Container IP: {containerIP}");
            y += 20;
            
            GUI.Label(new Rect(20, y, width - 20, 20), 
                $"Domain ID: {rosDomainId}");
            y += 20;
            
            GUI.Label(new Rect(20, y, width - 20, 20), 
                $"Endpoint: {(isEndpointRunning ? "Running" : "Not Running")} on port {rosEndpointPort}");
        }
        
        void OnDestroy()
        {
            if (endpointProcess != null && !endpointProcess.HasExited)
            {
                endpointProcess.Kill();
            }
        }
    }
}