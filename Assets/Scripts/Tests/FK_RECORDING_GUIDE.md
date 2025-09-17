# FK Recording Setup & Testing Guide

## Problem Solved
The FK recording was not working because the IK controller was storing calculated target angles instead of actual joint positions. 

## Solutions Implemented

### 1. IK Controller Fix (`OptimizedRB10IKController.cs`)
- **Line 311**: Now reads actual joint position from ArticulationBody
- **Line 333**: Stores actual position instead of calculated target
- **Lines 424-449**: `GetCurrentJointAngles()` now always returns actual positions

### 2. Motion Recorder Enhancement (`MotionRecorder.cs`)
- Uses reflection to access IK controller (avoids circular dependency)
- Reads joint angles from IK controller when available
- Falls back to ArticulationBody reading if IK not found
- Enhanced debug logging with formatted angles

## Testing Procedure

### Step 1: Attach Test Scripts
1. Add `VerifyJointAngleReading.cs` to any GameObject in the scene
2. Add `ValidateFKRecording.cs` to any GameObject in the scene

### Step 2: Verify Joint Angle Reading
1. Play the Unity scene
2. Select the GameObject with `VerifyJointAngleReading`
3. Right-click and choose "Start Joint Angle Monitoring"
4. Move the robot using IK
5. Check console for angle changes - should see varying values

### Step 3: Test FK Recording
1. Select the GameObject with `ValidateFKRecording`
2. Right-click and choose "Start FK Validation"
3. Move the robot using IK for 5 seconds
4. Check console for recorded waypoints

### Step 4: Record Actual Motion
1. Use the Recording UI to start recording
2. Move the robot through desired motions
3. Stop recording and save
4. Check the generated YAML file

## Expected Results

### Before Fix:
```yaml
joints:
- 45.05  # Always same
- -0.01  # Always same
- 65.11  # Always same
- 0.19   # Always same
- 90     # Always same
- 0      # Always same
```

### After Fix:
```yaml
joints:
- 23.45  # Varies with movement
- -45.67 # Varies with movement
- 78.90  # Varies with movement
- -12.34 # Varies with movement
- 56.78  # Varies with movement
- -89.01 # Varies with movement
```

## Configuration Settings

### IK Controller Settings (Recommended)
```
Motion Smoothing: 0.5
Max Joint Velocity: 90 deg/s
Max Joint Acceleration: 180 deg/s²
Drive Stiffness: 20000
Drive Damping: 200
```

### Motion Recorder Settings
```
Recording Interval: 0.1 seconds
Blend Radius Threshold: 10
Record FK Coordinates: true (checked)
```

## Troubleshooting

### Issue: Joint angles still not changing
1. Check console for "[MotionRecorder] Reading FK from IK controller"
2. If not present, IK controller may not be found
3. Use "Test Direct ArticulationBody Reading" to verify actual positions

### Issue: Recording falls back to ArticulationBody
1. Check that robot has `OptimizedRB10IKController` component
2. Verify controller has `GetCurrentJointAngles()` method
3. Check console for initialization messages

### Issue: Angles change but recording is wrong
1. Verify recording interval is appropriate (0.1s recommended)
2. Check that robot is actually moving during recording
3. Ensure FK recording mode is enabled in UI

## Console Debug Messages

### Successful FK Recording:
```
[MotionRecorder] Found IK controller: rb10_1300e with required methods
[MotionRecorder] Reading FK from IK controller: [23.45, -45.67, 78.90, -12.34, 56.78, -89.01]
```

### Fallback Mode:
```
[MotionRecorder] IK controller not found. Will fall back to ArticulationBody reading.
[MotionRecorder] Reading FK from ArticulationBody: [23.45, -45.67, 78.90, -12.34, 56.78, -89.01]
```

## Final Verification
1. Record a complex motion with multiple waypoints
2. Save the YAML file
3. Open the file and verify each waypoint has different joint values
4. Load the motion back and verify it plays correctly

## Notes
- The system now reads ACTUAL joint positions, not target values
- ArticulationBody.jointPosition[0] gives current position in radians
- ArticulationBody.xDrive.target is where the joint WANTS to be
- The IK controller continuously updates based on actual positions