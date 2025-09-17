using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using System.Reflection;
using System.Linq;
// ManualTransformOffsetCalibrator는 같은 네임스페이스에 있음

namespace SmartTeaching.Motion.Yaml
{
    public class MotionRecorder : MonoBehaviour
    {
        [Header("Recording Settings")]
        public float recordingInterval = 0.05f; // Reduced from 0.1s for better precision
        public float blendRadiusThreshold = 10f;
        public float angleThreshold = 0.5f; // 각도 변화 임계값 (노이즈 필터링)
        
        [Header("Robot References")]
        public Transform tcpTransform;
        protected List<ArticulationBody> jointBodies; // FK joint bodies
        protected Component ikController; // Reference to IK controller (using reflection to avoid circular dependency)
        protected MethodInfo getJointAnglesMethod; // Method to get joint angles from IK controller
        protected MethodInfo isIKActiveMethod; // Method to check if IK is active
        
        [Header("Recording State")]
        public bool isRecording = false;
        public int recordedWaypointCount = 0;
        
        [Header("Recording Mode")]
        public bool recordFKCoordinates = true; // Toggle between FK and IK recording
        public bool useTransformOffsets = true; // Transform 오프셋 보정 사용 여부
        
        [Header("Link3 Offset Settings")]
        [Tooltip("Add an offset to link3 (Joint 3) angle during recording")]
        public bool forceLink3Offset = true;
        [Tooltip("The offset to add to link3 (in degrees)")]
        [Range(-90f, 90f)]
        public float link3OffsetDegrees = 20f;
        
        [Header("Link6 Override Settings")]
        [Tooltip("Force link6 (Joint 6) to a specific angle during recording")]
        public bool forceLink6Angle = false;  // Changed to false to allow TargetTransform control
        [Tooltip("The angle to force link6 to (in degrees)")]
        [Range(-180f, 180f)]
        public float link6FixedAngle = 180f;
        
        [Header("Transform Offset Calibration")]
        public ManualTransformOffsetCalibrator offsetCalibrator; // Transform 오프셋 캘리브레이터
        
        protected List<Waypoint> recordedWaypoints;
        protected int waypointIdCounter = 0;
        protected float[] lastRecordedAngles = new float[6]; // 이전 프레임 각도 저장
        protected float[] initialXDriveTargets = new float[6]; // 시작 시점의 xDrive.target 값 저장
        protected Vector3[] initialEulerAngles = new Vector3[6]; // 시작 시점의 Transform 각도 저장
        
        protected virtual void Awake()
        {
            recordedWaypoints = new List<Waypoint>();
        }
        
        protected virtual void Start()
        {
            // Initialize robot references
            InitializeRobotReferences();
            
            // Initialize Transform offset calibrator if not assigned
            InitializeOffsetCalibrator();
        }
        
        void InitializeOffsetCalibrator()
        {
            if (offsetCalibrator == null)
            {
                offsetCalibrator = GetComponent<ManualTransformOffsetCalibrator>();
                if (offsetCalibrator == null)
                {
                    // Try to find in parent or children
                    offsetCalibrator = GetComponentInParent<ManualTransformOffsetCalibrator>() 
                        ?? GetComponentInChildren<ManualTransformOffsetCalibrator>();
                        
                    if (offsetCalibrator == null)
                    {
                        Debug.LogWarning("[MotionRecorder] ManualTransformOffsetCalibrator not found. Creating new one.");
                        offsetCalibrator = gameObject.AddComponent<ManualTransformOffsetCalibrator>();
                    }
                }
            }
            
            if (offsetCalibrator != null)
            {
                Debug.Log("[MotionRecorder] Transform offset calibrator initialized successfully");
            }
        }
        
