# RB10-1300E Robot Initial Pose Configuration

## Overview
This system provides automatic initial pose configuration for the RB10-1300E robot in Unity, setting specific joint angles on startup.

## Default Initial Pose Configuration
- **Joint 1 (Base)**: 45 degrees
- **Joint 2 (Shoulder)**: 0 degrees  
- **Joint 3 (Elbow)**: 90 degrees
- **Joint 4 (Wrist1)**: 0 degrees
- **Joint 5 (Wrist2)**: 90 degrees
- **Joint 6 (Wrist3)**: 0 degrees

## Components

### 1. RB10InitialPoseController
Main controller for setting robot joint positions.

**Location**: `Assets/Scripts/Robot/RB10InitialPoseController.cs`

**Features**:
- Automatic pose application on Start
- Smooth transition option with customizable duration
- Joint stiffness and damping configuration
- Real-time joint status display
- Custom pose application methods

**Inspector Settings**:
- `Set On Start`: Enable automatic pose application
- `Smooth Transition`: Enable smooth movement to target pose
- `Transition Duration`: Time for smooth transition (seconds)
- `Joint Stiffness`: Motor stiffness (default: 10000)
- `Joint Damping`: Motor damping (default: 100)
- `Debug Mode`: Show debug information

### 2. RobotPhysicsController Integration
The RobotPhysicsController has been updated to automatically apply the initial pose after physics configuration.

**Key Changes**:
- `lockJoints` set to `false` to allow joint movement
- `addFixedJoint` set to `false` to enable articulation
- Automatic pose application after physics stabilization

### 3. TestRB10InitialPose
Test utility for verifying pose functionality.

**Location**: `Assets/Scripts/Robot/TestRB10InitialPose.cs`

**Keyboard Controls**:
- **P**: Apply initial pose (45°, 0°, 90°, 0°, 90°, 0°)
- **R**: Reset to zero pose (all joints to 0°)
- **C**: Apply custom test pose

## Usage Instructions

### Method 1: Automatic Setup (Recommended)
1. The system automatically finds the rb10_1300e robot object
2. RobotPhysicsController adds the RB10InitialPoseController component
3. Initial pose is applied after physics stabilization (0.5 seconds)

### Method 2: Manual Setup
1. Add `RB10InitialPoseController` component to your rb10_1300e GameObject
2. Configure desired joint angles in the Inspector
3. Enable "Set On Start" for automatic application
4. Or call `InitializeRobotPose()` manually from your scripts

### Method 3: Runtime Control
```csharp
// Get reference to the controller
var poseController = robot.GetComponent<RB10InitialPoseController>();

// Apply default initial pose
poseController.ResetToDefaultPose();

// Set custom angles (in degrees)
float[] customAngles = { 45f, 0f, 90f, 0f, 90f, 0f };
poseController.SetCustomJointAngles(customAngles);

// Get current joint angles
float[] currentAngles = poseController.GetCurrentJointAngles();
```

## Troubleshooting

### Robot Falls or Doesn't Maintain Pose
1. Check that ArticulationBody components are properly configured
2. Ensure gravity is disabled (`useGravity = false`)
3. Verify joint stiffness is sufficient (default: 10000)
4. Check that root ArticulationBody is set to `immovable = true`

### Joints Don't Move
1. Verify `lockJoints` is set to `false` in RobotPhysicsController
2. Check joint type is not FixedJoint (should be RevoluteJoint)
3. Ensure joint drive settings are properly configured
4. Check joint force limits are sufficient

### Pose Not Applied on Start
1. Verify "Set On Start" is enabled in RB10InitialPoseController
2. Check that robot object name matches ("rb10_1300e")
3. Look for error messages in Console
4. Ensure physics has time to stabilize (0.5 second delay)

## Joint Mapping

| Joint Index | Joint Name | Robot Part | Default Angle |
|------------|------------|------------|---------------|
| 0 | joint1 | Base | 45° |
| 1 | joint2 | Shoulder | 0° |
| 2 | joint3 | Elbow | 90° |
| 3 | joint4 | Wrist1 | 0° |
| 4 | joint5 | Wrist2 | 90° |
| 5 | joint6 | Wrist3 | 0° |

## API Reference

### RB10InitialPoseController

#### Properties
- `float[] targetJointAngles`: Target angles for each joint
- `bool isInitialized`: Whether pose has been initialized

#### Methods
- `InitializeRobotPose()`: Apply the configured initial pose
- `SetCustomJointAngles(float[] angles)`: Set custom joint angles
- `ResetToDefaultPose()`: Reset to default initial pose
- `ResetToZeroPose()`: Set all joints to 0 degrees
- `GetCurrentJointAngles()`: Get current joint positions

#### Events
- Currently no events, but can be extended with:
  - OnPoseInitialized
  - OnPoseChanged
  - OnTransitionComplete

## Performance Considerations

- Initial pose application adds minimal overhead (~0.5 seconds on Start)
- Smooth transitions use coroutines (low performance impact)
- Joint status GUI display can be disabled for production builds
- ArticulationBody physics calculations are Unity-optimized

## Future Enhancements

Potential improvements for the system:
1. Save/Load pose configurations from JSON/XML
2. Multiple preset poses with quick switching
3. Pose recording and playback
4. Integration with motion planning system
5. Collision detection during pose changes
6. Visual pose editor in Unity Inspector
7. Pose validation against joint limits
8. Smooth interpolation between multiple poses

## Support

For issues or questions:
1. Check Console for error messages
2. Verify robot URDF model is properly imported
3. Ensure ArticulationBody chain is correctly configured
4. Contact technical support with log files

## Version History

- v1.0.0 (2024-01-25): Initial implementation
  - Basic pose control for RB10-1300E
  - Integration with RobotPhysicsController
  - Test utilities included