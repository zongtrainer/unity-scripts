using System;
using System.Collections.Generic;
using UnityEngine;
using SmartTeaching.Motion.Yaml;

namespace SmartTeaching.Adapters
{
    /// <summary>
    /// Adapter class to convert between RobotMotion presets and YAML motion data
    /// This class is in SmartTeaching assembly to avoid circular references
    /// </summary>
    public class YamlRobotPresetAdapter : MonoBehaviour
    {
        // Convert from RobotMotion preset to YAML
        public YamlMotionData ConvertRobotPresetToYaml(SmartTeaching.RobotMotion.Presets.MotionPreset robotPreset)
        {
            if (robotPreset == null || robotPreset.motionData == null || robotPreset.motionData.keyframes == null)
                return null;
                
            var yamlData = new YamlMotionData();
            yamlData.Version = "1.0";
            yamlData.Metadata = new Dictionary<string, object>
            {
                ["created_at"] = robotPreset.createdDate.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                ["description"] = robotPreset.description,
                ["robot_type"] = "ur5",
                ["created_by"] = robotPreset.createdBy
            };
            yamlData.Motions = new List<MotionDefinition>();
            
            var motion = new MotionDefinition();
            motion.Name = robotPreset.presetName;
            motion.Parameters = new MotionParameters();
            motion.Parameters.LinearSpeed = 0.5f; // Default values since MotionPreset doesn't have these
            motion.Parameters.AngularSpeed = 1.0f;
            motion.Parameters.Acceleration = 1.2f;
            motion.Parameters.BlendRadius = 0.1f;
            motion.Parameters.MotionType = "linear";
            motion.Parameters.CoordinateFrame = "base";
            motion.Waypoints = new List<Waypoint>();
            
            int waypointId = 1;
            foreach (var keyframe in robotPreset.motionData.keyframes)
            {
                var waypoint = new Waypoint
                {
                    Id = waypointId++,
                    Type = "cartesian"
                };
                
                waypoint.SetPositionFromMeters(keyframe.tcpPosition);
                waypoint.SetRotation(keyframe.tcpRotation);
                waypoint.Speed = keyframe.speed;
                waypoint.BlendRadius = keyframe.type == SmartTeaching.RobotMotion.Presets.KeyframeType.Smooth ? 0.1f : 0.0f;
                
                motion.Waypoints.Add(waypoint);
            }
            
            yamlData.Motions.Add(motion);
            return yamlData;
        }
        
        // Convert from YAML to RobotMotion preset
        public SmartTeaching.RobotMotion.Presets.MotionPreset ConvertYamlToRobotPreset(YamlMotionData yamlData)
        {
            if (yamlData == null || yamlData.Motions == null || yamlData.Motions.Count == 0)
                return null;
            
            var motion = yamlData.Motions[0];
            var robotPreset = new SmartTeaching.RobotMotion.Presets.MotionPreset
            {
                presetId = GeneratePresetId(),
                presetName = motion.Name,
                description = $"Imported from YAML",
                category = SmartTeaching.RobotMotion.Presets.PresetCategory.Custom,
                tags = new string[] { "yaml", "imported" },
                createdDate = DateTime.Now,
                modifiedDate = DateTime.Now,
                createdBy = "YAML Import",
                modifiedBy = "System"
            };
            
            // Create MotionData
            robotPreset.motionData = new SmartTeaching.RobotMotion.Presets.MotionData
            {
                keyframes = new List<SmartTeaching.RobotMotion.Presets.MotionKeyframe>(),
                interpolation = SmartTeaching.RobotMotion.Presets.InterpolationType.Linear,
                statistics = new SmartTeaching.RobotMotion.Presets.MotionStatistics()
            };
            
            float totalDuration = 0f;
            foreach (var waypoint in motion.Waypoints)
            {
                var keyframe = new SmartTeaching.RobotMotion.Presets.MotionKeyframe
                {
                    time = totalDuration,
                    tcpPosition = waypoint.GetPositionInMeters(),
                    tcpRotation = waypoint.GetRotation(),
                    speed = waypoint.Speed > 0 ? waypoint.Speed : motion.Parameters.LinearSpeed,
                    type = waypoint.BlendRadius > 0 ? SmartTeaching.RobotMotion.Presets.KeyframeType.Smooth : SmartTeaching.RobotMotion.Presets.KeyframeType.Linear,
                    jointValues = new float[6] // Default joint values
                };
                
                robotPreset.motionData.keyframes.Add(keyframe);
                totalDuration += 1.0f;
            }
            
            robotPreset.motionData.totalDuration = totalDuration;
            
            // Create metadata
            robotPreset.metadata = new SmartTeaching.RobotMotion.Presets.PresetMetadata
            {
                version = 1,
                robotModel = "UR5",
                recordingFPS = 30f,
                totalFrames = motion.Waypoints.Count,
                keyframeCount = motion.Waypoints.Count
            };
            
            return robotPreset;
        }
        
        private string GeneratePresetId()
        {
            return $"YAML_{DateTime.Now:yyyyMMddHHmmss}_{UnityEngine.Random.Range(1000, 9999)}";
        }
    }
}