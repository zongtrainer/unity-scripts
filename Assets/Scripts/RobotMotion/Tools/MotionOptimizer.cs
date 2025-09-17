using System.Collections.Generic;
using UnityEngine;
using SmartTeaching.RobotMotion.Presets;

namespace SmartTeaching.RobotMotion.Editor
{
    /// <summary>
    /// Motion optimization utility
    /// </summary>
    public class MotionOptimizer
    {
        public List<MotionKeyframe> Optimize(
            List<MotionKeyframe> keyframes,
            float tolerance)
        {
            var optimized = new List<MotionKeyframe>();
            
            if (keyframes.Count <= 2)
            {
                return new List<MotionKeyframe>(keyframes);
            }
            
            optimized.Add(keyframes[0]);
            
            for (int i = 1; i < keyframes.Count - 1; i++)
            {
                var prev = keyframes[i - 1];
                var curr = keyframes[i];
                var next = keyframes[i + 1];
                
                if (!IsRedundant(prev, curr, next, tolerance))
                {
                    optimized.Add(curr);
                }
            }
            
            optimized.Add(keyframes[keyframes.Count - 1]);
            
            return optimized;
        }
        
        private bool IsRedundant(
            MotionKeyframe prev,
            MotionKeyframe curr,
            MotionKeyframe next,
            float tolerance)
        {
            float t = (curr.time - prev.time) / (next.time - prev.time);
            
            for (int i = 0; i < curr.jointValues.Length; i++)
            {
                float interpolated = Mathf.Lerp(
                    prev.jointValues[i],
                    next.jointValues[i],
                    t
                );
                
                float diff = Mathf.Abs(interpolated - curr.jointValues[i]);
                
                if (diff > tolerance)
                {
                    return false;
                }
            }
            
            return true;
        }
    }
}