using UnityEngine;
using System.Collections.Generic;
using YamlDotNet.Serialization;

// PRESET...yaml 파일의 구조에 맞는 C# 클래스들
namespace SmartTeaching.Motion.Yaml.Preset
{
    public class PresetMotionFile
    {
        public string presetId { get; set; }
        public string presetName { get; set; }
        public MotionData motionData { get; set; }
    }

    public class MotionData
    {
        public List<Keyframe> keyframes { get; set; }
        public float totalDuration { get; set; }
    }

    public class Keyframe
    {
        public float time { get; set; }
        public Position tcpPosition { get; set; }
        public Rotation tcpRotation { get; set; }

         public List<float> jointValues { get; set; }
    }

    public class Position
    {
        public float x { get; set; }
        public float y { get; set; }
        public float z { get; set; }

        public Vector3 ToVector3() => new Vector3(x, y, z);
    }

    public class Rotation
    {
        public float x { get; set; }
        public float y { get; set; }
        public float z { get; set; }
        public float w { get; set; }

        public Quaternion ToQuaternion() => new Quaternion(x, y, z, w);
    }
}