        void InitializeRobotReferences()
        {
            GameObject robot = null;
            
            // Try multiple robot names
            string[] robotNames = { "rb10_1300e", "RB10-1300e", "Robot", "UR5" };
            foreach (var robotName in robotNames)
            {
                robot = GameObject.Find(robotName);
                if (robot != null) break;
            }
            
            if (robot != null)
            {
                // Initialize TCP transform if not already set
                if (tcpTransform == null)
                {
                    Transform tcp = robot.transform.Find("tcp");
                    if (tcp == null) tcp = robot.transform.Find("TCP");
                    if (tcp == null) tcp = robot.transform.Find("link6/tcp");
                    if (tcp == null) tcp = robot.transform.Find("link6/TCP");
                    
                    if (tcp != null)
                    {
                        tcpTransform = tcp;
                        Debug.Log($"[MotionRecorder] TCP found at: {robot.name}/{tcp.name}");
                    }
                }
                
                // Initialize joint bodies for FK recording
                jointBodies = new List<ArticulationBody>();
                for (int i = 1; i <= 6; i++)
                {
                    Transform link = FindDeepChild(robot.transform, $"link{i}");
                    if (link == null)
                        link = FindDeepChild(robot.transform, $"joint{i}");
                    
                    if (link != null)
                    {
                        ArticulationBody ab = link.GetComponent<ArticulationBody>();
                        if (ab != null)
                        {
                            jointBodies.Add(ab);
                        }
                    }
                }
                
                Debug.Log($"[MotionRecorder] Initialized with {jointBodies.Count} joint bodies for FK recording");
                
                // Find IK controller using reflection to avoid circular dependency
                Component[] components = robot.GetComponentsInChildren<Component>();
                foreach (var comp in components)
                {
                    if (comp != null && comp.GetType().Name == "OptimizedRB10IKController")
                    {
                        ikController = comp;
                        // Find the methods we need via reflection
                        System.Type ikType = comp.GetType();
                        getJointAnglesMethod = ikType.GetMethod("GetCurrentJointAngles", BindingFlags.Public | BindingFlags.Instance);
                        isIKActiveMethod = ikType.GetMethod("IsIKActive", BindingFlags.Public | BindingFlags.Instance);
                        
                        if (getJointAnglesMethod != null && isIKActiveMethod != null)
                        {
                            Debug.Log($"[MotionRecorder] Found IK controller: {comp.name} with required methods");
                        }
                        else
                        {
                            Debug.LogWarning("[MotionRecorder] IK controller found but missing required methods");
                            ikController = null;
                        }
                        break;
                    }
                }
                
                if (ikController == null)
                {
                    Debug.LogWarning("[MotionRecorder] IK controller not found. Will fall back to ArticulationBody reading.");
                }
            }
            else
            {
                Debug.LogError("[MotionRecorder] Robot not found! Please check robot name.");
            }
        }
        
        protected Transform FindDeepChild(Transform parent, string name)
        {
            if (parent == null) return null;
            
            foreach (Transform child in parent)
            {
                if (child.name.ToLower().Contains(name.ToLower()))
                    return child;
                
                Transform result = FindDeepChild(child, name);
                if (result != null)
                    return result;
            }
            return null;
        }
        
        public void StartRecording()
        {
            // For FK recording, we need joint bodies. For IK, we need TCP transform
            if (recordFKCoordinates && (jointBodies == null || jointBodies.Count != 6))
            {
                Debug.LogError("[MotionRecorder] FK recording enabled but joint bodies not properly initialized!");
                Debug.LogError($"[MotionRecorder] Joint bodies count: {jointBodies?.Count ?? 0} (expected 6)");
                return;
            }
            else if (!recordFKCoordinates && tcpTransform == null)
            {
                Debug.LogError("[MotionRecorder] IK recording enabled but TCP transform not assigned!");
                return;
            }
            
            recordedWaypoints.Clear();
            waypointIdCounter = 0;
            isRecording = true;
            
            // 초기 각도 값 설정 (jointPosition 기반)
            if (recordFKCoordinates)
            {
                // jointPosition으로 실제 현재 각도 읽기
                float[] initialAngles = GetJointPositionAngles();
                for (int i = 0; i < 6 && i < initialAngles.Length; i++)
                {
                    lastRecordedAngles[i] = initialAngles[i];
                }
                
                string initialAngleString = string.Join(", ", initialAngles.Select(a => a.ToString("F4")));
                Debug.Log($"[MotionRecorder] Recording started with initial FK angles (from jointPosition): [{initialAngleString}]");
            }
            
            StartCoroutine(RecordingCoroutine());
            Debug.Log($"[MotionRecorder] Recording started in {(recordFKCoordinates ? "FK" : "IK")} mode with hybrid delta calculation");
        }
        
