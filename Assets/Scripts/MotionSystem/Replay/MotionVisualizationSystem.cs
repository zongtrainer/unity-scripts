using System;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using SmartTeaching.MotionSystem.Core;
using SmartTeaching.MotionSystem.IK;

namespace SmartTeaching.MotionSystem.Replay
{
    /// <summary>
    /// 모션 시각화 시스템
    /// 모션 재생 중 궤적, 고스트 프레임, 속도 벡터 등을 시각화합니다.
    /// </summary>
    public class MotionVisualizationSystem : MonoBehaviour
    {
        [Header("Visualization Settings")]
        public bool showTrajectory = true;
        public bool showGhostFrames = true;
        public bool showVelocityVectors = false;
        public bool showWorkspace = true;
        public bool showKeyframeMarkers = false;
        
        [Header("Trajectory")]
        public LineRenderer trajectoryLine;
        public Gradient trajectoryGradient;
        public float trajectoryWidth = 0.02f;
        public int trajectoryResolution = 100;
        public bool showFutureTrajectory = true;
        public float futureTrajectoryAlpha = 0.5f;
        
        [Header("Ghost Frames")]
        public GameObject ghostRobotPrefab;
        public int maxGhostFrames = 5;
        public float ghostAlpha = 0.3f;
        public float ghostInterval = 0.5f; // seconds between ghosts
        public Color pastGhostColor = new Color(0.5f, 0.5f, 1f, 0.3f); // Blue
        public Color futureGhostColor = new Color(0.5f, 1f, 0.5f, 0.3f); // Green
        
        [Header("Velocity Vectors")]
        public GameObject velocityArrowPrefab;
        public float velocityScale = 0.1f;
        public Gradient velocityGradient;
        public float maxVelocityDisplay = 180f; // degrees/sec
        
        [Header("Workspace")]
        public Material workspaceMaterial;
        public Color workspaceColor = new Color(0, 1, 1, 0.1f);
        public bool showWorkspaceGrid = true;
        public float gridSpacing = 0.1f; // 10cm
        
        [Header("Keyframe Markers")]
        public GameObject keyframeMarkerPrefab;
        public float markerSize = 0.05f;
        public Color keyframeColor = Color.yellow;
        
        // 내부 컴포넌트
        private List<GameObject> ghostRobots;
        private List<GameObject> velocityArrows;
        private List<GameObject> keyframeMarkers;
        private GameObject workspaceVisualizer;
        private LineRenderer futureTrajectoryLine;
        private MotionDataJson currentMotion;
        private MotionReplayEngine replayEngine;
        private IKFKConverter ikfkConverter;
        
        // 캐시
        private List<Vector3> trajectoryPoints;
        private Dictionary<float, Vector3> keyframePositions;
        
        void Awake()
        {
            ghostRobots = new List<GameObject>();
            velocityArrows = new List<GameObject>();
            keyframeMarkers = new List<GameObject>();
            trajectoryPoints = new List<Vector3>();
            keyframePositions = new Dictionary<float, Vector3>();
            
            // 컴포넌트 참조
            replayEngine = GetComponent<MotionReplayEngine>();
            if (replayEngine == null)
            {
                replayEngine = GetComponentInParent<MotionReplayEngine>();
            }
            
            ikfkConverter = GetComponent<IKFKConverter>();
            if (ikfkConverter == null)
            {
                ikfkConverter = gameObject.AddComponent<IKFKConverter>();
            }
        }
        
        void Start()
        {
            // Replay Engine 이벤트 구독
            if (replayEngine != null)
            {
                replayEngine.OnFrameChanged += OnFrameChanged;
                replayEngine.OnStateChanged += OnPlaybackStateChanged;
            }
            
            // 시각화 컴포넌트 초기화
            InitializeVisualizationComponents();
        }
        
        void OnDestroy()
        {
            // 이벤트 구독 해제
            if (replayEngine != null)
            {
                replayEngine.OnFrameChanged -= OnFrameChanged;
                replayEngine.OnStateChanged -= OnPlaybackStateChanged;
            }
            
            // 생성된 오브젝트 정리
            CleanupVisualization();
        }
        
