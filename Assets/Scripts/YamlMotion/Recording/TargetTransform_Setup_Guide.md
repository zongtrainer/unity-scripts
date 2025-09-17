# TargetTransform Setup Guide

## Overview
TargetTransform allows you to control the robot's end effector joints (link4, link5, link6) using a single Transform object instead of reading from the actual joint transforms.

## Rotation Mapping
- **Link4 (Joint 4)** ← TargetTransform **X-axis** rotation
- **Link5 (Joint 5)** ← TargetTransform **Z-axis** rotation (inverted: -Z)
- **Link6 (Joint 6)** ← TargetTransform **Y-axis** rotation (inverted: -Y)

## Initial Setup

### 1. Create TargetTransform GameObject
```
1. Create empty GameObject: GameObject → Create Empty
2. Name it: "TargetTransform"
3. Set initial rotation: (0, 45, 0)
   - X: 0°
   - Y: 45° (initial offset)
   - Z: 0°
```

### 2. Configure TransformMotionRecorder
```
On rb10_1300e GameObject with TransformMotionRecorder:

1. Target Transform Control section:
   - Target Transform: Drag TargetTransform GameObject
   - Use Target Transform For End Effector: ✓ Check
   - Target Transform Initial Rotation: (0, 45, 0)
   - Debug Target Mapping: ✓ Check (for testing)
```

### 3. Configure TransformRecordingUI
```
On UI GameObject with TransformRecordingUI:

1. Target Transform Settings section:
   - Target Transform: Drag TargetTransform GameObject
   - Enable Target Control: ✓ Check
```

### 4. Add TargetTransformController (Optional - for testing)
```
1. Add TargetTransformController.cs to TargetTransform GameObject
2. Configure:
   - Target Transform: Self (auto-assigned)
   - Initial Rotation: (0, 45, 0)
   - Motion Recorder: Auto-finds or drag rb10_1300e
```

## How It Works

### Rotation Calculation
1. **Current Rotation** = TargetTransform.localRotation.eulerAngles
2. **Delta Rotation** = Current - Initial (0, 45, 0)
3. **Joint Values**:
   - Joint4 = Delta.X
   - Joint5 = -Delta.Z (inverted)
   - Joint6 = -Delta.Y (inverted)

### Example Mappings
| TargetTransform Rotation | Delta from (0,45,0) | Joint Values |
|-------------------------|---------------------|--------------|
| (0, 45, 0)             | (0, 0, 0)          | J4=0°, J5=0°, J6=0° |
| (30, 45, 0)            | (30, 0, 0)         | J4=30°, J5=0°, J6=0° |
| (0, 75, 0)             | (0, 30, 0)         | J4=0°, J5=0°, J6=-30° |
| (0, 45, 20)            | (0, 0, 20)         | J4=0°, J5=-20°, J6=0° |
| (10, 60, -15)          | (10, 15, -15)      | J4=10°, J5=15°, J6=-15° |

## Testing

### Using TargetTransformController
1. **Manual Control**:
   - Adjust Manual X/Y/Z sliders (-180 to 180)
   - Check "Apply Manual Rotation"
   - Watch Joint Mapping Preview values

2. **Context Menu Tests**:
   - Right-click component → Test Link4 (X-axis) +30°
   - Right-click component → Test Link5 (Z-axis inverted) +30°
   - Right-click component → Test Link6 (Y-axis inverted) +30°
   - Right-click component → Test Combined Rotation

### Verification Steps
1. Start recording with TransformRecordingUI
2. Rotate TargetTransform GameObject
3. Check console logs for mapped joint values
4. Stop recording and check YAML file
5. Verify joints 4,5,6 match expected mappings

## Troubleshooting

### Issue: Joint values not updating
- Check "Use Target Transform For End Effector" is enabled
- Verify Target Transform is assigned in recorder
- Enable "Debug Target Mapping" for detailed logs

### Issue: Wrong rotation values
- Verify Initial Rotation is set to (0, 45, 0)
- Check if Y and Z inversions are applied correctly
- Use TargetTransformController to test individual axes

### Issue: Recording still uses actual joints
- Ensure "Enable Target Control" is checked in UI
- Verify recorder has targetTransform assigned
- Check console for configuration messages

## Advanced Usage

### Runtime Control
```csharp
// Enable target control
recorder.useTargetTransformForEndEffector = true;
recorder.targetTransform = targetTransform;

// Change initial offset
recorder.targetTransformInitialRotation = new Vector3(0, 45, 0);

// Toggle debug logging
recorder.debugTargetMapping = true;
```

### Custom Rotation Mapping
To modify the mapping logic, edit `GetTargetTransformAngles()` in TransformMotionRecorder.cs:
```csharp
case 3: // link4 - Modify axis or inversion
    targetAngle = targetAngles.x; // Change axis or add inversion
    break;
```

## Notes
- Only affects joints 3,4,5 (link4,5,6)
- Joints 0,1,2 (link1,2,3) still use their actual transforms
- Inversion on Y and Z axes ensures proper robot movement direction
- Initial rotation offset allows for custom zero position