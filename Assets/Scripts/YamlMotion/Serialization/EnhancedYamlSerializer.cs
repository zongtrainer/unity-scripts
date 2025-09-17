using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Enhanced YAML serializer for motion data
    /// </summary>
    public static class EnhancedYamlSerializer
    {
        private static ISerializer serializer;
        private static IDeserializer deserializer;

        static EnhancedYamlSerializer()
        {
            // Initialize serializer with custom settings
            serializer = new SerializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .WithIndentedSequences()
                .Build();

            // Initialize deserializer with custom settings
            deserializer = new DeserializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();
        }

        /// <summary>
        /// Serialize EnhancedMotionDefinition to YAML string
        /// </summary>
        public static string SerializeMotion(EnhancedMotionDefinition motion)
        {
            try
            {
                return serializer.Serialize(motion);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to serialize motion: {e.Message}");
                return string.Empty;
            }
        }

        /// <summary>
        /// Deserialize YAML string to EnhancedMotionDefinition
        /// </summary>
        public static EnhancedMotionDefinition DeserializeMotion(string yaml)
        {
            try
            {
                return deserializer.Deserialize<EnhancedMotionDefinition>(yaml);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to deserialize motion: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// Save EnhancedMotionDefinition to file
        /// </summary>
        public static bool SaveToFile(EnhancedMotionDefinition motion, string filePath)
        {
            try
            {
                string yaml = SerializeMotion(motion);
                if (string.IsNullOrEmpty(yaml))
                    return false;

                File.WriteAllText(filePath, yaml);
                Debug.Log($"Motion saved to: {filePath}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to save motion to file: {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// Load EnhancedMotionDefinition from file
        /// </summary>
        public static EnhancedMotionDefinition LoadFromFile(string filePath)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    Debug.LogError($"File not found: {filePath}");
                    return null;
                }

                string yaml = File.ReadAllText(filePath);
                return DeserializeMotion(yaml);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to load motion from file: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// Serialize list of EnhancedWaypoint to YAML string
        /// </summary>
        public static string SerializeWaypoints(List<EnhancedWaypoint> waypoints)
        {
            try
            {
                return serializer.Serialize(waypoints);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to serialize waypoints: {e.Message}");
                return string.Empty;
            }
        }

        /// <summary>
        /// Deserialize YAML string to list of EnhancedWaypoint
        /// </summary>
        public static List<EnhancedWaypoint> DeserializeWaypoints(string yaml)
        {
            try
            {
                return deserializer.Deserialize<List<EnhancedWaypoint>>(yaml);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to deserialize waypoints: {e.Message}");
                return new List<EnhancedWaypoint>();
            }
        }
    }
}