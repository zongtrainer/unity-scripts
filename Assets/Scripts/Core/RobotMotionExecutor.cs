using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using RosMessageTypes.Geometry;
using Unity.Robotics.ROSTCPConnector.MessageGeneration;
using SmartTeaching.Communication;
// Use explicit type alias to avoid ambiguity
using PoseStampedMsg = RosMessageTypes.Geometry.PoseStampedMsg;

namespace SmartTeaching.Core
{
    /// <summary>
    /// 로봇 모션 실행 및 제어 시스템
    /// Rainbow Robotics RB10-1300 전용 최적화
    /// </summary>
    public class RobotMotionExecutor : MonoBehaviour
    {
        #region Configuration
        [Header("Robot Configuration")]
        [SerializeField] private string robotModel = "RB10-1300";
        [SerializeField] private int jointCount = 6;
        [SerializeField] private float maxReach = 1300f; // mm
        
        [Header("Motion Settings")]
        [SerializeField] private float defaultSpeed = 100f; // mm/s
        [SerializeField] private float defaultAcceleration = 200f; // mm/s²
        [SerializeField] private float blendRadius = 10f; // mm
        [SerializeField] private bool useLinearMotion = true;
        
        [Header("Safety Settings")]
        [SerializeField] private bool enableCollisionCheck = true;
        [SerializeField] private bool enableWorkspaceLimits = true;
        #pragma warning disable 0414
        [SerializeField] private float emergencyStopDeceleration = 1000f; // mm/s²
        #pragma warning restore 0414
        [SerializeField] private float safetyMargin = 50f; // mm
        
        [Header("Trajectory Planning")]
        [SerializeField] private int trajectoryResolution = 100; // points per meter
        [SerializeField] private float smoothingFactor = 0.5f;
        [SerializeField] private bool enablePathOptimization = true;
        #endregion

        #region Private Fields
        // Motion state
        private bool isExecutingMotion = false;
        private bool isMotionPaused = false;
        private bool emergencyStopActive = false;
        
        // Current motion data
        private List<Waypoint> currentTrajectory;
        private int currentWaypointIndex;
        private float motionStartTime;
        private float totalMotionDuration;
        
        // Robot state
        private Vector3 currentTCPPosition;
        private Quaternion currentTCPRotation;
        private float[] currentJointAngles;
        private float currentSpeed;
        
        // Motion queue
        private Queue<MotionCommand> motionQueue;
        private MotionCommand activeMotion;
        
        // ROS2 communication
        private ROS2Bridge ros2Bridge;
        
        // Kinematics
        private RobotKinematics kinematics;
        
        // Events
        public event Action<MotionStatus> OnMotionStatusChanged;
        public event Action<Waypoint> OnWaypointReached;
        public event Action<float> OnMotionProgress;
        public event Action<string> OnMotionError;
        #endregion

        #region Unity Lifecycle
        private void Awake()
        {
            InitializeMotionSystem();
        }

        private void Start()
        {
            ConnectToROS2Bridge();
            StartCoroutine(MotionExecutionLoop());
        }

        private void OnDestroy()
        {
            StopAllMotions();
            DisconnectFromROS2Bridge();
        }
        #endregion

        #region Initialization
        private void InitializeMotionSystem()
        {
            motionQueue = new Queue<MotionCommand>();
            currentTrajectory = new List<Waypoint>();
            currentJointAngles = new float[jointCount];
            
            // Initialize kinematics solver
            kinematics = new RobotKinematics(robotModel);
            
            Debug.Log($"[RobotMotionExecutor] Initialized for {robotModel}");
        }

        private void ConnectToROS2Bridge()
        {
            ros2Bridge = FindFirstObjectByType<ROS2Bridge>();
            if (ros2Bridge != null)
            {
                ros2Bridge.OnRobotPoseReceived += UpdateRobotPose;
                ros2Bridge.OnConnectionStatusChanged += HandleConnectionChange;
                
                Debug.Log("[RobotMotionExecutor] Connected to ROS2Bridge");
            }
            else
            {
                Debug.LogError("[RobotMotionExecutor] ROS2Bridge not found!");
            }
        }

