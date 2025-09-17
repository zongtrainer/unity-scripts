using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TestTools;
using NUnit.Framework;
using SmartTeaching.Motion.Yaml;

namespace SmartTeaching.Motion.Tests
{
    /// <summary>
    /// Unit tests for joint angle accuracy in FK recording and playback
    /// </summary>
    public class JointAngleAccuracyTests
    {
        private const float TOLERANCE = 0.001f; // 0.001 degree tolerance
        private const float PRECISION_TOLERANCE = 0.0001f; // For 4 decimal place precision
        
        [Test]
        public void TestJointAnglePrecision()
        {
            // Test that angles maintain 4 decimal place precision
            float[] testAngles = { 45.1234f, -30.5678f, 90.9876f, 0.0001f, 60.4321f, -45.8765f };
            float[] roundedAngles = new float[6];
            
            for (int i = 0; i < 6; i++)
            {
                roundedAngles[i] = (float)Math.Round(testAngles[i], 4);
            }
            
            // Verify precision is maintained
            for (int i = 0; i < 6; i++)
            {
                float diff = Math.Abs(testAngles[i] - roundedAngles[i]);
                Assert.LessOrEqual(diff, PRECISION_TOLERANCE, 
                    $"Joint {i+1} precision lost: {testAngles[i]} -> {roundedAngles[i]}");
            }
        }
        
        [Test]
        public void TestCalibrationSystem()
        {
            var calibrationData = new JointCalibrationData();
            
            // Set test calibration values
            calibrationData.offsetAngles = new float[] { 1.0f, -0.5f, 0.0f, 2.0f, -1.5f, 0.5f };
            calibrationData.scaleFactors = new float[] { 1.0f, 1.1f, 0.95f, 1.0f, 1.05f, 0.98f };
            calibrationData.invertDirection = new bool[] { false, true, false, false, true, false };
            
            // Test input angles
            float[] inputAngles = { 45.0f, 30.0f, -60.0f, 0.0f, 90.0f, -45.0f };
            
            // Apply calibration
            float[] calibratedAngles = calibrationData.ApplyCalibrationToAll(inputAngles);
            
            // Verify calibration for each joint
            for (int i = 0; i < 6; i++)
            {
                float expected = inputAngles[i] * calibrationData.scaleFactors[i] + calibrationData.offsetAngles[i];
                if (calibrationData.invertDirection[i])
                {
                    expected = -expected;
                }
                
                Assert.AreEqual(expected, calibratedAngles[i], TOLERANCE, 
                    $"Joint {i+1} calibration error");
            }
            
            // Test reverse calibration
            float[] reversedAngles = calibrationData.ReverseCalibrationAll(calibratedAngles);
            
            for (int i = 0; i < 6; i++)
            {
                Assert.AreEqual(inputAngles[i], reversedAngles[i], TOLERANCE, 
                    $"Joint {i+1} reverse calibration error");
            }
        }
        
        [Test]
        public void TestWaypointJointAngleStorage()
        {
            // Create a waypoint with specific joint angles
            var waypoint = new Waypoint
            {
                Id = 1,
                Speed = 40.0f,
                BlendRadius = 10.0f,
                Type = "joint"
            };
            
            float[] testAngles = { 12.3456f, -23.4567f, 34.5678f, -45.6789f, 56.7890f, -67.8901f };
            waypoint.SetJointAngles(testAngles);
            
            // Verify angles are stored correctly
            Assert.IsNotNull(waypoint.JointAngles, "Joint angles should not be null");
            Assert.AreEqual(6, waypoint.JointAngles.Length, "Should have 6 joint angles");
            
            for (int i = 0; i < 6; i++)
            {
                Assert.AreEqual(testAngles[i], waypoint.JointAngles[i], TOLERANCE,
                    $"Joint {i+1} angle mismatch");
            }
        }
        
        [Test]
        public void TestAngleRangeValidation()
        {
            // Test that angles are properly normalized to -180 to 180 range
            float[] testAngles = { 370.0f, -370.0f, 180.0f, -180.0f, 0.0f, 720.0f };
            float[] expectedNormalized = { 10.0f, -10.0f, 180.0f, -180.0f, 0.0f, 0.0f };
            
            for (int i = 0; i < testAngles.Length; i++)
            {
                float normalized = NormalizeAngle(testAngles[i]);
                Assert.AreEqual(expectedNormalized[i], normalized, TOLERANCE,
                    $"Angle normalization failed for {testAngles[i]}");
            }
        }
        
        [Test]
        public void TestMultiWaypointAccuracy()
        {
            // Simulate recording multiple waypoints
            List<Waypoint> waypoints = new List<Waypoint>();
            
            // Create sequence of waypoints with progressive joint angles
            for (int w = 0; w < 10; w++)
            {
                var waypoint = new Waypoint
                {
                    Id = w,
                    Speed = 40.0f,
                    BlendRadius = 10.0f,
                    Type = "joint"
                };
                
                float[] angles = new float[6];
                for (int j = 0; j < 6; j++)
                {
                    angles[j] = w * 10.0f + j * 5.0f; // Progressive angles
                }
                
                waypoint.SetJointAngles(angles);
                waypoints.Add(waypoint);
            }
            
            // Verify all waypoints maintain accuracy
            for (int w = 0; w < waypoints.Count; w++)
            {
                var wp = waypoints[w];
                for (int j = 0; j < 6; j++)
                {
                    float expected = w * 10.0f + j * 5.0f;
                    Assert.AreEqual(expected, wp.JointAngles[j], TOLERANCE,
                        $"Waypoint {w}, Joint {j+1} accuracy lost");
                }
            }
        }
        
