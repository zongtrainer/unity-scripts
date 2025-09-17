using System;
using YamlDotNet.Serialization;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Represents a pose with position and orientation
    /// </summary>
    [Serializable]
    public class PoseData
    {
        [YamlMember(Alias = "position")]
        public PositionData Position { get; set; }
        
        [YamlMember(Alias = "orientation")]
        public OrientationData Orientation { get; set; }

        public PoseData()
        {
            Position = new PositionData();
            Orientation = new OrientationData();
        }

        /// <summary>
        /// Validates the pose data
        /// </summary>
        public bool Validate()
        {
            if (Position == null)
                return false;

            if (Orientation == null)
                return false;

            return Position.Validate() && Orientation.Validate();
        }

        /// <summary>
        /// Creates a copy of the pose data
        /// </summary>
        public PoseData Clone()
        {
            return new PoseData
            {
                Position = this.Position?.Clone(),
                Orientation = this.Orientation?.Clone()
            };
        }

        /// <summary>
        /// Checks if two poses are approximately equal
        /// </summary>
        public bool ApproximatelyEquals(PoseData other, float positionTolerance = 0.1f, float rotationTolerance = 0.1f)
        {
            if (other == null)
                return false;

            return Position.ApproximatelyEquals(other.Position, positionTolerance) &&
                   Orientation.ApproximatelyEquals(other.Orientation, rotationTolerance);
        }

        public override string ToString()
        {
            return $"Pose[Pos: {Position}, Rot: {Orientation}]";
        }
    }
}