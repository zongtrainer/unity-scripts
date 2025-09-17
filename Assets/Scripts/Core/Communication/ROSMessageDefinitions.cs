using System;
using Unity.Robotics.ROSTCPConnector.MessageGeneration;

// Type aliases to make it easier to use the message types
namespace RosMessageTypes.Sensor
{
    // These messages are defined in HandwrittenMessages.cs
    using Unity.Robotics.ROSTCPConnector.MessageGeneration;
}

namespace RosMessageTypes.Geometry  
{
    // Geometry messages are defined in HandwrittenMessages.cs
}

namespace RosMessageTypes.Std
{
    // Standard messages are defined in HandwrittenMessages.cs
}

namespace RosMessageTypes.Trajectory
{
    // Trajectory messages are defined in HandwrittenMessages.cs
    // Creating type aliases for easy access
    using Unity.Robotics.ROSTCPConnector.MessageGeneration;
    
    // Commented out to avoid conflict with HandwrittenMessages.cs
    // public class JointTrajectoryMsg : Unity.Robotics.ROSTCPConnector.MessageGeneration.JointTrajectoryMsg { }
    // public class JointTrajectoryPointMsg : Unity.Robotics.ROSTCPConnector.MessageGeneration.JointTrajectoryPointMsg { }
}