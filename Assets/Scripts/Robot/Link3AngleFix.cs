using UnityEngine;
using SmartTeaching.Motion.Yaml.Recording;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Fixes Link3 angle reading issue without incorrect 90-degree corrections
    /// Uses ArticulationBody's native angle reporting which is already correct
    /// </summary>
    [RequireComponent(typeof(ArticulationBody))]
    public class Link3AngleFix : MonoBehaviour
    {
        [Header("References")]
        public ArticulationBody link3Body;
        public Transform link3Transform;
        
        [Header("Angle Values")]
        [SerializeField] private float currentAngleDegrees;
        [SerializeField] private float currentAngleRadians;
        [SerializeField] private float xDriveTarget;
        
        [Header("Debug")]
        public bool enableDebugLogging = false;
        
        private System.Collections.Generic.List<float> positionBuffer = new System.Collections.Generic.List<float>();
        
        void Awake()
        {
            link3Body = GetComponent<ArticulationBody>();
            link3Transform = transform;
            
            if (link3Body == null)
            {
                Debug.LogError("[Link3AngleFix] ArticulationBody not found on Link3!");
            }
        }
        
        void Start()
        {
            // Ensure we're on Link3
            if (!gameObject.name.ToLower().Contains("link3"))
            {
                Debug.LogWarning("[Link3AngleFix] This component should be on Link3 only!");
            }
            
            // Disable any existing correctors
            DisableOldCorrectors();
        }
        
        void FixedUpdate()
        {
            UpdateAngleReading();
        }
        
        /// <summary>
        /// Get the correct angle for Link3 without any 90-degree correction
        /// </summary>
        public float GetCorrectAngle()
        {
            UpdateAngleReading();
            return currentAngleDegrees;
        }
        
        /// <summary>
        /// Update angle reading from ArticulationBody
        /// The ArticulationBody already provides the correct angle
        /// </summary>
        private void UpdateAngleReading()
        {
            if (link3Body == null) return;
            
            // Get joint positions (this is the most accurate method)
            positionBuffer.Clear();
            link3Body.GetJointPositions(positionBuffer);
            
            if (positionBuffer.Count > 0)
            {
                // Get the angle in radians
                currentAngleRadians = positionBuffer[0];
                
                // Convert to degrees - this is the CORRECT angle
                // No need for any 90-degree correction
                currentAngleDegrees = currentAngleRadians * Mathf.Rad2Deg;
                
                // Also get xDrive target for comparison
                xDriveTarget = link3Body.xDrive.target;
                
                if (enableDebugLogging && Mathf.Abs(currentAngleDegrees) > 85f)
                {
                    Debug.Log($"[Link3AngleFix] Angle: {currentAngleDegrees:F2}° (Radians: {currentAngleRadians:F4}, xDrive: {xDriveTarget:F2}°)");
                }
            }
        }
        
        /// <summary>
        /// Set Link3 to a specific angle
        /// </summary>
        public void SetAngle(float angleDegrees)
        {
            if (link3Body == null) return;
            
            // Set the drive target
            var drive = link3Body.xDrive;
            drive.target = angleDegrees;
            link3Body.xDrive = drive;
            
            // Also set using SetDriveTarget for immediate response
            link3Body.SetDriveTarget(ArticulationDriveAxis.X, angleDegrees);
            
            Debug.Log($"[Link3AngleFix] Set Link3 to {angleDegrees}°");
        }
        
        /// <summary>
        /// Disable old correction components that cause the problem
        /// </summary>
        private void DisableOldCorrectors()
        {
            // Disable Link3AngleCorrector if it exists
            Link3AngleCorrector oldCorrector = GetComponent<Link3AngleCorrector>();
            if (oldCorrector != null)
            {
                oldCorrector.enableCorrection = false;
                oldCorrector.enabled = false;
                Debug.Log("[Link3AngleFix] Disabled old Link3AngleCorrector");
            }
        }
        
        /// <summary>
        /// Test method to verify angles work correctly
        /// </summary>
        [ContextMenu("Test Angle Range")]
        public void TestAngleRange()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[Link3AngleFix] Test can only run in Play mode!");
                return;
            }
            
            StartCoroutine(TestAngleRangeCoroutine());
        }
        
        System.Collections.IEnumerator TestAngleRangeCoroutine()
        {
            Debug.Log("[Link3AngleFix] Testing angle range 70° to 110°...");
            
            float[] testAngles = { 70f, 80f, 85f, 90f, 95f, 100f, 105f, 110f };
            
            foreach (float targetAngle in testAngles)
            {
                SetAngle(targetAngle);
                yield return new WaitForSeconds(1f);
                
                float readAngle = GetCorrectAngle();
                Debug.Log($"[Link3AngleFix] Target: {targetAngle}° → Read: {readAngle:F2}° (Difference: {Mathf.Abs(targetAngle - readAngle):F2}°)");
            }
            
            Debug.Log("[Link3AngleFix] Test complete!");
        }
        
        void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying || link3Transform == null) return;
            
            // Draw current angle
            Vector3 position = link3Transform.position;
            
            // Draw actual angle (green)
            Gizmos.color = Color.green;
            Vector3 direction = Quaternion.Euler(0, currentAngleDegrees, 0) * Vector3.forward;
            Gizmos.DrawRay(position, direction * 0.5f);
            
            // Draw xDrive target (blue)
            Gizmos.color = Color.blue;
            Vector3 targetDirection = Quaternion.Euler(0, xDriveTarget, 0) * Vector3.forward;
            Gizmos.DrawRay(position, targetDirection * 0.5f);
        }
    }
}