        private void DisconnectFromROS2Bridge()
        {
            if (ros2Bridge != null)
            {
                ros2Bridge.OnRobotPoseReceived -= UpdateRobotPose;
                ros2Bridge.OnConnectionStatusChanged -= HandleConnectionChange;
            }
        }
        #endregion

        #region Motion Execution
        public void ExecuteMotion(List<Vector3> positions, List<Quaternion> rotations = null, MotionParameters parameters = null)
        {
            if (positions == null || positions.Count == 0)
            {
                OnMotionError?.Invoke("Empty motion trajectory");
                return;
            }

            // Create motion command
            var command = new MotionCommand
            {
                id = Guid.NewGuid().ToString(),
                type = MotionType.Trajectory,
                waypoints = CreateWaypoints(positions, rotations),
                parameters = parameters ?? new MotionParameters
                {
                    speed = defaultSpeed,
                    acceleration = defaultAcceleration,
                    useLinear = useLinearMotion
                }
            };

            // Add to queue
            motionQueue.Enqueue(command);
            
            Debug.Log($"[RobotMotionExecutor] Queued motion with {command.waypoints.Count} waypoints");
        }

        public void ExecuteJointMotion(float[] targetJoints, float duration = 2.0f)
        {
            if (targetJoints == null || targetJoints.Length != jointCount)
            {
                OnMotionError?.Invoke($"Invalid joint configuration (expected {jointCount} joints)");
                return;
            }

            var command = new MotionCommand
            {
                id = Guid.NewGuid().ToString(),
                type = MotionType.Joint,
                jointTargets = targetJoints,
                parameters = new MotionParameters
                {
                    duration = duration
                }
            };

            motionQueue.Enqueue(command);
        }

        public void ExecuteCircularMotion(Vector3 center, float radius, Vector3 axis, float angleRadians)
        {
            List<Vector3> positions = new List<Vector3>();
            List<Quaternion> rotations = new List<Quaternion>();
            
            int steps = Mathf.Max(36, (int)(angleRadians * 180 / Mathf.PI / 5)); // 5 degree resolution
            
            for (int i = 0; i <= steps; i++)
            {
                float angle = angleRadians * i / steps;
                Vector3 offset = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, axis) * (Vector3.right * radius);
                positions.Add(center + offset);
                
                // Keep tool orientation constant
                rotations.Add(currentTCPRotation);
            }
            
            ExecuteMotion(positions, rotations);
        }

        private IEnumerator MotionExecutionLoop()
        {
            while (true)
            {
                if (!isExecutingMotion && motionQueue.Count > 0 && !emergencyStopActive)
                {
                    activeMotion = motionQueue.Dequeue();
                    yield return StartCoroutine(ExecuteMotionCommand(activeMotion));
                }
                
                yield return new WaitForSeconds(0.1f);
            }
        }

        private IEnumerator ExecuteMotionCommand(MotionCommand command)
        {
            isExecutingMotion = true;
            motionStartTime = Time.time;
            
            OnMotionStatusChanged?.Invoke(new MotionStatus
            {
                isExecuting = true,
                motionId = command.id,
                progress = 0f
            });

            switch (command.type)
            {
                case MotionType.Trajectory:
                    yield return ExecuteTrajectoryMotion(command);
                    break;
                    
                case MotionType.Joint:
                    yield return ExecuteJointMotion(command);
                    break;
                    
                case MotionType.Circular:
                    yield return ExecuteCircularMotion(command);
                    break;
            }

            isExecutingMotion = false;
            
            OnMotionStatusChanged?.Invoke(new MotionStatus
            {
                isExecuting = false,
                motionId = command.id,
                progress = 1f
            });
        }

