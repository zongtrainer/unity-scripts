using System.Collections.Generic;
using UnityEngine;
using SmartTeaching.RobotMotion.Presets;

namespace SmartTeaching.RobotMotion.Editor
{
    /// <summary>
    /// Motion smoothing utility
    /// </summary>
    public class MotionSmoother
    {
        public List<MotionKeyframe> Smooth(
            List<MotionKeyframe> keyframes,
            float smoothness)
        {
            var smoothed = new List<MotionKeyframe>();
            smoothness = Mathf.Clamp01(smoothness);
            
            for (int i = 0; i < keyframes.Count; i++)
            {
                var smoothedFrame = keyframes[i].Clone();
                
                // Apply Gaussian smoothing
                if (i > 0 && i < keyframes.Count - 1)
                {
                    for (int j = 0; j < smoothedFrame.jointValues.Length; j++)
                    {
                        float prev = keyframes[i - 1].jointValues[j];
                        float curr = keyframes[i].jointValues[j];
                        float next = keyframes[i + 1].jointValues[j];
                        
                        // Weighted average
                        float smoothedValue = (prev * 0.25f + curr * 0.5f + next * 0.25f);
                        smoothedFrame.jointValues[j] = Mathf.Lerp(
                            curr,
                            smoothedValue,
                            smoothness
                        );
                    }
                    
                    // Smooth TCP position
                    Vector3 prevPos = keyframes[i - 1].tcpPosition;
                    Vector3 currPos = keyframes[i].tcpPosition;
                    Vector3 nextPos = keyframes[i + 1].tcpPosition;
                    
                    Vector3 smoothedPos = (prevPos * 0.25f + currPos * 0.5f + nextPos * 0.25f);
                    smoothedFrame.tcpPosition = Vector3.Lerp(currPos, smoothedPos, smoothness);
                    
                    // Smooth TCP rotation
                    Quaternion prevRot = keyframes[i - 1].tcpRotation;
                    Quaternion currRot = keyframes[i].tcpRotation;
                    Quaternion nextRot = keyframes[i + 1].tcpRotation;
                    
                    Quaternion smoothedRot = Quaternion.Slerp(
                        Quaternion.Slerp(prevRot, nextRot, 0.5f),
                        currRot,
                        1f - smoothness * 0.5f
                    );
                    smoothedFrame.tcpRotation = smoothedRot;
                }
                
                smoothed.Add(smoothedFrame);
            }
            
            return smoothed;
        }
    }
}