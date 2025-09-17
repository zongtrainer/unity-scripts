# Complete Axis Synchronization Setup Guide

## Overview
This guide explains how to set up complete synchronization between:
- TargetTransform rotation values
- Link1-6 Transform rotations
- _Axis(1)-(6) objects
- ArticulationBody physics simulation

## Problem Solved
- TargetTransform rotation values were being recorded but not reflected in physics simulation
- _Axis objects were not synchronized with link transforms
- Physics engine shapes were not updating despite target value changes

## Solution Architecture

### Component Overview
1. **AxisTransformSynchronizer** - Main synchronization controller
2. **AxisPhysicsBridge** - Physics simulation bridge
3. **EnhancedHybridIKRotationController** - IK integration (optional)

### Rotation Mapping
- **TargetTransform X rotation** → **link4** & **_Axis(4)**
- **TargetTransform Z rotation** → **link5** & **_Axis(5)**
- **TargetTransform Y rotation** → **link6** & **_Axis(6)**

## Setup Instructions

### Step 1: Prepare the Robot GameObject
1. Find your robot GameObject (usually named `rb10_1300e`, `RB10`, or `Robot`)
2. Remove or disable any old synchronization scripts:
   - RB10HybridIKController
   - RB10HybridIKRotationController
   - Any other custom rotation controllers

### Step 2: Add Core Components
Add these components to your robot GameObject in this order:

1. **AxisTransformSynchronizer**
2. **AxisPhysicsBridge**

### Step 3: Configure AxisTransformSynchronizer

#### Basic Settings
```
Robot Configuration:
- Robot Root: [Auto-detects or manually assign]

Target Settings:
- Target Transform: [Assign TargetTransform GameObject]
- Rotation Baseline: (0, 45, 0)

Synchronization Settings:
- Enable Sync: ✓
- Sync Mode: TargetDriven
```

#### Rotation Mapping
```
Rotation Mapping for Link 4,5,6:
- Map X To Link4: ✓
- Map Z To Link5: ✓
- Map Y To Link6: ✓
- Invert Link4: [Test both on/off]
- Invert Link5: [Usually off]
- Invert Link6: [Usually off]
```

#### Physics Settings
```
Physics Update Settings:
- Force Physics Update: ✓
- Drive Stiffness: 10000000
- Drive Damping: 1000000
- Drive Force Limit: [Leave at max]

Update Timing:
- Update In Fixed Update: ✓
- Update In Late Update: ✓
```

### Step 4: Configure AxisPhysicsBridge

#### Mode Settings
```
Physics Bridge Mode:
- Bridge Mode: AxisDrivesPhysics (recommended)
  * Alternative: TargetOverride for direct control

Target Control:
- Target Transform: [Same as above]
- Rotation Baseline: (0, 45, 0)
```

#### Physics Configuration
```
Physics Settings:
- Force Immediate Update: ✓
- Drive Stiffness: 10000000
- Drive Damping: 1000000
- Drive Force Limit: [Max]
- Max Angular Velocity: 360

Update Settings:
- Update Mode: FixedUpdate
```

#### Rotation Mapping
```
Rotation Mapping:
- Enable Rotation Mapping: ✓
- Map Target X To Link4: ✓
- Map Target Z To Link5: ✓
- Map Target Y To Link6: ✓
- Invert settings: [Match AxisTransformSynchronizer]
```

### Step 5: Verify Auto-Discovery
After adding components, check that all references were found:

1. Click "Re-discover Axis-Link Pairs" in AxisTransformSynchronizer context menu
2. Check the Axis-Link Pairs list shows 6 entries
3. Verify each entry has:
   - Link Transform ✓
   - Axis Transform ✓
   - ArticulationBody ✓

### Step 6: Manual Assignment (if needed)
If auto-discovery fails for _Axis objects:

1. In AxisTransformSynchronizer → Axis-Link Pairs
2. For each pair, manually assign:
   - Link Transform: link1-6 GameObjects
   - Axis Transform: _Axis(1)-(6) GameObjects
   - ArticulationBody: Should auto-populate from link

