using System;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using SmartTeaching.RobotMotion.Presets;

namespace SmartTeaching.RobotMotion.ROS2
{
    /// <summary>
    /// ROS2 communication bridge for robot motion control
    /// </summary>
    public class ROS2MotionBridge : MonoBehaviour
    {
        [Header("Connection Settings")]
        [SerializeField] private string rosIP = "192.168.0.173";
        [SerializeField] private int tcpPort = 10000;
        [SerializeField] private int udpPort = 10001;
        [SerializeField] private float connectionTimeout = 5.0f;
        [SerializeField] private float heartbeatInterval = 1.0f;
        
        [Header("Topic Configuration")]
        [SerializeField] private string trajectoryTopic = "/rb10_joint_trajectory";
        [SerializeField] private string stateTopic = "/rb10_joint_states";
        [SerializeField] private string commandTopic = "/rb10_motion_command";
        [SerializeField] private string feedbackTopic = "/rb10_motion_feedback";
        
        // Connection State
        private ROSConnection ros;
        private TcpClient tcpClient;
        private UdpClient udpClient;
        private bool isConnected = false;
        public bool IsConnected => isConnected;
        private DateTime lastHeartbeat;
        
        // Motion Execution State
        private MotionExecutionState currentExecution;
        private Queue<MotionCommand> commandQueue = new Queue<MotionCommand>();
        
        // Robot State
        private RobotState currentRobotState = new RobotState();
        
        // Events
        public event Action<bool> OnConnectionChanged;
        public event Action<RobotState> OnRobotStateUpdated;
        public event Action<ExecutionStatus> OnExecutionStatusChanged;
        public event Action<string> OnErrorReceived;
        
        #region Initialization
        
        void Start()
        {
            InitializeROSConnection();
            StartCoroutine(ConnectionMonitor());
            StartCoroutine(StateUpdateLoop());
        }
        
        private void InitializeROSConnection()
        {
            try
            {
                ros = ROSConnection.GetOrCreateInstance();
                if (ros != null)
                {
                    ros.ConnectOnStart = false;
                    Debug.Log("[ROS2MotionBridge] ROSConnection initialized successfully");
                }
                else
                {
                    Debug.LogWarning("[ROS2MotionBridge] ROSConnection is null - ROS features disabled");
                    enabled = false;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ROS2MotionBridge] Failed to initialize ROSConnection: {e.Message}");
                Debug.LogWarning("[ROS2MotionBridge] ROS features will be disabled. Check if ROS-TCP-Connector package is properly installed.");
                enabled = false;
            }
        }
        
        #endregion
        
        #region Connection Management
        
        public async Task<bool> ConnectToROS()
        {
            try
            {
                Debug.Log($"[ROS2Bridge] Connecting to {rosIP}:{tcpPort}...");
                
                // Connect via Unity ROS-TCP-Connector
                ros.Connect(rosIP, tcpPort);
                
                // Wait for connection
                float elapsed = 0;
                while (!ros.HasConnectionThread && elapsed < connectionTimeout)
                {
                    await Task.Delay(100);
                    elapsed += 0.1f;
                }
                
                if (!ros.HasConnectionThread)
                {
                    throw new TimeoutException("ROS2 connection timeout");
                }
                
                // Setup UDP for real-time status
                udpClient = new UdpClient(udpPort);
                udpClient.Connect(rosIP, udpPort);
                
                isConnected = true;
                lastHeartbeat = DateTime.Now;
                
                OnConnectionChanged?.Invoke(true);
                Debug.Log("[ROS2Bridge] Connected successfully");
                
                // Request initial state
                await RequestRobotState();
                
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ROS2Bridge] Connection failed: {ex.Message}");
                OnErrorReceived?.Invoke($"Connection failed: {ex.Message}");
                return false;
            }
        }
        
        public void Disconnect()
        {
            if (isConnected)
            {
                SendCommand(new MotionCommand { type = CommandType.Disconnect });
                
                ros?.Disconnect();
                tcpClient?.Close();
                udpClient?.Close();
                
                isConnected = false;
                OnConnectionChanged?.Invoke(false);
                
                Debug.Log("[ROS2Bridge] Disconnected");
            }
        }
        
        private System.Collections.IEnumerator ConnectionMonitor()
        {
            while (true)
            {
                if (isConnected)
                {
                    var timeSinceHeartbeat = (DateTime.Now - lastHeartbeat).TotalSeconds;
                    if (timeSinceHeartbeat > heartbeatInterval * 3)
                    {
                        Debug.LogWarning("[ROS2Bridge] Connection lost (heartbeat timeout)");
                        HandleConnectionLost();
                    }
                    
                    SendHeartbeat();
                }
                
                yield return new WaitForSeconds(heartbeatInterval);
            }
        }
        
        private void SendHeartbeat()
        {
            // Send heartbeat command
            SendCommand(new MotionCommand { type = CommandType.Heartbeat });
        }
        
        private void HandleConnectionLost()
        {
            isConnected = false;
            OnConnectionChanged?.Invoke(false);
            
            _ = ReconnectAsync();
        }
        
