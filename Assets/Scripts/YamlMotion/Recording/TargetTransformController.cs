using UnityEngine;
using SmartTeaching.Motion.Yaml.Recording;

namespace SmartTeaching.Motion.Yaml.Recording
{
    /// <summary>
    /// Controller for TargetTransform to test and visualize link4,5,6 joint control
    /// </summary>
    public class TargetTransformController : MonoBehaviour
    {
        [Header("Target Transform")]
        public Transform targetTransform;
        
        [Header("Initial Configuration")]
        [Tooltip("Initial rotation that represents zero position")]
        public Vector3 initialRotation = new Vector3(0, 45, 0);
        
        [Header("Current Values")]
        [ReadOnly] public Vector3 currentRotation;
        [ReadOnly] public Vector3 deltaRotation;
        
        [Header("Joint Mapping Preview")]
        [ReadOnly] public float link4_X_Axis;
        [ReadOnly] public float link5_Z_Axis_Inverted;
        [ReadOnly] public float link6_Y_Axis_Inverted;
        
        [Header("Manual Control")]
        [Range(-180, 180)] public float manualX = 0;
        [Range(-180, 180)] public float manualY = 0;
        [Range(-180, 180)] public float manualZ = 0;
        public bool applyManualRotation = false;
        
        [Header("Recorder Link")]
        public TransformMotionRecorder motionRecorder;
        
        void Start()
        {
            // Auto-find components
            if (targetTransform == null)
                targetTransform = transform;
                
            if (motionRecorder == null)
                motionRecorder = FindObjectOfType<TransformMotionRecorder>();
            
            // Set initial rotation
            if (targetTransform != null)
            {
                targetTransform.localRotation = Quaternion.Euler(initialRotation);
                Debug.Log($"[TargetTransformController] Set initial rotation to {initialRotation}");
            }
        }
        
        void Update()
        {
            if (targetTransform == null) return;
            
            // Apply manual rotation if enabled
            if (applyManualRotation)
            {
                Vector3 newRotation = initialRotation + new Vector3(manualX, manualY, manualZ);
                targetTransform.localRotation = Quaternion.Euler(newRotation);
            }
            
            // Update current values
            currentRotation = targetTransform.localRotation.eulerAngles;
            
            // Calculate delta from initial
            deltaRotation = currentRotation - initialRotation;
            
            // Normalize to -180 to 180
            if (deltaRotation.x > 180) deltaRotation.x -= 360;
            if (deltaRotation.y > 180) deltaRotation.y -= 360;
            if (deltaRotation.z > 180) deltaRotation.z -= 360;
            if (deltaRotation.x < -180) deltaRotation.x += 360;
            if (deltaRotation.y < -180) deltaRotation.y += 360;
            if (deltaRotation.z < -180) deltaRotation.z += 360;
            
            // Update joint mapping preview
            link4_X_Axis = deltaRotation.x;
            link5_Z_Axis_Inverted = -deltaRotation.z;
            link6_Y_Axis_Inverted = -deltaRotation.y;
        }
        
        /// <summary>
        /// Reset to initial rotation
        /// </summary>
        [ContextMenu("Reset to Initial Rotation")]
        public void ResetToInitial()
        {
            if (targetTransform != null)
            {
                targetTransform.localRotation = Quaternion.Euler(initialRotation);
                manualX = manualY = manualZ = 0;
                Debug.Log("[TargetTransformController] Reset to initial rotation");
            }
        }
        
        /// <summary>
        /// Enable target control in recorder
        /// </summary>
        [ContextMenu("Enable Target Control in Recorder")]
        public void EnableTargetControl()
        {
            if (motionRecorder != null)
            {
                motionRecorder.targetTransform = targetTransform;
                motionRecorder.useTargetTransformForEndEffector = true;
                motionRecorder.targetTransformInitialRotation = initialRotation;
                motionRecorder.debugTargetMapping = true;
                Debug.Log("[TargetTransformController] Enabled target control in recorder");
            }
            else
            {
                Debug.LogError("[TargetTransformController] Motion recorder not found!");
            }
        }
        
        /// <summary>
        /// Test specific rotations
        /// </summary>
        [ContextMenu("Test Link4 (X-axis) +30°")]
        public void TestLink4()
        {
            ResetToInitial();
            manualX = 30;
            applyManualRotation = true;
            Debug.Log($"[TargetTransformController] Testing Link4: X+30° → Joint4 should be 30°");
        }
        
        [ContextMenu("Test Link5 (Z-axis inverted) +30°")]
        public void TestLink5()
        {
            ResetToInitial();
            manualZ = 30;
            applyManualRotation = true;
            Debug.Log($"[TargetTransformController] Testing Link5: Z+30° → Joint5 should be -30° (inverted)");
        }
        
        [ContextMenu("Test Link6 (Y-axis inverted) +30°")]
        public void TestLink6()
        {
            ResetToInitial();
            manualY = 30;
            applyManualRotation = true;
            Debug.Log($"[TargetTransformController] Testing Link6: Y+30° → Joint6 should be -30° (inverted)");
        }
        
        [ContextMenu("Test Combined Rotation")]
        public void TestCombined()
        {
            ResetToInitial();
            manualX = 20;
            manualY = -15;
            manualZ = 10;
            applyManualRotation = true;
            Debug.Log($"[TargetTransformController] Testing Combined: X=20°, Y=-15°, Z=10°");
            Debug.Log($"Expected: Joint4=20°, Joint5=-10° (inverted Z), Joint6=15° (inverted Y)");
        }
    }
    
    /// <summary>
    /// ReadOnly attribute for inspector display
    /// </summary>
    public class ReadOnlyAttribute : PropertyAttribute { }
    
    #if UNITY_EDITOR
    [UnityEditor.CustomPropertyDrawer(typeof(ReadOnlyAttribute))]
    public class ReadOnlyDrawer : UnityEditor.PropertyDrawer
    {
        public override void OnGUI(Rect position, UnityEditor.SerializedProperty property, GUIContent label)
        {
            GUI.enabled = false;
            UnityEditor.EditorGUI.PropertyField(position, property, label, true);
            GUI.enabled = true;
        }
    }
    #endif
}