3. In AxisPhysicsBridge:
   - Axis Transforms array: Assign _Axis(1) through _Axis(6)
   - Link Transforms array: Assign link1 through link6
   - ArticulationBodies array: Should auto-populate

## Testing the Setup

### Basic Test Procedure
1. Enter Play mode
2. Select the robot GameObject
3. Use context menu "Test Rotation Mapping" on either component
4. Watch console for test results

### Manual Testing
1. In Play mode, select TargetTransform
2. Adjust rotation values:
   - **Rotation.X**: Should rotate link4 & _Axis(4)
   - **Rotation.Y**: Should rotate link6 & _Axis(6)
   - **Rotation.Z**: Should rotate link5 & _Axis(5)

3. Verify synchronization:
   - _Axis objects should match link rotations
   - Physics visualization should update
   - Recording system should capture values

### Debug Visualization
1. Enable Gizmos in Scene view
2. Select robot GameObject
3. Look for:
   - Green spheres: Synchronized joints
   - Red spheres: Out-of-sync joints
   - Lines between link and axis: Connection visualization
   - Yellow highlights: Rotation joints (4,5,6)

## Troubleshooting

### _Axis Objects Not Found
```
Solution:
1. Check exact naming: "_Axis (1)" with space and parentheses
2. Try alternative names: "_Axis(1)", "Axis (1)", "Axis1"
3. Manually assign in inspector if auto-discovery fails
```

### Physics Not Updating
```
Solutions:
1. In AxisPhysicsBridge:
   - Change Bridge Mode to "TargetOverride"
   - Enable "Force Immediate Update"
   
2. Increase physics drive values:
   - Drive Stiffness: 100000000 (add a zero)
   - Drive Damping: 10000000
   
3. Use context menu "Force Physics Sync"
```

### Wrong Rotation Direction
```
Solution:
Toggle invert flags in both components:
- Invert Link4 (for X rotation)
- Invert Link5 (for Z rotation)
- Invert Link6 (for Y rotation)
```

### Jerky Movement
```
Solutions:
1. In AxisTransformSynchronizer:
   - Change Sync Mode to "Bidirectional"
   
2. In AxisPhysicsBridge:
   - Change Bridge Mode to "MutualSync"
   - Reduce Max Angular Velocity to 180
```

### _Axis and Link Out of Sync
```
Solutions:
1. Ensure both components have same settings:
   - Same Sync/Bridge modes
   - Same invert flags
   - Same update timing
   
2. Use "Force Sync Now" context menu
```

## Performance Optimization

### For Better Performance
1. In AxisTransformSynchronizer:
   - Disable "Update In Late Update" if visual sync not critical
   - Change Sync Mode to "LinkToAxis" for one-way sync

2. In AxisPhysicsBridge:
   - Change Update Mode to "FixedUpdate" only
   - Disable "Force Immediate Update" if slight delay acceptable

3. Reduce solver iterations:
   - Set to 15-20 instead of 30

### For Maximum Responsiveness
1. Keep all force updates enabled
2. Use "TargetOverride" bridge mode
3. Maximum drive stiffness values
4. Update in both Update and FixedUpdate

## Integration with Recording System

The synchronization system exposes all necessary values:
- Link rotations via Transform.localEulerAngles
- _Axis rotations synchronized automatically
- ArticulationBody.jointPosition for physics state
- Target angles accessible through component fields

## Verification Checklist

- [ ] TargetTransform assigned
- [ ] All 6 link transforms found
- [ ] All 6 _Axis transforms found
- [ ] All 6 ArticulationBodies configured
- [ ] Rotation baseline set to (0, 45, 0)
- [ ] Drive stiffness ≥ 10000000
- [ ] Sync mode set appropriately
- [ ] Rotation mapping enabled for links 4,5,6
- [ ] Test rotation mapping successful
- [ ] Physics visualization updating
- [ ] Recording capturing correct values

## Additional Notes

- System uses degrees internally for all angle values
- ArticulationBody expects degrees for drive targets
- Synchronization happens in multiple passes for stability
- _Axis objects can be anywhere in hierarchy
- Initial rotation baseline is critical for correct delta calculation
- Both components work together for complete synchronization