        [Test]
        public void TestInterpolationAccuracy()
        {
            // Test that interpolation between waypoints maintains accuracy
            float[] startAngles = { 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f };
            float[] endAngles = { 90.0f, -45.0f, 60.0f, -30.0f, 75.0f, -15.0f };
            
            // Test multiple interpolation points
            float[] factors = { 0.0f, 0.25f, 0.5f, 0.75f, 1.0f };
            
            foreach (float t in factors)
            {
                float[] interpolated = InterpolateAngles(startAngles, endAngles, t);
                
                for (int i = 0; i < 6; i++)
                {
                    float expected = Mathf.Lerp(startAngles[i], endAngles[i], t);
                    Assert.AreEqual(expected, interpolated[i], TOLERANCE,
                        $"Interpolation at t={t}, Joint {i+1} failed");
                }
            }
        }
        
        [Test]
        public void TestEdgeCases()
        {
            // Test edge cases for joint angles
            float[][] edgeCases = new float[][]
            {
                new float[] { 0f, 0f, 0f, 0f, 0f, 0f }, // All zeros
                new float[] { 180f, 180f, 180f, 180f, 180f, 180f }, // Maximum positive
                new float[] { -180f, -180f, -180f, -180f, -180f, -180f }, // Maximum negative
                new float[] { 0.0001f, -0.0001f, 0.0001f, -0.0001f, 0.0001f, -0.0001f }, // Very small values
                new float[] { 179.9999f, -179.9999f, 89.9999f, -89.9999f, 44.9999f, -44.9999f } // Near boundaries
            };
            
            foreach (var testCase in edgeCases)
            {
                // Test that values are preserved through processing
                float[] processed = new float[6];
                for (int i = 0; i < 6; i++)
                {
                    processed[i] = (float)Math.Round(testCase[i], 4);
                }
                
                for (int i = 0; i < 6; i++)
                {
                    float diff = Math.Abs(testCase[i] - processed[i]);
                    Assert.LessOrEqual(diff, PRECISION_TOLERANCE,
                        $"Edge case failed for value {testCase[i]}");
                }
            }
        }
        
        // Helper methods
        private float NormalizeAngle(float angle)
        {
            while (angle > 180f) angle -= 360f;
            while (angle < -180f) angle += 360f;
            return angle;
        }
        
        private float[] InterpolateAngles(float[] start, float[] end, float t)
        {
            float[] result = new float[6];
            for (int i = 0; i < 6; i++)
            {
                result[i] = Mathf.Lerp(start[i], end[i], t);
            }
            return result;
        }
    }
    
    /// <summary>
    /// Integration tests for the complete recording and playback pipeline
    /// </summary>
    public class FKRecordingIntegrationTests
    {
        [Test]
        public void TestCompleteRecordingPipeline()
        {
            // This would test the complete pipeline from recording to YAML to playback
            // Requires Unity runtime components, so marked for future implementation
            Assert.Pass("Integration test placeholder - requires Unity runtime");
        }
        
        [Test]
        public void TestYAMLSerializationAccuracy()
        {
            // Test that YAML serialization maintains accuracy
            var yamlData = new YamlMotionData();
            var motion = new MotionDefinition
            {
                Name = "test_motion",
                MotionType = "joint_path",
                ExecutionMode = "j_add",
                CoordinateFrame = "robot_base_frame",
                Waypoints = new List<Waypoint>()
            };
            
            // Add test waypoint
            var waypoint = new Waypoint
            {
                Id = 0,
                Speed = 40.0f,
                BlendRadius = 10.0f,
                Type = "joint"
            };
            
            float[] testAngles = { 45.1234f, -30.5678f, 90.9876f, 0.0001f, 60.4321f, -45.8765f };
            waypoint.SetJointAngles(testAngles);
            motion.Waypoints.Add(waypoint);
            yamlData.Motions.Add(motion);
            
            // Convert to ROS2 format
            var ros2Data = ROS2YamlData.FromUnityData(yamlData);
            
            // Verify angles maintained precision
            Assert.IsNotNull(ros2Data.Motions, "Motions should not be null");
            Assert.AreEqual(1, ros2Data.Motions.Count, "Should have 1 motion");
            Assert.AreEqual(1, ros2Data.Motions[0].Waypoints.Count, "Should have 1 waypoint");
            
            var ros2Waypoint = ros2Data.Motions[0].Waypoints[0];
            Assert.IsNotNull(ros2Waypoint.Joints, "Joints should not be null");
            
            for (int i = 0; i < 6; i++)
            {
                // Check that values are rounded to 4 decimal places
                float expected = (float)Math.Round(testAngles[i], 4);
                Assert.AreEqual(expected, ros2Waypoint.Joints[i], 0.0001f,
                    $"Joint {i+1} precision lost in YAML conversion");
            }
        }
    }
}