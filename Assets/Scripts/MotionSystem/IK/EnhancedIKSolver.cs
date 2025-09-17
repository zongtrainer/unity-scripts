using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Mathematics;
using SmartTeaching.MotionSystem.Core;

namespace SmartTeaching.MotionSystem.IK
{
    /// <summary>
    /// 향상된 IK 솔버 - Jacobian, FABRIK, CCD 알고리즘 지원
    /// HybridIKController를 기반으로 확장
    /// </summary>
    public class EnhancedIKSolver : MonoBehaviour
    {
        [Header("IK Configuration")]
        public Transform rootJoint;      // link0
        public Transform endEffector;    // tcp
        public Transform ikTarget;       // 목표 위치
        
        [Header("Solver Settings")]
        public SolverType solverType = SolverType.Jacobian;
        public int maxIterations = 50;
        public float positionTolerance = 0.001f;
        public float rotationTolerance = 0.1f;
        public float dampingFactor = 0.1f; // Damped least squares용
        
        [Header("Joint Constraints")]
        public JointLimit[] jointLimits;
        public float[] jointWeights;     // 각 조인트의 중요도
        
        [Header("Singularity Avoidance")]
        public bool enableSingularityAvoidance = true;
        public float singularityThreshold = 0.01f;
        
        [Header("Debug")]
        public bool showDebugInfo = false;
        public bool visualizeJacobian = false;
        
        public enum SolverType
        {
            Jacobian,      // 야코비안 기반
            FABRIK,        // Forward and Backward Reaching
            CCD,           // Cyclic Coordinate Descent
            Hybrid         // 복합 방식
        }
        
        private ArticulationBody[] articulationBodies;
        private Transform[] jointTransforms;
        private int numJoints;
        private float3x3[] jointOrientations;
        private float3[] jointPositions;
        private float3[] jointAxes;
        
        // 이벤트
        public event Action<IKSolution> OnIKSolved;
        public event Action<string> OnIKError;
        
        void Awake()
        {
            InitializeJointChain();
        }
        
        private void InitializeJointChain()
        {
            if (rootJoint == null || endEffector == null)
            {
                Debug.LogError("[EnhancedIKSolver] Root joint or end effector not set");
                return;
            }
            
            // ArticulationBody 체인 가져오기
            articulationBodies = rootJoint.GetComponentsInChildren<ArticulationBody>();
            numJoints = articulationBodies.Length - 1; // Root 제외
            
            jointTransforms = new Transform[numJoints];
            jointPositions = new float3[numJoints];
            jointOrientations = new float3x3[numJoints];
            jointAxes = new float3[numJoints];
            
            for (int i = 0; i < numJoints; i++)
            {
                jointTransforms[i] = articulationBodies[i + 1].transform;
                
                // 회전축 결정 (RB10-1300e 기준)
                if (i == 1 || i == 2 || i == 4) // Y축 회전
                {
                    jointAxes[i] = new float3(0, 1, 0);
                }
                else // Z축 회전
                {
                    jointAxes[i] = new float3(0, 0, 1);
                }
            }
            
            // 조인트 한계 초기화
            if (jointLimits == null || jointLimits.Length != numJoints)
            {
                jointLimits = new JointLimit[numJoints];
                for (int i = 0; i < numJoints; i++)
                {
                    jointLimits[i] = new JointLimit { min = -180f, max = 180f };
                }
            }
            
            // 가중치 초기화
            if (jointWeights == null || jointWeights.Length != numJoints)
            {
                jointWeights = new float[numJoints];
                for (int i = 0; i < numJoints; i++)
                {
                    jointWeights[i] = 1.0f;
                }
            }
        }
        
        /// <summary>
        /// IK 솔빙 메인 메서드
        /// </summary>
        public IKSolution SolveIK(Vector3 targetPosition, Quaternion targetRotation)
        {
            if (articulationBodies == null || articulationBodies.Length == 0)
            {
                InitializeJointChain();
            }
            
            IKSolution solution = new IKSolution
            {
                targetPosition = targetPosition,
                targetRotation = targetRotation
            };
            
            try
            {
                switch (solverType)
                {
                    case SolverType.Jacobian:
                        solution = SolveJacobian(targetPosition, targetRotation);
                        break;
                    case SolverType.FABRIK:
                        solution = SolveFABRIK(targetPosition, targetRotation);
                        break;
                    case SolverType.CCD:
                        solution = SolveCCD(targetPosition, targetRotation);
                        break;
                    case SolverType.Hybrid:
                        solution = SolveHybrid(targetPosition, targetRotation);
                        break;
                }
                
                // 조인트 한계 적용
                ApplyJointLimits(ref solution);
                
                // 특이점 회피
                if (enableSingularityAvoidance)
                {
                    AvoidSingularities(ref solution);
                }
                
                // 솔루션 검증
                ValidateSolution(ref solution);
                
                OnIKSolved?.Invoke(solution);
            }
            catch (Exception e)
            {
                solution.converged = false;
                solution.errorMessage = e.Message;
                OnIKError?.Invoke(e.Message);
                Debug.LogError($"[EnhancedIKSolver] Error: {e.Message}");
            }
            
            return solution;
        }
        
