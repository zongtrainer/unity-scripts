using System;
using UnityEngine;
using RosSharp.RosBridgeClient;
using RosSharp.RosBridgeClient.MessageTypes.Std;

namespace SmartTeaching.Motion.Yaml
{
    public class ROS2YamlBridge : MonoBehaviour
    {
        [Header("ROS2 Settings")]
        public string rosConnectionUrl = "ws://localhost:9090";
        public string yamlMotionTopic = "/robot_motion/yaml_command";
        public string feedbackTopic = "/robot_motion/feedback";
        
        [Header("Connection Status")]
        public bool isConnected = false;
        public string connectionStatus = "Disconnected";
        
        private RosSocket rosSocket;
        private string yamlPublisherId;
        private string feedbackSubscriberId;
        
        // Events
        public static event Action<string> OnConnectionStatusChanged;
        public static event Action<string> OnMessagePublished;
        public static event Action<string> OnFeedbackReceived;
        public static event Action<string> OnError;
        
        void Start()
        {
            ConnectToROS2();
        }
        
        public void ConnectToROS2()
        {
            try
            {
                rosSocket = new RosSocket(new RosSharp.RosBridgeClient.Protocols.WebSocketNetProtocol(rosConnectionUrl));
                
                // Advertise YAML motion topic
                yamlPublisherId = rosSocket.Advertise<RosSharp.RosBridgeClient.MessageTypes.Std.String>(yamlMotionTopic);
                
                // Subscribe to feedback
                feedbackSubscriberId = rosSocket.Subscribe<RosSharp.RosBridgeClient.MessageTypes.Std.String>(
                    feedbackTopic, 
                    FeedbackMessageHandler
                );
                
                isConnected = true;
                connectionStatus = $"Connected to {rosConnectionUrl}";
                OnConnectionStatusChanged?.Invoke(connectionStatus);
                
                Debug.Log($"[ROS2YamlBridge] Connected to ROS2 at {rosConnectionUrl}");
            }
            catch (Exception e)
            {
                isConnected = false;
                connectionStatus = $"Connection failed: {e.Message}";
                OnConnectionStatusChanged?.Invoke(connectionStatus);
                OnError?.Invoke(e.Message);
                
                Debug.LogError($"[ROS2YamlBridge] Connection failed: {e.Message}");
            }
        }
        
        public void PublishYamlMotion(string yamlContent)
        {
            if (!isConnected)
            {
                Debug.LogError("[ROS2YamlBridge] Not connected to ROS2");
                OnError?.Invoke("Not connected to ROS2");
                return;
            }
            
            if (string.IsNullOrEmpty(yamlContent))
            {
                Debug.LogError("[ROS2YamlBridge] Cannot publish empty YAML content");
                OnError?.Invoke("Empty YAML content");
                return;
            }
            
            try
            {
                var message = new RosSharp.RosBridgeClient.MessageTypes.Std.String
                {
                    data = yamlContent
                };
                
                rosSocket.Publish(yamlPublisherId, message);
                
                string msg = $"Published YAML motion ({yamlContent.Length} bytes)";
                OnMessagePublished?.Invoke(msg);
                
                Debug.Log($"[ROS2YamlBridge] {msg} to {yamlMotionTopic}");
            }
            catch (Exception e)
            {
                string errorMsg = $"Publish failed: {e.Message}";
                OnError?.Invoke(errorMsg);
                Debug.LogError($"[ROS2YamlBridge] {errorMsg}");
            }
        }
        
        public void PublishYamlMotionData(YamlMotionData motionData)
        {
            var serializer = GetComponent<YamlMotionSerializer>();
            if (serializer == null)
            {
                serializer = gameObject.AddComponent<YamlMotionSerializer>();
            }
            
            string yamlContent = serializer.SerializeToYaml(motionData);
            PublishYamlMotion(yamlContent);
        }
        
        public void PublishPresetAsYaml(MotionPreset preset)
        {
            var adapter = GetComponent<YamlPresetAdapter>();
            if (adapter == null)
            {
                adapter = gameObject.AddComponent<YamlPresetAdapter>();
            }
            
            var yamlData = adapter.ConvertPresetToYaml(preset);
            PublishYamlMotionData(yamlData);
        }
        
        private void FeedbackMessageHandler(RosSharp.RosBridgeClient.MessageTypes.Std.String message)
        {
            Debug.Log($"[ROS2YamlBridge] Feedback received: {message.data}");
            OnFeedbackReceived?.Invoke(message.data);
            
            // Parse feedback and update UI
            ProcessFeedback(message.data);
        }
        
        private void ProcessFeedback(string feedback)
        {
            // Parse feedback format: "STATUS:EXECUTING|PROGRESS:50|MESSAGE:Waypoint 3 reached"
            var parts = feedback.Split('|');
            
            foreach (var part in parts)
            {
                var keyValue = part.Split(':');
                if (keyValue.Length == 2)
                {
                    string key = keyValue[0];
                    string value = keyValue[1];
                    
                    switch (key)
                    {
                        case "STATUS":
                            UpdateExecutionStatus(value);
                            break;
                        case "PROGRESS":
                            if (int.TryParse(value, out int progress))
                            {
                                UpdateProgress(progress);
                            }
                            break;
                        case "MESSAGE":
                            DisplayMessage(value);
                            break;
                        case "ERROR":
                            HandleError(value);
                            break;
                    }
                }
            }
        }
        
        private void UpdateExecutionStatus(string status)
        {
            Debug.Log($"[ROS2YamlBridge] Execution status: {status}");
            // Update UI status indicator
        }
        
        private void UpdateProgress(int progressPercent)
        {
            Debug.Log($"[ROS2YamlBridge] Progress: {progressPercent}%");
            // Update UI progress bar
        }
        
        private void DisplayMessage(string message)
        {
            Debug.Log($"[ROS2YamlBridge] Message: {message}");
            // Display in UI message panel
        }
        
        private void HandleError(string error)
        {
            Debug.LogError($"[ROS2YamlBridge] Error: {error}");
            OnError?.Invoke(error);
            // Show error dialog
        }
        
        public void Disconnect()
        {
            if (rosSocket != null)
            {
                try
                {
                    if (!string.IsNullOrEmpty(yamlPublisherId))
                        rosSocket.Unadvertise(yamlPublisherId);
                    
                    if (!string.IsNullOrEmpty(feedbackSubscriberId))
                        rosSocket.Unsubscribe(feedbackSubscriberId);
                    
                    rosSocket.Close();
                    
                    isConnected = false;
                    connectionStatus = "Disconnected";
                    OnConnectionStatusChanged?.Invoke(connectionStatus);
                    
                    Debug.Log("[ROS2YamlBridge] Disconnected from ROS2");
                }
                catch (Exception e)
                {
                    Debug.LogError($"[ROS2YamlBridge] Disconnect error: {e.Message}");
                }
            }
        }
        
        void OnDestroy()
        {
            Disconnect();
        }
        
        void OnApplicationQuit()
        {
            Disconnect();
        }
    }
}