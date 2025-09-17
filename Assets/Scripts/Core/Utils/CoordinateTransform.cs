using System;
using UnityEngine;
using Unity.Mathematics;
using Unity.Collections;

namespace SmartTeaching.Core.Utils
{
    /// <summary>
    /// ROS2와 Unity 간의 좌표계 변환 유틸리티
    /// ROS2: X-forward, Y-left, Z-up (오른손 좌표계)
    /// Unity: X-right, Y-up, Z-forward (왼손 좌표계)
    /// </summary>
    public static class CoordinateTransform
    {
        #region Constants
        // 변환 행렬 캐시
        private static readonly Matrix4x4 ROS_TO_UNITY_MATRIX = new Matrix4x4(
            new Vector4(0, 0, 1, 0),   // Unity X = ROS Z
            new Vector4(0, 1, 0, 0),   // Unity Y = ROS Y  
            new Vector4(1, 0, 0, 0),   // Unity Z = ROS X
            new Vector4(0, 0, 0, 1)
        );
        
        private static readonly Matrix4x4 UNITY_TO_ROS_MATRIX = new Matrix4x4(
            new Vector4(0, 0, 1, 0),   // ROS X = Unity Z
            new Vector4(0, 1, 0, 0),   // ROS Y = Unity Y
            new Vector4(1, 0, 0, 0),   // ROS Z = Unity X
            new Vector4(0, 0, 0, 1)
        );

        // RealSense 카메라 좌표계 변환
        private static readonly Matrix4x4 REALSENSE_TO_ROS_MATRIX = new Matrix4x4(
            new Vector4(1, 0, 0, 0),
            new Vector4(0, 1, 0, 0),
            new Vector4(0, 0, 1, 0),
            new Vector4(0, 0, 0, 1)
        );
        #endregion
        
        #region Position Transforms
        /// <summary>
        /// ROS 좌표를 Unity 좌표로 변환
        /// </summary>
        public static Vector3 ROSToUnityPosition(Vector3 rosPosition)
        {
            // ROS (X-forward, Y-left, Z-up) → Unity (X-right, Y-up, Z-forward)
            return new Vector3(
                -rosPosition.y,  // Unity X = -ROS Y
                rosPosition.z,   // Unity Y = ROS Z
                rosPosition.x    // Unity Z = ROS X
            );
        }
        
        /// <summary>
        /// Unity 좌표를 ROS 좌표로 변환
        /// </summary>
        public static Vector3 UnityToROSPosition(Vector3 unityPosition)
        {
            // Unity (X-right, Y-up, Z-forward) → ROS (X-forward, Y-left, Z-up)
            return new Vector3(
                unityPosition.z,  // ROS X = Unity Z
                -unityPosition.x, // ROS Y = -Unity X
                unityPosition.y   // ROS Z = Unity Y
            );
        }
        
        /// <summary>
        /// float3 버전 - Job System 호환
        /// </summary>
        public static float3 ROSToUnityPosition(float3 rosPosition)
        {
            return new float3(
                -rosPosition.y,
                rosPosition.z,
                rosPosition.x
            );
        }
        
        public static float3 UnityToROSPosition(float3 unityPosition)
        {
            return new float3(
                unityPosition.z,
                -unityPosition.x,
                unityPosition.y
            );
        }
        #endregion
        
        #region Rotation Transforms
        /// <summary>
        /// ROS Quaternion을 Unity Quaternion으로 변환
        /// </summary>
        public static Quaternion ROSToUnityRotation(Quaternion rosRotation)
        {
            // ROS to Unity quaternion conversion
            // 좌표계 변환에 따른 회전 변환
            return new Quaternion(
                -rosRotation.y,  // Unity X
                rosRotation.z,   // Unity Y
                rosRotation.x,   // Unity Z
                rosRotation.w    // Unity W
            );
        }
        
        /// <summary>
        /// Unity Quaternion을 ROS Quaternion으로 변환
        /// </summary>
        public static Quaternion UnityToROSRotation(Quaternion unityRotation)
        {
            return new Quaternion(
                unityRotation.z,  // ROS X
                -unityRotation.x, // ROS Y
                unityRotation.y,  // ROS Z
                unityRotation.w   // ROS W
            );
        }
        
