using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Fixed motion recorder that properly reads joint angles from ArticulationBody
    /// </summary>
    public class FixedMotionRecorder : MotionRecorder
    {
        protected override float[] GetJointPositionAngles()
        {
            if (jointBodies == null || jointBodies.Count != 6)
            {
                Debug.LogError($"[FixedMotionRecorder] Invalid joint bodies: {jointBodies?.Count ?? 0} joints (expected 6)");
                return new float[6];
            }

            float[] angles = new float[6];
            
            for (int i = 0; i < 6; i++)
            {
                if (jointBodies[i] == null)
                {
                    Debug.LogError($"[FixedMotionRecorder] Joint {i+1} body is null");
                    continue;
                }

                // Method 1: Try jointPosition first (most reliable for current position)
                if (jointBodies[i].jointPosition.dofCount > 0)
                {
                    float radians = jointBodies[i].jointPosition[0];
                    angles[i] = radians * Mathf.Rad2Deg;
                    
                    // Only log significant values
                    if (Mathf.Abs(angles[i]) > 0.01f)
                    {
                        Debug.Log($"[FixedMotionRecorder] Joint {i+1}: {angles[i]:F4}° from jointPosition");
                    }
                }
                // Method 2: Fallback to xDrive.target if jointPosition is not available
                else
                {
                    angles[i] = jointBodies[i].xDrive.target;
                    Debug.LogWarning($"[FixedMotionRecorder] Joint {i+1}: Using xDrive.target fallback: {angles[i]:F4}°");
                }
            }
            
            // Log the complete result
            string angleString = string.Join(", ", angles.Select(a => a.ToString("F4")));
            Debug.Log($"[FixedMotionRecorder] Final angles: [{angleString}]");
            
            return angles;
        }

        protected override float[] GetCurrentJointAngles()
        {
            // Always use jointPosition for FK recording
            if (recordFKCoordinates)
            {
                return GetJointPositionAngles();
            }
            
            // Call base implementation for IK mode
            return base.GetCurrentJointAngles();
        }
    }
}