        private async Task ReconnectAsync()
        {
            for (int i = 0; i < 3; i++)
            {
                await Task.Delay(2000);
                
                if (await ConnectToROS())
                {
                    Debug.Log("[ROS2Bridge] Reconnection successful");
                    return;
                }
            }
            
            Debug.LogError("[ROS2Bridge] Reconnection failed after 3 attempts");
        }
        
        #endregion
        
        #region Motion Execution
        
        public async Task<ExecutionResult> SendMotionTrajectory(MotionPreset preset)
        {
            if (!isConnected)
            {
                return new ExecutionResult
                {
                    success = false,
                    error = "Not connected to ROS2"
                };
            }
            
            try
            {
                var validation = ValidateMotion(preset);
                if (!validation.isValid)
                {
                    return new ExecutionResult
                    {
                        success = false,
                        error = validation.error
                    };
                }
                
                // Convert to ROS2 trajectory format
                var trajectory = ConvertToROSTrajectory(preset);
                
                // Send trajectory (simplified for now)
                SendTrajectory(trajectory);
                
                currentExecution = new MotionExecutionState
                {
                    presetId = preset.presetId,
                    startTime = DateTime.Now,
                    totalDuration = preset.motionData.totalDuration,
                    status = ExecutionStatus.Executing
                };
                
                OnExecutionStatusChanged?.Invoke(ExecutionStatus.Executing);
                
                var result = await WaitForExecutionComplete();
                
                return result;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ROS2Bridge] Motion execution failed: {ex.Message}");
                return new ExecutionResult
                {
                    success = false,
                    error = ex.Message
                };
            }
        }
        
        private JointTrajectory ConvertToROSTrajectory(MotionPreset preset)
        {
            var trajectory = new JointTrajectory();
            
            trajectory.jointNames = new string[]
            {
                "joint1", "joint2", "joint3",
                "joint4", "joint5", "joint6"
            };
            
            var points = new List<JointTrajectoryPoint>();
            
            foreach (var keyframe in preset.motionData.keyframes)
            {
                var point = new JointTrajectoryPoint();
                
                point.positions = new double[6];
                for (int i = 0; i < 6; i++)
                {
                    point.positions[i] = keyframe.jointValues[i] * Mathf.Deg2Rad;
                }
                
                point.velocities = CalculateVelocities(
                    preset.motionData.keyframes,
                    keyframe
                );
                
                point.timeFromStart = keyframe.time;
                
                points.Add(point);
            }
            
            trajectory.points = points.ToArray();
            
            return trajectory;
        }
        
        private double[] CalculateVelocities(
            List<MotionKeyframe> keyframes,
            MotionKeyframe current)
        {
            var velocities = new double[6];
            
            int index = keyframes.IndexOf(current);
            
            if (index > 0 && index < keyframes.Count - 1)
            {
                var prev = keyframes[index - 1];
                var next = keyframes[index + 1];
                float dt = next.time - prev.time;
                
                for (int i = 0; i < 6; i++)
                {
                    float dAngle = (next.jointValues[i] - prev.jointValues[i]) * Mathf.Deg2Rad;
                    velocities[i] = dAngle / dt;
                }
            }
            
            return velocities;
        }
        
        public void StopMotion()
        {
            if (!isConnected) return;
            
            SendCommand(new MotionCommand { type = CommandType.Stop });
            
            if (currentExecution != null)
            {
                currentExecution.status = ExecutionStatus.Stopped;
                OnExecutionStatusChanged?.Invoke(ExecutionStatus.Stopped);
            }
        }
        
        public void PauseMotion()
        {
            if (!isConnected) return;
            
            SendCommand(new MotionCommand { type = CommandType.Pause });
            
            if (currentExecution != null)
            {
                currentExecution.status = ExecutionStatus.Paused;
                OnExecutionStatusChanged?.Invoke(ExecutionStatus.Paused);
            }
        }
        
        public void ResumeMotion()
        {
            if (!isConnected) return;
            
            SendCommand(new MotionCommand { type = CommandType.Resume });
            
            if (currentExecution != null)
            {
                currentExecution.status = ExecutionStatus.Executing;
                OnExecutionStatusChanged?.Invoke(ExecutionStatus.Executing);
            }
        }
        
        #endregion
        
        #region Status Monitoring
        
        private async Task<RobotState> RequestRobotState()
        {
            SendCommand(new MotionCommand { type = CommandType.GetState });
            
            await Task.Delay(100);
            
            return currentRobotState;
        }
        
        private System.Collections.IEnumerator StateUpdateLoop()
        {
            while (true)
            {
                if (isConnected && currentExecution != null)
                {
                    if (currentExecution.status == ExecutionStatus.Executing)
                    {
                        var elapsed = (DateTime.Now - currentExecution.startTime).TotalSeconds;
                        currentExecution.progress = (float)(elapsed / currentExecution.totalDuration);
                        
                        if (currentExecution.progress >= 1.0f)
                        {
                            currentExecution.status = ExecutionStatus.Completed;
                            OnExecutionStatusChanged?.Invoke(ExecutionStatus.Completed);
                        }
                    }
                }
                
                yield return new WaitForSeconds(0.1f);
            }
        }
        
        #endregion
        
        #region Safety & Validation
        
        private ValidationResult ValidateMotion(MotionPreset preset)
        {
            var result = new ValidationResult { isValid = true };
            
            foreach (var keyframe in preset.motionData.keyframes)
            {
                for (int i = 0; i < 6; i++)
                {
                    if (!IsWithinJointLimits(i, keyframe.jointValues[i]))
                    {
                        result.isValid = false;
                        result.error = $"Joint {i + 1} exceeds limits at time {keyframe.time}s";
                        return result;
                    }
                }
            }
            
            for (int i = 1; i < preset.motionData.keyframes.Count; i++)
            {
                var prev = preset.motionData.keyframes[i - 1];
                var curr = preset.motionData.keyframes[i];
                float dt = curr.time - prev.time;
                
                for (int j = 0; j < 6; j++)
                {
                    float velocity = Mathf.Abs(curr.jointValues[j] - prev.jointValues[j]) / dt;
                    if (velocity > GetMaxVelocity(j))
                    {
                        result.isValid = false;
                        result.error = $"Joint {j + 1} velocity exceeds limit at time {curr.time}s";
                        return result;
                    }
                }
            }
            
            if (!CheckCollisionFree(preset))
            {
                result.isValid = false;
                result.error = "Motion contains potential collisions";
                return result;
            }
            
            return result;
        }
        
        private bool IsWithinJointLimits(int jointIndex, float angle)
        {
            float[,] jointLimits = new float[,]
            {
                { -360, 360 },
                { -130, 130 },
                { -150, 150 },
                { -360, 360 },
                { -130, 130 },
                { -360, 360 }
            };
            
            return angle >= jointLimits[jointIndex, 0] &&
                   angle <= jointLimits[jointIndex, 1];
        }
        
        private float GetMaxVelocity(int jointIndex)
        {
            float[] maxVelocities = new float[]
            {
                150, 150, 180, 225, 225, 350
            };
            
            return maxVelocities[jointIndex];
        }
        
        private bool CheckCollisionFree(MotionPreset preset)
        {
            // Simplified collision check
            return true;
        }
        
        #endregion
        
        #region Helper Methods
        
        private void SendCommand(MotionCommand command)
        {
            // Simplified command sending
            Debug.Log($"[ROS2Bridge] Sending command: {command.type}");
        }
        
        private void SendTrajectory(JointTrajectory trajectory)
        {
            // Simplified trajectory sending
            Debug.Log($"[ROS2Bridge] Sending trajectory with {trajectory.points.Length} points");
        }
        
        private async Task<ExecutionResult> WaitForExecutionComplete()
        {
            float timeout = currentExecution.totalDuration + 5.0f;
            float elapsed = 0;
            
            while (elapsed < timeout)
            {
                if (currentExecution.status == ExecutionStatus.Completed)
                {
                    return new ExecutionResult
                    {
                        success = true,
                        executionTime = elapsed
                    };
                }
                
                if (currentExecution.status == ExecutionStatus.Error ||
                    currentExecution.status == ExecutionStatus.Stopped)
                {
                    return new ExecutionResult
                    {
                        success = false,
                        error = currentRobotState.errorMessage ?? "Execution stopped"
                    };
                }
                
                await Task.Delay(100);
                elapsed += 0.1f;
            }
            
            return new ExecutionResult
            {
                success = false,
                error = "Execution timeout"
            };
        }
        
        #endregion
        
        void OnDestroy()
        {
            Disconnect();
        }
        
        #region Data Classes
        
        public class RobotState
        {
            public DateTime timestamp;
            public float[] jointPositions = new float[6];
            public float[] jointVelocities = new float[6];
            public float[] jointEfforts = new float[6];
            public Vector3 tcpPosition;
            public Quaternion tcpRotation;
            public bool isMoving;
            public bool hasError;
            public string errorMessage;
        }
        
        public class MotionExecutionState
        {
            public string presetId;
            public DateTime startTime;
            public float totalDuration;
            public float progress;
            public ExecutionStatus status;
        }
        
        public enum ExecutionStatus
        {
            Idle,
            Executing,
            Paused,
            Completed,
            Stopped,
            Error
        }
        
        public class ExecutionResult
        {
            public bool success;
            public string error;
            public float executionTime;
        }
        
        public class ValidationResult
        {
            public bool isValid;
            public string error;
        }
        
        public class MotionCommand
        {
            public CommandType type;
            public string data;
        }
        
        public enum CommandType
        {
            Execute,
            Stop,
            Pause,
            Resume,
            GetState,
            Disconnect,
            Heartbeat
        }
        
        // Simplified ROS message structures
        public class JointTrajectory
        {
            public string[] jointNames;
            public JointTrajectoryPoint[] points;
        }
        
        public class JointTrajectoryPoint
        {
            public double[] positions;
            public double[] velocities;
            public float timeFromStart;
        }
        
        #endregion
    }
}