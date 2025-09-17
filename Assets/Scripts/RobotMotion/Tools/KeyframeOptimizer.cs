using System.Collections.Generic;
using UnityEngine;

namespace SmartTeaching.RobotMotion.Presets
{
    /// <summary>
    /// Keyframe optimization utility
    /// </summary>
    public class KeyframeOptimizer
    {
        public List<MotionRecordingManager.RecordingFrame> OptimizeFrames(
            List<MotionRecordingManager.RecordingFrame> frames,
            float tolerance = 0.01f)
        {
            if (frames.Count <= 2)
            {
                return new List<MotionRecordingManager.RecordingFrame>(frames);
            }

            var optimized = new List<MotionRecordingManager.RecordingFrame>();
            
            // Always include first frame
            optimized.Add(frames[0]);
            
            // Douglas-Peucker algorithm for keyframe reduction
            for (int i = 1; i < frames.Count - 1; i++)
            {
                var prev = frames[i - 1];
                var curr = frames[i];
                var next = frames[i + 1];
                
                if (!IsRedundant(prev, curr, next, tolerance))
                {
                    optimized.Add(curr);
                }
            }
            
            // Always include last frame
            optimized.Add(frames[frames.Count - 1]);
            
            return optimized;
        }
        
        private bool IsRedundant(
            MotionRecordingManager.RecordingFrame prev,
            MotionRecordingManager.RecordingFrame curr,
            MotionRecordingManager.RecordingFrame next,
            float tolerance)
        {
            // Interpolate between prev and next at curr's time
            float t = (curr.timestamp - prev.timestamp) / (next.timestamp - prev.timestamp);
            
            for (int i = 0; i < curr.jointAngles.Length; i++)
            {
                float interpolated = Mathf.Lerp(
                    prev.jointAngles[i],
                    next.jointAngles[i],
                    t
                );
                
                float diff = Mathf.Abs(interpolated - curr.jointAngles[i]);
                
                if (diff > tolerance)
                {
                    return false;
                }
            }
            
            // Check TCP position
            Vector3 interpolatedPos = Vector3.Lerp(prev.tcpPosition, next.tcpPosition, t);
            float posDiff = Vector3.Distance(interpolatedPos, curr.tcpPosition);
            
            if (posDiff > 0.001f) // 1mm tolerance
            {
                return false;
            }
            
            return true;
        }
    }
}