using System;
using System.Collections.Generic;
using YamlDotNet.Serialization;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Root data structure for YAML motion files
    /// Contains a list of motion definitions
    /// </summary>
    [Serializable]
    public class YamlMotionData
    {
        [YamlMember(Alias = "version")]
        public string Version { get; set; }

        [YamlMember(Alias = "metadata")]
        public Dictionary<string, object> Metadata { get; set; }

        [YamlMember(Alias = "presetId")] // 이 속성을 추가합니다.
        public string PresetId { get; set; }

        [YamlMember(Alias = "motions")]
        public List<MotionDefinition> Motions { get; set; }

        public YamlMotionData()
        {
            Version = "1.0";
            Metadata = new Dictionary<string, object>();
            Motions = new List<MotionDefinition>();
        }

        /// <summary>
        /// Validates the YAML motion data structure
        /// </summary>
        public bool Validate()
        {
            if (Motions == null || Motions.Count == 0)
                return false;

            foreach (var motion in Motions)
            {
                if (!motion.Validate())
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Gets a summary of the motion data
        /// </summary>
        public string GetSummary()
        {
            if (Motions == null || Motions.Count == 0)
                return "No motions defined";

            int totalWaypoints = 0;
            foreach (var motion in Motions)
            {
                if (motion.Waypoints != null)
                    totalWaypoints += motion.Waypoints.Count;
            }

            return $"Motions: {Motions.Count}, Total Waypoints: {totalWaypoints}";
        }
    }
}