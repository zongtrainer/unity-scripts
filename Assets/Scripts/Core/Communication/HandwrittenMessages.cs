using System;
using Unity.Robotics.ROSTCPConnector.MessageGeneration;

namespace Unity.Robotics.ROSTCPConnector.MessageGeneration
{
    [Serializable]
    public class TimeMsg : Message
    {
        public const string k_RosMessageName = "builtin_interfaces/Time";
        public override string RosMessageName => k_RosMessageName;

        public int sec;
        public uint nanosec;

        public TimeMsg()
        {
            this.sec = 0;
            this.nanosec = 0;
        }

        public TimeMsg(int sec, uint nanosec)
        {
            this.sec = sec;
            this.nanosec = nanosec;
        }

        public override void SerializeTo(MessageSerializer state)
        {
            state.Write(this.sec);
            state.Write(this.nanosec);
        }

        public override string ToString()
        {
            return "Time: " +
                   "\nsec: " + sec.ToString() +
                   "\nnanosec: " + nanosec.ToString();
        }
    }

    [Serializable]
    public class DurationMsg : Message
    {
        public const string k_RosMessageName = "builtin_interfaces/Duration";
        public override string RosMessageName => k_RosMessageName;

        public int sec;
        public uint nanosec;

        public DurationMsg()
        {
            this.sec = 0;
            this.nanosec = 0;
        }

        public DurationMsg(int sec, uint nanosec)
        {
            this.sec = sec;
            this.nanosec = nanosec;
        }

        public override void SerializeTo(MessageSerializer state)
        {
            state.Write(this.sec);
            state.Write(this.nanosec);
        }

        public override string ToString()
        {
            return "Duration: " +
                   "\nsec: " + sec.ToString() +
                   "\nnanosec: " + nanosec.ToString();
        }
    }

    [Serializable]
    public class HeaderMsg : Message
    {
        public const string k_RosMessageName = "std_msgs/Header";
        public override string RosMessageName => k_RosMessageName;

        public TimeMsg stamp;
        public string frame_id;

        public HeaderMsg()
        {
            this.stamp = new TimeMsg();
            this.frame_id = "";
        }

        public HeaderMsg(TimeMsg stamp, string frame_id)
        {
            this.stamp = stamp;
            this.frame_id = frame_id;
        }

        public override void SerializeTo(MessageSerializer state)
        {
            this.stamp.SerializeTo(state);
            state.Write(this.frame_id);
        }

        public override string ToString()
        {
            return "Header: " +
                   "\nstamp: " + stamp.ToString() +
                   "\nframe_id: " + frame_id.ToString();
        }
    }

    // Additional ROS Message Types
    [Serializable]
    public class StringMsg : Message
    {
        public const string k_RosMessageName = "std_msgs/String";
        public override string RosMessageName => k_RosMessageName;
        
        public string data;
        
        public StringMsg()
        {
            this.data = "";
        }
        
        public StringMsg(string data)
        {
            this.data = data;
        }
        
        public override void SerializeTo(MessageSerializer state)
        {
            state.Write(this.data);
        }
        
        public override string ToString()
        {
            return "String: " + data;
        }
    }
    
    [Serializable]
    public class PointFieldMsg : Message
    {
        public const string k_RosMessageName = "sensor_msgs/PointField";
        public override string RosMessageName => k_RosMessageName;
        
        public const byte INT8 = 1;
        public const byte UINT8 = 2;
        public const byte INT16 = 3;
        public const byte UINT16 = 4;
        public const byte INT32 = 5;
        public const byte UINT32 = 6;
        public const byte FLOAT32 = 7;
        public const byte FLOAT64 = 8;
        
        public string name;
        public uint offset;
        public byte datatype;
        public uint count;
        
        public PointFieldMsg()
        {
            this.name = "";
            this.offset = 0;
            this.datatype = 0;
            this.count = 0;
        }
        
        public override void SerializeTo(MessageSerializer state)
        {
            state.Write(this.name);
            state.Write(this.offset);
            state.Write(this.datatype);
            state.Write(this.count);
        }
        
        public override string ToString()
        {
            return "PointField: " + name;
        }
    }
    
    [Serializable]
    public class PointCloud2Msg : Message
    {
        public const string k_RosMessageName = "sensor_msgs/PointCloud2";
        public override string RosMessageName => k_RosMessageName;
        
        public HeaderMsg header;
        public uint height;
        public uint width;
        public PointFieldMsg[] fields;
        public bool is_bigendian;
        public uint point_step;
        public uint row_step;
        public byte[] data;
        public bool is_dense;
        
        public PointCloud2Msg()
        {
            this.header = new HeaderMsg();
            this.height = 0;
            this.width = 0;
            this.fields = new PointFieldMsg[0];
            this.is_bigendian = false;
            this.point_step = 0;
            this.row_step = 0;
            this.data = new byte[0];
            this.is_dense = false;
        }
        