        /// <summary>
        /// ROS Euler angles (radians)를 Unity Euler angles (degrees)로 변환
        /// </summary>
        public static Vector3 ROSToUnityEuler(Vector3 rosEulerRad)
        {
            // ROS uses radians, Unity uses degrees
            Vector3 rosEulerDeg = rosEulerRad * Mathf.Rad2Deg;
            
            // 좌표계 변환
            return new Vector3(
                -rosEulerDeg.y,  // Pitch
                rosEulerDeg.z,   // Yaw
                rosEulerDeg.x    // Roll
            );
        }
        
        /// <summary>
        /// Unity Euler angles (degrees)를 ROS Euler angles (radians)로 변환
        /// </summary>
        public static Vector3 UnityToROSEuler(Vector3 unityEulerDeg)
        {
            // 좌표계 변환
            Vector3 rosEulerDeg = new Vector3(
                unityEulerDeg.z,  // Roll
                -unityEulerDeg.x, // Pitch
                unityEulerDeg.y   // Yaw
            );
            
            // Unity uses degrees, ROS uses radians
            return rosEulerDeg * Mathf.Deg2Rad;
        }
        #endregion
        
        #region Scale Transforms
        /// <summary>
        /// ROS 스케일을 Unity 스케일로 변환 (일반적으로 m → m, 변경 없음)
        /// </summary>
        public static Vector3 ROSToUnityScale(Vector3 rosScale)
        {
            // 스케일은 좌표계 변환에 영향받지 않음
            // 단, 축 순서는 변경됨
            return new Vector3(
                rosScale.y,
                rosScale.z,
                rosScale.x
            );
        }
        
        public static Vector3 UnityToROSScale(Vector3 unityScale)
        {
            return new Vector3(
                unityScale.z,
                unityScale.x,
                unityScale.y
            );
        }
        #endregion
        
        #region Transform Matrices
        /// <summary>
        /// ROS Transform Matrix를 Unity Transform Matrix로 변환
        /// </summary>
        public static Matrix4x4 ROSToUnityMatrix(Matrix4x4 rosMatrix)
        {
            // Extract position and rotation
            Vector3 rosPosition = new Vector3(rosMatrix.m03, rosMatrix.m13, rosMatrix.m23);
            Quaternion rosRotation = rosMatrix.rotation;
            
            // Convert to Unity
            Vector3 unityPosition = ROSToUnityPosition(rosPosition);
            Quaternion unityRotation = ROSToUnityRotation(rosRotation);
            
            // Create Unity matrix
            return Matrix4x4.TRS(unityPosition, unityRotation, Vector3.one);
        }
        
        /// <summary>
        /// Unity Transform Matrix를 ROS Transform Matrix로 변환
        /// </summary>
        public static Matrix4x4 UnityToROSMatrix(Matrix4x4 unityMatrix)
        {
            // Extract position and rotation
            Vector3 unityPosition = new Vector3(unityMatrix.m03, unityMatrix.m13, unityMatrix.m23);
            Quaternion unityRotation = unityMatrix.rotation;
            
            // Convert to ROS
            Vector3 rosPosition = UnityToROSPosition(unityPosition);
            Quaternion rosRotation = UnityToROSRotation(unityRotation);
            
            // Create ROS matrix
            return Matrix4x4.TRS(rosPosition, rosRotation, Vector3.one);
        }
        
        /// <summary>
        /// 사전 정의된 변환 행렬 반환
        /// </summary>
        public static Matrix4x4 GetROSToUnityMatrix()
        {
            return ROS_TO_UNITY_MATRIX;
        }
        
        public static Matrix4x4 GetUnityToROSMatrix()
        {
            return UNITY_TO_ROS_MATRIX;
        }
        #endregion
        
        #region Velocity Transforms
        /// <summary>
        /// ROS linear velocity를 Unity로 변환
        /// </summary>
        public static Vector3 ROSToUnityLinearVelocity(Vector3 rosVelocity)
        {
            // 속도 벡터도 좌표계 변환 적용
            return ROSToUnityPosition(rosVelocity);
        }
        
        /// <summary>
        /// ROS angular velocity를 Unity로 변환
        /// </summary>
        public static Vector3 ROSToUnityAngularVelocity(Vector3 rosAngularVel)
        {
            // 각속도 벡터 변환
            return new Vector3(
                -rosAngularVel.y,
                rosAngularVel.z,
                rosAngularVel.x
            );
        }
        
        public static Vector3 UnityToROSLinearVelocity(Vector3 unityVelocity)
        {
            return UnityToROSPosition(unityVelocity);
        }
        
        public static Vector3 UnityToROSAngularVelocity(Vector3 unityAngularVel)
        {
            return new Vector3(
                unityAngularVel.z,
                -unityAngularVel.x,
                unityAngularVel.y
            );
        }
        #endregion
        
