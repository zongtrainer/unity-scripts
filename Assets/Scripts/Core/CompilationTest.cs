using UnityEngine;
using Unity.Robotics.ROSTCPConnector.MessageGeneration;
using SmartTeaching.Core;
using SmartTeaching.Communication;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Simple test script to verify compilation
    /// </summary>
    public class CompilationTest : MonoBehaviour
    {
        void Start()
        {
            // Test message creation
            var timeMsg = new TimeMsg(1, 0);
            var headerMsg = new HeaderMsg(timeMsg, "test_frame");
            var stringMsg = new StringMsg("Test message");
            
            // Test trajectory message
            var trajectoryMsg = new JointTrajectoryMsg();
            trajectoryMsg.joint_names = new string[] { "joint1", "joint2" };
            trajectoryMsg.points = new JointTrajectoryPointMsg[]
            {
                new JointTrajectoryPointMsg
                {
                    positions = new double[] { 0.0, 0.0 },
                    velocities = new double[] { 0.0, 0.0 },
                    time_from_start = new DurationMsg(1, 0)
                }
            };
            
            Debug.Log("Compilation test successful!");
        }
    }
}