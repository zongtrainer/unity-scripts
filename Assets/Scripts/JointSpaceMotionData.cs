using System.Collections.Generic;
using YamlDotNet.Serialization;

// 이 파일 형식에 맞는 C# 클래스들
namespace SmartTeaching.Motion.Yaml.JointSpace
{
    public class JointSpaceRoot
    {
        public List<JointSpaceMotion> motions { get; set; }
    }

    public class JointSpaceMotion
    {
        public string name { get; set; }
        public MotionParameters parameters { get; set; }
        public List<JointSpaceWaypoint> waypoints { get; set; }
    }

    public class MotionParameters
    {
        [YamlMember(Alias = "joint_speed_deg_s")]
        public float joint_speed_deg_s { get; set; }
    }

    public class JointSpaceWaypoint
    {
        public int id { get; set; }
        public List<float> joints { get; set; }
        public float speed { get; set; }
    }
}
