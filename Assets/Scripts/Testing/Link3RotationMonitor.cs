using UnityEngine;
using SmartTeaching.Motion.Yaml.Recording;
using System.Collections;

namespace SmartTeaching.Testing
{
    /// <summary>
    /// Monitor and test Link3 angle with Y,Z rotation-based correction
    /// Shows real-time angle values and transform rotations
    /// </summary>
    public class Link3RotationMonitor : MonoBehaviour
    {
        [Header("References")]
        public Transform link3Transform;
        public ArticulationBody link3Body;
        public AdvancedJointReader link3Reader;
        public UltimateMotionRecorder ultimateRecorder;
        
        [Header("Real-time Values")]
        [SerializeField] private float rawAngle;
        [SerializeField] private float correctedAngle;
        [SerializeField] private float transformX;
        [SerializeField] private float transformY;
        [SerializeField] private float transformZ;
        [SerializeField] private bool isOver90Degrees;
        
        [Header("Test Settings")]
        public bool enableAutoTest = false;
        public float testStartAngle = 70f;
        public float testEndAngle = 110f;
        public float testStepSize = 5f;
        public float testStepDelay = 1f;
        
        [Header("Debug")]
        public bool enableLogging = true;
        public float logInterval = 1f;
        
        private float lastLogTime;
        
        void Start()
        {
            FindComponents();
        }
        
        void FindComponents()
        {
            // Find link3
            if (link3Transform == null)
            {
                GameObject robot = GameObject.Find("rb10_1300e");
                if (robot != null)
                {
                    link3Transform = FindDeepChild(robot.transform, "link3");
                }
            }
            
            if (link3Transform != null)
            {
                link3Body = link3Transform.GetComponent<ArticulationBody>();
                link3Reader = link3Transform.GetComponent<AdvancedJointReader>();
                
                if (link3Reader == null)
                {
                    link3Reader = link3Transform.gameObject.AddComponent<AdvancedJointReader>();
                    Debug.Log("[Link3RotationMonitor] Added AdvancedJointReader to Link3");
                }
            }
            
            // Find UltimateMotionRecorder
            if (ultimateRecorder == null)
            {
                ultimateRecorder = FindObjectOfType<UltimateMotionRecorder>();
            }
            
            if (link3Transform == null || link3Body == null)
            {
                Debug.LogError("[Link3RotationMonitor] Link3 components not found!");
            }
        }
        
        void Update()
        {
            if (link3Transform == null || link3Body == null) return;
            
            UpdateValues();
            
            // Log periodically
            if (enableLogging && Time.time - lastLogTime > logInterval)
            {
                LogCurrentState();
                lastLogTime = Time.time;
            }
        }
        
        void UpdateValues()
        {
            // Get raw angle from ArticulationBody
            if (link3Reader != null)
            {
                rawAngle = link3Reader.GetJointAngle();
            }
            else
            {
                var positions = new System.Collections.Generic.List<float>();
                link3Body.GetJointPositions(positions);
                if (positions.Count > 0)
                {
                    rawAngle = positions[0] * Mathf.Rad2Deg;
                }
            }
            
            // Get transform rotation
            Vector3 euler = link3Transform.localRotation.eulerAngles;
            transformX = euler.x;
            transformY = euler.y;
            transformZ = euler.z;
            
            // Check if over 90 degrees based on Y,Z rotation
            float yNorm = transformY > 180f ? transformY - 360f : transformY;
            float zNorm = transformZ > 180f ? transformZ - 360f : transformZ;
            
            isOver90Degrees = (Mathf.Abs(yNorm - 180f) < 30f || Mathf.Abs(yNorm + 180f) < 30f) &&
                             (Mathf.Abs(zNorm - 180f) < 30f || Mathf.Abs(zNorm + 180f) < 30f);
            
            // Calculate corrected angle
            correctedAngle = CalculateCorrectedAngle(rawAngle);
        }
        
        float CalculateCorrectedAngle(float angle)
        {
            float yNorm = transformY > 180f ? transformY - 360f : transformY;
            float zNorm = transformZ > 180f ? transformZ - 360f : transformZ;
            
            if (isOver90Degrees)
            {
                // In 91-180 range
                if (angle < 90f && angle > 0f)
                {
                    return 180f - angle;
                }
            }
            else
            {
                // In 0-90 range
                if (angle > 90f)
                {
                    float possible = 180f - angle;
                    if (possible >= 0f && possible <= 90f)
                    {
                        return possible;
                    }
                }
            }
            
            return angle;
        }
        
        void LogCurrentState()
        {
            Debug.Log($"[Link3Monitor] Raw: {rawAngle:F2}° → Corrected: {correctedAngle:F2}° | " +
                     $"Transform(Y:{transformY:F1}, Z:{transformZ:F1}) | " +
                     $"Over90: {isOver90Degrees}");
        }
        
        [ContextMenu("Start Angle Test")]
        public void StartAngleTest()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[Link3RotationMonitor] Test can only run in Play mode!");
                return;
            }
            
            StartCoroutine(TestAngleRange());
        }
        
        IEnumerator TestAngleRange()
        {
            Debug.Log($"[Link3RotationMonitor] Testing angles from {testStartAngle}° to {testEndAngle}°...");
            
            for (float targetAngle = testStartAngle; targetAngle <= testEndAngle; targetAngle += testStepSize)
            {
                SetLink3Angle(targetAngle);
                yield return new WaitForSeconds(testStepDelay);
                
                UpdateValues();
                
                Debug.Log($"[Link3Test] Target: {targetAngle:F0}° | " +
                         $"Raw: {rawAngle:F2}° | " +
                         $"Corrected: {correctedAngle:F2}° | " +
                         $"Y:{transformY:F1}, Z:{transformZ:F1} | " +
                         $"Over90: {isOver90Degrees}");
                
                // Also test with UltimateMotionRecorder if available
                if (ultimateRecorder != null)
                {
                    float[] angles = ultimateRecorder.GetCurrentJointAngles();
                    if (angles.Length > 2)
                    {
                        Debug.Log($"[Link3Test] UltimateRecorder Link3: {angles[2]:F2}°");
                    }
                }
            }
            
            Debug.Log("[Link3RotationMonitor] Test complete!");
        }
        
        void SetLink3Angle(float angleDegrees)
        {
            if (link3Body == null) return;
            
            var drive = link3Body.xDrive;
            drive.target = angleDegrees;
            link3Body.xDrive = drive;
            
            link3Body.SetDriveTarget(ArticulationDriveAxis.X, angleDegrees);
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
        
        void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying || link3Transform == null) return;
            
            Vector3 position = link3Transform.position;
            
            // Draw raw angle (red)
            Gizmos.color = Color.red;
            Vector3 rawDir = Quaternion.Euler(0, rawAngle, 0) * Vector3.forward;
            Gizmos.DrawRay(position, rawDir * 0.5f);
            
            // Draw corrected angle (green)
            Gizmos.color = Color.green;
            Vector3 correctedDir = Quaternion.Euler(0, correctedAngle, 0) * Vector3.forward;
            Gizmos.DrawRay(position, correctedDir * 0.5f);
            
            // Draw sphere to indicate over 90 degrees
            if (isOver90Degrees)
            {
                Gizmos.color = new Color(1f, 0.5f, 0f, 0.5f); // Orange
                Gizmos.DrawSphere(position + Vector3.up * 0.1f, 0.05f);
            }
        }
    }
}