        public override void SerializeTo(MessageSerializer state)
        {
            this.header.SerializeTo(state);
            state.Write(this.height);
            state.Write(this.width);
            // For arrays of messages, write the length first, then each message
            state.Write(this.fields.Length);
            for (int i = 0; i < this.fields.Length; i++)
            {
                this.fields[i].SerializeTo(state);
            }
            state.Write(this.is_bigendian);
            state.Write(this.point_step);
            state.Write(this.row_step);
            state.Write(this.data);
            state.Write(this.is_dense);
        }
        
        public override string ToString()
        {
            return "PointCloud2: " + width + "x" + height;
        }
    }
    
    [Serializable]
    public class ImageMsg : Message
    {
        public const string k_RosMessageName = "sensor_msgs/Image";
        public override string RosMessageName => k_RosMessageName;
        
        public HeaderMsg header;
        public uint height;
        public uint width;
        public string encoding;
        public byte is_bigendian;
        public uint step;
        public byte[] data;
        
        public ImageMsg()
        {
            this.header = new HeaderMsg();
            this.height = 0;
            this.width = 0;
            this.encoding = "";
            this.is_bigendian = 0;
            this.step = 0;
            this.data = new byte[0];
        }
        
        public override void SerializeTo(MessageSerializer state)
        {
            this.header.SerializeTo(state);
            state.Write(this.height);
            state.Write(this.width);
            state.Write(this.encoding);
            state.Write(this.is_bigendian);
            state.Write(this.step);
            state.Write(this.data);
        }
        
        public override string ToString()
        {
            return "Image: " + width + "x" + height + " (" + encoding + ")";
        }
    }
    
    [Serializable]
    // Renamed to avoid conflict with RosMessageTypes.Sensor.CompressedImageMsg
    public class CustomCompressedImageMsg : Message
    {
        public const string k_RosMessageName = "sensor_msgs/CompressedImage";
        public override string RosMessageName => k_RosMessageName;
        
        public HeaderMsg header;
        public string format;
        public byte[] data;
        
        public CustomCompressedImageMsg()
        {
            this.header = new HeaderMsg();
            this.format = "";
            this.data = new byte[0];
        }
        
        public override void SerializeTo(MessageSerializer state)
        {
            this.header.SerializeTo(state);
            state.Write(this.format);
            state.Write(this.data);
        }
        
        public override string ToString()
        {
            return "CompressedImage: " + format;
        }
    }
    
    [Serializable]
    public class JointTrajectoryPointMsg : Message
    {
        public const string k_RosMessageName = "trajectory_msgs/JointTrajectoryPoint";
        public override string RosMessageName => k_RosMessageName;
        
        public double[] positions;
        public double[] velocities;
        public double[] accelerations;
        public double[] effort;
        public DurationMsg time_from_start;
        
        public JointTrajectoryPointMsg()
        {
            this.positions = new double[0];
            this.velocities = new double[0];
            this.accelerations = new double[0];
            this.effort = new double[0];
            this.time_from_start = new DurationMsg();
        }
        
        public override void SerializeTo(MessageSerializer state)
        {
            state.Write(this.positions);
            state.Write(this.velocities);
            state.Write(this.accelerations);
            state.Write(this.effort);
            this.time_from_start.SerializeTo(state);
        }
        
        public override string ToString()
        {
            return "JointTrajectoryPoint: " + positions.Length + " joints";
        }
    }
    
    [Serializable]
    public class JointTrajectoryMsg : Message
    {
        public const string k_RosMessageName = "trajectory_msgs/JointTrajectory";
        public override string RosMessageName => k_RosMessageName;
        
        public HeaderMsg header;
        public string[] joint_names;
        public JointTrajectoryPointMsg[] points;
        
        public JointTrajectoryMsg()
        {
            this.header = new HeaderMsg();
            this.joint_names = new string[0];
            this.points = new JointTrajectoryPointMsg[0];
        }
        
        public override void SerializeTo(MessageSerializer state)
        {
            this.header.SerializeTo(state);
            state.Write(this.joint_names);
            // For arrays of messages, write the length first, then each message
            state.Write(this.points.Length);
            for (int i = 0; i < this.points.Length; i++)
            {
                this.points[i].SerializeTo(state);
            }
        }
        
        public override string ToString()
        {
            return "JointTrajectory: " + joint_names.Length + " joints, " + points.Length + " points";
        }
    }
    
    [Serializable]
    public class JointStateMsg : Message
    {
        public const string k_RosMessageName = "sensor_msgs/JointState";
        public override string RosMessageName => k_RosMessageName;
        