        private IEnumerator ExecuteTrajectoryMotion(MotionCommand command)
        {
            currentTrajectory = command.waypoints;
            currentWaypointIndex = 0;
            
            // Plan trajectory
            if (enablePathOptimization)
            {
                OptimizeTrajectory(currentTrajectory);
            }
            
            // Calculate total duration
            totalMotionDuration = CalculateMotionDuration(currentTrajectory, command.parameters.speed);
            
            // Send trajectory to robot
            SendTrajectoryToRobot(currentTrajectory, command.parameters);
            
            // Monitor execution
            while (currentWaypointIndex < currentTrajectory.Count)
            {
                if (emergencyStopActive)
                {
                    yield break;
                }
                
                if (isMotionPaused)
                {
                    yield return new WaitUntil(() => !isMotionPaused);
                }
                
                // Check if waypoint reached
                float distanceToWaypoint = Vector3.Distance(
                    currentTCPPosition, 
                    currentTrajectory[currentWaypointIndex].position
                );
                
                if (distanceToWaypoint < blendRadius)
                {
                    OnWaypointReached?.Invoke(currentTrajectory[currentWaypointIndex]);
                    currentWaypointIndex++;
                }
                
                // Update progress
                float progress = (float)currentWaypointIndex / currentTrajectory.Count;
                OnMotionProgress?.Invoke(progress);
                
                yield return new WaitForSeconds(0.05f); // 20Hz monitoring
            }
        }

        private IEnumerator ExecuteJointMotion(MotionCommand command)
        {
            // Create joint trajectory message
            var jointTrajectory = new JointTrajectoryMsg
            {
                joint_names = GetJointNames(),
                points = new JointTrajectoryPointMsg[]
                {
                    new JointTrajectoryPointMsg
                    {
                        positions = command.jointTargets.Select(j => (double)j).ToArray(),
                        time_from_start = new DurationMsg
                        {
                            sec = (int)command.parameters.duration,
                            nanosec = (uint)((command.parameters.duration % 1) * 1e9)
                        }
                    }
                }
            };
            
            // Send to robot
            ros2Bridge?.PublishRobotCommand(jointTrajectory);
            
            // Wait for completion
            yield return new WaitForSeconds(command.parameters.duration);
        }

        private IEnumerator ExecuteCircularMotion(MotionCommand command)
        {
            // Circular motion is converted to trajectory in ExecuteCircularMotion public method
            yield return null;
        }
        #endregion

        #region Trajectory Planning
        private List<Waypoint> CreateWaypoints(List<Vector3> positions, List<Quaternion> rotations)
        {
            var waypoints = new List<Waypoint>();
            
            for (int i = 0; i < positions.Count; i++)
            {
                waypoints.Add(new Waypoint
                {
                    position = positions[i],
                    rotation = (rotations != null && i < rotations.Count) ? rotations[i] : currentTCPRotation,
                    speed = defaultSpeed
                });
            }
            
            return waypoints;
        }

        private void OptimizeTrajectory(List<Waypoint> trajectory)
        {
            if (trajectory.Count < 3) return;
            
            // Smooth trajectory using Bezier curves or splines
            for (int i = 1; i < trajectory.Count - 1; i++)
            {
                Vector3 prev = trajectory[i - 1].position;
                Vector3 curr = trajectory[i].position;
                Vector3 next = trajectory[i + 1].position;
                
                // Apply smoothing
                trajectory[i].position = curr + (prev + next - 2 * curr) * smoothingFactor * 0.5f;
            }
            
            // Add intermediate points for smooth motion
            if (trajectoryResolution > 0)
            {
                var smoothed = new List<Waypoint>();
                
                for (int i = 0; i < trajectory.Count - 1; i++)
                {
                    smoothed.Add(trajectory[i]);
                    
                    float distance = Vector3.Distance(trajectory[i].position, trajectory[i + 1].position);
                    int subdivisions = Mathf.Max(1, (int)(distance * trajectoryResolution / 1000f));
                    
                    for (int j = 1; j < subdivisions; j++)
                    {
                        float t = (float)j / subdivisions;
                        smoothed.Add(new Waypoint
                        {
                            position = Vector3.Lerp(trajectory[i].position, trajectory[i + 1].position, t),
                            rotation = Quaternion.Slerp(trajectory[i].rotation, trajectory[i + 1].rotation, t),
                            speed = trajectory[i].speed
                        });
                    }
                }
                
                smoothed.Add(trajectory[trajectory.Count - 1]);
                trajectory.Clear();
                trajectory.AddRange(smoothed);
            }
        }

