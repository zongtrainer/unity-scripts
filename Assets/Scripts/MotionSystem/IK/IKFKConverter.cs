using System;
using System.Collections.Generic;
using UnityEngine;
using SmartTeaching.MotionSystem.Core;
using Unity.Mathematics;

namespace SmartTeaching.MotionSystem.IK
{
    /// <summary>
    /// IK와 FK 간 상호 변환 시스템
    /// RB10-1300e 로봇의 DH 파라미터 기반 구현
    /// </summary>
    public class IKFKConverter : MonoBehaviour
    {
        [Header("Robot Configuration")]
        public string robotModel = "RB10-1300e";
        public int degreesOfFreedom = 6;
        
        [Header("DH Parameters")]
        // RB10-1300e DH 파라미터 (단위: meter, radian)
        // a: link length, alpha: link twist, d: link offset, theta: joint angle
        private readonly float[] a = { 0, 0.24365f, 1.075f, 0.225f, 0, 0 };
        private readonly float[] alpha = { 0, Mathf.PI/2, 0, Mathf.PI/2, -Mathf.PI/2, Mathf.PI/2 };
        private readonly float[] d = { 0.4265f, 0, 0, 0, 0.11f, 0.11f };
        
        [Header("IK Solver Reference")]
        public EnhancedIKSolver ikSolver;
        
        [Header("Performance")]
        public bool enableCaching = true;
        private Dictionary<string, FKData> fkCache = new Dictionary<string, FKData>();
        private Dictionary<string, IKData> ikCache = new Dictionary<string, IKData>();
        