        /// <summary>
        /// 야코비안 기반 IK 솔빙 (Damped Least Squares)
        /// </summary>
        private IKSolution SolveJacobian(Vector3 targetPos, Quaternion targetRot)
        {
            IKSolution solution = new IKSolution();
            float[] currentJointAngles = GetCurrentJointAngles();
            
            for (int iteration = 0; iteration < maxIterations; iteration++)
            {
                // 현재 엔드이펙터 위치/회전
                Vector3 currentPos = endEffector.position;
                Quaternion currentRot = endEffector.rotation;
                
                // 오차 계산
                Vector3 posError = targetPos - currentPos;
                Vector3 rotError = CalculateRotationError(currentRot, targetRot);
                
                // 수렴 체크
                if (posError.magnitude < positionTolerance && 
                    rotError.magnitude < rotationTolerance)
                {
                    solution.converged = true;
                    solution.iterations = iteration + 1;
                    break;
                }
                
                // 6x6 야코비안 행렬 계산 (위치 3 + 회전 3)
                float[,] jacobian = CalculateJacobian();
                
                // 오차 벡터 (6x1)
                float[] deltaX = new float[6];
                deltaX[0] = posError.x;
                deltaX[1] = posError.y;
                deltaX[2] = posError.z;
                deltaX[3] = rotError.x;
                deltaX[4] = rotError.y;
                deltaX[5] = rotError.z;
                
                // Damped Least Squares로 역운동학 해결
                float[] deltaTheta = SolveDampedLeastSquares(jacobian, deltaX);
                
                // 조인트 각도 업데이트
                for (int i = 0; i < numJoints; i++)
                {
                    currentJointAngles[i] += deltaTheta[i] * 0.5f; // 스텝 크기 조절
                    
                    // 조인트 한계 적용
                    currentJointAngles[i] = Mathf.Clamp(
                        currentJointAngles[i],
                        jointLimits[i].min,
                        jointLimits[i].max
                    );
                }
                
                // ArticulationBody에 적용
                ApplyJointAngles(currentJointAngles);
                
                solution.iterations = iteration + 1;
            }
            
            solution.jointAngles = currentJointAngles;
            solution.tcpPosition = endEffector.position;
            solution.tcpRotation = endEffector.rotation;
            solution.error = Vector3.Distance(targetPos, endEffector.position);
            
            return solution;
        }
        
        /// <summary>
        /// FABRIK 알고리즘
        /// </summary>
        private IKSolution SolveFABRIK(Vector3 targetPos, Quaternion targetRot)
        {
            IKSolution solution = new IKSolution();
            
            // FABRIK은 위치 기반 알고리즘
            Vector3[] positions = new Vector3[numJoints + 1];
            float[] lengths = new float[numJoints];
            
            // 초기 위치 저장
            for (int i = 0; i < numJoints; i++)
            {
                positions[i] = jointTransforms[i].position;
                if (i > 0)
                {
                    lengths[i - 1] = Vector3.Distance(positions[i - 1], positions[i]);
                }
            }
            positions[numJoints] = endEffector.position;
            lengths[numJoints - 1] = Vector3.Distance(positions[numJoints - 1], positions[numJoints]);
            
            float totalLength = 0;
            for (int i = 0; i < numJoints; i++)
            {
                totalLength += lengths[i];
            }
            
            // 목표가 도달 가능한지 확인
            float targetDistance = Vector3.Distance(positions[0], targetPos);
            if (targetDistance > totalLength)
            {
                // 도달 불가능 - 최대한 가까이
                for (int i = 1; i <= numJoints; i++)
                {
                    Vector3 direction = (targetPos - positions[i - 1]).normalized;
                    positions[i] = positions[i - 1] + direction * lengths[i - 1];
                }
            }
            else
            {
                // FABRIK 반복
                for (int iteration = 0; iteration < maxIterations; iteration++)
                {
                    Vector3 rootPos = positions[0];
                    
                    // Forward reaching
                    positions[numJoints] = targetPos;
                    for (int i = numJoints - 1; i >= 0; i--)
                    {
                        Vector3 direction = (positions[i] - positions[i + 1]).normalized;
                        positions[i] = positions[i + 1] + direction * lengths[i];
                    }
                    
                    // Backward reaching
                    positions[0] = rootPos;
                    for (int i = 1; i <= numJoints; i++)
                    {
                        Vector3 direction = (positions[i] - positions[i - 1]).normalized;
                        positions[i] = positions[i - 1] + direction * lengths[i - 1];
                    }
                    
                    // 수렴 체크
                    if (Vector3.Distance(positions[numJoints], targetPos) < positionTolerance)
                    {
                        solution.converged = true;
                        solution.iterations = iteration + 1;
                        break;
                    }
                }
            }
            
            // 위치로부터 조인트 각도 계산
            solution.jointAngles = CalculateJointAnglesFromPositions(positions);
            solution.tcpPosition = positions[numJoints];
            solution.tcpRotation = targetRot; // FABRIK은 회전을 직접 처리하지 않음
            solution.error = Vector3.Distance(targetPos, positions[numJoints]);
            
            return solution;
        }
        