        /// <summary>
        /// 시각화 초기화
        /// </summary>
        public void InitializeVisualization(MotionDataJson motion)
        {
            if (motion == null)
            {
                Debug.LogWarning("[Visualization] Cannot initialize with null motion");
                return;
            }
            
            currentMotion = motion;
            
            // 각 시각화 요소 생성
            if (showTrajectory)
            {
                GenerateTrajectory();
            }
            
            if (showGhostFrames)
            {
                CreateGhostFrames();
            }
            
            if (showVelocityVectors)
            {
                CreateVelocityVectors();
            }
            
            if (showWorkspace)
            {
                CreateWorkspaceVisualization();
            }
            
            if (showKeyframeMarkers)
            {
                CreateKeyframeMarkers();
            }
            
            Debug.Log($"[Visualization] Initialized for motion with {motion.motion?.keyframes?.Count ?? 0} keyframes");
        }
        
        /// <summary>
        /// 시각화 컴포넌트 초기화
        /// </summary>
        private void InitializeVisualizationComponents()
        {
            // 궤적 라인 렌더러
            if (trajectoryLine == null)
            {
                GameObject trajectoryObj = new GameObject("TrajectoryLine");
                trajectoryObj.transform.SetParent(transform);
                trajectoryLine = trajectoryObj.AddComponent<LineRenderer>();
                ConfigureLineRenderer(trajectoryLine, trajectoryGradient, trajectoryWidth);
            }
            
            // 미래 궤적 라인 렌더러
            if (showFutureTrajectory && futureTrajectoryLine == null)
            {
                GameObject futureTrajectoryObj = new GameObject("FutureTrajectoryLine");
                futureTrajectoryObj.transform.SetParent(transform);
                futureTrajectoryLine = futureTrajectoryObj.AddComponent<LineRenderer>();
                
                // 미래 궤적은 반투명하게
                Gradient futureGradient = new Gradient();
                GradientColorKey[] colorKeys = trajectoryGradient.colorKeys;
                GradientAlphaKey[] alphaKeys = new GradientAlphaKey[2];
                alphaKeys[0] = new GradientAlphaKey(futureTrajectoryAlpha, 0);
                alphaKeys[1] = new GradientAlphaKey(futureTrajectoryAlpha, 1);
                futureGradient.SetKeys(colorKeys, alphaKeys);
                
                ConfigureLineRenderer(futureTrajectoryLine, futureGradient, trajectoryWidth * 0.8f);
            }
        }
        
        /// <summary>
        /// LineRenderer 설정
        /// </summary>
        private void ConfigureLineRenderer(LineRenderer lineRenderer, Gradient gradient, float width)
        {
            lineRenderer.material = new Material(Shader.Find("Sprites/Default"));
            lineRenderer.widthMultiplier = width;
            lineRenderer.colorGradient = gradient;
            lineRenderer.useWorldSpace = true;
            lineRenderer.numCapVertices = 5;
            lineRenderer.numCornerVertices = 5;
        }
        
        /// <summary>
        /// 궤적 생성
        /// </summary>
        private void GenerateTrajectory()
        {
            if (trajectoryLine == null || currentMotion?.motion?.keyframes == null) return;
            
            trajectoryPoints.Clear();
            keyframePositions.Clear();
            
            var frames = currentMotion.motion.keyframes;
            float duration = currentMotion.motion.duration;
            
            if (duration <= 0 || frames.Count < 2) return;
            
            float timeStep = duration / trajectoryResolution;
            
            // 전체 궤적 포인트 생성
            for (float t = 0; t <= duration; t += timeStep)
            {
                var frame = GetFrameAtTime(t);
                if (frame != null)
                {
                    Vector3 position = GetFramePosition(frame);
                    trajectoryPoints.Add(position);
                    
                    // 키프레임 위치 저장
                    if (frame.ikData != null)
                    {
                        keyframePositions[frame.time] = position;
                    }
                }
            }
            
            // 마지막 프레임 확실히 포함
            if (frames.Count > 0)
            {
                var lastFrame = frames[frames.Count - 1];
                Vector3 lastPos = GetFramePosition(lastFrame);
                if (trajectoryPoints.Count == 0 || Vector3.Distance(trajectoryPoints[trajectoryPoints.Count - 1], lastPos) > 0.001f)
                {
                    trajectoryPoints.Add(lastPos);
                }
            }
            
            // LineRenderer에 적용
            trajectoryLine.positionCount = trajectoryPoints.Count;
            trajectoryLine.SetPositions(trajectoryPoints.ToArray());
            
            Debug.Log($"[Visualization] Generated trajectory with {trajectoryPoints.Count} points");
        }
        