        private float CalculateMotionDuration(List<Waypoint> trajectory, float speed)
        {
            float totalDistance = 0f;
            
            for (int i = 1; i < trajectory.Count; i++)
            {
                totalDistance += Vector3.Distance(trajectory[i - 1].position, trajectory[i].position);
            }
            
            return totalDistance / speed;
        }

        private void SendTrajectoryToRobot(List<Waypoint> trajectory, MotionParameters parameters)
        {
            if (ros2Bridge == null || !ros2Bridge.IsConnected)
            {
                OnMotionError?.Invoke("Not connected to robot");
                return;
            }

            // Convert waypoints to joint trajectory
            var jointTrajectory = new JointTrajectoryMsg
            {
                joint_names = GetJointNames(),
                points = new JointTrajectoryPointMsg[trajectory.Count]
            };

            float cumulativeTime = 0f;
            
            for (int i = 0; i < trajectory.Count; i++)
            {
                // Calculate inverse kinematics
                float[] jointAngles = kinematics.CalculateInverseKinematics(
                    trajectory[i].position, 
                    trajectory[i].rotation
                );
                
                if (jointAngles == null)
                {
                    OnMotionError?.Invoke($"IK solution not found for waypoint {i}");
                    continue;
                }
                
                // Calculate time for this segment
                if (i > 0)
                {
                    float distance = Vector3.Distance(trajectory[i - 1].position, trajectory[i].position);
                    cumulativeTime += distance / parameters.speed;
                }
                
                jointTrajectory.points[i] = new JointTrajectoryPointMsg
                {
                    positions = jointAngles.Select(j => (double)j).ToArray(),
                    velocities = new double[jointCount], // Let robot controller handle velocities
                    time_from_start = new DurationMsg
                    {
                        sec = (int)cumulativeTime,
                        nanosec = (uint)((cumulativeTime % 1) * 1e9)
                    }
                };
            }
            
            // Send trajectory
            ros2Bridge.PublishRobotCommand(jointTrajectory);
        }
        #endregion

        #region Safety and Control
        public void PauseMotion()
        {
            isMotionPaused = true;
            SendStopCommand(false); // Soft stop
            
            OnMotionStatusChanged?.Invoke(new MotionStatus
            {
                isExecuting = isExecutingMotion,
                isPaused = true,
                motionId = activeMotion?.id
            });
        }

        public void ResumeMotion()
        {
            isMotionPaused = false;
            
            OnMotionStatusChanged?.Invoke(new MotionStatus
            {
                isExecuting = isExecutingMotion,
                isPaused = false,
                motionId = activeMotion?.id
            });
        }

        public void StopMotion()
        {
            StopAllMotions();
            SendStopCommand(false);
        }

        public void EmergencyStop()
        {
            emergencyStopActive = true;
            StopAllMotions();
            SendStopCommand(true); // Hard stop
            
            OnMotionError?.Invoke("Emergency stop activated");
        }

        public void ResetEmergencyStop()
        {
            emergencyStopActive = false;
            Debug.Log("[RobotMotionExecutor] Emergency stop reset");
        }

        private void StopAllMotions()
        {
            isExecutingMotion = false;
            isMotionPaused = false;
            currentWaypointIndex = 0;
            motionQueue.Clear();
            currentTrajectory.Clear();
        }

        private void SendStopCommand(bool emergency)
        {
            if (ros2Bridge != null && ros2Bridge.IsConnected)
            {
                // Send empty trajectory to stop robot
                var stopTrajectory = new JointTrajectoryMsg
                {
                    joint_names = GetJointNames(),
                    points = new JointTrajectoryPointMsg[0]
                };
                
                ros2Bridge.PublishRobotCommand(stopTrajectory);
                
                if (emergency)
                {
                    ros2Bridge.PublishSystemStatus("EMERGENCY_STOP");
                }
            }
        }

