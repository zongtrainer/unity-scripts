using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using Unity.Robotics.ROSTCPConnector.ROSGeometry;
using Unity.Robotics.ROSTCPConnector.MessageGeneration;
using PointCloud2Msg = Unity.Robotics.ROSTCPConnector.MessageGeneration.PointCloud2Msg;
using ImageMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.ImageMsg;
using PoseStampedMsg = RosMessageTypes.Geometry.PoseStampedMsg;
using StringMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.StringMsg;
using JointTrajectoryMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.JointTrajectoryMsg;

namespace SmartTeaching.Communication
{
    /// <summary>
    /// ROS2와 Unity 간의 통신을 담당하는 브릿지 컴포넌트
    /// </summary>
    public class ROS2Bridge : MonoBehaviour
    {
        #region Configuration
        [Header("ROS Connection Settings")]
        [SerializeField] private string rosConnectionIP = "127.0.0.1";
        [SerializeField] private int rosConnectionPort = 10000;
        [SerializeField] private float reconnectDelay = 5.0f;
        
        [Header("Topic Names")]
        [SerializeField] private string pointCloudTopic = "/camera/depth/color/points";
        [SerializeField] private string rgbImageTopic = "/camera/color/image_raw";
        [SerializeField] private string depthImageTopic = "/camera/depth/image_rect_raw";
        [SerializeField] private string robotPoseTopic = "/robot/current_pose";
        [SerializeField] private string robotCommandTopic = "/robot/command";
        [SerializeField] private string systemStatusTopic = "/system/status";
        
        [Header("Performance Settings")]
        [SerializeField] private float messageQueueSize = 10;
        #pragma warning disable 0414
        [SerializeField] private bool useCompression = true;
        #pragma warning restore 0414
        #endregion

        #region Private Fields
        private ROSConnection rosConnection;
        private bool isConnected = false;
        private Queue<PointCloud2Msg> pointCloudQueue;
        private Queue<ImageMsg> rgbImageQueue;
        private Queue<ImageMsg> depthImageQueue;
        
        // 이벤트 핸들러
        public event Action<PointCloud2Msg> OnPointCloudReceived;
        public event Action<ImageMsg> OnRGBImageReceived;
        public event Action<ImageMsg> OnDepthImageReceived;
        public event Action<PoseStampedMsg> OnRobotPoseReceived;
        public event Action<bool> OnConnectionStatusChanged;
        #endregion

        #region Unity Lifecycle
        private void Awake()
        {
            InitializeQueues();
            SetupROSConnection();
        }

        private void Start()
        {
            StartCoroutine(ConnectionMonitor());
            SubscribeToTopics();
        }

        private void OnDestroy()
        {
            Disconnect();
        }
        #endregion

        #region Initialization
        private void InitializeQueues()
        {
            int queueSize = (int)messageQueueSize;
            pointCloudQueue = new Queue<PointCloud2Msg>(queueSize);
            rgbImageQueue = new Queue<ImageMsg>(queueSize);
            depthImageQueue = new Queue<ImageMsg>(queueSize);
        }

        private void SetupROSConnection()
        {
            try
            {
                rosConnection = ROSConnection.GetOrCreateInstance();
                rosConnection.RosIPAddress = rosConnectionIP;
                rosConnection.RosPort = rosConnectionPort;
                
                Debug.Log($"[ROS2Bridge] Connecting to ROS2 at {rosConnectionIP}:{rosConnectionPort}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[ROS2Bridge] Failed to setup ROS connection: {e.Message}");
            }
        }
        #endregion

        #region Connection Management
        private IEnumerator ConnectionMonitor()
        {
            while (true)
            {
                bool currentStatus = CheckConnection();
                
                if (currentStatus != isConnected)
                {
                    isConnected = currentStatus;
                    OnConnectionStatusChanged?.Invoke(isConnected);
                    
                    if (isConnected)
                    {
                        Debug.Log("[ROS2Bridge] Connected to ROS2");
                    }
                    else
                    {
                        Debug.LogWarning("[ROS2Bridge] Disconnected from ROS2");
                    }
                }
                
                if (!isConnected)
                {
                    AttemptReconnection();
                }
                
                yield return new WaitForSeconds(reconnectDelay);
            }
        }

        private bool CheckConnection()
        {
            // ROS-TCP-Connector의 연결 상태 확인
            return rosConnection != null && rosConnection.HasConnectionThread;
        }

        private void AttemptReconnection()
        {
            Debug.Log("[ROS2Bridge] Attempting to reconnect...");
            SetupROSConnection();
            SubscribeToTopics();
        }

        public void Disconnect()
        {
            if (rosConnection != null)
            {
                // Unsubscribe from all topics
                rosConnection.Unsubscribe(pointCloudTopic);
                rosConnection.Unsubscribe(rgbImageTopic);
                rosConnection.Unsubscribe(depthImageTopic);
                rosConnection.Unsubscribe(robotPoseTopic);
                
                isConnected = false;
                OnConnectionStatusChanged?.Invoke(false);
            }
        }
        #endregion