        /// <summary>
        /// 고스트 프레임 생성
        /// </summary>
        private void CreateGhostFrames()
        {
            // 기존 고스트 제거
            foreach (var ghost in ghostRobots)
            {
                if (ghost != null) Destroy(ghost);
            }
            ghostRobots.Clear();
            
            // 고스트 로봇 프리팹 확인
            if (ghostRobotPrefab == null)
            {
                Debug.LogWarning("[Visualization] Ghost robot prefab not assigned, creating simple representation");
                CreateSimpleGhostRepresentation();
                return;
            }
            
            // 새 고스트 생성
            for (int i = 0; i < maxGhostFrames; i++)
            {
                GameObject ghost = Instantiate(ghostRobotPrefab, transform);
                ghost.name = $"GhostRobot_{i}";
                
                // 고스트 설정
                ConfigureGhostRobot(ghost, i);
                
                ghostRobots.Add(ghost);
                ghost.SetActive(false);
            }
            
            Debug.Log($"[Visualization] Created {maxGhostFrames} ghost frames");
        }
        
        /// <summary>
        /// 간단한 고스트 표현 생성
        /// </summary>
        private void CreateSimpleGhostRepresentation()
        {
            for (int i = 0; i < maxGhostFrames; i++)
            {
                GameObject ghost = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ghost.name = $"GhostMarker_{i}";
                ghost.transform.SetParent(transform);
                ghost.transform.localScale = Vector3.one * 0.1f;
                
                // 렌더러 설정
                Renderer renderer = ghost.GetComponent<Renderer>();
                if (renderer != null)
                {
                    Material mat = new Material(Shader.Find("Standard"));
                    mat.color = i < maxGhostFrames / 2 ? pastGhostColor : futureGhostColor;
                    mat.SetFloat("_Mode", 3); // Transparent mode
                    mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite", 0);
                    mat.DisableKeyword("_ALPHATEST_ON");
                    mat.EnableKeyword("_ALPHABLEND_ON");
                    mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    mat.renderQueue = 3000;
                    renderer.material = mat;
                }
                
                ghostRobots.Add(ghost);
                ghost.SetActive(false);
            }
        }
        
        /// <summary>
        /// 고스트 로봇 설정
        /// </summary>
        private void ConfigureGhostRobot(GameObject ghost, int index)
        {
            // 모든 렌더러 찾기
            Renderer[] renderers = ghost.GetComponentsInChildren<Renderer>();
            
            // 고스트 색상 및 투명도 설정
            Color ghostColor = index < maxGhostFrames / 2 ? pastGhostColor : futureGhostColor;
            float alpha = ghostAlpha * (1f - (float)Math.Abs(index - maxGhostFrames / 2) / (maxGhostFrames / 2));
            
            foreach (var renderer in renderers)
            {
                // 머테리얼 복사
                Material mat = new Material(renderer.material);
                
                // 투명도 설정
                if (mat.HasProperty("_Color"))
                {
                    Color color = mat.color;
                    color.a = alpha;
                    mat.color = color * ghostColor;
                }
                
                // 투명 렌더링 설정
                mat.SetFloat("_Mode", 3); // Transparent
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = 3000;
                
                renderer.material = mat;
            }
            
            // 물리 비활성화
            Collider[] colliders = ghost.GetComponentsInChildren<Collider>();
            foreach (var collider in colliders)
            {
                collider.enabled = false;
            }
            
            // ArticulationBody 비활성화
            ArticulationBody[] articulations = ghost.GetComponentsInChildren<ArticulationBody>();
            foreach (var articulation in articulations)
            {
                articulation.enabled = false;
            }
        }
        
