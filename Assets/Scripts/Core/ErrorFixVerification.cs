using UnityEngine;
using Unity.Robotics.ROSTCPConnector.MessageGeneration;
using SmartTeaching.Core;
using SmartTeaching.Communication;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Verification script to test that all compilation errors are fixed
    /// </summary>
    public class ErrorFixVerification : MonoBehaviour
    {
        void Start()
        {
            // Test that message types are correctly resolved
            JointTrajectoryMsg trajectory = new JointTrajectoryMsg();
            trajectory.joint_names = new string[] { "joint1", "joint2", "joint3" };
            
            JointTrajectoryPointMsg point = new JointTrajectoryPointMsg();
            point.positions = new double[] { 0.0, 0.0, 0.0 };
            point.time_from_start = new DurationMsg(1, 0);
            
            trajectory.points = new JointTrajectoryPointMsg[] { point };
            
            // Test that HeaderMsg is available
            HeaderMsg header = new HeaderMsg();
            header.frame_id = "base_link";
            header.stamp = new TimeMsg(1, 0);
            trajectory.header = header;
            
            Debug.Log("✅ All message types are correctly resolved!");
            Debug.Log($"Created trajectory with {trajectory.joint_names.Length} joints");
        }
    }
}