        /// <summary>
        /// CCD (Cyclic Coordinate Descent) 알고리즘
        /// </summary>
        private IKSolution SolveCCD(Vector3 targetPos, Quaternion targetRot)
        {
            IKSolution solution = new IKSolution();
            float[] currentJointAngles = GetCurrentJointAngles();
            
            for (int iteration = 0; iteration < maxIterations; iteration++)
            {
                // 끝 조인트부터 시작
                for (int i = numJoints - 1; i >= 0; i--)
                {
                    Vector3 toEnd = endEffector.position - jointTransforms[i].position;
                    Vector3 toTarget = targetPos - jointTransforms[i].position;
                    
                    // 회전 각도 계산
                    float angle = Vector3.SignedAngle(toEnd, toTarget, jointAxes[i]);
                    angle = Mathf.Clamp(angle, -30f, 30f); // 스텝 크기 제한
                    
                    // 조인트 회전
                    jointTransforms[i].Rotate(jointAxes[i], angle, Space.World);
                    currentJointAngles[i] += angle;
                    
                    // 조인트 한계 적용
                    currentJointAngles[i] = Mathf.Clamp(
                        currentJointAngles[i],
                        jointLimits[i].min,
                        jointLimits[i].max
                    );
                }
                
                // 수렴 체크
                float error = Vector3.Distance(endEffector.position, targetPos);
                if (error < positionTolerance)
                {
                    solution.converged = true;
                    solution.iterations = iteration + 1;
                    break;
                }
            }
            
            solution.jointAngles = currentJointAngles;
            solution.tcpPosition = endEffector.position;
            solution.tcpRotation = endEffector.rotation;
            solution.error = Vector3.Distance(targetPos, endEffector.position);
            
            return solution;
        }
        
        /// <summary>
        /// 하이브리드 솔빙 (FABRIK + Jacobian)
        /// </summary>
        private IKSolution SolveHybrid(Vector3 targetPos, Quaternion targetRot)
        {
            // 먼저 FABRIK으로 대략적인 위치 찾기
            var fabrikSolution = SolveFABRIK(targetPos, targetRot);
            
            if (fabrikSolution.converged)
            {
                // FABRIK 결과를 초기값으로 사용하여 Jacobian으로 정밀 조정
                ApplyJointAngles(fabrikSolution.jointAngles);
                return SolveJacobian(targetPos, targetRot);
            }
            
            // FABRIK 실패시 Jacobian만 사용
            return SolveJacobian(targetPos, targetRot);
        }
        
        /// <summary>
        /// 야코비안 행렬 계산
        /// </summary>
        private float[,] CalculateJacobian()
        {
            float[,] jacobian = new float[6, numJoints];
            
            Vector3 endPos = endEffector.position;
            
            for (int i = 0; i < numJoints; i++)
            {
                Vector3 jointPos = jointTransforms[i].position;
                Vector3 axis = jointTransforms[i].TransformDirection(jointAxes[i]);
                
                // 위치에 대한 야코비안 (선속도)
                Vector3 linearVelocity = Vector3.Cross(axis, endPos - jointPos);
                jacobian[0, i] = linearVelocity.x;
                jacobian[1, i] = linearVelocity.y;
                jacobian[2, i] = linearVelocity.z;
                
                // 회전에 대한 야코비안 (각속도)
                jacobian[3, i] = axis.x;
                jacobian[4, i] = axis.y;
                jacobian[5, i] = axis.z;
            }
            
            return jacobian;
        }
        