        /// <summary>
        /// 고스트 프레임 업데이트
        /// </summary>
        public void UpdateGhostFrames(float currentTime)
        {
            if (!showGhostFrames || ghostRobots == null || currentMotion == null) return;
            
            int ghostIndex = 0;
            int halfGhosts = maxGhostFrames / 2;
            
            // 과거 고스트
            for (int i = 1; i <= halfGhosts && ghostIndex < ghostRobots.Count; i++)
            {
                float ghostTime = currentTime - (ghostInterval * i);
                if (ghostTime >= 0)
                {
                    UpdateGhostAtTime(ghostRobots[ghostIndex], ghostTime, true);
                    ghostIndex++;
                }
            }
            
            // 미래 고스트
            for (int i = 1; i <= halfGhosts && ghostIndex < ghostRobots.Count; i++)
            {
                float ghostTime = currentTime + (ghostInterval * i);
                if (ghostTime <= currentMotion.motion.duration)
                {
                    UpdateGhostAtTime(ghostRobots[ghostIndex], ghostTime, false);
                    ghostIndex++;
                }
            }
            
            // 사용하지 않는 고스트 비활성화
            for (int i = ghostIndex; i < ghostRobots.Count; i++)
            {
                ghostRobots[i].SetActive(false);
            }
        }
        
        /// <summary>
        /// 특정 시간의 고스트 업데이트
        /// </summary>
        private void UpdateGhostAtTime(GameObject ghost, float time, bool isPast)
        {
            if (ghost == null || currentMotion == null) return;
            
            var frame = GetFrameAtTime(time);
            if (frame == null) return;
            
            ghost.SetActive(true);
            
            // 위치 설정
            Vector3 position = GetFramePosition(frame);
            ghost.transform.position = position;
            
            // 회전 설정 (IK 데이터 사용)
            if (frame.ikData != null)
            {
                ghost.transform.rotation = frame.ikData.rotation.ToQuaternion();
            }
            
            // FK 데이터가 있고 고스트가 완전한 로봇 모델인 경우
            if (frame.fkData != null && ghost.GetComponent<ArticulationBody>() != null)
            {
                ApplyFKToGhost(ghost, frame.fkData);
            }
        }
        
        /// <summary>
        /// FK 데이터를 고스트에 적용
        /// </summary>
        private void ApplyFKToGhost(GameObject ghost, FKData fkData)
        {
            // 간단한 구현 - 실제 로봇 구조에 맞게 수정 필요
            Transform[] joints = ghost.GetComponentsInChildren<Transform>()
                .Where(t => t.name.Contains("Joint") || t.name.Contains("Link"))
                .ToArray();
                
            for (int i = 0; i < joints.Length && i < fkData.jointAngles.Length; i++)
            {
                joints[i].localRotation = Quaternion.Euler(0, 0, fkData.jointAngles[i]);
            }
        }
        
        /// <summary>
        /// 속도 벡터 생성
        /// </summary>
        private void CreateVelocityVectors()
        {
            // 기존 화살표 제거
            foreach (var arrow in velocityArrows)
            {
                if (arrow != null) Destroy(arrow);
            }
            velocityArrows.Clear();
            
            // 화살표 프리팹 확인
            if (velocityArrowPrefab == null)
            {
                CreateSimpleVelocityArrows();
                return;
            }
            
            // 각 조인트에 대한 속도 벡터 화살표 생성 (6-DOF)
            for (int i = 0; i < 6; i++)
            {
                GameObject arrow = Instantiate(velocityArrowPrefab, transform);
                arrow.name = $"VelocityArrow_Joint{i}";
                velocityArrows.Add(arrow);
                arrow.SetActive(false);
            }
        }
        
        /// <summary>
        /// 간단한 속도 화살표 생성
        /// </summary>
        private void CreateSimpleVelocityArrows()
        {
            for (int i = 0; i < 6; i++)
            {
                GameObject arrow = new GameObject($"VelocityArrow_Joint{i}");
                arrow.transform.SetParent(transform);
                
                // 화살표 시각화 (간단한 라인)
                LineRenderer line = arrow.AddComponent<LineRenderer>();
                line.material = new Material(Shader.Find("Sprites/Default"));
                line.widthMultiplier = 0.01f;
                line.positionCount = 2;
                
                velocityArrows.Add(arrow);
                arrow.SetActive(false);
            }
        }
        
