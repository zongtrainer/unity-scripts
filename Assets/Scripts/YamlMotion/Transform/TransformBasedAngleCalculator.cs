using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Advanced Transform-based absolute angle calculator for accurate FK recording
    /// Calculates true joint angles from Unity Transform hierarchy
    /// </summary>
    public class TransformBasedAngleCalculator : MonoBehaviour
    {
        [Header("Joint Configuration")]
        [Tooltip("List of joint ArticulationBody components")]
        public List<ArticulationBody> jointBodies = new List<ArticulationBody>();
        
        [Header("Joint Axis Definitions")]
        [Tooltip("Define which axis each joint rotates around")]
        public JointAxisDefinition[] jointAxes = new JointAxisDefinition[6];
        
        [Header("Calculation Settings")]
        [Tooltip("Use quaternion decomposition for angle extraction")]
        public bool useQuaternionDecomposition = true;
        
        [Tooltip("Apply coordinate system conversion")]
        public bool applyCoordinateConversion = true;
        
        [Tooltip("Account for parent chain rotations")]
        public bool accountForParentChain = true;
        
        [Header("Debug Settings")]
        public bool showDebugInfo = false;
        public bool visualizeJointAxes = false;
        
        // Cached data for performance
        private Transform[] jointTransforms;
        private Quaternion[] initialRotations;
        private Vector3[] initialEulerAngles;
        private Matrix4x4[] referenceMatrices;
        
        [System.Serializable]
        public class JointAxisDefinition
        {
            public string jointName;
            public Vector3 localAxis = Vector3.right; // Default to X-axis
            public bool invertRotation = false;
            public float angleOffset = 0f;
            public CoordinateSpace space = CoordinateSpace.Local;
            
            public enum CoordinateSpace
            {
                Local,
                Parent,
                World
            }
        }
        
        void Awake()
        {
            InitializeJointData();
        }
        
        void InitializeJointData()
        {
            // Cache transforms and initial rotations
            jointTransforms = new Transform[jointBodies.Count];
            initialRotations = new Quaternion[jointBodies.Count];
            initialEulerAngles = new Vector3[jointBodies.Count];
            referenceMatrices = new Matrix4x4[jointBodies.Count];
            
            for (int i = 0; i < jointBodies.Count; i++)
            {
                if (jointBodies[i] != null)
                {
                    jointTransforms[i] = jointBodies[i].transform;
                    initialRotations[i] = jointTransforms[i].localRotation;
                    initialEulerAngles[i] = jointTransforms[i].localEulerAngles;
                    
                    // Store reference transformation matrix
                    referenceMatrices[i] = Matrix4x4.TRS(
                        jointTransforms[i].localPosition,
                        jointTransforms[i].localRotation,
                        jointTransforms[i].localScale
                    );
                    
                    // Initialize joint axis if not set
                    if (i < jointAxes.Length && string.IsNullOrEmpty(jointAxes[i].jointName))
                    {
                        jointAxes[i].jointName = $"Joint_{i + 1}";
                        DetermineJointAxis(i);
                    }
                }
            }
            
            Debug.Log($"[TransformAngleCalculator] Initialized with {jointBodies.Count} joints");
        }
        
        /// <summary>
        /// Automatically determine joint rotation axis based on ArticulationBody configuration
        /// </summary>
        void DetermineJointAxis(int jointIndex)
        {
            var joint = jointBodies[jointIndex];
            if (joint == null) return;
            
            // Check which drive is configured (xDrive, yDrive, or zDrive)
            bool hasXDrive = joint.xDrive.lowerLimit != joint.xDrive.upperLimit;
            bool hasYDrive = joint.yDrive.lowerLimit != joint.yDrive.upperLimit;
            bool hasZDrive = joint.zDrive.lowerLimit != joint.zDrive.upperLimit;
            
            if (hasXDrive && !hasYDrive && !hasZDrive)
            {
                jointAxes[jointIndex].localAxis = Vector3.right;
            }
            else if (!hasXDrive && hasYDrive && !hasZDrive)
            {
                jointAxes[jointIndex].localAxis = Vector3.up;
            }
            else if (!hasXDrive && !hasYDrive && hasZDrive)
            {
                jointAxes[jointIndex].localAxis = Vector3.forward;
            }
            
            // Use anchor rotation to refine axis direction
            Vector3 anchorAxis = joint.anchorRotation * Vector3.right;
            jointAxes[jointIndex].localAxis = anchorAxis.normalized;
        }
        
        /// <summary>
        /// Calculate absolute angles for all joints based on Transform data
        /// </summary>
        public float[] CalculateAbsoluteAngles()
        {
            float[] absoluteAngles = new float[jointBodies.Count];
            
            for (int i = 0; i < jointBodies.Count; i++)
            {
                if (jointBodies[i] != null && jointTransforms[i] != null)
                {
                    if (useQuaternionDecomposition)
                    {
                        absoluteAngles[i] = CalculateAngleUsingQuaternion(i);
                    }
                    else
                    {
                        absoluteAngles[i] = CalculateAngleUsingMatrix(i);
                    }
                    
                    // Apply offset and inversion if configured
                    if (i < jointAxes.Length)
                    {
                        absoluteAngles[i] += jointAxes[i].angleOffset;
                        if (jointAxes[i].invertRotation)
                        {
                            absoluteAngles[i] = -absoluteAngles[i];
                        }
                    }
                }
            }
            
            if (showDebugInfo)
            {
                string angleStr = string.Join(", ", Array.ConvertAll(absoluteAngles, a => a.ToString("F4")));
                Debug.Log($"[TransformAngles] Absolute: [{angleStr}]");
            }
            
            return absoluteAngles;
        }
        
        /// <summary>
        /// Calculate joint angle using quaternion decomposition
        /// </summary>
        float CalculateAngleUsingQuaternion(int jointIndex)
        {
            Transform joint = jointTransforms[jointIndex];
            Quaternion currentRotation = joint.localRotation;
            Quaternion initialRotation = initialRotations[jointIndex];
            
            // Calculate relative rotation from initial state
            Quaternion relativeRotation = Quaternion.Inverse(initialRotation) * currentRotation;
            
            // Get the rotation axis for this joint
            Vector3 jointAxis = GetJointAxisInLocalSpace(jointIndex);
            
            // Project quaternion rotation onto joint axis
            float angle = ExtractAngleAroundAxis(relativeRotation, jointAxis);
            
            // Account for parent chain if enabled
            if (accountForParentChain && joint.parent != null)
            {
                angle += CalculateParentChainContribution(jointIndex);
            }
            
            return angle;
        }
        
        /// <summary>
        /// Calculate joint angle using transformation matrix decomposition
        /// </summary>
        float CalculateAngleUsingMatrix(int jointIndex)
        {
            Transform joint = jointTransforms[jointIndex];
            
            // Get current transformation matrix
            Matrix4x4 currentMatrix = Matrix4x4.TRS(
                joint.localPosition,
                joint.localRotation,
                joint.localScale
            );
            
            // Calculate relative transformation from reference
            Matrix4x4 relativeMatrix = referenceMatrices[jointIndex].inverse * currentMatrix;
            
            // Extract rotation from matrix
            Quaternion relativeRotation = ExtractRotationFromMatrix(relativeMatrix);
            
            // Get joint axis and extract angle
            Vector3 jointAxis = GetJointAxisInLocalSpace(jointIndex);
            float angle = ExtractAngleAroundAxis(relativeRotation, jointAxis);
            
            return angle;
        }
        
        /// <summary>
        /// Extract rotation angle around a specific axis from quaternion
        /// </summary>
        float ExtractAngleAroundAxis(Quaternion rotation, Vector3 axis)
        {
            // Convert quaternion to axis-angle representation
            rotation.ToAngleAxis(out float angle, out Vector3 rotationAxis);
            
            // Ensure angle is in correct range
            if (angle > 180f) angle -= 360f;
            
            // Check if rotation is around the desired axis
            float alignment = Vector3.Dot(rotationAxis.normalized, axis.normalized);
            
            // If axes are opposed, invert the angle
            if (alignment < 0)
            {
                angle = -angle;
                alignment = -alignment;
            }
            
            // Scale angle by how well the rotation aligns with desired axis
            // This handles cases where rotation isn't perfectly aligned
            angle *= Mathf.Abs(alignment);
            
            return angle;
        }
        
        /// <summary>
        /// Calculate contribution from parent chain rotations
        /// </summary>
        float CalculateParentChainContribution(int jointIndex)
        {
            float contribution = 0f;
            Transform joint = jointTransforms[jointIndex];
            Transform parent = joint.parent;
            
            // Walk up the parent chain to find cumulative rotation effects
            while (parent != null && parent != transform)
            {
                // Check if parent is also a joint
                int parentJointIndex = GetJointIndex(parent);
                if (parentJointIndex >= 0 && parentJointIndex < jointIndex)
                {
                    // Calculate how parent's rotation affects this joint
                    Vector3 parentAxis = GetJointAxisInLocalSpace(parentJointIndex);
                    Vector3 childAxis = GetJointAxisInLocalSpace(jointIndex);
                    
                    // Cross-coupling factor
                    float coupling = Vector3.Dot(parentAxis, childAxis);
                    if (Mathf.Abs(coupling) > 0.1f)
                    {
                        // Parent rotation affects child
                        float parentAngle = jointBodies[parentJointIndex].jointPosition[0] * Mathf.Rad2Deg;
                        contribution += parentAngle * coupling * 0.1f; // Scale down coupling effect
                    }
                }
                
                parent = parent.parent;
            }
            
            return contribution;
        }
        
        /// <summary>
        /// Get joint axis in appropriate coordinate space
        /// </summary>
        Vector3 GetJointAxisInLocalSpace(int jointIndex)
        {
            if (jointIndex >= jointAxes.Length) return Vector3.right;
            
            var axisDef = jointAxes[jointIndex];
            Vector3 axis = axisDef.localAxis;
            
            // Convert to appropriate space
            switch (axisDef.space)
            {
                case JointAxisDefinition.CoordinateSpace.Local:
                    // Already in local space
                    break;
                    
                case JointAxisDefinition.CoordinateSpace.Parent:
                    if (jointTransforms[jointIndex].parent != null)
                    {
                        axis = jointTransforms[jointIndex].parent.InverseTransformDirection(
                            jointTransforms[jointIndex].TransformDirection(axis)
                        );
                    }
                    break;
                    
                case JointAxisDefinition.CoordinateSpace.World:
                    axis = jointTransforms[jointIndex].InverseTransformDirection(
                        transform.TransformDirection(axis)
                    );
                    break;
            }
            
            return axis.normalized;
        }
        
        /// <summary>
        /// Extract rotation from transformation matrix
        /// </summary>
        Quaternion ExtractRotationFromMatrix(Matrix4x4 matrix)
        {
            // Extract rotation, removing scale effects
            Vector3 forward = matrix.GetColumn(2).normalized;
            Vector3 up = matrix.GetColumn(1).normalized;
            return Quaternion.LookRotation(forward, up);
        }
        
        /// <summary>
        /// Get joint index from transform
        /// </summary>
        int GetJointIndex(Transform t)
        {
            for (int i = 0; i < jointTransforms.Length; i++)
            {
                if (jointTransforms[i] == t) return i;
            }
            return -1;
        }
        
        /// <summary>
        /// Calculate difference between Transform angles and xDrive targets
        /// </summary>
        public float[] CalculateAngleDifferences()
        {
            float[] absoluteAngles = CalculateAbsoluteAngles();
            float[] differences = new float[jointBodies.Count];
            
            for (int i = 0; i < jointBodies.Count; i++)
            {
                if (jointBodies[i] != null)
                {
                    float xDriveAngle = jointBodies[i].xDrive.target;
                    differences[i] = absoluteAngles[i] - xDriveAngle;
                }
            }
            
            return differences;
        }
        
        /// <summary>
        /// Get initial offset angles at startup
        /// </summary>
        public float[] GetInitialOffsets()
        {
            float[] offsets = new float[jointBodies.Count];
            
            for (int i = 0; i < jointBodies.Count; i++)
            {
                if (jointBodies[i] != null)
                {
                    // Initial offset is the difference between Transform rotation and xDrive at startup
                    float transformAngle = ExtractAngleFromTransform(i);
                    float xDriveAngle = jointBodies[i].xDrive.target;
                    offsets[i] = transformAngle - xDriveAngle;
                }
            }
            
            return offsets;
        }
        
        /// <summary>
        /// Extract angle directly from Transform Euler angles
        /// </summary>
        float ExtractAngleFromTransform(int jointIndex)
        {
            if (jointIndex >= jointAxes.Length) return 0f;
            
            Vector3 euler = jointTransforms[jointIndex].localEulerAngles;
            Vector3 axis = jointAxes[jointIndex].localAxis;
            
            // Determine which Euler component to use based on axis
            float angle = 0f;
            if (Mathf.Abs(axis.x) > 0.9f)
            {
                angle = euler.x;
            }
            else if (Mathf.Abs(axis.y) > 0.9f)
            {
                angle = euler.y;
            }
            else if (Mathf.Abs(axis.z) > 0.9f)
            {
                angle = euler.z;
            }
            
            // Normalize to -180 to 180 range
            if (angle > 180f) angle -= 360f;
            
            return angle;
        }
        
        /// <summary>
        /// Visualize joint axes for debugging
        /// </summary>
        void OnDrawGizmos()
        {
            if (!visualizeJointAxes || jointTransforms == null) return;
            
            for (int i = 0; i < jointTransforms.Length; i++)
            {
                if (jointTransforms[i] != null && i < jointAxes.Length)
                {
                    Vector3 worldAxis = jointTransforms[i].TransformDirection(jointAxes[i].localAxis);
                    
                    // Draw axis line
                    Gizmos.color = GetAxisColor(i);
                    Gizmos.DrawRay(jointTransforms[i].position, worldAxis * 0.2f);
                    
                    // Draw rotation indicator
                    float currentAngle = CalculateAngleUsingQuaternion(i);
                    DrawRotationArc(jointTransforms[i].position, worldAxis, currentAngle);
                }
            }
        }
        
        Color GetAxisColor(int index)
        {
            Color[] colors = { Color.red, Color.green, Color.blue, Color.yellow, Color.magenta, Color.cyan };
            return colors[index % colors.Length];
        }
        
        void DrawRotationArc(Vector3 center, Vector3 axis, float angle)
        {
            // Simplified arc drawing for visualization
            int segments = 20;
            Vector3 perpendicular = Vector3.Cross(axis, Vector3.up).normalized * 0.15f;
            if (perpendicular.magnitude < 0.01f)
            {
                perpendicular = Vector3.Cross(axis, Vector3.right).normalized * 0.15f;
            }
            
            for (int i = 0; i < segments; i++)
            {
                float t1 = (float)i / segments * angle * Mathf.Deg2Rad;
                float t2 = (float)(i + 1) / segments * angle * Mathf.Deg2Rad;
                
                Vector3 p1 = center + Quaternion.AngleAxis(t1 * Mathf.Rad2Deg, axis) * perpendicular;
                Vector3 p2 = center + Quaternion.AngleAxis(t2 * Mathf.Rad2Deg, axis) * perpendicular;
                
                Gizmos.DrawLine(p1, p2);
            }
        }
    }
}