        /// <summary>
        /// Damped Least Squares 솔버
        /// </summary>
        private float[] SolveDampedLeastSquares(float[,] jacobian, float[] error)
        {
            int m = 6; // 출력 차원
            int n = numJoints; // 입력 차원
            
            float[] result = new float[n];
            
            // J^T * J + λI 계산
            float[,] JtJ = new float[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    for (int k = 0; k < m; k++)
                    {
                        JtJ[i, j] += jacobian[k, i] * jacobian[k, j];
                    }
                    
                    // Damping factor 추가
                    if (i == j)
                    {
                        JtJ[i, j] += dampingFactor * dampingFactor;
                    }
                }
            }
            
            // J^T * error 계산
            float[] Jte = new float[n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < m; j++)
                {
                    Jte[i] += jacobian[j, i] * error[j];
                }
            }
            
            // (J^T * J + λI)^-1 * J^T * error 해결
            // 여기서는 간단한 Gauss-Jordan 소거법 사용
            result = SolveLinearSystem(JtJ, Jte);
            
            return result;
        }
        
        /// <summary>
        /// 선형 시스템 해결 (Gauss-Jordan)
        /// </summary>
        private float[] SolveLinearSystem(float[,] A, float[] b)
        {
            int n = b.Length;
            float[] x = new float[n];
            float[,] augmented = new float[n, n + 1];
            
            // Augmented matrix 생성
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    augmented[i, j] = A[i, j];
                }
                augmented[i, n] = b[i];
            }
            
            // Gauss-Jordan 소거
            for (int i = 0; i < n; i++)
            {
                // Pivot 찾기
                float maxVal = Mathf.Abs(augmented[i, i]);
                int maxRow = i;
                for (int k = i + 1; k < n; k++)
                {
                    if (Mathf.Abs(augmented[k, i]) > maxVal)
                    {
                        maxVal = Mathf.Abs(augmented[k, i]);
                        maxRow = k;
                    }
                }
                
                // 행 교환
                for (int k = i; k <= n; k++)
                {
                    float tmp = augmented[maxRow, k];
                    augmented[maxRow, k] = augmented[i, k];
                    augmented[i, k] = tmp;
                }
                
                // 전진 소거
                for (int k = i + 1; k < n; k++)
                {
                    float c = augmented[k, i] / augmented[i, i];
                    for (int j = i; j <= n; j++)
                    {
                        if (i == j)
                        {
                            augmented[k, j] = 0;
                        }
                        else
                        {
                            augmented[k, j] -= c * augmented[i, j];
                        }
                    }
                }
            }
            
            // 후진 대입
            for (int i = n - 1; i >= 0; i--)
            {
                x[i] = augmented[i, n] / augmented[i, i];
                for (int k = i - 1; k >= 0; k--)
                {
                    augmented[k, n] -= augmented[k, i] * x[i];
                }
            }
            
            return x;
        }
        
        /// <summary>
        /// 회전 오차 계산
        /// </summary>
        private Vector3 CalculateRotationError(Quaternion current, Quaternion target)
        {
            Quaternion error = target * Quaternion.Inverse(current);
            error.ToAngleAxis(out float angle, out Vector3 axis);
            
            // 각도를 [-180, 180] 범위로 정규화
            if (angle > 180f)
            {
                angle -= 360f;
            }
            
            return axis * angle * Mathf.Deg2Rad;
        }
        
        /// <summary>
        /// 조인트 각도 적용
        /// </summary>
        private void ApplyJointAngles(float[] angles)
        {
            for (int i = 0; i < numJoints && i < angles.Length; i++)
            {
                if (articulationBodies[i + 1] != null)
                {
                    ArticulationDrive drive = articulationBodies[i + 1].xDrive;
                    drive.target = angles[i];
                    articulationBodies[i + 1].xDrive = drive;
                }
            }
        }
        
        /// <summary>
        /// 현재 조인트 각도 가져오기
        /// </summary>
        private float[] GetCurrentJointAngles()
        {
            float[] angles = new float[numJoints];
            for (int i = 0; i < numJoints; i++)
            {
                if (articulationBodies[i + 1] != null)
                {
                    angles[i] = articulationBodies[i + 1].xDrive.target;
                }
            }
            return angles;
        }
        
        /// <summary>
        /// 위치로부터 조인트 각도 계산 (FABRIK용)
        /// </summary>
        private float[] CalculateJointAnglesFromPositions(Vector3[] positions)
        {
            float[] angles = new float[numJoints];
            
            for (int i = 0; i < numJoints - 1; i++)
            {
                Vector3 v1 = positions[i + 1] - positions[i];
                Vector3 v2 = positions[i + 2] - positions[i + 1];
                
                // 조인트 축에 대한 회전 각도 계산
                angles[i] = Vector3.SignedAngle(v1, v2, jointAxes[i]);
            }
            
            return angles;
        }
        
        /// <summary>
        /// 조인트 한계 적용
        /// </summary>
        private void ApplyJointLimits(ref IKSolution solution)
        {
            if (solution.jointAngles == null)
                return;
                
            for (int i = 0; i < solution.jointAngles.Length && i < jointLimits.Length; i++)
            {
                solution.jointAngles[i] = Mathf.Clamp(
                    solution.jointAngles[i],
                    jointLimits[i].min,
                    jointLimits[i].max
                );
            }
        }
        
        /// <summary>
        /// 특이점 회피
        /// </summary>
        private void AvoidSingularities(ref IKSolution solution)
        {
            // Manipulability 계산
            float manipulability = CalculateManipulability();
            
            if (manipulability < singularityThreshold)
            {
                // 특이점 근처 - 작은 랜덤 perturbation 추가
                for (int i = 0; i < solution.jointAngles.Length; i++)
                {
                    solution.jointAngles[i] += UnityEngine.Random.Range(-1f, 1f);
                }
                
                solution.warnings.Add("Near singularity - applied perturbation");
            }
        }
        
        /// <summary>
        /// Manipulability 측정 (특이점 감지)
        /// </summary>
        private float CalculateManipulability()
        {
            float[,] jacobian = CalculateJacobian();
            
            // J * J^T의 determinant 계산 (간단한 근사)
            float sum = 0;
            for (int i = 0; i < 6; i++)
            {
                for (int j = 0; j < numJoints; j++)
                {
                    sum += jacobian[i, j] * jacobian[i, j];
                }
            }
            
            return Mathf.Sqrt(sum / (6 * numJoints));
        }
        
        /// <summary>
        /// 솔루션 검증
        /// </summary>
        private void ValidateSolution(ref IKSolution solution)
        {
            if (solution.jointAngles == null)
            {
                solution.converged = false;
                solution.errorMessage = "No joint angles calculated";
                return;
            }
            
            // NaN 체크
            for (int i = 0; i < solution.jointAngles.Length; i++)
            {
                if (float.IsNaN(solution.jointAngles[i]))
                {
                    solution.converged = false;
                    solution.errorMessage = $"NaN detected in joint {i}";
                    solution.jointAngles[i] = 0;
                }
            }
        }
        
        void OnDrawGizmos()
        {
            if (!showDebugInfo)
                return;
                
            if (ikTarget != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawWireSphere(ikTarget.position, 0.05f);
                Gizmos.DrawRay(ikTarget.position, ikTarget.forward * 0.2f);
            }
            
            if (endEffector != null)
            {
                Gizmos.color = Color.blue;
                Gizmos.DrawWireSphere(endEffector.position, 0.04f);
                Gizmos.DrawRay(endEffector.position, endEffector.forward * 0.15f);
            }
            
            // 조인트 체인 시각화
            if (jointTransforms != null)
            {
                Gizmos.color = Color.yellow;
                for (int i = 0; i < jointTransforms.Length - 1; i++)
                {
                    if (jointTransforms[i] != null && jointTransforms[i + 1] != null)
                    {
                        Gizmos.DrawLine(jointTransforms[i].position, jointTransforms[i + 1].position);
                        Gizmos.DrawWireSphere(jointTransforms[i].position, 0.02f);
                    }
                }
            }
        }
    }
    
    /// <summary>
    /// IK 솔루션 데이터
    /// </summary>
    [Serializable]
    public class IKSolution
    {
        public bool converged;
        public int iterations;
        public float[] jointAngles;
        public Vector3 tcpPosition;
        public Quaternion tcpRotation;
        public Vector3 targetPosition;
        public Quaternion targetRotation;
        public float error;
        public string errorMessage;
        public List<string> warnings;
        
        public IKSolution()
        {
            warnings = new List<string>();
        }
    }
    
    /// <summary>
    /// 조인트 한계
    /// </summary>
    [Serializable]
    public class JointLimit
    {
        public float min = -180f;
        public float max = 180f;
    }
}