        /// <summary>
        /// 속도 벡터 업데이트
        /// </summary>
        public void UpdateVelocityVectors(Core.MotionKeyframe frame)
        {
            if (!showVelocityVectors || velocityArrows == null || frame == null) return;
            
            if (frame.fkData?.jointVelocities != null)
            {
                for (int i = 0; i < velocityArrows.Count && i < frame.fkData.jointVelocities.Length; i++)
                {
                    float velocity = frame.fkData.jointVelocities[i];
                    
                    // 속도가 있을 때만 표시
                    bool showArrow = Mathf.Abs(velocity) > 0.01f;
                    velocityArrows[i].SetActive(showArrow);
                    
                    if (showArrow)
                    {
                        // 화살표 크기와 색상 설정
                        float normalizedVel = Mathf.Clamp01(Mathf.Abs(velocity) / maxVelocityDisplay);
                        Vector3 scale = Vector3.one * (normalizedVel * velocityScale);
                        velocityArrows[i].transform.localScale = scale;
                        
                        // 속도에 따른 색상
                        if (velocityGradient != null)
                        {
                            Color arrowColor = velocityGradient.Evaluate(normalizedVel);
                            SetArrowColor(velocityArrows[i], arrowColor);
                        }
                        
                        // 방향 설정
                        velocityArrows[i].transform.rotation = Quaternion.LookRotation(
                            velocity > 0 ? Vector3.forward : Vector3.back
                        );
                    }
                }
            }
        }
        
        /// <summary>
        /// 화살표 색상 설정
        /// </summary>
        private void SetArrowColor(GameObject arrow, Color color)
        {
            Renderer renderer = arrow.GetComponent<Renderer>();
            if (renderer != null && renderer.material != null)
            {
                renderer.material.color = color;
            }
            
            LineRenderer line = arrow.GetComponent<LineRenderer>();
            if (line != null)
            {
                line.startColor = color;
                line.endColor = color;
            }
        }
        
        /// <summary>
        /// 작업 공간 시각화 생성
        /// </summary>
        private void CreateWorkspaceVisualization()
        {
            if (workspaceVisualizer != null)
            {
                Destroy(workspaceVisualizer);
            }
            
            workspaceVisualizer = new GameObject("WorkspaceVisualization");
            workspaceVisualizer.transform.SetParent(transform);
            
            // 작업 공간 경계 계산
            if (currentMotion?.motion?.statistics != null)
            {
                var stats = currentMotion.motion.statistics;
                
                // 바운딩 박스 생성
                CreateWorkspaceBoundingBox(stats);
                
                // 그리드 생성
                if (showWorkspaceGrid)
                {
                    CreateWorkspaceGrid(stats);
                }
            }
        }
        
        /// <summary>
        /// 작업 공간 바운딩 박스 생성
        /// </summary>
        private void CreateWorkspaceBoundingBox(MotionStatistics stats)
        {
            // 간단한 바운딩 박스 시각화
            GameObject boundingBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
            boundingBox.name = "WorkspaceBounds";
            boundingBox.transform.SetParent(workspaceVisualizer.transform);
            
            // 크기 설정 (통계 기반 또는 기본값)
            Vector3 size = new Vector3(2f, 2f, 2f); // 기본 2m x 2m x 2m
            boundingBox.transform.localScale = size;
            boundingBox.transform.position = Vector3.zero;
            
            // 머테리얼 설정
            Renderer renderer = boundingBox.GetComponent<Renderer>();
            if (renderer != null)
            {
                if (workspaceMaterial != null)
                {
                    renderer.material = workspaceMaterial;
                }
                else
                {
                    Material mat = new Material(Shader.Find("Standard"));
                    mat.color = workspaceColor;
                    mat.SetFloat("_Mode", 3); // Transparent
                    mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite", 0);
                    mat.DisableKeyword("_ALPHATEST_ON");
                    mat.EnableKeyword("_ALPHABLEND_ON");
                    mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    mat.renderQueue = 3000;
                    renderer.material = mat;
                }
            }
            
            // 콜라이더 제거
            Collider collider = boundingBox.GetComponent<Collider>();
            if (collider != null)
            {
                Destroy(collider);
            }
        }
        
        /// <summary>
        /// 작업 공간 그리드 생성
        /// </summary>
        private void CreateWorkspaceGrid(MotionStatistics stats)
        {
            GameObject grid = new GameObject("WorkspaceGrid");
            grid.transform.SetParent(workspaceVisualizer.transform);
            
            // 그리드 라인 생성
            float gridSize = 2f; // 2m x 2m
            int gridLines = Mathf.CeilToInt(gridSize / gridSpacing);
            
            // X-Z 평면 그리드
            for (int i = 0; i <= gridLines; i++)
            {
                float pos = -gridSize / 2f + i * gridSpacing;
                
                // X 방향 라인
                CreateGridLine(
                    new Vector3(-gridSize / 2f, 0, pos),
                    new Vector3(gridSize / 2f, 0, pos),
                    grid.transform
                );
                
                // Z 방향 라인
                CreateGridLine(
                    new Vector3(pos, 0, -gridSize / 2f),
                    new Vector3(pos, 0, gridSize / 2f),
                    grid.transform
                );
            }
        }
        
