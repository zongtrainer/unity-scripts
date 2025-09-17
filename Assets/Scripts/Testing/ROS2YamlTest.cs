using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using SmartTeaching.Motion.Yaml;

namespace SmartTeaching.Testing
{
    /// <summary>
    /// Test script to verify ROS2-compatible YAML generation
    /// </summary>
    public class ROS2YamlTest : MonoBehaviour
    {
        void Start()
        {
            Debug.Log("===== ROS2 YAML Test Started =====");
            TestROS2YamlGeneration();
        }
        
        async void TestROS2YamlGeneration()
        {
            Debug.Log("[ROS2Test] Creating test motion data...");
            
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
            
            Debug.Log("[ROS2Test] Motion data created with " + motion.Waypoints.Count + " waypoints");
            
            // Test ROS2-compatible serialization
            var yamlManager = YamlMotionManager.Instance;
            if (yamlManager != null && yamlManager.serializer != null)
            {
                Debug.Log("[ROS2Test] Testing ROS2 YAML serialization...");
                
                // Generate ROS2-compatible YAML
                string ros2Yaml = yamlManager.serializer.SerializeToROS2Yaml(yamlData);
                
                if (!string.IsNullOrEmpty(ros2Yaml))
                {
                    Debug.Log("[ROS2Test] ROS2 YAML generated successfully!");
                    Debug.Log("[ROS2Test] YAML Preview (first 500 chars):");
                    Debug.Log(ros2Yaml.Substring(0, Mathf.Min(ros2Yaml.Length, 500)));
                    
                    // Save test file
                    string testFileName = $"ros2_test_{System.DateTime.Now:yyyyMMdd_HHmmss}";
                    bool saved = await yamlManager.SaveMotionToYaml(yamlData, testFileName, SaveContext.Exported);
                    
                    if (saved)
                    {
                        Debug.Log($"[ROS2Test] ✅ Test file saved: {testFileName}.yaml");
                        Debug.Log("[ROS2Test] Check the exported folder for the generated YAML file");
                    }
                    else
                    {
                        Debug.LogError("[ROS2Test] ❌ Failed to save test file");
                    }
                }
                else
                {
                    Debug.LogError("[ROS2Test] ❌ Failed to generate ROS2 YAML");
                }
            }
            else
            {
                Debug.LogError("[ROS2Test] ❌ YamlMotionManager or serializer not found");
            }
            
            Debug.Log("===== ROS2 YAML Test Completed =====");
        }
    }
}