        #region Topic Subscription
        private void SubscribeToTopics()
        {
            if (rosConnection == null) return;

            // PointCloud2 구독
            rosConnection.Subscribe<PointCloud2Msg>(
                pointCloudTopic, 
                OnPointCloudMessageReceived
            );

            // RGB 이미지 구독
            rosConnection.Subscribe<ImageMsg>(
                rgbImageTopic,
                OnRGBImageMessageReceived
            );

            // Depth 이미지 구독
            rosConnection.Subscribe<ImageMsg>(
                depthImageTopic,
                OnDepthImageMessageReceived
            );

            // 로봇 포즈 구독
            rosConnection.Subscribe<PoseStampedMsg>(
                robotPoseTopic,
                OnRobotPoseMessageReceived
            );

            Debug.Log("[ROS2Bridge] Subscribed to all topics");
        }
        #endregion

        #region Message Callbacks
        private void OnPointCloudMessageReceived(PointCloud2Msg message)
        {
            if (message == null) return;

            // 큐가 가득 찬 경우 오래된 메시지 제거
            if (pointCloudQueue.Count >= messageQueueSize)
            {
                pointCloudQueue.Dequeue();
            }
            
            pointCloudQueue.Enqueue(message);
            
            // 메인 스레드에서 이벤트 발생
            UnityMainThreadDispatcher.Instance().Enqueue(() =>
            {
                OnPointCloudReceived?.Invoke(message);
            });
        }

        private void OnRGBImageMessageReceived(ImageMsg message)
        {
            if (message == null) return;

            if (rgbImageQueue.Count >= messageQueueSize)
            {
                rgbImageQueue.Dequeue();
            }
            
            rgbImageQueue.Enqueue(message);
            
            UnityMainThreadDispatcher.Instance().Enqueue(() =>
            {
                OnRGBImageReceived?.Invoke(message);
            });
        }

        private void OnDepthImageMessageReceived(ImageMsg message)
        {
            if (message == null) return;

            if (depthImageQueue.Count >= messageQueueSize)
            {
                depthImageQueue.Dequeue();
            }
            
            depthImageQueue.Enqueue(message);
            
            UnityMainThreadDispatcher.Instance().Enqueue(() =>
            {
                OnDepthImageReceived?.Invoke(message);
            });
        }

        private void OnRobotPoseMessageReceived(PoseStampedMsg message)
        {
            if (message == null) return;

            UnityMainThreadDispatcher.Instance().Enqueue(() =>
            {
                OnRobotPoseReceived?.Invoke(message);
            });
        }
        #endregion

        #region Topic Publishing
        /// <summary>
        /// 로봇 명령 발행
        /// </summary>
        public void PublishRobotCommand(JointTrajectoryMsg command)
        {
            if (!isConnected || rosConnection == null)
            {
                Debug.LogWarning("[ROS2Bridge] Cannot publish: Not connected to ROS2");
                return;
            }

            rosConnection.Publish(robotCommandTopic, command);
        }

        /// <summary>
        /// 타겟 포즈 발행
        /// </summary>
        public void PublishTargetPose(PoseStampedMsg targetPose)
        {
            if (!isConnected || rosConnection == null)
            {
                Debug.LogWarning("[ROS2Bridge] Cannot publish: Not connected to ROS2");
                return;
            }

            rosConnection.Publish("/robot/target_pose", targetPose);
        }

        /// <summary>
        /// 시스템 상태 메시지 발행
        /// </summary>
        public void PublishSystemStatus(string status)
        {
            if (!isConnected || rosConnection == null) return;

            var statusMsg = new StringMsg
            {
                data = status
            };

            rosConnection.Publish(systemStatusTopic, statusMsg);
        }
        #endregion

        #region Public API
        /// <summary>
        /// 현재 연결 상태 반환
        /// </summary>
        public bool IsConnected => isConnected;

        /// <summary>
        /// 큐에 있는 포인트 클라우드 메시지 가져오기
        /// </summary>
        public PointCloud2Msg GetLatestPointCloud()
        {
            if (pointCloudQueue.Count > 0)
            {
                return pointCloudQueue.Dequeue();
            }
            return null;
        }

        /// <summary>
        /// 큐에 있는 RGB 이미지 가져오기
        /// </summary>
        public ImageMsg GetLatestRGBImage()
        {
            if (rgbImageQueue.Count > 0)
            {
                return rgbImageQueue.Dequeue();
            }
            return null;
        }

        /// <summary>
        /// 큐에 있는 Depth 이미지 가져오기
        /// </summary>
        public ImageMsg GetLatestDepthImage()
        {
            if (depthImageQueue.Count > 0)
            {
                return depthImageQueue.Dequeue();
            }
            return null;
        }

        /// <summary>
        /// 연결 설정 업데이트
        /// </summary>
        public void UpdateConnectionSettings(string ip, int port)
        {
            rosConnectionIP = ip;
            rosConnectionPort = port;
            
            Disconnect();
            SetupROSConnection();
            SubscribeToTopics();
        }
        #endregion
    }
}