        public void StopRecording()
        {
            isRecording = false;
            recordedWaypointCount = recordedWaypoints.Count;
            Debug.Log($"[MotionRecorder] Stopped. {recordedWaypointCount} waypoints");
        }
        
        private IEnumerator RecordingCoroutine()
        {
            while (isRecording)
            {
                CaptureWaypoint();
                yield return new WaitForSeconds(recordingInterval);
            }
        }
        
        protected virtual void CaptureWaypoint()
        {
            var waypoint = new Waypoint
            {
                Id = waypointIdCounter++,
                Speed = 40.0f,
                BlendRadius = blendRadiusThreshold
            };
            
            if (recordFKCoordinates && jointBodies != null && jointBodies.Count == 6)
            {
                // Record FK coordinates (joint angles)
                float[] jointAngles = GetCurrentJointAngles();
                waypoint.SetJointAngles(jointAngles);
                waypoint.Type = "joint";
                
                // Optionally still capture TCP position for visualization
                if (tcpTransform != null)
                {
                    Vector3 unityPos = tcpTransform.position;
                    Vector3 robotPos = new Vector3(
                        unityPos.x * 1000f,  // X stays X (mm)
                        unityPos.z * 1000f,  // Unity Z becomes robot Y (mm)
                        unityPos.y * 1000f   // Unity Y becomes robot Z (mm)
                    );
                    Vector3 euler = tcpTransform.rotation.eulerAngles;
                    
                    waypoint.Pose = new PoseData
                    {
                        Position = new PositionData(robotPos.x, robotPos.y, robotPos.z),
                        Orientation = new OrientationData(euler.x, euler.y, euler.z)
                    };
                }
            }
            else if (tcpTransform != null)
            {
                // Fall back to IK coordinates if FK not available
                Vector3 unityPos = tcpTransform.position;
                Vector3 robotPos = new Vector3(
                    unityPos.x * 1000f,  // X stays X (mm)
                    unityPos.z * 1000f,  // Unity Z becomes robot Y (mm)
                    unityPos.y * 1000f   // Unity Y becomes robot Z (mm)
                );
                
                Vector3 euler = tcpTransform.rotation.eulerAngles;
                
                waypoint.Type = "cartesian";
                waypoint.Pose = new PoseData
                {
                    Position = new PositionData(robotPos.x, robotPos.y, robotPos.z),
                    Orientation = new OrientationData(euler.x, euler.y, euler.z)
                };
            }
            else
            {
                Debug.LogWarning("[MotionRecorder] No valid reference for capturing waypoint!");
                return;
            }
            
            recordedWaypoints.Add(waypoint);
            recordedWaypointCount = recordedWaypoints.Count;
        }
        
        protected virtual float[] GetCurrentJointAngles()
        {
            // FK 레코딩 모드일 때: jointPosition 값을 사용 (실제 현재 각도)
            if (recordFKCoordinates)
            {
                // jointPosition을 사용하여 실제 현재 각도를 읽음
                return GetJointPositionAngles();
            }
            
            // First try to get angles from IK controller if it's active
            if (ikController != null && getJointAnglesMethod != null && isIKActiveMethod != null)
            {
                // Check if IK is active using reflection
                bool isIKActive = (bool)isIKActiveMethod.Invoke(ikController, null);
                if (isIKActive)
                {
                    // Get joint angles using reflection
                    float[] ikAngles = (float[])getJointAnglesMethod.Invoke(ikController, null);
                    if (ikAngles != null)
                    {
                        // Format angles with 4 decimal places for better precision
                        string ikAngleString = string.Join(", ", ikAngles.Select(a => a.ToString("F4")));
                        Debug.Log($"[MotionRecorder] Reading FK from IK controller: [{ikAngleString}]");
                        
                        // Transform 오프셋 보정 적용 (IK 각도에도)
                        if (useTransformOffsets && offsetCalibrator != null)
                        {
                            for (int i = 0; i < ikAngles.Length && i < 6; i++)
                            {
                                ikAngles[i] = offsetCalibrator.ConvertToLogicalAngle(i, ikAngles[i]);
                            }
                            string correctedString = string.Join(", ", ikAngles.Select(a => a.ToString("F4")));
                            Debug.Log($"[MotionRecorder] Transform-corrected IK angles: [{correctedString}]");
                        }
                        
                        // Joint 6 (index 5) 고정 각도 적용
                        if (forceLink6Angle && ikAngles.Length > 5)
                        {
                            ikAngles[5] = link6FixedAngle;
                            Debug.Log($"[MotionRecorder] Joint 6 forced to fixed angle in IK mode: {link6FixedAngle:F4}°");
                        }
                        
                        return ikAngles;
                    }
                }
            }
            
            // Fallback: xDrive.target 값 사용
            return GetXDriveBasedAngles();
        }
        
