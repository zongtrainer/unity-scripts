using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
using SmartTeaching.Motion.Yaml;

namespace SmartTeaching.Editor
{
    /// <summary>
    /// Editor menu for testing ROS2-compatible YAML generation
    /// </summary>
    public static class ROS2YamlTestMenu
    {
        [MenuItem("SmartTeaching/Test ROS2 YAML Generation")]
        public static async void TestROS2YamlGeneration()
        {
            Debug.Log("===== ROS2 YAML Generation Test =====");
            
            // Create test data matching the working YAML structure
            var yamlData = new YamlMotionData();
            
            var motion = new MotionDefinition
            {
                Name = "smooth_path",
                MotionType = "pb_add_path",
                ExecutionMode = "pb_add",
                CoordinateFrame = "robot_base_frame",
                Parameters = new MotionParameters
                {
                    ApproachDistanceMm = 120.0f,
                    MotionHeightMm = 120.0f,
                    PathWidthMm = 80.0f,
                    PathDepthMm = 60.0f,
                    LinearSpeedMmS = 40.0f,
                    AccelerationMmS2 = 80.0f,
                    BlendOption = "RADIUS",
                    BlendType = "INTENDED"
                },
                Waypoints = new List<Waypoint>
                {
                    // WP0
                    new Waypoint
                    {
                        Id = 0,
                        Type = "cartesian",
                        Pose = new PoseData
                        {
                            Position = new PositionData(726.66f, 537.79f, 650.0f),
                            Orientation = new OrientationData(-85.53f, -16.98f, -49.42f)
                        },
                        Speed = 40.0f,
                        BlendRadius = 40.0f
                    },
                    // WP1 (deceleration point)
                    new Waypoint
                    {
                        Id = 1,
                        Type = "cartesian",
                        Pose = new PoseData
                        {
                            Position = new PositionData(704.00f, 484.00f, 650.0f),
                            Orientation = new OrientationData(-85.53f, -16.98f, -49.42f)
                        },
                        Speed = 15.0f,
                        BlendRadius = 10.0f
                    },
                    // WP2 (final stop)
                    new Waypoint
                    {
                        Id = 2,
                        Type = "cartesian",
                        Pose = new PoseData
                        {
                            Position = new PositionData(700.00f, 480.00f, 650.0f),
                            Orientation = new OrientationData(-85.53f, -16.98f, -49.42f)
                        },
                        Speed = 10.0f,
                        BlendRadius = 0.0f
                    }
                }
            };
            
            yamlData.Motions.Add(motion);
            
            Debug.Log($"[ROS2Test] Created test motion with {motion.Waypoints.Count} waypoints");
            
            // Create serializer
            var serializer = new YamlMotionSerializer();
            
            // Test both Unity and ROS2 formats
            Debug.Log("[ROS2Test] Testing Unity format serialization...");
            string unityYaml = serializer.SerializeToYaml(yamlData);
            
            Debug.Log("[ROS2Test] Testing ROS2 format serialization...");
            string ros2Yaml = serializer.SerializeToROS2Yaml(yamlData);
            
            if (!string.IsNullOrEmpty(ros2Yaml))
            {
                Debug.Log("[ROS2Test] ✅ ROS2 YAML generated successfully!");
                
                // Show first part of generated YAML
                Debug.Log("[ROS2Test] ROS2 YAML Preview:");
                Debug.Log("=== ROS2 Format ===");
                Debug.Log(ros2Yaml);
                
                // Save to file for inspection
                string directory = Path.Combine(Application.dataPath, "yamlmotion", "exported");
                if (!Directory.Exists(directory))
                    Directory.CreateDirectory(directory);
                    
                string fileName = $"ros2_test_{System.DateTime.Now:yyyyMMdd_HHmmss}.yaml";
                string path = Path.Combine(directory, fileName);
                
                await File.WriteAllTextAsync(path, ros2Yaml);
                
                Debug.Log($"[ROS2Test] ✅ Saved to: {path}");
                
                // Also show Unity format for comparison
                if (!string.IsNullOrEmpty(unityYaml))
                {
                    Debug.Log("=== Unity Format (for comparison) ===");
                    Debug.Log(unityYaml.Substring(0, Mathf.Min(unityYaml.Length, 500)));
                }
                
                AssetDatabase.Refresh();
                
                Debug.Log("[ROS2Test] ✅ Test completed successfully!");
                Debug.Log("[ROS2Test] Check the Assets/yamlmotion/exported folder for the generated file");
            }
            else
            {
                Debug.LogError("[ROS2Test] ❌ Failed to generate ROS2 YAML");
            }
            
            Debug.Log("===== Test Completed =====");
        }
    }
}