        /// <summary>
        /// 그리드 라인 생성
        /// </summary>
        private void CreateGridLine(Vector3 start, Vector3 end, Transform parent)
        {
            GameObject lineObj = new GameObject("GridLine");
            lineObj.transform.SetParent(parent);
            
            LineRenderer line = lineObj.AddComponent<LineRenderer>();
            line.material = new Material(Shader.Find("Sprites/Default"));
            line.startColor = new Color(workspaceColor.r, workspaceColor.g, workspaceColor.b, 0.2f);
            line.endColor = line.startColor;
            line.widthMultiplier = 0.002f;
            line.positionCount = 2;
            line.SetPosition(0, start);
            line.SetPosition(1, end);
        }
        
        /// <summary>
        /// 키프레임 마커 생성
        /// </summary>
        private void CreateKeyframeMarkers()
        {
            // 기존 마커 제거
            foreach (var marker in keyframeMarkers)
            {
                if (marker != null) Destroy(marker);
            }
            keyframeMarkers.Clear();
            
            if (currentMotion?.motion?.keyframes == null) return;
            
            // 키프레임 위치에 마커 생성
            foreach (var keyframe in currentMotion.motion.keyframes)
            {
                GameObject marker = CreateKeyframeMarker(keyframe);
                if (marker != null)
                {
                    keyframeMarkers.Add(marker);
                }
            }
        }
        
        /// <summary>
        /// 개별 키프레임 마커 생성
        /// </summary>
        private GameObject CreateKeyframeMarker(Core.MotionKeyframe keyframe)
        {
            if (keyframeMarkerPrefab != null)
            {
                GameObject marker = Instantiate(keyframeMarkerPrefab, transform);
                marker.name = $"KeyframeMarker_{keyframe.time:F2}s";
                marker.transform.position = GetFramePosition(keyframe);
                return marker;
            }
            else
            {
                // 간단한 구 마커 생성
                GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                marker.name = $"KeyframeMarker_{keyframe.time:F2}s";
                marker.transform.SetParent(transform);
                marker.transform.position = GetFramePosition(keyframe);
                marker.transform.localScale = Vector3.one * markerSize;
                
                // 색상 설정
                Renderer renderer = marker.GetComponent<Renderer>();
                if (renderer != null)
                {
                    renderer.material.color = keyframeColor;
                }
                
                // 콜라이더 제거
                Collider collider = marker.GetComponent<Collider>();
                if (collider != null)
                {
                    Destroy(collider);
                }
                
                return marker;
            }
        }
        
        /// <summary>
        /// 시각화 새로고침
        /// </summary>
        public void RefreshVisualization()
        {
            if (currentMotion == null) return;
            
            CleanupVisualization();
            InitializeVisualization(currentMotion);
        }
        
        /// <summary>
        /// 고스트 투명도 업데이트
        /// </summary>
        public void UpdateGhostOpacity()
        {
            foreach (var ghost in ghostRobots)
            {
                if (ghost != null)
                {
                    Renderer[] renderers = ghost.GetComponentsInChildren<Renderer>();
                    foreach (var renderer in renderers)
                    {
                        if (renderer.material.HasProperty("_Color"))
                        {
                            Color color = renderer.material.color;
                            color.a = ghostAlpha;
                            renderer.material.color = color;
                        }
                    }
                }
            }
        }
        
        /// <summary>
        /// 시각화 정리
        /// </summary>
        private void CleanupVisualization()
        {
            // 고스트 제거
            foreach (var ghost in ghostRobots)
            {
                if (ghost != null) Destroy(ghost);
            }
            ghostRobots.Clear();
            
            // 속도 벡터 제거
            foreach (var arrow in velocityArrows)
            {
                if (arrow != null) Destroy(arrow);
            }
            velocityArrows.Clear();
            
            // 키프레임 마커 제거
            foreach (var marker in keyframeMarkers)
            {
                if (marker != null) Destroy(marker);
            }
            keyframeMarkers.Clear();
            
            // 작업 공간 시각화 제거
            if (workspaceVisualizer != null)
            {
                Destroy(workspaceVisualizer);
            }
        }
        
