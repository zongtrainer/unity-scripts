using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using SmartTeaching.RobotMotion;
using SmartTeaching.RobotMotion.Presets;

namespace SmartTeaching.RobotMotion.Editor
{
    /// <summary>
    /// Editable motion data structure
    /// </summary>
    public class EditableMotion
    {
        public List<MotionKeyframe> keyframes { get; private set; }
        public MotionPreset sourcePreset { get; private set; }
        
        public float duration { get; private set; }
        public float totalDuration => duration;
        public InterpolationType interpolationType { get; set; }
        public int KeyframeCount => keyframes.Count;
        
        public EditableMotion(MotionPreset preset)
        {
            sourcePreset = preset;
            keyframes = new List<MotionKeyframe>(preset.motionData.keyframes);
            duration = preset.motionData.totalDuration;
            interpolationType = preset.motionData.interpolation;
        }
        
        public MotionKeyframe GetKeyframe(int index)
        {
            if (index >= 0 && index < keyframes.Count)
            {
                return keyframes[index];
            }
            return null;
        }
        
        public List<MotionKeyframe> GetAllKeyframes()
        {
            return new List<MotionKeyframe>(keyframes);
        }
        
        public void AddKeyframe(MotionKeyframe keyframe)
        {
            keyframes.Add(keyframe);
            keyframes.Sort((a, b) => a.time.CompareTo(b.time));
            UpdateDuration();
        }
        
        public void RemoveKeyframe(int index)
        {
            if (index >= 0 && index < keyframes.Count)
            {
                keyframes.RemoveAt(index);
                UpdateDuration();
            }
        }
        
        public void UpdateKeyframe(int index, MotionKeyframe keyframe)
        {
            if (index >= 0 && index < keyframes.Count)
            {
                keyframes[index] = keyframe;
                keyframes.Sort((a, b) => a.time.CompareTo(b.time));
                UpdateDuration();
            }
        }
        
        public void ReplaceKeyframes(List<MotionKeyframe> newKeyframes)
        {
            keyframes = new List<MotionKeyframe>(newKeyframes);
            keyframes.Sort((a, b) => a.time.CompareTo(b.time));
            UpdateDuration();
        }
        
        public InterpolatedFrame GetInterpolatedValues(float time)
        {
            var frame = new InterpolatedFrame();
            
            if (keyframes.Count == 0)
            {
                frame.jointValues = new float[6];
                frame.position = Vector3.zero;
                frame.rotation = Quaternion.identity;
                return frame;
            }
            
            if (time <= keyframes[0].time)
            {
                var kf = keyframes[0];
                frame.jointValues = (float[])kf.jointValues.Clone();
                frame.position = kf.tcpPosition;
                frame.rotation = kf.tcpRotation;
                return frame;
            }
            
            if (time >= keyframes[keyframes.Count - 1].time)
            {
                var kf = keyframes[keyframes.Count - 1];
                frame.jointValues = (float[])kf.jointValues.Clone();
                frame.position = kf.tcpPosition;
                frame.rotation = kf.tcpRotation;
                return frame;
            }
            
            // Find surrounding keyframes
            int prevIndex = 0;
            int nextIndex = 1;
            
            for (int i = 0; i < keyframes.Count - 1; i++)
            {
                if (time >= keyframes[i].time && time <= keyframes[i + 1].time)
                {
                    prevIndex = i;
                    nextIndex = i + 1;
                    break;
                }
            }
            
            var prev = keyframes[prevIndex];
            var next = keyframes[nextIndex];
            
            float t = (time - prev.time) / (next.time - prev.time);
            
            // Interpolate based on type
            switch (interpolationType)
            {
                case InterpolationType.Linear:
                    frame = InterpolateLinear(prev, next, t);
                    break;
                case InterpolationType.Cubic:
                    frame = InterpolateCubic(prev, next, t);
                    break;
                case InterpolationType.Bezier:
                    frame = InterpolateBezier(prev, next, t);
                    break;
                default:
                    frame = InterpolateLinear(prev, next, t);
                    break;
            }
            
            return frame;
        }
        
        private InterpolatedFrame InterpolateLinear(
            MotionKeyframe prev,
            MotionKeyframe next,
            float t)
        {
            var frame = new InterpolatedFrame();
            frame.jointValues = new float[prev.jointValues.Length];
            
            for (int i = 0; i < prev.jointValues.Length; i++)
            {
                frame.jointValues[i] = Mathf.Lerp(prev.jointValues[i], next.jointValues[i], t);
            }
            
            frame.position = Vector3.Lerp(prev.tcpPosition, next.tcpPosition, t);
            frame.rotation = Quaternion.Slerp(prev.tcpRotation, next.tcpRotation, t);
            
            return frame;
        }
        
        private InterpolatedFrame InterpolateCubic(
            MotionKeyframe prev,
            MotionKeyframe next,
            float t)
        {
            // Smooth step function
            t = t * t * (3f - 2f * t);
            return InterpolateLinear(prev, next, t);
        }
        
        private InterpolatedFrame InterpolateBezier(
            MotionKeyframe prev,
            MotionKeyframe next,
            float t)
        {
            // Simplified Bezier interpolation
            float tt = t * t;
            float ttt = tt * t;
            float u = 1 - t;
            float uu = u * u;
            float uuu = uu * u;
            
            return InterpolateLinear(prev, next, t);
        }
        
        public MotionPreset ToPreset()
        {
            sourcePreset.motionData.keyframes = new List<MotionKeyframe>(keyframes);
            sourcePreset.motionData.totalDuration = duration;
            sourcePreset.motionData.interpolation = interpolationType;
            
            return sourcePreset;
        }
        
        private void UpdateDuration()
        {
            if (keyframes.Count > 0)
            {
                duration = keyframes[keyframes.Count - 1].time;
            }
            else
            {
                duration = 0f;
            }
        }
        
        public MotionData ToMotionData()
        {
            return new MotionData
            {
                keyframes = new List<MotionKeyframe>(keyframes),
                totalDuration = duration,
                interpolation = interpolationType
            };
        }
    }
}