        private bool CheckSafety(Vector3 position)
        {
            // Check workspace limits
            if (enableWorkspaceLimits)
            {
                float distance = position.magnitude;
                if (distance > maxReach - safetyMargin)
                {
                    OnMotionError?.Invoke($"Position outside workspace: {distance:F1}mm");
                    return false;
                }
            }
            
            // Check collision (simplified)
            if (enableCollisionCheck)
            {
                // Add collision detection logic here
            }
            
            return true;
        }
        #endregion

        #region Robot State Updates
        private void UpdateRobotPose(PoseStampedMsg poseMsg)
        {
            // Convert ROS pose to Unity
            var pose = poseMsg.pose;
            
            currentTCPPosition = new Vector3(
                (float)pose.position.x * 1000f, // Convert to mm
                (float)pose.position.y * 1000f,
                (float)pose.position.z * 1000f
            );
            
            currentTCPRotation = new Quaternion(
                (float)pose.orientation.x,
                (float)pose.orientation.y,
                (float)pose.orientation.z,
                (float)pose.orientation.w
            );
            
            // Transform from ROS to Unity coordinates
            currentTCPPosition = TransformROSToUnity(currentTCPPosition);
            currentTCPRotation = TransformROSToUnity(currentTCPRotation);
        }

        private void HandleConnectionChange(bool connected)
        {
            if (!connected && isExecutingMotion)
            {
                StopMotion();
                OnMotionError?.Invoke("Lost connection to robot");
            }
        }

        private Vector3 TransformROSToUnity(Vector3 rosPos)
        {
            return new Vector3(-rosPos.y, rosPos.z, rosPos.x);
        }

        private Quaternion TransformROSToUnity(Quaternion rosQuat)
        {
            return new Quaternion(-rosQuat.y, rosQuat.z, rosQuat.x, rosQuat.w);
        }
        #endregion

        #region Utility
        private string[] GetJointNames()
        {
            string[] names = new string[jointCount];
            for (int i = 0; i < jointCount; i++)
            {
                names[i] = $"joint_{i + 1}";
            }
            return names;
        }
        #endregion

        #region Public API
        public bool IsExecuting => isExecutingMotion;
        public bool IsPaused => isMotionPaused;
        public bool IsEmergencyStopped => emergencyStopActive;
        public int QueuedMotions => motionQueue.Count;
        
        public Vector3 GetCurrentPosition() => currentTCPPosition;
        public Quaternion GetCurrentRotation() => currentTCPRotation;
        public float[] GetCurrentJointAngles() => (float[])currentJointAngles?.Clone();
        
        public void ClearMotionQueue()
        {
            motionQueue.Clear();
        }
        #endregion

        #region Data Structures
        [Serializable]
        public class Waypoint
        {
            public Vector3 position;
            public Quaternion rotation;
            public float speed;
            public float blendRadius;
        }

        [Serializable]
        public class MotionCommand
        {
            public string id;
            public MotionType type;
            public List<Waypoint> waypoints;
            public float[] jointTargets;
            public MotionParameters parameters;
        }

        [Serializable]
        public class MotionParameters
        {
            public float speed = 100f;
            public float acceleration = 200f;
            public float duration = 2f;
            public bool useLinear = true;
            public bool waitForCompletion = true;
        }

        [Serializable]
        public class MotionStatus
        {
            public bool isExecuting;
            public bool isPaused;
            public string motionId;
            public float progress;
        }

        public enum MotionType
        {
            Trajectory,
            Joint,
            Circular,
            Spline
        }

        // Simplified kinematics class
        private class RobotKinematics
        {
            private string model;
            
            public RobotKinematics(string robotModel)
            {
                model = robotModel;
            }
            
            public float[] CalculateInverseKinematics(Vector3 position, Quaternion rotation)
            {
                // Simplified IK - should be replaced with actual IK solver
                float[] joints = new float[6];
                
                // Basic calculation for demonstration
                float distance = position.magnitude;
                joints[0] = Mathf.Atan2(position.x, position.z) * Mathf.Rad2Deg;
                joints[1] = Mathf.Atan2(position.y, distance) * Mathf.Rad2Deg;
                // ... more complex IK calculations
                
                return joints;
            }
        }
        #endregion
    }
}