        /// <summary>
        /// 프레임 변경 이벤트 처리
        /// </summary>
        private void OnFrameChanged(Core.MotionKeyframe frame)
        {
            if (frame == null) return;
            
            // 현재 시간의 고스트 업데이트
            UpdateGhostFrames(frame.time);
            
            // 속도 벡터 업데이트
            UpdateVelocityVectors(frame);
            
            // 현재 시간의 궤적 하이라이트 업데이트
            UpdateTrajectoryHighlight(frame.time);
        }
        
        /// <summary>
        /// 재생 상태 변경 처리
        /// </summary>
        private void OnPlaybackStateChanged(MotionReplayEngine.PlaybackState state)
        {
            // 상태에 따른 시각화 조정
            switch (state)
            {
                case MotionReplayEngine.PlaybackState.Stopped:
                    // 모든 고스트 숨기기
                    foreach (var ghost in ghostRobots)
                    {
                        if (ghost != null) ghost.SetActive(false);
                    }
                    break;
                    
                case MotionReplayEngine.PlaybackState.Playing:
                    // 시각화 활성화
                    break;
            }
        }
        
        /// <summary>
        /// 궤적 하이라이트 업데이트
        /// </summary>
        private void UpdateTrajectoryHighlight(float currentTime)
        {
            if (!showFutureTrajectory || futureTrajectoryLine == null || currentMotion == null)
                return;
                
            // 현재 시간 이후의 궤적 표시
            List<Vector3> futurePoints = new List<Vector3>();
            float duration = currentMotion.motion.duration;
            float timeStep = (duration - currentTime) / 50f; // 50개 포인트
            
            for (float t = currentTime; t <= duration; t += timeStep)
            {
                var frame = GetFrameAtTime(t);
                if (frame != null)
                {
                    futurePoints.Add(GetFramePosition(frame));
                }
            }
            
            if (futurePoints.Count > 0)
            {
                futureTrajectoryLine.positionCount = futurePoints.Count;
                futureTrajectoryLine.SetPositions(futurePoints.ToArray());
                futureTrajectoryLine.enabled = true;
            }
            else
            {
                futureTrajectoryLine.enabled = false;
            }
        }
        
        /// <summary>
        /// 특정 시간의 프레임 가져오기
        /// </summary>
        private Core.MotionKeyframe GetFrameAtTime(float time)
        {
            if (currentMotion?.motion?.keyframes == null) return null;
            
            var frames = currentMotion.motion.keyframes;
            
            // 정확한 프레임 찾기
            for (int i = 0; i < frames.Count - 1; i++)
            {
                if (time >= frames[i].time && time < frames[i + 1].time)
                {
                    // 보간
                    float t = (time - frames[i].time) / (frames[i + 1].time - frames[i].time);
                    return InterpolateFrames(frames[i], frames[i + 1], t);
                }
            }
            
            // 마지막 프레임
            if (time >= frames[frames.Count - 1].time)
            {
                return frames[frames.Count - 1];
            }
            
            // 첫 프레임
            return frames[0];
        }
        
        /// <summary>
        /// 프레임 보간
        /// </summary>
        private Core.MotionKeyframe InterpolateFrames(Core.MotionKeyframe f1, Core.MotionKeyframe f2, float t)
        {
            Core.MotionKeyframe interpolated = new Core.MotionKeyframe
            {
                time = Mathf.Lerp(f1.time, f2.time, t)
            };
            
            // IK 데이터 보간
            if (f1.ikData != null && f2.ikData != null)
            {
                interpolated.ikData = new IKData
                {
                    position = new Vector3Json(Vector3.Lerp(
                        f1.ikData.position.ToVector3(),
                        f2.ikData.position.ToVector3(),
                        t
                    )),
                    rotation = new QuaternionJson(Quaternion.Slerp(
                        f1.ikData.rotation.ToQuaternion(),
                        f2.ikData.rotation.ToQuaternion(),
                        t
                    ))
                };
            }
            
            return interpolated;
        }
        
        /// <summary>
        /// 프레임 위치 가져오기
        /// </summary>
        private Vector3 GetFramePosition(Core.MotionKeyframe frame)
        {
            if (frame?.ikData != null)
            {
                return frame.ikData.position.ToVector3();
            }
            return Vector3.zero;
        }
    }
}