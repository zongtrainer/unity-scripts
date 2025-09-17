using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmartTeaching.Motion.Yaml
{
    [Serializable]
    public class MotionPreset
    {
        public string presetId;
        public string presetName;
        public string description;
        public PresetCategory category;
        public string[] tags;
        public DateTime createdDate;
        public DateTime modifiedDate;
        public string createdBy;
        public string modifiedBy;
        public MotionData motionData;
        public PresetMetadata metadata;
        public bool isValidated;
        public ValidationResult validation;
    }
    
    [Serializable]
    public enum PresetCategory
    {
        PickAndPlace,
        Welding,
        Assembly,
        Painting,
        Custom
    }
    
    [Serializable]
    public class MotionData
    {
        public List<MotionKeyframe> keyframes;
        public float totalDuration;
        public InterpolationType interpolation;
        public MotionStatistics statistics;
    }
    
    [Serializable]
    public enum InterpolationType
    {
        Linear,
        Cubic,
        Spline
    }
    
    [Serializable]
    public class MotionKeyframe
    {
        public float time;
        public Vector3 tcpPosition;
        public Quaternion tcpRotation;
        public float speed;
        public KeyframeType type;
        public float[] jointValues;
    }
    
    [Serializable]
    public enum KeyframeType
    {
        Sharp,
        Smooth
    }
    
    [Serializable]
    public class MotionStatistics
    {
        public float totalDistance;
        public float averageSpeed;
        public float maxVelocity;
        public float maxAcceleration;
        public Vector3 workspaceMin;
        public Vector3 workspaceMax;
    }
    
    [Serializable]
    public class PresetMetadata
    {
        public int version;
        public string robotModel;
        public float recordingFPS;
        public int totalFrames;
        public int keyframeCount;
        public float compressionRatio;
        public Dictionary<string, object> customData;
    }
    
    [Serializable]
    public class ValidationResult
    {
        public bool isValid;
        public List<ValidationError> errors;
        public List<ValidationWarning> warnings;
        public DateTime validatedAt;
    }
    
    [Serializable]
    public class ValidationError
    {
        public string message;
        public string field;
    }
    
    [Serializable]
    public class ValidationWarning
    {
        public string message;
        public string field;
    }
}