using UnityEngine;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Test script for RB10 initial pose verification
    /// </summary>
    public class TestRB10InitialPose : MonoBehaviour
    {
        [Header("Test Settings")]
        [SerializeField] private KeyCode applyPoseKey = KeyCode.P;
        [SerializeField] private KeyCode resetPoseKey = KeyCode.R;
        [SerializeField] private KeyCode customPoseKey = KeyCode.C;
        
        [Header("Custom Test Angles")]
        [SerializeField] private float[] customAngles = new float[] { 30f, -45f, 60f, -30f, 45f, 90f };
        
        private RB10InitialPoseController poseController;
        
        void Start()
        {
            // Find or add pose controller
            poseController = GetComponent<RB10InitialPoseController>();
            if (poseController == null)
            {
                poseController = gameObject.AddComponent<RB10InitialPoseController>();
            }
            
            Debug.Log("[TestRB10InitialPose] Ready for testing:");
            Debug.Log($"  Press [{applyPoseKey}] to apply initial pose (Base 45°, Elbow 90°, Wrist2 90°)");
            Debug.Log($"  Press [{resetPoseKey}] to reset to zero pose");
            Debug.Log($"  Press [{customPoseKey}] to apply custom test pose");
        }
        
        void Update()
        {
            if (Input.GetKeyDown(applyPoseKey))
            {
                Debug.Log("[TestRB10InitialPose] Applying initial pose...");
                poseController.ResetToDefaultPose();
            }
            
            if (Input.GetKeyDown(resetPoseKey))
            {
                Debug.Log("[TestRB10InitialPose] Resetting to zero pose...");
                poseController.ResetToZeroPose();
            }
            
            if (Input.GetKeyDown(customPoseKey))
            {
                Debug.Log("[TestRB10InitialPose] Applying custom test pose...");
                poseController.SetCustomJointAngles(customAngles);
            }
        }
        
        void OnGUI()
        {
            GUI.Box(new Rect(Screen.width - 310, 10, 300, 120), "RB10 Pose Test Controls");
            
            GUI.Label(new Rect(Screen.width - 300, 35, 280, 20), 
                $"[{applyPoseKey}] - Apply Initial Pose (45°, 0°, 90°, 0°, 90°, 0°)");
            
            GUI.Label(new Rect(Screen.width - 300, 60, 280, 20), 
                $"[{resetPoseKey}] - Reset to Zero Pose");
            
            GUI.Label(new Rect(Screen.width - 300, 85, 280, 20), 
                $"[{customPoseKey}] - Apply Custom Test Pose");
            
            if (poseController != null)
            {
                float[] currentAngles = poseController.GetCurrentJointAngles();
                GUI.Label(new Rect(Screen.width - 300, 110, 280, 20), 
                    $"Current: [{string.Join(", ", System.Array.ConvertAll(currentAngles, x => x.ToString("F1")))}]°");
            }
        }
    }
}