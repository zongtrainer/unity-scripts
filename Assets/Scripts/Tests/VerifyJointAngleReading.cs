using UnityEngine;
using SmartTeaching.Robot;
using System.Linq;
using System.Collections;

namespace SmartTeaching.Tests
{
    /// <summary>
    /// Test script to verify that joint angles are being read correctly from the IK controller
    /// </summary>
    public class VerifyJointAngleReading : MonoBehaviour
    {
        private OptimizedRB10IKController ikController;
        private bool isMonitoring = false;
        private float monitorInterval = 0.5f; // Check every 0.5 seconds
        
        void Start()
        {
            ikController = FindObjectOfType<OptimizedRB10IKController>();
            
            if (ikController == null)
            {
                Debug.LogError("[VerifyJointAngleReading] IK Controller not found!");
                return;
            }
            
            Debug.Log("[VerifyJointAngleReading] IK Controller found. Use context menu to start monitoring.");
        }
        
        [ContextMenu("Start Joint Angle Monitoring")]
        public void StartMonitoring()
        {
            if (ikController == null)
            {
                Debug.LogError("[VerifyJointAngleReading] IK Controller not set!");
                return;
            }
            
            isMonitoring = true;
            StartCoroutine(MonitorJointAngles());
            Debug.Log("[VerifyJointAngleReading] ===== Started Joint Angle Monitoring =====");
        }
        
        [ContextMenu("Stop Joint Angle Monitoring")]
        public void StopMonitoring()
        {
            isMonitoring = false;
            Debug.Log("[VerifyJointAngleReading] ===== Stopped Joint Angle Monitoring =====");
        }
        
        IEnumerator MonitorJointAngles()
        {
            float[] previousAngles = null;
            int unchangedCount = 0;
            
            while (isMonitoring)
            {
                // Get current joint angles from IK controller
                float[] currentAngles = ikController.GetCurrentJointAngles();
                
                // Format for display
                string angleString = string.Join(", ", currentAngles.Select(a => a.ToString("F2")));
                
                // Check if angles have changed
                bool hasChanged = false;
                if (previousAngles != null)
                {
                    for (int i = 0; i < currentAngles.Length; i++)
                    {
                        if (Mathf.Abs(currentAngles[i] - previousAngles[i]) > 0.01f) // Threshold of 0.01 degrees
                        {
                            hasChanged = true;
                            break;
                        }
                    }
                    
                    if (!hasChanged)
                    {
                        unchangedCount++;
                        Debug.LogWarning($"[VerifyJointAngleReading] Angles UNCHANGED for {unchangedCount} checks: [{angleString}]");
                    }
                    else
                    {
                        unchangedCount = 0;
                        
                        // Show which joints changed
                        string changes = "";
                        for (int i = 0; i < currentAngles.Length; i++)
                        {
                            float delta = currentAngles[i] - previousAngles[i];
                            if (Mathf.Abs(delta) > 0.01f)
                            {
                                changes += $"J{i+1}:{delta:+0.00;-0.00} ";
                            }
                        }
                        
                        Debug.Log($"[VerifyJointAngleReading] Angles CHANGED: [{angleString}] | Changes: {changes}");
                    }
                }
                else
                {
                    Debug.Log($"[VerifyJointAngleReading] Initial angles: [{angleString}]");
                }
                
                previousAngles = (float[])currentAngles.Clone();
                
                yield return new WaitForSeconds(monitorInterval);
            }
        }
        
        [ContextMenu("Test Direct ArticulationBody Reading")]
        public void TestDirectReading()
        {
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot == null) robot = GameObject.Find("RB10-1300e");
            if (robot == null) robot = GameObject.Find("Robot");
            
            if (robot == null)
            {
                Debug.LogError("[VerifyJointAngleReading] Robot not found!");
                return;
            }
            
            Debug.Log("[VerifyJointAngleReading] ===== Direct ArticulationBody Reading Test =====");
            
            for (int i = 1; i <= 6; i++)
            {
                Transform link = FindDeepChild(robot.transform, $"link{i}");
                if (link != null)
                {
                    ArticulationBody ab = link.GetComponent<ArticulationBody>();
                    if (ab != null && ab.jointType == ArticulationJointType.RevoluteJoint)
                    {
                        float angleDeg = ab.jointPosition[0] * Mathf.Rad2Deg;
                        float targetDeg = ab.xDrive.target;
                        
                        Debug.Log($"  Joint {i} ({link.name}):");
                        Debug.Log($"    - Actual Position: {angleDeg:F2}°");
                        Debug.Log($"    - Target Position: {targetDeg:F2}°");
                        Debug.Log($"    - Difference: {(targetDeg - angleDeg):F2}°");
                    }
                }
            }
            
            Debug.Log("[VerifyJointAngleReading] ===== End Direct Reading Test =====");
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
    }
}