        public HeaderMsg header;
        public string[] name;
        public double[] position;
        public double[] velocity;
        public double[] effort;
        
        public JointStateMsg()
        {
            this.header = new HeaderMsg();
            this.name = new string[0];
            this.position = new double[0];
            this.velocity = new double[0];
            this.effort = new double[0];
        }
        
        public override void SerializeTo(MessageSerializer state)
        {
            this.header.SerializeTo(state);
            state.Write(this.name);
            state.Write(this.position);
            state.Write(this.velocity);
            state.Write(this.effort);
        }
        
        public override string ToString()
        {
            return "JointState: " + name.Length + " joints";
        }
    }
}

// Additional namespaces for ROS message types
namespace RosMessageTypes.Geometry
{
    using Unity.Robotics.ROSTCPConnector.MessageGeneration;
    
    [Serializable]
    public class Vector3Msg : Message
    {
        public const string k_RosMessageName = "geometry_msgs/Vector3";
        public override string RosMessageName => k_RosMessageName;
        
        public double x;
        public double y;
        public double z;
        
        public Vector3Msg()
        {
            this.x = 0;
            this.y = 0;
            this.z = 0;
        }
        
        public override void SerializeTo(MessageSerializer state)
        {
            state.Write(this.x);
            state.Write(this.y);
            state.Write(this.z);
        }
    }
    
    [Serializable]
    // Renamed to avoid conflict with RosMessageTypes.Geometry.QuaternionMsg
    public class CustomQuaternionMsg : Message
    {
        public const string k_RosMessageName = "geometry_msgs/Quaternion";
        public override string RosMessageName => k_RosMessageName;
        
        public double x;
        public double y;
        public double z;
        public double w;
        
        public CustomQuaternionMsg()
        {
            this.x = 0;
            this.y = 0;
            this.z = 0;
            this.w = 1;
        }
        
        public override void SerializeTo(MessageSerializer state)
        {
            state.Write(this.x);
            state.Write(this.y);
            state.Write(this.z);
            state.Write(this.w);
        }
    }
    
    [Serializable]
    // Renamed to avoid conflict with RosMessageTypes.Geometry.PointMsg
    public class CustomPointMsg : Message
    {
        public const string k_RosMessageName = "geometry_msgs/Point";
        public override string RosMessageName => k_RosMessageName;
        
        public double x;
        public double y;
        public double z;
        
        public CustomPointMsg()
        {
            this.x = 0;
            this.y = 0;
            this.z = 0;
        }
        
        public override void SerializeTo(MessageSerializer state)
        {
            state.Write(this.x);
            state.Write(this.y);
            state.Write(this.z);
        }
    }
    
    [Serializable]
    // Renamed to avoid conflict with RosMessageTypes.Geometry.PoseMsg
    public class CustomPoseMsg : Message
    {
        public const string k_RosMessageName = "geometry_msgs/Pose";
        public override string RosMessageName => k_RosMessageName;
        
        public CustomPointMsg position;
        public CustomQuaternionMsg orientation;
        
        public CustomPoseMsg()
        {
            this.position = new CustomPointMsg();
            this.orientation = new CustomQuaternionMsg();
        }
        
        public override void SerializeTo(MessageSerializer state)
        {
            this.position.SerializeTo(state);
            this.orientation.SerializeTo(state);
        }
    }
    
    [Serializable]
    // Renamed to avoid conflict with RosMessageTypes.Geometry.PoseStampedMsg
    public class CustomPoseStampedMsg : Message
    {
        public const string k_RosMessageName = "geometry_msgs/PoseStamped";
        public override string RosMessageName => k_RosMessageName;
        
        public HeaderMsg header;
        public CustomPoseMsg pose;
        
        public CustomPoseStampedMsg()
        {
            this.header = new HeaderMsg();
            this.pose = new CustomPoseMsg();
        }
        
        public override void SerializeTo(MessageSerializer state)
        {
            this.header.SerializeTo(state);
            this.pose.SerializeTo(state);
        }
    }
}

namespace RosMessageTypes.BuiltinInterfaces
{
    using Unity.Robotics.ROSTCPConnector.MessageGeneration;
    
    // Type aliases - commented out to avoid conflicts with the custom implementations above
    // public class TimeMsg : Unity.Robotics.ROSTCPConnector.MessageGeneration.TimeMsg { }
    // public class DurationMsg : Unity.Robotics.ROSTCPConnector.MessageGeneration.DurationMsg { }
}

namespace RosMessageTypes.Sensor
{
    using Unity.Robotics.ROSTCPConnector.MessageGeneration;
    
    // Type aliases - commented out to avoid conflicts  
    // public class JointStateMsg : Unity.Robotics.ROSTCPConnector.MessageGeneration.JointStateMsg { }
}