        /// <summary>
        /// xDrive.target과 Transform 차이를 이용한 안정적인 각도 읽기 (개선된 버전)
        /// </summary>
        protected virtual float[] GetTransformBasedAngles()
        {
            float[] angles = new float[6];
            
            for (int i = 0; i < 6 && i < jointBodies.Count; i++)
            {
                if (jointBodies[i] != null && jointBodies[i].jointType == ArticulationJointType.RevoluteJoint)
                {
                    // 현재 xDrive.target 값 읽기
                    float currentXDrive = jointBodies[i].xDrive.target;
                    
                    // 현재 Transform euler angles 읽기
                    Vector3 currentEuler = jointBodies[i].transform.localRotation.eulerAngles;
                    
                    // 각 관절의 활성 축에 따라 Transform 각도 선택
                    float currentTransformAngle = 0f;
                    float initialTransformAngle = 0f;
                    string axisName = "";
                    
                    switch (i)
                    {
                        case 0: // Joint 1 - Y축
                            currentTransformAngle = currentEuler.y;
                            initialTransformAngle = initialEulerAngles[i].y;
                            axisName = "Y";
                            break;
                        case 1: // Joint 2 - X축
                            currentTransformAngle = currentEuler.x;
                            initialTransformAngle = initialEulerAngles[i].x;
                            axisName = "X";
                            break;
                        case 2: // Joint 3 - X축
                            currentTransformAngle = currentEuler.x;
                            initialTransformAngle = initialEulerAngles[i].x;
                            axisName = "X";
                            break;
                        case 3: // Joint 4 - X축
                            currentTransformAngle = currentEuler.x;
                            initialTransformAngle = initialEulerAngles[i].x;
                            axisName = "X";
                            break;
                        case 4: // Joint 5 - Y축
                            currentTransformAngle = currentEuler.y;
                            initialTransformAngle = initialEulerAngles[i].y;
                            axisName = "Y";
                            break;
                        case 5: // Joint 6 - X축
                            if (forceLink6Angle)
                            {
                                currentTransformAngle = link6FixedAngle;
                                initialTransformAngle = link6FixedAngle;
                                axisName = "X (Fixed)";
                            }
                            else
                            {
                                currentTransformAngle = currentEuler.x;
                                initialTransformAngle = initialEulerAngles[i].x;
                                axisName = "X";
                            }
                            break;
                    }
                    
                    // 각도 차이 계산 (현재 Transform - 초기 Transform)
                    float deltaTransform = currentTransformAngle - initialTransformAngle;
                    
                    // 360도 경계 처리
                    while (deltaTransform > 180f) deltaTransform -= 360f;
                    while (deltaTransform < -180f) deltaTransform += 360f;
                    
                    // xDrive 변화량 계산
                    float deltaXDrive = currentXDrive - initialXDriveTargets[i];
                    
                    // 안정적인 값 선택 로직 (개선)
                    float finalAngle;
                    
                    // Case 1: 초기 Transform 각도가 비정상적 (0에 가깝거나 360에 가까움)
                    if ((Mathf.Abs(initialTransformAngle) < 1f || Mathf.Abs(initialTransformAngle - 360f) < 1f) 
                        && Mathf.Abs(initialXDriveTargets[i]) > 1f)
                    {
                        // xDrive 값을 신뢰하고 직접 사용
                        finalAngle = currentXDrive;
                        Debug.Log($"[MotionRecorder] J{i+1} {axisName}: Initial Transform unreliable, using xDrive directly: {currentXDrive:F2}°");
                    }
                    // Case 2: 델타가 매우 작을 때 (움직임이 거의 없음)
                    else if (Mathf.Abs(deltaTransform) < 0.01f && Mathf.Abs(deltaXDrive) < 0.01f)
                    {
                        // xDrive 값 직접 사용 (더 신뢰성 높음)
                        finalAngle = currentXDrive;
                    }
                    // Case 3: Transform이 Gimbal Lock 상태 (급격한 변화)
                    else if (Mathf.Abs(deltaTransform) > 90f && Mathf.Abs(deltaXDrive) < 10f)
                    {
                        // xDrive 델타를 사용하여 안정적인 값 계산
                        finalAngle = initialXDriveTargets[i] + deltaXDrive;
                        Debug.Log($"[MotionRecorder] J{i+1} {axisName}: Gimbal Lock detected, using xDrive base: {finalAngle:F2}°");
                    }
                    // Case 4: 일반적인 경우
                    else
                    {
                        // xDrive와 Transform 델타 중 더 작은 변화량 사용
                        if (Mathf.Abs(deltaXDrive) < Mathf.Abs(deltaTransform))
                        {
                            finalAngle = currentXDrive;
                        }
                        else
                        {
                            finalAngle = initialXDriveTargets[i] + deltaTransform;
                        }
                    }
                    
                    // -180~180 범위로 정규화
                    while (finalAngle > 180f) finalAngle -= 360f;
                    while (finalAngle < -180f) finalAngle += 360f;
                    
                    // Transform 오프셋 보정 적용 (선택적)
                    if (useTransformOffsets && offsetCalibrator != null)
                    {
                        angles[i] = offsetCalibrator.ConvertToLogicalAngle(i, finalAngle);
                    }
                    else
                    {
                        angles[i] = finalAngle;
                    }
                    
                    // 디버그 출력 (변화가 있을 때만)
                    if (Mathf.Abs(angles[i] - lastRecordedAngles[i]) > 0.1f)
                    {
                        Debug.Log($"[MotionRecorder] J{i+1} {axisName}: Final={angles[i]:F2}° (Transform={currentTransformAngle:F2}°, xDrive={currentXDrive:F2}°, deltaT={deltaTransform:F2}°, deltaX={deltaXDrive:F2}°)");
                        lastRecordedAngles[i] = angles[i];
                    }
                }
                else
                {
                    angles[i] = 0f;
                }
            }
            
            return angles;
        }
        
