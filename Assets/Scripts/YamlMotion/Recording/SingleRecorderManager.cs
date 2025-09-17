using UnityEngine;
using System.Linq;
using SmartTeaching.Motion.Yaml;

namespace SmartTeaching.Motion.Yaml.Recording
{
    /// <summary>
    /// 단일 레코더만 활성화되도록 관리하는 매니저
    /// 여러 레코더가 동시에 활성화되어 발생하는 충돌 문제 해결
    /// </summary>
    public class SingleRecorderManager : MonoBehaviour
    {
        [Header("Primary Recorder Selection")]
        [SerializeField] private RecorderType primaryRecorder = RecorderType.RobustMotionRecorder;
        
        [Header("Recorder References")]
        public RobustMotionRecorder robustRecorder;
        public MonoBehaviour directRecorder; // DirectJointRecorder is not derived from MotionRecorder
        public MotionRecorder baseRecorder;
        
        [Header("Support Components")]
        public ZeroWaypointMonitor zeroMonitor;
        public RecordingTestManager testManager;
        
        [Header("Robot Configuration")]
        public Transform robotRoot;
        public Transform tcpTransform;
        
        public enum RecorderType
        {
            RobustMotionRecorder,
            DirectJointRecorder,
            BaseMotionRecorder,
            UltimateMotionRecorder,
            PrecisionMotionRecorder,
            ImprovedMotionRecorder
        }
        
        void Awake()
        {
            // Force physics to be ready
            Physics.autoSyncTransforms = true;
            
            InitializeRecorders();
            ConfigurePrimaryRecorder();
            DisableUnusedRecorders();
        }
        
        void Start()
        {
            // Double-check initialization after Start
            StartCoroutine(DelayedInitialization());
        }
        
        System.Collections.IEnumerator DelayedInitialization()
        {
            yield return new WaitForFixedUpdate();
            yield return new WaitForSeconds(0.1f);
            
            // Re-initialize the primary recorder's cache
            if (primaryRecorder == RecorderType.RobustMotionRecorder && robustRecorder != null)
            {
                robustRecorder.RefreshCache();
                Debug.Log("[SingleRecorderManager] Refreshed RobustMotionRecorder cache after physics stabilization");
            }
        }
        
        void InitializeRecorders()
        {
            // Find robot root if not assigned
            if (robotRoot == null)
            {
                GameObject robot = GameObject.Find("rb10_1300e");
                if (robot != null) robotRoot = robot.transform;
            }
            
            // Find TCP transform if not assigned
            if (tcpTransform == null && robotRoot != null)
            {
                tcpTransform = robotRoot.Find("link6/tcp");
                if (tcpTransform == null)
                {
                    tcpTransform = FindDeepChild(robotRoot, "tcp");
                }
            }
            
            // Find recorder components
            if (robotRoot != null)
            {
                if (robustRecorder == null)
                    robustRecorder = robotRoot.GetComponent<RobustMotionRecorder>();
                if (directRecorder == null) 
                    directRecorder = robotRoot.GetComponent(typeof(DirectJointRecorder)) as MonoBehaviour;
                if (baseRecorder == null)
                    baseRecorder = robotRoot.GetComponent<MotionRecorder>();
                if (zeroMonitor == null)
                    zeroMonitor = robotRoot.GetComponent<ZeroWaypointMonitor>();
                if (testManager == null)
                    testManager = robotRoot.GetComponent<RecordingTestManager>();
            }
        }
        
        void ConfigurePrimaryRecorder()
        {
            switch (primaryRecorder)
            {
                case RecorderType.RobustMotionRecorder:
                    ConfigureRobustRecorder();
                    break;
                case RecorderType.DirectJointRecorder:
                    ConfigureDirectRecorder();
                    break;
                case RecorderType.BaseMotionRecorder:
                    ConfigureBaseRecorder();
                    break;
            }
        }
        
