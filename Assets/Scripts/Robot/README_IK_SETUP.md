# RB10 Robot Hybrid IK Setup Instructions

## Overview
This implementation enables the RB10_1300e 6-axis robot to follow a TargetTransform using Hybrid IK system.

## Setup Steps

### 1. Scene Setup
1. Open your Unity scene with the rb10_1300e robot
2. Make sure the robot GameObject has the `_HybridIK` component attached

### 2. Add Components
Add the following components to the rb10_1300e GameObject:
- `SimpleIKSetup` - Basic IK configuration and testing
- `RB10HybridIKController` - Advanced IK controller with ArticulationBody integration (optional)
- `RB10IKSetupHelper` - Automatic setup helper (optional)

### 3. Configure Target
1. Find or create a GameObject named "TargetTransform"
2. Add the `RB10IKTargetController` component to TargetTransform for interactive control
3. Position the TargetTransform at the robot's TCP (Tool Center Point) initially

### 4. Test in Play Mode
1. Enter Play Mode
2. The SimpleIKSetup script will automatically:
   - Find and configure the IK chain (link0 to link6/tcp)
   - Set up the target transform
   - Initialize the Hybrid IK system

### 5. Control the Target
Use keyboard controls to move the target:
- **W/S** - Forward/Backward
- **A/D** - Left/Right  
- **Q/E** - Up/Down
- **R** - Reset to TCP position

With RB10IKTargetController:
- **Mouse Left Click** - Drag in XZ plane
- **Mouse Right Click** - Adjust height
- **Mouse Middle Click** - Rotate
- **Mouse Scroll** - Move forward/backward

## Script Descriptions

### SimpleIKSetup.cs
- Basic setup script that automatically configures the IK system
- Provides simple keyboard controls for testing
- Auto-creates TCP and TargetTransform if missing

### RB10HybridIKController.cs
- Advanced controller that bridges HybridIK with ArticulationBody physics
- Handles joint limits and drive parameters
- Provides smooth motion and proper joint angle conversion

### RB10IKSetupHelper.cs
- Helper script with editor buttons for easy setup
- Auto-finds robot components
- Creates visual indicators

### RB10IKTargetController.cs
- Interactive target control with mouse and keyboard
- Movement limits and visual feedback
- Trail renderer for path visualization

## Troubleshooting

### Robot not following target:
1. Check that _HybridIK component is enabled
2. Verify rootNode is set to "link0"
3. Verify endNode is set to "tcp" or "link6/tcp"
4. Ensure TargetTransform is active and visible

### IK chain not initialized:
1. Check console for error messages
2. Verify all link1-link6 transforms exist
3. Make sure ProcessChain() is called after setup

### Jerky motion:
1. Adjust smoothingFactor in RB10HybridIKController
2. Reduce numIterations if too high
3. Check drive parameters (stiffness, damping)

## Key Parameters

### HybridIK Settings:
- **numIterations**: 10-20 (higher = more accurate but slower)
- **jointLimitStrength**: 0.8 (how strictly to enforce limits)
- **mode**: Hybrid (best for robotic arms)

### Drive Settings (ArticulationBody):
- **driveStiffness**: 10000-20000
- **driveDamping**: 1000-2000
- **driveForceLimit**: 1000

## Additional Features

### Visual Debugging:
- Enable Gizmos in Scene view to see IK chain
- Yellow sphere = Target
- Blue sphere = End effector (TCP)
- Red line = Distance between TCP and target

### Joint Limits:
The system respects the RB10's joint limits:
- Base: ±180°
- Shoulder: ±130°
- Elbow: ±162°
- Wrist1: ±180°
- Wrist2: ±180°
- Wrist3: ±180°

## Performance Tips
1. Keep numIterations as low as possible while maintaining accuracy
2. Use smoothingFactor to reduce jitter
3. Disable debug visualization when not needed
4. Consider using LOD for visual meshes

## Next Steps
1. Add collision detection between robot and environment
2. Implement path planning for obstacle avoidance
3. Add trajectory recording and playback
4. Integrate with real robot controller via ROS