        /// <summary>
        /// jointPosition 기반 실제 현재 각도 읽기
        /// </summary>
        protected virtual float[] GetJointPositionAngles()
        {
            float[] angles = new float[6];
            
            for (int i = 0; i < 6; i++)
            {
                if (i < jointBodies.Count && jointBodies[i] != null)
                {
                    if (jointBodies[i].jointType == ArticulationJointType.RevoluteJoint)
                    {
                        // ArticulationBody에서 실제 현재 각도 읽기
                        // 1. xDrive.target 시도 (현재 목표값)
                        float targetAngle = jointBodies[i].xDrive.target;
                        
                        // 2. jointPosition[0] 시도 (실제 현재 위치)
                        float radianAngle = 0f;
                        if (jointBodies[i].jointPosition.dofCount > 0)
                        {
                            radianAngle = jointBodies[i].jointPosition[0];
                        }
                        float positionAngle = radianAngle * Mathf.Rad2Deg;
                        
                        // 3. Transform에서 직접 읽기
                        Vector3 localEuler = jointBodies[i].transform.localRotation.eulerAngles;
                        float transformAngle = 0f;
                        
                        // 각 관절의 회전 축에 따라 적절한 값 선택
                        switch (i)
                        {
                            case 0: // Joint 1 - Y축 회전
                                transformAngle = localEuler.y;
                                if (transformAngle > 180f) transformAngle -= 360f;
                                transformAngle = -transformAngle; // Joint 1 Y축 반전
                                break;
                            case 1: // Joint 2 - X축 회전
                                transformAngle = localEuler.x;
                                if (transformAngle > 180f) transformAngle -= 360f;
                                break;
                            case 2: // Joint 3 - X축 회전
                                transformAngle = localEuler.x;
                                if (transformAngle > 180f) transformAngle -= 360f;
                                // Link3 오프셋 적용
                                if (forceLink3Offset)
                                {
                                    transformAngle += link3OffsetDegrees;
                                    Debug.Log($"[MotionRecorder] Joint 3 offset applied: +{link3OffsetDegrees:F4}° (final: {transformAngle:F4}°)");
                                }
                                break;
                            case 3: // Joint 4 - X축 회전
                                transformAngle = localEuler.x;
                                if (transformAngle > 180f) transformAngle -= 360f;
                                break;
                            case 4: // Joint 5 - Y축 회전
                                transformAngle = localEuler.y;
                                if (transformAngle > 180f) transformAngle -= 360f;
                                transformAngle = -transformAngle; // Y축 반전
                                break;
                            case 5: // Joint 6 - X축 회전
                                if (forceLink6Angle)
                                {
                                    transformAngle = link6FixedAngle;
                                    Debug.Log($"[MotionRecorder] Joint 6 forced to fixed angle: {link6FixedAngle:F4}°");
                                }
                                else
                                {
                                    transformAngle = localEuler.x;
                                    if (transformAngle > 180f) transformAngle -= 360f;
                                }
                                break;
                        }
                        
                        // 디버그: 모든 값 비교
                        Debug.Log($"[MotionRecorder] Joint {i+1}: target={targetAngle:F4}°, position={positionAngle:F4}°, transform={transformAngle:F4}°");
                        
                        // Transform 각도 사용 (가장 신뢰할 수 있음)
                        angles[i] = transformAngle;
                    }
                    else
                    {
                        Debug.LogWarning($"[MotionRecorder] Joint {i+1} is not a revolute joint!");
                        angles[i] = 0f;
                    }
                }
                else
                {
                    Debug.LogWarning($"[MotionRecorder] Joint {i+1} body is null or out of range!");
                    angles[i] = 0f;
                }
            }
            
            // 최종 결과 출력
            string angleString = string.Join(", ", angles.Select(a => a.ToString("F4")));
            Debug.Log($"[MotionRecorder] Final FK angles for recording: [{angleString}]");
            
            return angles;
        }
        
