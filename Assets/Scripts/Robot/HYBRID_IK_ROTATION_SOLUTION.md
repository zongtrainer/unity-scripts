# Hybrid IK Rotation Mapping Solution

## Overview
This solution addresses two main issues:
1. **Rotation Mapping**: TargetTransform rotations now correctly control link4 and link6 joints
2. **Physics Update**: Fixed the issue where xDrive.target changes weren't updating the Transform

## Components Created

### 1. RB10HybridIKRotationController.cs
The main controller that handles rotation mapping with three modes:
- **Direct Mode**: Bypasses physics, directly manipulates transforms
- **Physics Mode**: Uses ArticulationBody physics system
- **Hybrid Mode**: Combines physics with transform override for immediate visual feedback

### 2. HybridIKRotationSetup.cs
Setup helper that automatically configures the entire system with proper settings.

### 3. Updated RB10HybridIKController.cs
Modified to improve physics response with:
- Higher drive stiffness/damping values
- SetDriveTarget() calls for immediate updates
- Direct jointPosition setting for critical joints
- FixedUpdate() implementation for physics

## Setup Instructions

### Method 1: Automatic Setup (Recommended)
1. Find your robot GameObject (rb10_1300e or RB10)
2. Add the `HybridIKRotationSetup` component
3. Click "Perform Complete Setup" button in Inspector
4. The system will automatically:
   - Find/create TargetTransform
   - Configure all joints
   - Set optimal physics parameters
   - Disable conflicting controllers

### Method 2: Manual Setup
1. Add `RB10HybridIKRotationController` to your robot
2. Set the following in Inspector:
   ```
   Target Transform: TargetTransform GameObject
   Y Baseline: 45
   X Baseline: 0
   Control Mode: Hybrid
   Enable Control: true
   Invert Link4 X: true
   ```
3. The script will auto-find link4 and link6

## Rotation Mapping Logic

### TargetTransform → Joint Mapping
- **X-axis rotation** → **link4 X-axis** (inverted)
  - TargetTransform X=0° (baseline) → link4 X=0°
  - TargetTransform X=30° → link4 X=-30°
  - TargetTransform X=-30° → link4 X=30°

- **Y-axis rotation** → **link6 X-axis**
  - TargetTransform Y=45° (baseline) → link6 X=0°
  - TargetTransform Y=75° → link6 X=30°
  - TargetTransform Y=15° → link6 X=-30°

## Physics Fix Details

### Issue Resolution
The physics simulation wasn't updating because:
1. Drive parameters were too low
2. Missing SetDriveTarget() calls
3. No direct jointPosition updates
4. Updates only in LateUpdate, not FixedUpdate

### Solution Applied
1. **Increased Drive Parameters**:
   ```csharp
   drive.stiffness = 10000000f;  // Was 10000f
   drive.damping = 1000000f;     // Was 1000f
   drive.forceLimit = float.MaxValue;  // Was 1000f
   ```

2. **Force Updates**:
   ```csharp
   joint.SetDriveTarget(ArticulationDriveAxis.X, angle);
   joint.jointPosition = new ArticulationReducedSpace(radians);
   ```

3. **Hybrid Mode**: Updates both physics and transform for immediate visual feedback

## Testing

### In Unity Editor
1. Enter Play Mode
2. Select TargetTransform in Hierarchy
3. Rotate it using the rotation tool or Inspector
4. Observe link4 and link6 rotating accordingly

### Using Test Functions
1. Select robot with HybridIKRotationSetup
2. Click "Test Rotation Mapping" button
3. Watch automatic test sequence

### Debug Output
Enable debug output to see:
- Target rotation values
- Calculated delta from baselines
- Applied joint angles
- Current vs target angles

## Control Modes Comparison

| Mode | Pros | Cons | Best For |
|------|------|------|----------|
| Direct | Immediate response, no physics delay | No physics simulation | Visual demos, UI control |
| Physics | Realistic physics, collision detection | Delayed response | Simulation, physics interaction |
| Hybrid | Immediate visual + physics | More complex | Recording, real-time control |

## Troubleshooting

### Joints Not Moving
1. Check if ArticulationBody exists on link4/link6
2. Verify jointType is RevoluteJoint, not FixedJoint
3. Check Control Mode setting
4. Ensure Enable Control is checked

### Wrong Rotation Direction
1. Toggle "Invert Link4 X" setting
2. Adjust baseline values if needed

### Physics Lag
1. Switch to Hybrid or Direct mode
2. Increase drive stiffness further
3. Reduce smoothing factor in RB10HybridIKController

### Transform Resets
1. Disable other controllers (RB10TransformDirectController)
2. Check for conflicting HybridIKController instances
3. Use HybridIKRotationSetup to auto-disable conflicts

## Integration with Ultimate Motion Recorder

The system works with Ultimate Motion Recorder:
1. TargetTransform rotation changes are captured
2. Joint rotations are recorded via ArticulationBody
3. Use Hybrid mode for best recording results

## Performance Notes

- **Hybrid Mode**: Recommended for most use cases
- **Direct Mode**: Use when physics isn't needed
- **Physics Mode**: Use for pure physics simulation
- Updates in both Update() and FixedUpdate() for optimal response
- High drive values don't impact performance significantly

## API Reference

### RB10HybridIKRotationController
```csharp
// Control the rotation mapping
controller.enableControl = true/false;
controller.controlMode = ControlMode.Hybrid;
controller.invertLink4X = true/false;

// Adjust baselines
controller.xBaseline = 0f;  // degrees
controller.yBaseline = 45f; // degrees

// Manual initialization
controller.ForceInitialize();
```

### Testing Functions
```csharp
// Test rotation mapping
controller.TestRotationMapping();

// Log current state
controller.LogCurrentState();
```

## Summary

The solution successfully:
1. ✅ Maps TargetTransform X rotation to link4 (inverted)
2. ✅ Maps TargetTransform Y rotation to link6 (from 45° baseline)
3. ✅ Fixes physics update issue with high stiffness and direct updates
4. ✅ Provides immediate visual feedback with Hybrid mode
5. ✅ Works with Ultimate Motion Recorder
6. ✅ Includes automatic setup and testing tools