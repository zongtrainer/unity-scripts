using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmartTeaching.Motion.Yaml
{
    public class YamlPresetAdapter : MonoBehaviour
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
                    type = waypoint.BlendRadius > 0 ? 
                        SmartTeaching.RobotMotion.Presets.KeyframeType.Smooth : 
                        SmartTeaching.RobotMotion.Presets.KeyframeType.Linear,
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
        
        // Legacy methods for internal YAML preset types
        public MotionPreset ConvertYamlToPreset(YamlMotionData yamlData)
        {
            if (yamlData == null || yamlData.Motions == null || yamlData.Motions.Count == 0)
                return null;
            
            var motion = yamlData.Motions[0];
            var preset = new MotionPreset
            {
                presetId = GeneratePresetId(),
                presetName = motion.Name,
                description = $"Imported from YAML: {motion.MotionType}",
                category = PresetCategory.Custom,
                tags = new string[] { "yaml", "imported" },
                createdDate = DateTime.Now,
                modifiedDate = DateTime.Now,
                createdBy = "YAML Import",
                modifiedBy = "System"
            };
            
            var keyframes = new List<MotionKeyframe>();
            float totalDuration = 0f;
            
            foreach (var waypoint in motion.Waypoints)
            {
                var keyframe = new MotionKeyframe
                {
                    time = totalDuration,
                    tcpPosition = waypoint.GetPositionInMeters(),
                    tcpRotation = waypoint.GetRotation(),
                    speed = waypoint.Speed / 1000f,
                    type = waypoint.BlendRadius > 0 ? KeyframeType.Smooth : KeyframeType.Sharp,
                    jointValues = new float[6]
                };
                
                keyframes.Add(keyframe);
                totalDuration += 0.1f; // Fixed time increment
            }
            
            preset.motionData = new MotionData
            {
                keyframes = keyframes,
                totalDuration = totalDuration,
                interpolation = InterpolationType.Cubic,
                statistics = new MotionStatistics()
            };
            
            preset.metadata = new PresetMetadata
            {
                version = 1,
                robotModel = "RB10-1300e",
                recordingFPS = 60f,
                totalFrames = keyframes.Count,
                keyframeCount = keyframes.Count,
                compressionRatio = 1.0f,
                customData = new Dictionary<string, object>()
            };
            
            preset.isValidated = true;
            preset.validation = new ValidationResult
            {
                isValid = true,
                errors = new List<ValidationError>(),
                warnings = new List<ValidationWarning>(),
                validatedAt = DateTime.Now
            };
            
            return preset;
        }
        
        public YamlMotionData ConvertPresetToYaml(MotionPreset preset)
        {
            if (preset == null || preset.motionData == null)
                return null;
            
            var yamlData = new YamlMotionData
            {
                Version = "1.0",
                Metadata = new Dictionary<string, object>
                {
                    ["created_at"] = preset.createdDate.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                    ["description"] = preset.description,
                    ["robot_type"] = "ur5",
                    ["created_by"] = preset.createdBy
                },
                Motions = new List<MotionDefinition>()
            };
            
            var motion = new MotionDefinition
            {
                Name = preset.presetName,
                MotionType = "pb_add_path",
                ExecutionMode = "pb_add",
                CoordinateFrame = "robot_base_frame",
                Parameters = new MotionParameters
                {
                    LinearSpeed = 0.5f,
                    AngularSpeed = 1.0f,
                    Acceleration = 1.2f,
                    BlendRadius = 0.1f,
                    MotionType = "linear"
                },
                Waypoints = new List<Waypoint>()
            };
            
            int waypointId = 0;
            foreach (var keyframe in preset.motionData.keyframes)
            {
                var waypoint = new Waypoint
                {
                    Id = waypointId++,
                    Type = "cartesian"
                };
                
                waypoint.SetPositionFromMeters(keyframe.tcpPosition);
                waypoint.SetRotation(keyframe.tcpRotation);
                waypoint.Speed = keyframe.speed * 1000f;
                waypoint.BlendRadius = keyframe.type == KeyframeType.Smooth ? 10.0f : 0.0f;
                
                motion.Waypoints.Add(waypoint);
            }
            
            yamlData.Motions.Add(motion);
            return yamlData;
        }
        
        private string GeneratePresetId()
        {
            return $"YAML_{DateTime.Now:yyyyMMddHHmmss}_{UnityEngine.Random.Range(1000, 9999)}";
        }
    }
}