using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmartTeaching.MotionSystem.Core
{
    /// <summary>
    /// JSON 기반 통합 모션 데이터 모델
    /// IK 좌표를 주 데이터로 사용하며 FK는 선택적으로 포함
    /// </summary>
    [Serializable]
    public class MotionDataJson
    {
        public string version = "2.0";
        public string format = "json";
        public MotionMetadata metadata;
        public MotionContent motion;
        public ValidationInfo validation;
        
        public MotionDataJson()
        {
            metadata = new MotionMetadata();
            motion = new MotionContent();
            validation = new ValidationInfo();
        }
        
        public bool Validate()
        {
            if (metadata == null || motion == null)
                return false;
                
            if (string.IsNullOrEmpty(metadata.robotModel))
                return false;
                
            if (motion.keyframes == null || motion.keyframes.Count == 0)
                return false;
                
            return true;
        }
    }
    
    [Serializable]
    public class MotionMetadata
    {
        public string robotModel = "RB10-1300e";
        public string coordinateSystem = "IK"; // "IK", "FK", or "Hybrid"
        public string createdDate;
        public string modifiedDate;
        public int fps = 60;
        public string createdBy;
        public string description;
        public string[] tags;
        
        public MotionMetadata()
        {
            createdDate = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ssZ");
            modifiedDate = createdDate;
            tags = new string[0];
        }
    }
    
    [Serializable]
    public class MotionContent
    {
        public List<MotionKeyframe> keyframes;
        public float duration;
        public string interpolationType = "cubic"; // "linear", "cubic", "bezier"
        public MotionStatistics statistics;
        
        public MotionContent()
        {
            keyframes = new List<MotionKeyframe>();
            statistics = new MotionStatistics();
        }
    }
    
    [Serializable]
    public class MotionKeyframe
    {
        public float time;
        public IKData ikData;
        public FKData fkData;
        public float speed = 1.0f;
        public string type = "smooth"; // "smooth", "sharp", "hold"
        public BezierHandles bezierHandles;
        
        public MotionKeyframe()
        {
            ikData = new IKData();
            fkData = new FKData();
        }
    }
    
    [Serializable]
    public class IKData
    {
        public Vector3Json position;
        public QuaternionJson rotation;
        public float[] ikSolution; // IK 솔버 파라미터 (선택적)
        
        public IKData()
        {
            position = new Vector3Json(Vector3.zero);
            rotation = new QuaternionJson(Quaternion.identity);
        }
        
        public IKData(Vector3 pos, Quaternion rot)
        {
            position = new Vector3Json(pos);
            rotation = new QuaternionJson(rot);
        }
    }
    
    [Serializable]
    public class FKData
    {
        public float[] jointAngles;
        public float[] jointVelocities;
        public float[] jointAccelerations;
        
        public FKData()
        {
            jointAngles = new float[6];
            jointVelocities = new float[6];
            jointAccelerations = new float[6];
        }
    }
    
    [Serializable]
    public class Vector3Json
    {
        public float x, y, z;
        
        public Vector3Json() { }
        
        public Vector3Json(Vector3 v)
        {
            x = v.x;
            y = v.y;
            z = v.z;
        }
        
        public Vector3 ToVector3()
        {
            return new Vector3(x, y, z);
        }
        
        public static implicit operator Vector3(Vector3Json v)
        {
            return v?.ToVector3() ?? Vector3.zero;
        }
    }
    
    [Serializable]
    public class QuaternionJson
    {
        public float x, y, z, w;
        
        public QuaternionJson() 
        {
            w = 1; // Identity quaternion
        }
        
        public QuaternionJson(Quaternion q)
        {
            x = q.x;
            y = q.y;
            z = q.z;
            w = q.w;
        }
        
        public Quaternion ToQuaternion()
        {
            return new Quaternion(x, y, z, w);
        }
        
        public static implicit operator Quaternion(QuaternionJson q)
        {
            return q?.ToQuaternion() ?? Quaternion.identity;
        }
    }
    
    [Serializable]
    public class BezierHandles
    {
        public Vector3Json inTangent;
        public Vector3Json outTangent;
        
        public BezierHandles()
        {
            inTangent = new Vector3Json(Vector3.zero);
            outTangent = new Vector3Json(Vector3.zero);
        }
    }
    
    [Serializable]
    public class MotionStatistics
    {
        public int totalFrames;
        public int keyframeCount;
        public float averageSpeed;
        public float maxVelocity;
        public float maxAcceleration;
        public float pathLength;
        
        public void Calculate(List<MotionKeyframe> keyframes)
        {
            if (keyframes == null || keyframes.Count == 0)
                return;
                
            keyframeCount = keyframes.Count;
            totalFrames = keyframeCount; // Will be updated based on interpolation
            
            // Calculate path length and velocities
            pathLength = 0;
            for (int i = 1; i < keyframes.Count; i++)
            {
                var prev = keyframes[i - 1];
                var curr = keyframes[i];
                
                if (prev.ikData != null && curr.ikData != null)
                {
                    float distance = Vector3.Distance(
                        prev.ikData.position.ToVector3(),
                        curr.ikData.position.ToVector3()
                    );
                    pathLength += distance;
                    
                    float deltaTime = curr.time - prev.time;
                    if (deltaTime > 0)
                    {
                        float velocity = distance / deltaTime;
                        maxVelocity = Mathf.Max(maxVelocity, velocity);
                    }
                }
            }
            
            if (keyframes.Count > 0 && keyframes[keyframes.Count - 1].time > 0)
            {
                averageSpeed = pathLength / keyframes[keyframes.Count - 1].time;
            }
        }
    }
    
    /// <summary>
    /// 프리셋 데이터 구조 (JSON)
    /// </summary>
    [Serializable]
    public class PresetDataJson
    {
        public string presetId;
        public string presetName;
        public string description;
        public string category;
        public string[] tags;
        public string createdDate;
        public string modifiedDate;
        public string createdBy;
        public string modifiedBy;
        public MotionDataJson motionData;
        public PresetThumbnail thumbnail;
        public bool isValidated;
        public ValidationInfo validation;
        
        public PresetDataJson()
        {
            presetId = System.Guid.NewGuid().ToString();
            createdDate = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ssZ");
            modifiedDate = createdDate;
            tags = new string[0];
            validation = new ValidationInfo();
        }
        
        public bool Validate()
        {
            validation = new ValidationInfo();
            validation.isValid = true;
            
            if (string.IsNullOrEmpty(presetName))
            {
                validation.AddError("Preset name is required");
            }
            
            if (motionData == null)
            {
                validation.AddError("Motion data is missing");
            }
            else if (!motionData.Validate())
            {
                validation.AddError("Motion data validation failed");
            }
            
            return validation.isValid;
        }
    }
    
    [Serializable]
    public class ValidationInfo
    {
        public bool isValid;
        public List<string> errors;
        public List<string> warnings;
        public DateTime lastValidated;
        
        public ValidationInfo()
        {
            errors = new List<string>();
            warnings = new List<string>();
        }
        
        public void AddError(string error)
        {
            errors.Add(error);
            isValid = false;
        }
        
        public void AddWarning(string warning)
        {
            warnings.Add(warning);
        }
        
        public void Clear()
        {
            errors.Clear();
            warnings.Clear();
            isValid = true;
            lastValidated = DateTime.Now;
        }
    }
    
    /// <summary>
    /// 프리셋 썸네일 데이터
    /// </summary>
    [Serializable]
    public class PresetThumbnail
    {
        public string encodedImage; // Base64 인코딩된 이미지
        public int width = 256;
        public int height = 256;
    }
}