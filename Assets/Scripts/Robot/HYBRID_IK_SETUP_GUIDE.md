# Hybrid IK with Physics Simulation Setup Guide

## Overview
This guide explains how to properly setup the Hybrid IK system to control the robot's physics simulation using TargetTransform rotation values.

## Problem Addressed
- TargetTransform rotation values were being recorded but not reflected in the physics simulation
- Need to map TargetTransform position to link1,2,3 and rotation to link4,5,6
- Physics engine shapes were not updating despite IK calculations

## Solution Components

### 1. EnhancedHybridIKRotationController
Main controller that handles the mapping:
- **Position Control**: TargetTransform position → link1, link2, link3
- **Rotation Control**: 
  - TargetTransform X rotation → link4 (Wrist1 X-axis)
  - TargetTransform Z rotation → link5 (Wrist2 Z-axis)  
  - TargetTransform Y rotation → link6 (Wrist3 Y-axis)

### 2. HybridIKPhysicsIntegrator
Ensures physics simulation properly updates:
- Forces ArticulationBody components to match IK targets
- Provides multiple integration modes for different scenarios
- Handles the synchronization between IK solver and physics engine

## Setup Instructions

### Step 1: Remove Old Controllers
1. Find your robot GameObject (rb10_1300e or RB10)
2. Remove or disable these old components if present:
   - `RB10HybridIKController`
   - `RB10HybridIKRotationController`
   - `HybridIKRotationSetup`

### Step 2: Add New Components
1. Select your robot GameObject
2. Add the following components in this order:
   - `EnhancedHybridIKRotationController`
   - `HybridIKPhysicsIntegrator`
   - Your existing `HybridIK_Ex` component (keep this)

### Step 3: Configure EnhancedHybridIKRotationController
1. **Target Settings**:
   - Target Transform: Assign your TargetTransform GameObject
   - Rotation Baseline: Set to (0, 45, 0) as per your requirements

2. **Robot References**:
   - Robot Root: Should auto-detect, or manually assign rb10_1300e

3. **Control Settings**:
   - Enable Control: ✓
   - Enable Position Control: ✓
   - Enable Rotation Control: ✓

4. **Rotation Mapping**:
   - Invert Link4 X: Try both on/off to see which gives correct behavior
   - Invert Link5 Z: Usually leave off
   - Invert Link6 Y: Usually leave off

5. **Physics Drive Settings** (Important for responsiveness):
   ```
   Position Drive Stiffness: 10000000
   Position Drive Damping: 1000000
   Rotation Drive Stiffness: 10000000
   Rotation Drive Damping: 1000000
   Drive Force Limit: Max (leave at default)
   ```

### Step 4: Configure HybridIKPhysicsIntegrator
1. **Integration Mode**: 
   - Start with `ForcePhysicsUpdate` for most direct control
   - Try `BlendWithPhysics` if movement is too jerky
   - Use `IKOverridePhysics` for maximum IK control

2. **Update Settings**:
   - Update Interval: 1 (every frame for best responsiveness)
   - Physics Blend Factor: 0.8 (only if using BlendWithPhysics mode)

3. **Force Update Settings**:
   - Force Joint Position Update: ✓
   - Force Drive Target Update: ✓
   - Force Wake Up: ✓

### Step 5: Verify ArticulationBody Settings
For each link (link1 through link6):
1. Select the link GameObject
2. Check ArticulationBody component:
   - Joint Type: Should be `Revolute Joint`
   - Solver Iterations: 20-30
   - Solver Velocity Iterations: 10-15
   - X Drive:
     - Drive Type: `Target`
     - Stiffness: 10000000
     - Damping: 1000000
     - Force Limit: Leave at max

## Testing the Setup

### Basic Test
1. Enter Play mode
2. Select the robot GameObject
3. In EnhancedHybridIKRotationController, use context menu:
   - Right-click component header → "Test Rotation Mapping"
   - This will test each axis individually and show results in console

### Manual Testing
1. In Play mode, select TargetTransform
2. In the Transform component:
   - Rotate X: Should affect link4 (wrist roll)
   - Rotate Y: Should affect link6 (wrist yaw)
   - Rotate Z: Should affect link5 (wrist pitch)
3. Watch the robot physics visualization update in real-time

### Debug Visualization
1. Select robot GameObject in Play mode
2. Enable Gizmos in Scene view
3. You should see:
   - Yellow sphere at TargetTransform
   - Colored spheres at each joint
   - Lines showing rotation axes
   - Color coding: Green = matched position, Red = large difference

## Troubleshooting

### Physics Not Updating
1. Check HybridIKPhysicsIntegrator:
   - Try different Integration Modes
   - Ensure Force Update Settings are all enabled
   - Use context menu "Force Physics Update Now"

2. Check ArticulationBody drives:
   - Increase Stiffness values (up to 100000000)
   - Ensure Drive Type is set to "Target"

### Wrong Rotation Mapping
1. Toggle the invert flags in EnhancedHybridIKRotationController:
   - Invert Link4 X
   - Invert Link5 Z  
   - Invert Link6 Y

2. Check rotation baseline matches your initial setup

### Jerky Movement
1. Reduce Update Interval in HybridIKPhysicsIntegrator
2. Try BlendWithPhysics mode with lower blend factor (0.5-0.7)
3. Increase Damping values in drive settings

### Recording Issues
1. Ensure the values are being read correctly:
   - Use "Log Current State" context menu
   - Check that target angles are changing
   - Verify joint positions are updating

## Integration with Recording System

The enhanced controller exposes all necessary values for recording:
- Position targets: link1TargetAngle, link2TargetAngle, link3TargetAngle
- Rotation targets: link4TargetAngle, link5TargetAngle, link6TargetAngle

These can be accessed by your recording system to save the robot state.

## Performance Optimization

If experiencing performance issues:
1. Increase Update Interval to 2-3 frames
2. Disable debug visualization
3. Reduce Solver Iterations to 10-15
4. Use simpler IK calculations for position control

## Additional Notes

- The system uses degrees for all angle values internally
- ArticulationBody expects degrees for drive targets
- The physics integration happens in FixedUpdate for stability
- IK calculations happen in Update for responsiveness
- Initial rotation baseline is important for correct delta calculations