        private static IKFKConverter _instance;
        public static IKFKConverter Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<IKFKConverter>();
                    if (_instance == null)
                    {
                        GameObject go = new GameObject("IKFKConverter");
                        _instance = go.AddComponent<IKFKConverter>();
                    }
                }
                return _instance;
            }
        }
        
        void Awake()
        {
            if (_instance == null)
            {
                _instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else if (_instance != this)
            {
                Destroy(gameObject);
                return;
            }
            
            // IK 솔버 참조
            if (ikSolver == null)
            {
                ikSolver = GetComponent<EnhancedIKSolver>();
                if (ikSolver == null)
                {
                    ikSolver = gameObject.AddComponent<EnhancedIKSolver>();
                }
            }
        }
        
        /// <summary>
        /// FK → IK 변환 (조인트 각도에서 TCP 위치/회전 계산)
        /// </summary>
        public IKData ConvertFKToIK(FKData fkData)
        {
            if (fkData == null || fkData.jointAngles == null || fkData.jointAngles.Length != degreesOfFreedom)
            {
                Debug.LogError("[IKFKConverter] Invalid FK data");
                return null;
            }
            
            // 캐싱 체크
            if (enableCaching)
            {
                string key = GetFKCacheKey(fkData.jointAngles);
                if (ikCache.ContainsKey(key))
                {
                    return ikCache[key];
                }
            }
            
            IKData ikData = new IKData();
            
            try
            {
                // DH 파라미터를 사용한 순운동학 계산
                Matrix4x4 transform = CalculateForwardKinematics(fkData.jointAngles);
                
                // TCP 위치 추출
                ikData.position = new Vector3Json(new Vector3(
                    transform.m03,
                    transform.m13,
                    transform.m23
                ));
                
                // TCP 회전 추출
                Quaternion rotation = transform.rotation;
                ikData.rotation = new QuaternionJson(rotation);
                
                // IK 솔루션 파라미터 저장 (선택적)
                ikData.ikSolution = new float[degreesOfFreedom];
                Array.Copy(fkData.jointAngles, ikData.ikSolution, degreesOfFreedom);
                
                // 캐싱
                if (enableCaching)
                {
                    string key = GetFKCacheKey(fkData.jointAngles);
                    ikCache[key] = ikData;
                }
                
                Debug.Log($"[IKFKConverter] FK→IK conversion successful: Pos({ikData.position.x:F3}, {ikData.position.y:F3}, {ikData.position.z:F3})");
            }
            catch (Exception e)
            {
                Debug.LogError($"[IKFKConverter] FK to IK conversion error: {e.Message}");
            }
            
            return ikData;
        }
        
        /// <summary>
        /// IK → FK 변환 (TCP 위치/회전에서 조인트 각도 계산)
        /// </summary>
        public FKData ConvertIKToFK(IKData ikData)
        {
            if (ikData == null || ikData.position == null || ikData.rotation == null)
            {
                Debug.LogError("[IKFKConverter] Invalid IK data");
                return null;
            }
            
            // 캐싱 체크
            if (enableCaching)
            {
                string key = GetIKCacheKey(ikData);
                if (fkCache.ContainsKey(key))
                {
                    return fkCache[key];
                }
            }
            
            FKData fkData = new FKData();
            
            try
            {
                Vector3 targetPos = ikData.position.ToVector3();
                Quaternion targetRot = ikData.rotation.ToQuaternion();
                
                // IK 솔버를 사용하여 조인트 각도 계산
                IKSolution solution = ikSolver.SolveIK(targetPos, targetRot);
                
                if (solution.converged)
                {
                    fkData.jointAngles = solution.jointAngles;
                    
                    // 속도와 가속도 계산 (필요시)
                    fkData.jointVelocities = CalculateVelocities(solution.jointAngles);
                    fkData.jointAccelerations = CalculateAccelerations(fkData.jointVelocities);
                    
                    Debug.Log($"[IKFKConverter] IK→FK conversion successful in {solution.iterations} iterations");
                }
                else
                {
                    Debug.LogWarning($"[IKFKConverter] IK solution did not converge: {solution.errorMessage}");
                    
                    // 대체 솔루션 또는 기본값 제공
                    fkData = GetDefaultFKData();
                    
                    // 수치 해법 시도 (Analytical IK for 6-DOF)
                    float[] analyticalSolution = SolveAnalyticalIK(targetPos, targetRot);
                    if (analyticalSolution != null)
                    {
                        fkData.jointAngles = analyticalSolution;
                        Debug.Log("[IKFKConverter] Used analytical IK solution");
                    }
                }
                
                // 캐싱
                if (enableCaching && solution.converged)
                {
                    string key = GetIKCacheKey(ikData);
                    fkCache[key] = fkData;
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[IKFKConverter] IK to FK conversion error: {e.Message}");
                fkData = GetDefaultFKData();
            }
            
            return fkData;
        }
        
        /// <summary>
        /// 모션 데이터 전체를 IK 좌표계로 변환
        /// </summary>
        public MotionDataJson ConvertMotionToIK(MotionDataJson motionData)
        {
            if (motionData == null || motionData.motion == null)
            {
                Debug.LogError("[IKFKConverter] Invalid motion data");
                return null;
            }
            
            // 이미 IK 좌표계인 경우
            if (motionData.metadata.coordinateSystem == "IK")
            {
                Debug.Log("[IKFKConverter] Motion data is already in IK coordinate system");
                return motionData;
            }
            
            int convertedCount = 0;
            int failedCount = 0;
            
            foreach (var keyframe in motionData.motion.keyframes)
            {
                try
                {
                    // FK 데이터가 있고 IK 데이터가 없는 경우
                    if (keyframe.fkData != null && keyframe.ikData == null)
                    {
                        keyframe.ikData = ConvertFKToIK(keyframe.fkData);
                        convertedCount++;
                    }
                    // 둘 다 있는 경우 IK 데이터 업데이트
                    else if (keyframe.fkData != null && keyframe.ikData != null)
                    {
                        var newIKData = ConvertFKToIK(keyframe.fkData);
                        if (newIKData != null)
                        {
                            keyframe.ikData = newIKData;
                            convertedCount++;
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[IKFKConverter] Failed to convert keyframe at time {keyframe.time}: {e.Message}");
                    failedCount++;
                }
            }
            
            // 메타데이터 업데이트
            motionData.metadata.coordinateSystem = "IK";
            motionData.metadata.modifiedDate = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ssZ");
            
            Debug.Log($"[IKFKConverter] Motion conversion complete: {convertedCount} keyframes converted, {failedCount} failed");
            
            return motionData;
        }
        
        /// <summary>
        /// 모션 데이터 전체를 FK 좌표계로 변환
        /// </summary>
        public MotionDataJson ConvertMotionToFK(MotionDataJson motionData)
        {
            if (motionData == null || motionData.motion == null)
            {
                Debug.LogError("[IKFKConverter] Invalid motion data");
                return null;
            }
            
            // 이미 FK 좌표계인 경우
            if (motionData.metadata.coordinateSystem == "FK")
            {
                Debug.Log("[IKFKConverter] Motion data is already in FK coordinate system");
                return motionData;
            }
            
            int convertedCount = 0;
            int failedCount = 0;
            
            foreach (var keyframe in motionData.motion.keyframes)
            {
                try
                {
                    // IK 데이터가 있고 FK 데이터가 없는 경우
                    if (keyframe.ikData != null && keyframe.fkData == null)
                    {
                        keyframe.fkData = ConvertIKToFK(keyframe.ikData);
                        convertedCount++;
                    }
                    // 둘 다 있는 경우 FK 데이터 업데이트
                    else if (keyframe.ikData != null && keyframe.fkData != null)
                    {
                        var newFKData = ConvertIKToFK(keyframe.ikData);
                        if (newFKData != null)
                        {
                            keyframe.fkData = newFKData;
                            convertedCount++;
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[IKFKConverter] Failed to convert keyframe at time {keyframe.time}: {e.Message}");
                    failedCount++;
                }
            }
            
            // 메타데이터 업데이트
            motionData.metadata.coordinateSystem = "FK";
            motionData.metadata.modifiedDate = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ssZ");
            
            Debug.Log($"[IKFKConverter] Motion conversion complete: {convertedCount} keyframes converted, {failedCount} failed");
            
            return motionData;
        }
        
        /// <summary>
        /// DH 파라미터를 사용한 순운동학 계산
        /// </summary>
        private Matrix4x4 CalculateForwardKinematics(float[] jointAngles)
        {
            Matrix4x4 transform = Matrix4x4.identity;
            
            for (int i = 0; i < degreesOfFreedom; i++)
            {
                float theta = jointAngles[i] * Mathf.Deg2Rad;
                
                // DH 변환 행렬
                Matrix4x4 A = GetDHTransform(a[i], alpha[i], d[i], theta);
                
                // 누적 변환
                transform = transform * A;
            }
            
            // Tool offset 추가 (필요시)
            Matrix4x4 toolTransform = Matrix4x4.TRS(
                new Vector3(0, 0, 0.1f), // TCP offset
                Quaternion.identity,
                Vector3.one
            );
            
            transform = transform * toolTransform;
            
            return transform;
        }
        
        /// <summary>
        /// DH 변환 행렬 생성
        /// </summary>
        private Matrix4x4 GetDHTransform(float a, float alpha, float d, float theta)
        {
            float ct = Mathf.Cos(theta);
            float st = Mathf.Sin(theta);
            float ca = Mathf.Cos(alpha);
            float sa = Mathf.Sin(alpha);
            
            Matrix4x4 transform = new Matrix4x4();
            
            // DH 변환 행렬
            transform.m00 = ct;
            transform.m01 = -st * ca;
            transform.m02 = st * sa;
            transform.m03 = a * ct;
            
            transform.m10 = st;
            transform.m11 = ct * ca;
            transform.m12 = -ct * sa;
            transform.m13 = a * st;
            
            transform.m20 = 0;
            transform.m21 = sa;
            transform.m22 = ca;
            transform.m23 = d;
            
            transform.m30 = 0;
            transform.m31 = 0;
            transform.m32 = 0;
            transform.m33 = 1;
            
            return transform;
        }
        
        /// <summary>
        /// 해석적 IK 솔루션 (6-DOF 로봇용)
        /// </summary>
        private float[] SolveAnalyticalIK(Vector3 position, Quaternion rotation)
        {
            // RB10-1300e에 대한 해석적 IK 솔루션
            // 여기서는 간단한 근사치를 반환 (실제 구현시 정확한 해석해 필요)
            float[] solution = new float[degreesOfFreedom];
            
            try
            {
                // Wrist position 계산
                Vector3 wristPos = position - rotation * Vector3.forward * 0.11f;
                
                // Base rotation (theta1)
                solution[0] = Mathf.Atan2(wristPos.y, wristPos.x) * Mathf.Rad2Deg;
                
                // Shoulder and elbow angles (theta2, theta3)
                float r = Mathf.Sqrt(wristPos.x * wristPos.x + wristPos.y * wristPos.y);
                float s = wristPos.z - d[0];
                float D = (r * r + s * s - a[1] * a[1] - a[2] * a[2]) / (2 * a[1] * a[2]);
                
                if (Mathf.Abs(D) <= 1)
                {
                    solution[2] = Mathf.Acos(D) * Mathf.Rad2Deg;
                    
                    float beta = Mathf.Atan2(s, r);
                    float psi = Mathf.Atan2(a[2] * Mathf.Sin(solution[2] * Mathf.Deg2Rad), 
                                           a[1] + a[2] * Mathf.Cos(solution[2] * Mathf.Deg2Rad));
                    solution[1] = (beta - psi) * Mathf.Rad2Deg;
                    
                    // Wrist angles (theta4, theta5, theta6)
                    // 간단한 근사치 사용
                    Vector3 euler = rotation.eulerAngles;
                    solution[3] = euler.x;
                    solution[4] = euler.y;
                    solution[5] = euler.z;
                }
                else
                {
                    Debug.LogWarning("[IKFKConverter] Position out of reach for analytical IK");
                    return null;
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[IKFKConverter] Analytical IK error: {e.Message}");
                return null;
            }
            
            return solution;
        }
        
        /// <summary>
        /// 조인트 속도 계산 (유한 차분법)
        /// </summary>
        private float[] CalculateVelocities(float[] jointAngles, float deltaTime = 0.01f)
        {
            float[] velocities = new float[jointAngles.Length];
            
            // 이전 각도와 비교하여 속도 계산 (여기서는 0으로 초기화)
            // 실제 구현시 이전 프레임 데이터 필요
            for (int i = 0; i < velocities.Length; i++)
            {
                velocities[i] = 0;
            }
            
            return velocities;
        }
        
        /// <summary>
        /// 조인트 가속도 계산
        /// </summary>
        private float[] CalculateAccelerations(float[] jointVelocities, float deltaTime = 0.01f)
        {
            float[] accelerations = new float[jointVelocities.Length];
            
            // 이전 속도와 비교하여 가속도 계산 (여기서는 0으로 초기화)
            for (int i = 0; i < accelerations.Length; i++)
            {
                accelerations[i] = 0;
            }
            
            return accelerations;
        }
        
        /// <summary>
        /// 기본 FK 데이터 생성
        /// </summary>
        private FKData GetDefaultFKData()
        {
            return new FKData
            {
                jointAngles = new float[] { 0, -90, 90, 0, 90, 0 },
                jointVelocities = new float[degreesOfFreedom],
                jointAccelerations = new float[degreesOfFreedom]
            };
        }
        
        /// <summary>
        /// FK 캐시 키 생성
        /// </summary>
        private string GetFKCacheKey(float[] jointAngles)
        {
            return string.Join("_", jointAngles);
        }
        
        /// <summary>
        /// IK 캐시 키 생성
        /// </summary>
        private string GetIKCacheKey(IKData ikData)
        {
            return $"{ikData.position.x:F3}_{ikData.position.y:F3}_{ikData.position.z:F3}_" +
                   $"{ikData.rotation.x:F3}_{ikData.rotation.y:F3}_{ikData.rotation.z:F3}_{ikData.rotation.w:F3}";
        }
        
        /// <summary>
        /// 캐시 초기화
        /// </summary>
        public void ClearCache()
        {
            fkCache.Clear();
            ikCache.Clear();
            Debug.Log("[IKFKConverter] Cache cleared");
        }
        
        /// <summary>
        /// 변환 정확도 검증
        /// </summary>
        public bool ValidateConversion(IKData originalIK, float tolerance = 0.01f)
        {
            // IK → FK → IK 변환 후 원본과 비교
            FKData fkData = ConvertIKToFK(originalIK);
            IKData reconvertedIK = ConvertFKToIK(fkData);
            
            if (reconvertedIK == null)
                return false;
            
            Vector3 posError = originalIK.position.ToVector3() - reconvertedIK.position.ToVector3();
            Quaternion rotError = originalIK.rotation.ToQuaternion() * 
                                 Quaternion.Inverse(reconvertedIK.rotation.ToQuaternion());
            
            float angle;
            Vector3 axis;
            rotError.ToAngleAxis(out angle, out axis);
            
            bool positionValid = posError.magnitude < tolerance;
            bool rotationValid = angle < tolerance * Mathf.Rad2Deg;
            
            if (!positionValid || !rotationValid)
            {
                Debug.LogWarning($"[IKFKConverter] Conversion validation failed - " +
                               $"Pos error: {posError.magnitude:F4}, Rot error: {angle:F2}°");
            }
            
            return positionValid && rotationValid;
        }
    }
}