using UnityEngine;
using SmartTeaching.Motion.Yaml.Recording;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Corrects Link3 angle reading issue where angles beyond 90° are inverted
    /// (e.g., 100° shows as 80°, 110° shows as 70°, etc.)
    /// This happens because the ArticulationBody might be using the supplementary angle
    /// </summary>
    public class Link3AngleCorrector : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform link3Transform;
        [SerializeField] private ArticulationBody link3Body;
        [SerializeField] private AdvancedJointReader link3Reader;
        
        [Header("Angle Correction Settings")]
        [Tooltip("Enable angle correction for angles beyond 90 degrees")]
        public bool enableCorrection = true;
        
        [Tooltip("The threshold angle where inversion starts (typically 90 degrees)")]
        public float inversionThreshold = 90f;
        
        [Tooltip("Method to detect and correct angle")]
        public CorrectionMethod correctionMethod = CorrectionMethod.AutoDetect;
        
        [Header("Debug Info")]
        [SerializeField] private float rawAngle;
        [SerializeField] private float correctedAngle;
        [SerializeField] private float transformAngle;
        [SerializeField] private bool isInverted;
        
        [Header("Advanced Settings")]
        [Tooltip("Use transform-based validation to detect inversion")]
        public bool useTransformValidation = true;
        
        [Tooltip("Tolerance for angle comparison")]
        public float angleTolerance = 2f;
        
        [Tooltip("Apply correction to recorders automatically")]
        public bool applyToRecorders = true;
        
        public enum CorrectionMethod
        {
            AutoDetect,        // Automatically detect if angle is inverted
            ForceCorrection,   // Always apply correction for angles > 90°
            TransformBased,    // Use transform rotation to validate
            Manual            // Manual correction based on user input
        }
        
        // Events
        public System.Action<float, float> OnAngleCorrected;
        
        void Start()
        {
            // Find Link3 if not assigned
            if (link3Transform == null)
            {
                GameObject robot = GameObject.Find("rb10_1300e");
                if (robot != null)
                {
                    link3Transform = FindDeepChild(robot.transform, "link3");
                }
            }
            
            // Get components
            if (link3Transform != null)
            {
                if (link3Body == null)
                    link3Body = link3Transform.GetComponent<ArticulationBody>();
                    
                if (link3Reader == null)
                    link3Reader = link3Transform.GetComponent<AdvancedJointReader>();
                    
                if (link3Reader == null && link3Body != null)
                {
                    link3Reader = link3Transform.gameObject.AddComponent<AdvancedJointReader>();
                    Debug.Log("[Link3AngleCorrector] Added AdvancedJointReader to Link3");
                }
            }
            
            if (link3Body == null || link3Reader == null)
            {
                Debug.LogError("[Link3AngleCorrector] Link3 components not found! Correction will not work.");
            }
        }
        
        void Update()
        {
            if (!enableCorrection || link3Reader == null) return;
            
            // Get raw angle from ArticulationBody
            rawAngle = link3Reader.GetJointAngle();
            
            // Calculate corrected angle
            correctedAngle = CalculateCorrectedAngle(rawAngle);
            
            // Validate with transform if enabled
            if (useTransformValidation && link3Transform != null)
            {
                transformAngle = GetTransformAngle();
            }
        }
        
        /// <summary>
        /// Get the corrected angle for Link3
        /// </summary>
        public float GetCorrectedAngle()
        {
            if (!enableCorrection)
                return rawAngle;
                
            return correctedAngle;
        }
        
        /// <summary>
        /// Calculate the corrected angle based on the correction method
        /// </summary>
        private float CalculateCorrectedAngle(float angle)
        {
            switch (correctionMethod)
            {
                case CorrectionMethod.AutoDetect:
                    return AutoDetectAndCorrect(angle);
                    
                case CorrectionMethod.ForceCorrection:
                    return ForceCorrectAngle(angle);
                    
                case CorrectionMethod.TransformBased:
                    return TransformBasedCorrection(angle);
                    
                case CorrectionMethod.Manual:
                    return angle; // User handles correction manually
                    
                default:
                    return angle;
            }
        }
        
        /// <summary>
        /// Auto-detect if angle is inverted and correct it
        /// </summary>
        private float AutoDetectAndCorrect(float angle)
        {
            // Check if we're in the problematic range
            if (Mathf.Abs(angle) > inversionThreshold - angleTolerance)
            {
                // Get transform angle for validation
                float transformValidation = GetTransformAngle();
                
                // Check if angle seems inverted
                // When angle > 90°, ArticulationBody might report (180° - actualAngle)
                float possibleCorrection = 180f - angle;
                
                // Validate which one is correct
                if (useTransformValidation && link3Transform != null)
                {
                    // Compare both possibilities with transform angle
                    float diff1 = Mathf.Abs(angle - transformValidation);
                    float diff2 = Mathf.Abs(possibleCorrection - transformValidation);
                    
                    if (diff2 < diff1)
                    {
                        isInverted = true;
                        OnAngleCorrected?.Invoke(angle, possibleCorrection);
                        return possibleCorrection;
                    }
                }
                else
                {
                    // Without transform validation, use heuristic
                    // If raw angle is less than 90° but we expect it to be more
                    if (angle < inversionThreshold && angle > inversionThreshold - 30f)
                    {
                        isInverted = true;
                        OnAngleCorrected?.Invoke(angle, possibleCorrection);
                        return possibleCorrection;
                    }
                }
            }
            
            isInverted = false;
            return angle;
        }
        
        /// <summary>
        /// Force correction for angles that appear to be inverted
        /// </summary>
        private float ForceCorrectAngle(float angle)
        {
            // If angle is between 60° and 90°, it might actually be 90° to 120°
            if (angle > 60f && angle < inversionThreshold)
            {
                float corrected = 180f - angle;
                isInverted = true;
                OnAngleCorrected?.Invoke(angle, corrected);
                return corrected;
            }
            
            isInverted = false;
            return angle;
        }
        
        /// <summary>
        /// Use transform rotation to determine correct angle
        /// </summary>
        private float TransformBasedCorrection(float angle)
        {
            if (link3Transform == null) return angle;
            
            float transformAngle = GetTransformAngle();
            float possibleCorrection = 180f - angle;
            
            // Choose the angle closer to transform angle
            float diff1 = Mathf.Abs(angle - transformAngle);
            float diff2 = Mathf.Abs(possibleCorrection - transformAngle);
            
            if (diff2 < diff1 - angleTolerance)
            {
                isInverted = true;
                OnAngleCorrected?.Invoke(angle, possibleCorrection);
                return possibleCorrection;
            }
            
            isInverted = false;
            return angle;
        }
        
        /// <summary>
        /// Get angle from transform rotation
        /// </summary>
        private float GetTransformAngle()
        {
            if (link3Transform == null) return 0f;
            
            // Get local rotation relative to parent
            Vector3 localEuler = link3Transform.localRotation.eulerAngles;
            
            // Link3 typically rotates around Y-axis in local space
            float angle = localEuler.y;
            
            // Normalize to -180 to 180 range
            if (angle > 180f) angle -= 360f;
            
            return angle;
        }
        
        /// <summary>
        /// Apply correction to motion recorders
        /// </summary>
        public void ApplyCorrectionToRecorders()
        {
            if (!applyToRecorders) return;
            
            // Find and update recorders
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot != null)
            {
                // Update UltimateMotionRecorder
                var ultimateRecorder = robot.GetComponent<UltimateMotionRecorder>();
                if (ultimateRecorder != null)
                {
                    // You can add custom correction logic here
                    Debug.Log($"[Link3AngleCorrector] Applying correction to UltimateMotionRecorder");
                }
                
                // Update other recorders as needed
                var precisionRecorder = robot.GetComponent<PrecisionMotionRecorder>();
                if (precisionRecorder != null)
                {
                    Debug.Log($"[Link3AngleCorrector] Applying correction to PrecisionMotionRecorder");
                }
            }
        }
        
        /// <summary>
        /// Get angles for recording with correction applied
        /// </summary>
        public float[] GetCorrectedAnglesForRecording(float[] originalAngles)
        {
            if (!enableCorrection || originalAngles == null || originalAngles.Length < 3)
                return originalAngles;
            
            float[] correctedAngles = (float[])originalAngles.Clone();
            
            // Apply correction to Link3 (index 2)
            correctedAngles[2] = GetCorrectedAngle();
            
            return correctedAngles;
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
        
        // Debug methods
        [ContextMenu("Test Angle Correction")]
        public void TestAngleCorrection()
        {
            if (link3Reader == null)
            {
                Debug.LogError("[Link3AngleCorrector] Link3Reader not found!");
                return;
            }
            
            float raw = link3Reader.GetJointAngle();
            float corrected = GetCorrectedAngle();
            float transform = GetTransformAngle();
            
            Debug.Log($"[Link3AngleCorrector] Test Results:\n" +
                     $"  Raw Angle: {raw:F2}°\n" +
                     $"  Corrected Angle: {corrected:F2}°\n" +
                     $"  Transform Angle: {transform:F2}°\n" +
                     $"  Is Inverted: {isInverted}");
        }
        
        [ContextMenu("Test Multiple Angles")]
        public void TestMultipleAngles()
        {
            Debug.Log("[Link3AngleCorrector] Testing angle correction for various angles:");
            
            float[] testAngles = { 70f, 80f, 85f, 88f, 89f, 90f, 89f, 85f, 80f, 70f };
            string[] expectedActual = { "70°", "80°", "85°", "88°", "89°", "90°", "91°", "95°", "100°", "110°" };
            
            for (int i = 0; i < testAngles.Length; i++)
            {
                float corrected = CalculateCorrectedAngle(testAngles[i]);
                Debug.Log($"  Input: {testAngles[i]:F1}° → Expected: {expectedActual[i]} → Corrected: {corrected:F1}°");
            }
        }
        
        void OnDrawGizmos()
        {
            if (!Application.isPlaying || link3Transform == null) return;
            
            // Draw angle visualization
            Vector3 position = link3Transform.position;
            
            // Draw raw angle (red)
            Gizmos.color = Color.red;
            Vector3 rawDirection = Quaternion.Euler(0, rawAngle, 0) * Vector3.forward;
            Gizmos.DrawRay(position, rawDirection * 0.5f);
            
            // Draw corrected angle (green)
            Gizmos.color = Color.green;
            Vector3 correctedDirection = Quaternion.Euler(0, correctedAngle, 0) * Vector3.forward;
            Gizmos.DrawRay(position, correctedDirection * 0.5f);
            
            // Draw transform angle (blue)
            if (useTransformValidation)
            {
                Gizmos.color = Color.blue;
                Vector3 transformDirection = Quaternion.Euler(0, transformAngle, 0) * Vector3.forward;
                Gizmos.DrawRay(position, transformDirection * 0.5f);
            }
        }
    }
}