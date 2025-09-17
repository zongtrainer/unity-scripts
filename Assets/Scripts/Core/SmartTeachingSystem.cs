using System;
using System.Collections;
using UnityEngine;
using SmartTeaching.Communication;
using Unity.Robotics.ROSTCPConnector.MessageGeneration;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Smart Teaching 시스템의 메인 컨트롤러
    /// PointCloud 시각화와 Robot Control 기능을 통합
    /// </summary>
    public class SmartTeachingSystem : MonoBehaviour
    {
        [Header("System Components")]
        [SerializeField] private UnityPointCloudSystem pointCloudSystem;
        [SerializeField] private ROS2Bridge ros2Bridge;
        
        [Header("Teaching Settings")]
        [SerializeField] private bool enablePointCloudVisualization = true;
        [SerializeField] private bool enableRobotControl = true;
        [SerializeField] private bool autoStartSystem = true;
        
        [Header("Connection Settings")]
        [SerializeField] private string rosConnectionIP = "127.0.0.1";
        [SerializeField] private int rosConnectionPort = 10000;
        
        // System status
        private bool isSystemInitialized = false;
        private bool isPointCloudActive = false;
        private bool isRobotConnected = false;
        
        // Events
        public event Action<bool> OnSystemStatusChanged;
        public event Action<bool> OnPointCloudStatusChanged;
        public event Action<bool> OnRobotConnectionChanged;
        
        #region Unity Lifecycle
        
        private void Awake()
        {
            InitializeComponents();
        }
        
        private void Start()
        {
            if (autoStartSystem)
            {
                StartCoroutine(InitializeSystemAsync());
            }
        }
        
        private void OnDestroy()
        {
            ShutdownSystem();
        }
        
        #endregion
        
        #region System Initialization
        
        private void InitializeComponents()
        {
            // Find or create PointCloud system if not assigned
            if (pointCloudSystem == null && enablePointCloudVisualization)
            {
                pointCloudSystem = FindFirstObjectByType<UnityPointCloudSystem>();
                if (pointCloudSystem == null)
                {
                    GameObject pointCloudGO = new GameObject("PointCloudSystem");
                    pointCloudGO.transform.SetParent(transform);
                    pointCloudSystem = pointCloudGO.AddComponent<UnityPointCloudSystem>();
                }
            }
            
            // Find or create ROS2 Bridge if not assigned
            if (ros2Bridge == null && enableRobotControl)
            {
                ros2Bridge = FindFirstObjectByType<ROS2Bridge>();
                if (ros2Bridge == null)
                {
                    GameObject ros2GO = new GameObject("ROS2Bridge");
                    ros2GO.transform.SetParent(transform);
                    ros2Bridge = ros2GO.AddComponent<ROS2Bridge>();
                }
            }
            
            Debug.Log("[SmartTeachingSystem] Components initialized");
        }
        
        private IEnumerator InitializeSystemAsync()
        {
            Debug.Log("[SmartTeachingSystem] Starting system initialization...");
            
            // Initialize PointCloud system
            if (enablePointCloudVisualization && pointCloudSystem != null)
            {
                yield return StartCoroutine(InitializePointCloudSystem());
            }
            
            // Initialize Robot Control system
            if (enableRobotControl && ros2Bridge != null)
            {
                yield return StartCoroutine(InitializeRobotSystem());
            }
            
            // Setup event handlers
            SetupEventHandlers();
            
            isSystemInitialized = true;
            OnSystemStatusChanged?.Invoke(true);
            
            Debug.Log("[SmartTeachingSystem] System initialization completed");
        }
        
        private IEnumerator InitializePointCloudSystem()
        {
            Debug.Log("[SmartTeachingSystem] Initializing PointCloud system...");
            
            // Wait for PointCloud system to be ready
            yield return new WaitForSeconds(1.0f);
            
            isPointCloudActive = true;
            OnPointCloudStatusChanged?.Invoke(true);
            
            Debug.Log("[SmartTeachingSystem] PointCloud system initialized");
        }
        
        private IEnumerator InitializeRobotSystem()
        {
            Debug.Log("[SmartTeachingSystem] Initializing Robot Control system...");
            
            // Configure ROS2 connection
            if (ros2Bridge != null)
            {
                ros2Bridge.UpdateConnectionSettings(rosConnectionIP, rosConnectionPort);
            }
            
            // Wait for connection
            yield return new WaitForSeconds(2.0f);
            
            Debug.Log("[SmartTeachingSystem] Robot Control system initialized");
        }
        
        private void SetupEventHandlers()
        {
            if (ros2Bridge != null)
            {
                ros2Bridge.OnConnectionStatusChanged += OnRobotConnectionStatusChanged;
                ros2Bridge.OnPointCloudReceived += OnPointCloudDataReceived;
            }
        }
        
        #endregion
        
        #region Event Handlers
        
        private void OnRobotConnectionStatusChanged(bool isConnected)
        {
            isRobotConnected = isConnected;
            OnRobotConnectionChanged?.Invoke(isConnected);
            
            if (isConnected)
            {
                Debug.Log("[SmartTeachingSystem] Robot connected successfully");
            }
            else
            {
                Debug.LogWarning("[SmartTeachingSystem] Robot disconnected");
            }
        }
        
        private void OnPointCloudDataReceived(PointCloud2Msg pointCloudData)
        {
            // Forward point cloud data to visualization system
            if (pointCloudSystem != null && isPointCloudActive)
            {
                // Process point cloud data if needed
                // This can be expanded based on specific requirements
            }
        }
        
        #endregion
        
        #region Public API
        
        /// <summary>
        /// 시스템 수동 시작
        /// </summary>
        public void StartSystem()
        {
            if (!isSystemInitialized)
            {
                StartCoroutine(InitializeSystemAsync());
            }
        }
        
        /// <summary>
        /// 시스템 종료
        /// </summary>
        public void ShutdownSystem()
        {
            if (ros2Bridge != null)
            {
                ros2Bridge.OnConnectionStatusChanged -= OnRobotConnectionStatusChanged;
                ros2Bridge.OnPointCloudReceived -= OnPointCloudDataReceived;
                ros2Bridge.Disconnect();
            }
            
            isSystemInitialized = false;
            isPointCloudActive = false;
            isRobotConnected = false;
            
            OnSystemStatusChanged?.Invoke(false);
            OnPointCloudStatusChanged?.Invoke(false);
            OnRobotConnectionChanged?.Invoke(false);
            
            Debug.Log("[SmartTeachingSystem] System shutdown completed");
        }
        
        /// <summary>
        /// PointCloud 시각화 토글
        /// </summary>
        public void TogglePointCloudVisualization()
        {
            enablePointCloudVisualization = !enablePointCloudVisualization;
            
            if (pointCloudSystem != null)
            {
                pointCloudSystem.gameObject.SetActive(enablePointCloudVisualization);
            }
            
            isPointCloudActive = enablePointCloudVisualization;
            OnPointCloudStatusChanged?.Invoke(isPointCloudActive);
        }
        
        /// <summary>
        /// 로봇 제어 토글
        /// </summary>
        public void ToggleRobotControl()
        {
            enableRobotControl = !enableRobotControl;
            
            if (ros2Bridge != null)
            {
                if (enableRobotControl)
                {
                    ros2Bridge.UpdateConnectionSettings(rosConnectionIP, rosConnectionPort);
                }
                else
                {
                    ros2Bridge.Disconnect();
                }
            }
        }
        
        /// <summary>
        /// ROS2 연결 설정 업데이트
        /// </summary>
        public void UpdateROS2Connection(string ip, int port)
        {
            rosConnectionIP = ip;
            rosConnectionPort = port;
            
            if (ros2Bridge != null && enableRobotControl)
            {
                ros2Bridge.UpdateConnectionSettings(ip, port);
            }
        }
        
        /// <summary>
        /// 시스템 상태 정보 반환
        /// </summary>
        public SystemStatus GetSystemStatus()
        {
            return new SystemStatus
            {
                isInitialized = isSystemInitialized,
                isPointCloudActive = isPointCloudActive,
                isRobotConnected = isRobotConnected,
                pointCloudEnabled = enablePointCloudVisualization,
                robotControlEnabled = enableRobotControl
            };
        }
        
        #endregion
        
        #region System Status Structure
        
        [Serializable]
        public struct SystemStatus
        {
            public bool isInitialized;
            public bool isPointCloudActive;
            public bool isRobotConnected;
            public bool pointCloudEnabled;
            public bool robotControlEnabled;
        }
        
        #endregion
    }
}