        #region Point Cloud Transforms
        /// <summary>
        /// RealSense 포인트 클라우드를 Unity 좌표계로 변환
        /// </summary>
        public static void TransformPointCloudToUnity(
            Vector3[] rosPoints, 
            out Vector3[] unityPoints,
            bool flipY = false)
        {
            unityPoints = new Vector3[rosPoints.Length];
            
            for (int i = 0; i < rosPoints.Length; i++)
            {
                unityPoints[i] = ROSToUnityPosition(rosPoints[i]);
                
                // RealSense는 때때로 Y축 반전이 필요
                if (flipY)
                {
                    unityPoints[i].y = -unityPoints[i].y;
                }
            }
        }
        
        /// <summary>
        /// Batch transform for performance (Job System compatible)
        /// </summary>
        public static void TransformPointCloudBatch(
            NativeArray<float3> rosPoints,
            NativeArray<float3> unityPoints)
        {
            for (int i = 0; i < rosPoints.Length; i++)
            {
                unityPoints[i] = ROSToUnityPosition(rosPoints[i]);
            }
        }
        #endregion
        
        #region Robot-Specific Transforms
        /// <summary>
        /// 로봇 관절 각도 변환 (degrees to radians for ROS)
        /// </summary>
        public static double[] UnityToROSJointAngles(float[] unityAngles)
        {
            double[] rosAngles = new double[unityAngles.Length];
            for (int i = 0; i < unityAngles.Length; i++)
            {
                rosAngles[i] = unityAngles[i] * Mathf.Deg2Rad;
            }
            return rosAngles;
        }
        
        /// <summary>
        /// 로봇 관절 각도 변환 (radians from ROS to degrees)
        /// </summary>
        public static float[] ROSToUnityJointAngles(double[] rosAngles)
        {
            float[] unityAngles = new float[rosAngles.Length];
            for (int i = 0; i < rosAngles.Length; i++)
            {
                unityAngles[i] = (float)(rosAngles[i] * Mathf.Rad2Deg);
            }
            return unityAngles;
        }
        
        /// <summary>
        /// 로봇 TCP (Tool Center Point) 변환
        /// </summary>
        public static (Vector3 position, Quaternion rotation) ROSToUnityTCP(
            Vector3 rosTCPPosition, 
            Quaternion rosTCPRotation)
        {
            // TCP는 일반적으로 mm 단위
            Vector3 unityPosition = ROSToUnityPosition(rosTCPPosition * 0.001f) * 1000f;
            Quaternion unityRotation = ROSToUnityRotation(rosTCPRotation);
            
            return (unityPosition, unityRotation);
        }
        #endregion
        
        #region Utility Methods
        /// <summary>
        /// 두 좌표계 간의 변환이 올바른지 검증
        /// </summary>
        public static bool ValidateTransform(Vector3 original, Vector3 transformed, float tolerance = 0.001f)
        {
            // Round-trip 테스트
            Vector3 roundTrip = UnityToROSPosition(ROSToUnityPosition(original));
            return Vector3.Distance(original, roundTrip) < tolerance;
        }
        
        /// <summary>
        /// 디버그용 변환 정보 출력
        /// </summary>
        public static void DebugTransform(Vector3 rosPos, Quaternion rosRot)
        {
            Vector3 unityPos = ROSToUnityPosition(rosPos);
            Quaternion unityRot = ROSToUnityRotation(rosRot);
            
            Debug.Log($"ROS Position: {rosPos} → Unity Position: {unityPos}");
            Debug.Log($"ROS Rotation: {rosRot.eulerAngles} → Unity Rotation: {unityRot.eulerAngles}");
        }
        #endregion
    }
    
    /// <summary>
    /// 좌표계 변환을 위한 확장 메서드
    /// </summary>
    public static class CoordinateTransformExtensions
    {
        public static Vector3 ToUnityPosition(this Vector3 rosPosition)
        {
            return CoordinateTransform.ROSToUnityPosition(rosPosition);
        }
        
        public static Vector3 ToROSPosition(this Vector3 unityPosition)
        {
            return CoordinateTransform.UnityToROSPosition(unityPosition);
        }
        
        public static Quaternion ToUnityRotation(this Quaternion rosRotation)
        {
            return CoordinateTransform.ROSToUnityRotation(rosRotation);
        }
        
        public static Quaternion ToROSRotation(this Quaternion unityRotation)
        {
            return CoordinateTransform.UnityToROSRotation(unityRotation);
        }
    }
}