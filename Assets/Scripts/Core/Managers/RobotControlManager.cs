using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using RosMessageTypes.Geometry;
using Unity.Robotics.ROSTCPConnector.MessageGeneration;
using SmartTeaching.Communication;
// Use explicit type aliases to avoid ambiguity
using PoseStampedMsg = RosMessageTypes.Geometry.PoseStampedMsg;
using JointTrajectoryMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.JointTrajectoryMsg;
using JointTrajectoryPointMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.JointTrajectoryPointMsg;
using DurationMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.DurationMsg;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Rainbow Robotics RB10-1300 로봇 제어 관리자
    /// </summary>
    public class RobotControlManager : MonoBehaviour
    {
        #region Configuration
        [Header("Robot Settings")]
        #pragma warning disable 0414 // Field is assigned but never used
        [SerializeField] private string robotName = "RB10-1300";
        #pragma warning restore 0414
        [SerializeField] private string[] jointNames = {
            "joint1", "joint2", "joint3", "joint4", "joint5", "joint6"
        };
        
        [Header("Motion Limits")]
        [SerializeField] private float maxLinearSpeed = 250.0f; // mm/s
        [SerializeField] private float maxAngularSpeed = 90.0f; // deg/s
        #pragma warning disable 0414
        [SerializeField] private float maxAcceleration = 500.0f; // mm/s²
        #pragma warning restore 0414
        [SerializeField] private float safetyDistance = 10.0f; // mm
        
        [Header("Joint Limits (degrees)")]
        [SerializeField] private float[] jointMinLimits = { -170f, -120f, -150f, -180f, -120f, -360f };
        [SerializeField] private float[] jointMaxLimits = { 170f, 120f, 150f, 180f, 120f, 360f };
        
        [Header("Workspace Limits (mm)")]
        [SerializeField] private Vector3 workspaceMin = new Vector3(-1300, -1300, 0);
        [SerializeField] private Vector3 workspaceMax = new Vector3(1300, 1300, 1600);
        #endregion

        #region Private Fields
        // 로봇 상태
        private RobotState currentState;
        private Vector3 currentPosition;
        private Quaternion currentRotation;
        private float[] currentJointAngles;
        
        // 모션 제어
        private List<MotionWaypoint> currentMotionPath;
        private int currentWaypointIndex = 0;
        private bool isExecutingMotion = false;
        private bool isMotionPaused = false;
        
        // 안전 시스템
        private bool emergencyStop = false;
        private bool safetyCheckEnabled = true;
        
        // 통신
        private ROS2Bridge ros2Bridge;
        
        // 역기구학 파라미터 (DH Parameters for RB10-1300)
        private readonly DHParameter[] dhParameters = new DHParameter[]
        {
            new DHParameter { a = 0, alpha = 0, d = 157.5f, theta = 0 },
            new DHParameter { a = 264, alpha = 90, d = 0, theta = -90 },
            new DHParameter { a = 228, alpha = 0, d = 0, theta = 0 },
            new DHParameter { a = 0, alpha = 90, d = 228, theta = -90 },
            new DHParameter { a = 0, alpha = -90, d = 0, theta = 0 },
            new DHParameter { a = 0, alpha = 90, d = 60, theta = 180 }
        };
        
        // 이벤트
        public event Action<RobotState> OnRobotStateChanged;
        public event Action<MotionWaypoint> OnWaypointReached;
        public event Action<bool> OnMotionStateChanged;
        public event Action<string> OnErrorOccurred;
        #endregion

        #region Unity Lifecycle
        private void Awake()
        {
            InitializeRobotState();
        }

        private void Start()
        {
            // ROS2Bridge 연결
            ros2Bridge = FindFirstObjectByType<ROS2Bridge>();
            if (ros2Bridge != null)
            {
                ros2Bridge.OnRobotPoseReceived += HandleRobotPoseMessage;
                ros2Bridge.OnConnectionStatusChanged += OnConnectionStatusChanged;
            }
            else
            {
                Debug.LogError("[RobotControlManager] ROS2Bridge not found!");
            }
        }

        private void Update()
        {
            if (isExecutingMotion && !isMotionPaused && !emergencyStop)
            {
                UpdateMotionExecution();
            }
        }

        private void OnDestroy()
        {
            if (ros2Bridge != null)
            {
                ros2Bridge.OnRobotPoseReceived -= HandleRobotPoseMessage;
                ros2Bridge.OnConnectionStatusChanged -= OnConnectionStatusChanged;
            }
        }
        #endregion

        #region Initialization
        private void InitializeRobotState()
        {
            currentState = new RobotState
            {
                isConnected = false,
                isHomed = false,
                isMoving = false,
                isInError = false,
                currentMode = RobotMode.Manual
            };
            
            currentJointAngles = new float[6];
            currentPosition = Vector3.zero;
            currentRotation = Quaternion.identity;
        }
        #endregion

        #region ROS2 Communication
        private void HandleRobotPoseMessage(PoseStampedMsg message)
        {
            if (message == null) return;

            // 포즈 업데이트
            currentPosition = new Vector3(
                (float)message.pose.position.x * 1000f, // m to mm
                (float)message.pose.position.y * 1000f,
                (float)message.pose.position.z * 1000f
            );

            currentRotation = new Quaternion(
                (float)message.pose.orientation.x,
                (float)message.pose.orientation.y,
                (float)message.pose.orientation.z,
                (float)message.pose.orientation.w
            );

            // 역기구학으로 관절각 계산
            currentJointAngles = CalculateInverseKinematics(currentPosition, currentRotation);

            // 상태 업데이트
            currentState.position = currentPosition;
            currentState.rotation = currentRotation;
            currentState.jointAngles = currentJointAngles;
            currentState.lastUpdateTime = Time.time;

            OnRobotStateChanged?.Invoke(currentState);
        }

        private void OnConnectionStatusChanged(bool isConnected)
        {
            currentState.isConnected = isConnected;
            
            if (!isConnected)
            {
                // 연결 끊어짐 - 모션 정지
                StopMotion();
            }

            OnRobotStateChanged?.Invoke(currentState);
        }
        #endregion

        #region Motion Control
        public void ExecuteMotion(List<MotionWaypoint> motionPath)
        {
            if (!ValidateMotionPath(motionPath))
            {
                OnErrorOccurred?.Invoke("Invalid motion path");
                return;
            }

            currentMotionPath = new List<MotionWaypoint>(motionPath);
            currentWaypointIndex = 0;
            isExecutingMotion = true;
            isMotionPaused = false;

            currentState.isMoving = true;
            OnMotionStateChanged?.Invoke(true);
            OnRobotStateChanged?.Invoke(currentState);

            Debug.Log($"[RobotControlManager] Starting motion execution with {motionPath.Count} waypoints");
        }

        public void StopMotion()
        {
            if (!isExecutingMotion) return;

            isExecutingMotion = false;
            isMotionPaused = false;
            currentState.isMoving = false;

            // 로봇 정지 명령 전송
            SendStopCommand();

            OnMotionStateChanged?.Invoke(false);
            OnRobotStateChanged?.Invoke(currentState);

            Debug.Log("[RobotControlManager] Motion stopped");
        }

        public void PauseMotion()
        {
            if (!isExecutingMotion) return;

            isMotionPaused = true;
            SendStopCommand();

            Debug.Log("[RobotControlManager] Motion paused");
        }

        public void ResumeMotion()
        {
            if (!isExecutingMotion || !isMotionPaused) return;

            isMotionPaused = false;

            Debug.Log("[RobotControlManager] Motion resumed");
        }

        public void MoveToPosition(Vector3 targetPosition, Quaternion targetRotation, float speed = 100f)
        {
            // 단일 포즈로 이동
            List<MotionWaypoint> singleWaypoint = new List<MotionWaypoint>
            {
                new MotionWaypoint
                {
                    position = targetPosition,
                    rotation = targetRotation,
                    speed = Mathf.Clamp(speed, 10f, maxLinearSpeed),
                    motionType = MotionType.Linear
                }
            };

            ExecuteMotion(singleWaypoint);
        }

        private void UpdateMotionExecution()
        {
            if (currentMotionPath == null || currentWaypointIndex >= currentMotionPath.Count)
            {
                // 모션 완료
                isExecutingMotion = false;
                currentState.isMoving = false;
                OnMotionStateChanged?.Invoke(false);
                OnRobotStateChanged?.Invoke(currentState);
                return;
            }

            MotionWaypoint currentWaypoint = currentMotionPath[currentWaypointIndex];

            // 안전 검사
            if (safetyCheckEnabled && !IsSafeToMove(currentWaypoint))
            {
                StopMotion();
                OnErrorOccurred?.Invoke("Safety violation detected");
                return;
            }

            // 웨이포인트 도달 확인
            float positionThreshold = 5.0f; // 5mm
            float rotationThreshold = 5.0f; // 5도

            float positionError = Vector3.Distance(currentPosition, currentWaypoint.position);
            float rotationError = Quaternion.Angle(currentRotation, currentWaypoint.rotation);

            if (positionError <= positionThreshold && rotationError <= rotationThreshold)
            {
                // 웨이포인트 도달
                OnWaypointReached?.Invoke(currentWaypoint);
                currentWaypointIndex++;

                if (currentWaypointIndex < currentMotionPath.Count)
                {
                    // 다음 웨이포인트로 이동
                    SendMotionCommand(currentMotionPath[currentWaypointIndex]);
                }
            }
            else
            {
                // 현재 웨이포인트로 계속 이동
                SendMotionCommand(currentWaypoint);
            }
        }

        private void SendMotionCommand(MotionWaypoint waypoint)
        {
            if (ros2Bridge == null || !ros2Bridge.IsConnected) return;

            // 역기구학 계산
            float[] jointAngles = CalculateInverseKinematics(waypoint.position, waypoint.rotation);

            // JointTrajectory 메시지 생성
            var trajectoryMsg = new JointTrajectoryMsg
            {
                header = new Unity.Robotics.ROSTCPConnector.MessageGeneration.HeaderMsg
                {
                    stamp = new Unity.Robotics.ROSTCPConnector.MessageGeneration.TimeMsg { sec = (int)Time.time, nanosec = 0 },
                    frame_id = "base_link"
                },
                joint_names = jointNames,
                points = new JointTrajectoryPointMsg[]
                {
                    new JointTrajectoryPointMsg
                    {
                        positions = jointAngles.Select(angle => (double)(angle * Mathf.Deg2Rad)).ToArray(),
                        velocities = new double[6],
                        accelerations = new double[6],
                        time_from_start = new DurationMsg { sec = 1, nanosec = 0 }
                    }
                }
            };

            ros2Bridge.PublishRobotCommand(trajectoryMsg);
        }

        private void SendStopCommand()
        {
            if (ros2Bridge == null || !ros2Bridge.IsConnected) return;

            // 현재 위치에서 정지
            float[] currentJoints = currentJointAngles ?? new float[6];

            var stopMsg = new JointTrajectoryMsg
            {
                header = new Unity.Robotics.ROSTCPConnector.MessageGeneration.HeaderMsg
                {
                    stamp = new Unity.Robotics.ROSTCPConnector.MessageGeneration.TimeMsg { sec = (int)Time.time, nanosec = 0 },
                    frame_id = "base_link"
                },
                joint_names = jointNames,
                points = new JointTrajectoryPointMsg[]
                {
                    new JointTrajectoryPointMsg
                    {
                        positions = currentJoints.Select(angle => (double)(angle * Mathf.Deg2Rad)).ToArray(),
                        velocities = new double[6],
                        accelerations = new double[6],
                        time_from_start = new DurationMsg { sec = 0, nanosec = 100000000 } // 0.1초
                    }
                }
            };

            ros2Bridge.PublishRobotCommand(stopMsg);
        }
        #endregion

        #region Inverse Kinematics
        public float[] CalculateInverseKinematics(Vector3 position, Quaternion rotation)
        {
            // RB10-1300 역기구학 계산
            // 간소화된 구현 - 실제로는 더 복잡한 수치해석 필요
            
            float[] jointAngles = new float[6];
            
            // 위치를 mm에서 m로 변환
            Vector3 positionM = position * 0.001f;
            
            try
            {
                // Joint 1: Base rotation
                jointAngles[0] = Mathf.Atan2(positionM.y, positionM.x) * Mathf.Rad2Deg;
                
                // Joint 2, 3: Arm positioning (simplified 2D calculation)
                float r = Mathf.Sqrt(positionM.x * positionM.x + positionM.y * positionM.y);
                float z = positionM.z - dhParameters[0].d * 0.001f; // Base height
                
                float l1 = dhParameters[1].a * 0.001f; // Upper arm length
                float l2 = dhParameters[2].a * 0.001f; // Forearm length
                
                float d = Mathf.Sqrt(r * r + z * z);
                
                if (d > l1 + l2)
                {
                    // Out of reach - scale down
                    float scale = (l1 + l2) * 0.95f / d;
                    r *= scale;
                    z *= scale;
                    d = Mathf.Sqrt(r * r + z * z);
                }
                
                // Elbow up configuration
                float cosTheta3 = (d * d - l1 * l1 - l2 * l2) / (2 * l1 * l2);
                cosTheta3 = Mathf.Clamp(cosTheta3, -1f, 1f);
                jointAngles[2] = Mathf.Acos(cosTheta3) * Mathf.Rad2Deg;
                
                float alpha = Mathf.Atan2(z, r);
                float beta = Mathf.Atan2(l2 * Mathf.Sin(jointAngles[2] * Mathf.Deg2Rad), 
                                       l1 + l2 * Mathf.Cos(jointAngles[2] * Mathf.Deg2Rad));
                jointAngles[1] = (alpha + beta) * Mathf.Rad2Deg;
                
                // Joint 4, 5, 6: Wrist orientation (simplified)
                Vector3 eulerAngles = rotation.eulerAngles;
                jointAngles[3] = eulerAngles.z;
                jointAngles[4] = eulerAngles.x;
                jointAngles[5] = eulerAngles.y;
                
                // Joint limits 적용
                for (int i = 0; i < 6; i++)
                {
                    jointAngles[i] = Mathf.Clamp(jointAngles[i], jointMinLimits[i], jointMaxLimits[i]);
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[RobotControlManager] IK calculation error: {e.Message}");
                // 안전한 기본값 반환
                jointAngles = new float[6];
            }
            
            return jointAngles;
        }

        public Vector3 CalculateForwardKinematics(float[] jointAngles)
        {
            // 순기구학 계산 (DH Parameter 기반)
            Matrix4x4 T = Matrix4x4.identity;
            
            for (int i = 0; i < jointAngles.Length; i++)
            {
                float theta = jointAngles[i] * Mathf.Deg2Rad + dhParameters[i].theta * Mathf.Deg2Rad;
                float d = dhParameters[i].d * 0.001f; // mm to m
                float a = dhParameters[i].a * 0.001f;
                float alpha = dhParameters[i].alpha * Mathf.Deg2Rad;
                
                Matrix4x4 Ti = DHTransform(theta, d, a, alpha);
                T = T * Ti;
            }
            
            return new Vector3(T.m03, T.m13, T.m23) * 1000f; // m to mm
        }

        private Matrix4x4 DHTransform(float theta, float d, float a, float alpha)
        {
            float ct = Mathf.Cos(theta);
            float st = Mathf.Sin(theta);
            float ca = Mathf.Cos(alpha);
            float sa = Mathf.Sin(alpha);
            
            Matrix4x4 T = new Matrix4x4();
            T.m00 = ct; T.m01 = -st * ca; T.m02 = st * sa;  T.m03 = a * ct;
            T.m10 = st; T.m11 = ct * ca;  T.m12 = -ct * sa; T.m13 = a * st;
            T.m20 = 0;  T.m21 = sa;      T.m22 = ca;       T.m23 = d;
            T.m30 = 0;  T.m31 = 0;       T.m32 = 0;        T.m33 = 1;
            
            return T;
        }
        #endregion

        #region Safety System
        private bool ValidateMotionPath(List<MotionWaypoint> path)
        {
            if (path == null || path.Count == 0) return false;

            foreach (var waypoint in path)
            {
                if (!IsPositionInWorkspace(waypoint.position))
                {
                    Debug.LogWarning($"Waypoint outside workspace: {waypoint.position}");
                    return false;
                }

                if (waypoint.speed > maxLinearSpeed)
                {
                    Debug.LogWarning($"Speed too high: {waypoint.speed} > {maxLinearSpeed}");
                    return false;
                }

                float[] joints = CalculateInverseKinematics(waypoint.position, waypoint.rotation);
                if (!AreJointAnglesValid(joints))
                {
                    Debug.LogWarning($"Invalid joint angles for waypoint: {waypoint.position}");
                    return false;
                }
            }

            return true;
        }

        private bool IsSafeToMove(MotionWaypoint waypoint)
        {
            if (emergencyStop) return false;
            if (!currentState.isConnected) return false;

            // 작업 공간 검사
            if (!IsPositionInWorkspace(waypoint.position)) return false;

            // 속도 검사
            if (waypoint.speed > maxLinearSpeed) return false;

            // 관절 한계 검사
            float[] joints = CalculateInverseKinematics(waypoint.position, waypoint.rotation);
            if (!AreJointAnglesValid(joints)) return false;

            // 충돌 검사 (간소화)
            if (Vector3.Distance(currentPosition, waypoint.position) > safetyDistance * 10)
            {
                // 큰 이동 시 중간 점검 필요
                return true; // 실제로는 더 정교한 충돌 검사 필요
            }

            return true;
        }

        private bool IsPositionInWorkspace(Vector3 position)
        {
            return position.x >= workspaceMin.x && position.x <= workspaceMax.x &&
                   position.y >= workspaceMin.y && position.y <= workspaceMax.y &&
                   position.z >= workspaceMin.z && position.z <= workspaceMax.z;
        }

        private bool AreJointAnglesValid(float[] joints)
        {
            for (int i = 0; i < joints.Length && i < jointMinLimits.Length; i++)
            {
                if (joints[i] < jointMinLimits[i] || joints[i] > jointMaxLimits[i])
                {
                    return false;
                }
            }
            return true;
        }

        public void EmergencyStop()
        {
            emergencyStop = true;
            StopMotion();
            
            ros2Bridge?.PublishSystemStatus("EMERGENCY_STOP");
            OnErrorOccurred?.Invoke("Emergency stop activated");
            
            Debug.LogWarning("[RobotControlManager] EMERGENCY STOP ACTIVATED");
        }

        public void ResetEmergencyStop()
        {
            emergencyStop = false;
            ros2Bridge?.PublishSystemStatus("EMERGENCY_RESET");
            
            Debug.Log("[RobotControlManager] Emergency stop reset");
        }
        #endregion

        #region Public API
        public RobotState GetCurrentState() => currentState;
        public bool IsConnected => currentState.isConnected;
        public bool IsMoving => currentState.isMoving;
        public bool IsInEmergencyStop => emergencyStop;
        
        public Vector3 GetCurrentPosition() => currentPosition;
        public Quaternion GetCurrentRotation() => currentRotation;
        public float[] GetCurrentJointAngles() => (float[])currentJointAngles?.Clone();
        
        public void SetSafetyCheckEnabled(bool enabled)
        {
            safetyCheckEnabled = enabled;
        }
        
        public void SetMaxSpeeds(float linear, float angular)
        {
            maxLinearSpeed = Mathf.Max(1f, linear);
            maxAngularSpeed = Mathf.Max(1f, angular);
        }
        #endregion
    }

    // Data structures are now defined in RobotDataStructures.cs
}