        /// <summary>
        /// xDrive.target 값 기반 각도 읽기 (백업 방식)
        /// </summary>
        protected virtual float[] GetXDriveBasedAngles()
        {
            float[] angles = new float[6];
            
            for (int i = 0; i < 6; i++)
            {
                if (i < jointBodies.Count && jointBodies[i] != null)
                {
                    if (jointBodies[i].jointType == ArticulationJointType.RevoluteJoint)
                    {
                        // xDrive.target 값 가져오기 (가장 신뢰성 높은 값)
                        float rawAngle = jointBodies[i].xDrive.target;
                        
                        // 디버그: 각 관절의 raw 값 출력
                        Debug.Log($"[MotionRecorder] Joint {i+1} raw xDrive.target: {rawAngle:F4}°");
                        
                        // Transform 오프셋 보정을 사용하지 않음 - xDrive.target 값을 그대로 사용
                        // offsetCalibrator가 잘못된 변환을 수행하고 있음
                        angles[i] = rawAngle;
                        
                        // Joint 1 (index 0) Y축 반전 처리 (like Joint 5)
                        if (i == 0)
                        {
                            angles[i] = -rawAngle;  // Joint 1 Y축 반전
                            Debug.Log($"[MotionRecorder] Joint 1 Y-axis inverted: {angles[i]:F4}°");
                        }
                        // Joint 3 (index 2) 오프셋 적용
                        else if (i == 2 && forceLink3Offset)
                        {
                            angles[i] = rawAngle + link3OffsetDegrees;
                            Debug.Log($"[MotionRecorder] Joint 3 offset applied: +{link3OffsetDegrees:F4}° (final: {angles[i]:F4}°)");
                        }
                        // Joint 5 (index 4)만 Y축 반전 처리 필요
                        else if (i == 4)
                        {
                            angles[i] = -rawAngle;  // Joint 5 Y축 반전
                            Debug.Log($"[MotionRecorder] Joint {i+1} Y-axis inverted: {angles[i]:F4}°");
                        }
                        // Joint 6 (index 5) 고정 각도 적용
                        else if (i == 5 && forceLink6Angle)
                        {
                            angles[i] = link6FixedAngle;
                            Debug.Log($"[MotionRecorder] Joint 6 forced to fixed angle: {link6FixedAngle:F4}°");
                        }
                        else
                        {
                            angles[i] = rawAngle;
                        }
                    }
                    else
                    {
                        Debug.LogWarning($"[MotionRecorder] Joint {i+1} is not a revolute joint!");
                        angles[i] = 0f;
                    }
                }
                else
                {
                    Debug.LogWarning($"[MotionRecorder] Joint {i+1} body is null or out of range!");
                    angles[i] = 0f;
                }
            }
            
            // 최종 결과 출력
            string angleString = string.Join(", ", angles.Select(a => a.ToString("F4")));
            Debug.Log($"[MotionRecorder] Final FK angles for recording: [{angleString}]");
            
            return angles;
        }
        