        void ConfigureRobustRecorder()
        {
            if (robustRecorder != null)
            {
                // Enable and configure
                robustRecorder.enabled = true;
                
                // Force physics sync for proper joint reading
                Physics.SyncTransforms();
                
                // Delay cache initialization until Start() when components are ready
                // robustRecorder.ForceInitializeCache(); // Moved to DelayedInitialization
                
                // Set missing references
                if (robustRecorder.tcpTransform == null)
                    robustRecorder.tcpTransform = tcpTransform;
                
                // Get offset calibrator
                var calibrator = robotRoot.GetComponent<ManualTransformOffsetCalibrator>();
                if (calibrator != null)
                {
                    robustRecorder.offsetCalibrator = calibrator;
                }
                
                // Ensure proper initialization
                robustRecorder.recordFKCoordinates = true;
                robustRecorder.useTransformOffsets = true;
                robustRecorder.useAngleCache = true;
                robustRecorder.requireCacheBeforeRecording = true;
                robustRecorder.debugLogging = true;
                
                Debug.Log("[SingleRecorderManager] RobustMotionRecorder configured as primary");
            }
            else
            {
                Debug.LogError("[SingleRecorderManager] RobustMotionRecorder not found!");
            }
        }
        
        void ConfigureDirectRecorder()
        {
            if (directRecorder != null)
            {
                directRecorder.enabled = true;
                // Use reflection to set recordFKCoordinates since DirectJointRecorder is not a MotionRecorder
                var fkField = directRecorder.GetType().GetField("recordFKCoordinates", 
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                if (fkField != null)
                {
                    fkField.SetValue(directRecorder, true);
                }
                Debug.Log("[SingleRecorderManager] DirectJointRecorder configured as primary");
            }
        }
        
        void ConfigureBaseRecorder()
        {
            if (baseRecorder != null)
            {
                baseRecorder.enabled = true;
                baseRecorder.recordFKCoordinates = true;
                
                if (baseRecorder.tcpTransform == null)
                    baseRecorder.tcpTransform = tcpTransform;
                    
                Debug.Log("[SingleRecorderManager] BaseMotionRecorder configured as primary");
            }
        }
        
        void DisableUnusedRecorders()
        {
            // Disable non-primary recorders
            switch (primaryRecorder)
            {
                case RecorderType.RobustMotionRecorder:
                    if (directRecorder != null) directRecorder.enabled = false;
                    if (baseRecorder != null && baseRecorder != robustRecorder) 
                        baseRecorder.enabled = false;
                    break;
                    
                case RecorderType.DirectJointRecorder:
                    if (robustRecorder != null) robustRecorder.enabled = false;
                    if (baseRecorder != null && baseRecorder != directRecorder) 
                        baseRecorder.enabled = false;
                    break;
                    
                case RecorderType.BaseMotionRecorder:
                    if (robustRecorder != null && robustRecorder != baseRecorder) 
                        robustRecorder.enabled = false;
                    if (directRecorder != null && directRecorder != baseRecorder) 
                        directRecorder.enabled = false;
                    break;
            }
            
            // Always disable test manager during normal recording
            if (testManager != null)
            {
                // Use reflection to access private fields
                var autoStartField = testManager.GetType().GetField("autoStartTest", 
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (autoStartField != null)
                {
                    autoStartField.SetValue(testManager, false);
                    Debug.Log("[SingleRecorderManager] Disabled RecordingTestManager auto-start");
                }
            }
            
            // Configure ZeroWaypointMonitor
            if (zeroMonitor != null)
            {
                // Use reflection to access private fields
                var verboseField = zeroMonitor.GetType().GetField("verboseLogging", 
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var autoStartField = zeroMonitor.GetType().GetField("autoStart", 
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                
                if (verboseField != null)
                    verboseField.SetValue(zeroMonitor, false);
                if (autoStartField != null)  
                    autoStartField.SetValue(zeroMonitor, false);
                    
                Debug.Log("[SingleRecorderManager] Configured ZeroWaypointMonitor");
            }
        }
        
        Transform FindDeepChild(Transform parent, string name)
        {
            if (parent == null) return null;
            
            foreach (Transform child in parent)
            {
                if (child.name.ToLower().Contains(name.ToLower()))
                    return child;
                
                Transform result = FindDeepChild(child, name);
                if (result != null)
                    return result;
            }
            return null;
        }
        
        public MotionRecorder GetActiveRecorder()
        {
            // Note: UltimateMotionRecorder, PrecisionMotionRecorder, and ImprovedMotionRecorder
            // do not inherit from MotionRecorder - they inherit directly from MonoBehaviour
            // So we cannot return them as MotionRecorder type
            
            // Fall back to the configured primary recorder that actually inherits from MotionRecorder
            switch (primaryRecorder)
            {
                case RecorderType.RobustMotionRecorder:
                    return robustRecorder;
                case RecorderType.DirectJointRecorder:
                    // DirectJointRecorder doesn't inherit from MotionRecorder
                    Debug.LogWarning("[SingleRecorderManager] DirectJointRecorder is not a MotionRecorder. Returning null.");
                    return null;
                case RecorderType.BaseMotionRecorder:
                    return baseRecorder;
                case RecorderType.UltimateMotionRecorder:
                    // UltimateMotionRecorder doesn't inherit from MotionRecorder
                    Debug.LogWarning("[SingleRecorderManager] UltimateMotionRecorder is not a MotionRecorder type. Use GetActiveRecorderMonoBehaviour() instead.");
                    return null;
                case RecorderType.PrecisionMotionRecorder:
                    // PrecisionMotionRecorder doesn't inherit from MotionRecorder
                    Debug.LogWarning("[SingleRecorderManager] PrecisionMotionRecorder is not a MotionRecorder type. Use GetActiveRecorderMonoBehaviour() instead.");
                    return null;
                case RecorderType.ImprovedMotionRecorder:
                    // ImprovedMotionRecorder doesn't inherit from MotionRecorder  
                    Debug.LogWarning("[SingleRecorderManager] ImprovedMotionRecorder is not a MotionRecorder type. Use GetActiveRecorderMonoBehaviour() instead.");
                    return null;
                default:
                    return null;
            }
        }
        
        /// <summary>
        /// Get the active recorder as a MonoBehaviour (works with all recorder types)
        /// </summary>
        public MonoBehaviour GetActiveRecorderMonoBehaviour()
        {
            // First check if there's an UltimateMotionRecorder (highest priority)
            var ultimateRecorder = robotRoot?.GetComponent<UltimateMotionRecorder>();
            if (ultimateRecorder != null)
            {
                Debug.Log("[SingleRecorderManager] Found UltimateMotionRecorder - using it as active recorder");
                return ultimateRecorder;
            }
            
            // Check for PrecisionMotionRecorder
            var precisionRecorder = robotRoot?.GetComponent<PrecisionMotionRecorder>();
            if (precisionRecorder != null)
            {
                Debug.Log("[SingleRecorderManager] Found PrecisionMotionRecorder - using it as active recorder");
                return precisionRecorder;
            }
            
            // Check for ImprovedMotionRecorder
            var improvedRecorder = robotRoot?.GetComponent<ImprovedMotionRecorder>();
            if (improvedRecorder != null)
            {
                Debug.Log("[SingleRecorderManager] Found ImprovedMotionRecorder - using it as active recorder");
                return improvedRecorder;
            }
            
            // Fall back to the configured primary recorder
            switch (primaryRecorder)
            {
                case RecorderType.RobustMotionRecorder:
                    return robustRecorder;
                case RecorderType.DirectJointRecorder:
                    return directRecorder;
                case RecorderType.BaseMotionRecorder:
                    return baseRecorder;
                case RecorderType.UltimateMotionRecorder:
                    return ultimateRecorder;
                case RecorderType.PrecisionMotionRecorder:
                    return precisionRecorder;
                case RecorderType.ImprovedMotionRecorder:
                    return improvedRecorder;
                default:
                    return null;
            }
        }
    }
}