        public virtual YamlMotionData ConvertToYaml(string motionName)
        {
            var yamlData = new YamlMotionData();
            
            // Transform 오프셋 메타데이터 추가
            if (useTransformOffsets && offsetCalibrator != null)
            {
                yamlData.Metadata = new Dictionary<string, object>();
                yamlData.Metadata["transform_offset_applied"] = true;
                yamlData.Metadata["calibration_timestamp"] = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                yamlData.Metadata["unity_version"] = Application.unityVersion;
                
                // 각 관절의 오프셋 정보 저장
                for (int i = 0; i < 6; i++)
                {
                    if (i < jointBodies.Count && jointBodies[i] != null)
                    {
                        float testAngle = 90f; // 테스트 각도
                        float transformAngle = offsetCalibrator.ConvertToTransformAngle(i, testAngle);
                        float offset = transformAngle - testAngle;
                        yamlData.Metadata[$"joint_{i}_offset_deg"] = offset.ToString("F3");
                    }
                }
                
                Debug.Log("[MotionRecorder] Added Transform offset metadata to YAML");
            }
            
            // Check if this is FK or IK based on waypoints
            bool isFKMotion = recordedWaypoints.Count > 0 && recordedWaypoints[0].Type == "joint";
            
            // Set up parameters based on motion type
            var parameters = new MotionParameters();
            if (isFKMotion)
            {
                // FK motion doesn't need cartesian parameters
                parameters.BlendOption = "RADIUS";
                parameters.BlendType = "INTENDED";
            }
            else
            {
                // IK motion parameters
                parameters.ApproachDistanceMm = 120.0f;
                parameters.MotionHeightMm = 120.0f;
                parameters.PathWidthMm = 80.0f;
                parameters.PathDepthMm = 60.0f;
                parameters.LinearSpeedMmS = 40.0f;
                parameters.AccelerationMmS2 = 80.0f;
                parameters.BlendOption = "RADIUS";
                parameters.BlendType = "INTENDED";
            }
            
            var motion = new MotionDefinition
            {
                Name = motionName ?? (isFKMotion ? "joint_from_pendant" : "smooth_path"),
                MotionType = isFKMotion ? "joint_path" : "pb_add_path",
                ExecutionMode = isFKMotion ? "j_add" : "pb_add",
                CoordinateFrame = "robot_base_frame",
                Parameters = parameters,
                Waypoints = new List<Waypoint>(recordedWaypoints)
            };
            
            // Adjust waypoint speeds for smoother motion
            if (motion.Waypoints.Count >= 2)
            {
                // Set last waypoint to slower speed for stopping
                motion.Waypoints[motion.Waypoints.Count - 1].Speed = 10.0f;
                motion.Waypoints[motion.Waypoints.Count - 1].BlendRadius = 0.0f;
                
                // If there are more than 2 waypoints, set second-to-last to decelerate
                if (motion.Waypoints.Count > 2)
                {
                    motion.Waypoints[motion.Waypoints.Count - 2].Speed = 15.0f;
                    motion.Waypoints[motion.Waypoints.Count - 2].BlendRadius = 10.0f;
                }
            }
            
            yamlData.Motions.Add(motion);
            return yamlData;
        }
        
        public async Task<bool> SaveRecordingAsYaml(string fileName)
        {
            var yamlData = ConvertToYaml(System.IO.Path.GetFileNameWithoutExtension(fileName));
            var serializer = GetComponent<YamlMotionSerializer>();
            
            if (serializer == null)
            {
                serializer = gameObject.AddComponent<YamlMotionSerializer>();
            }
            
            // 녹화된 모션은 recorded 폴더에 저장
            return await serializer.SaveYamlFileAsync(yamlData, fileName, SaveContext.Recorded);
        }
    }
}