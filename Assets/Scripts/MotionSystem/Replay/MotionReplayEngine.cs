using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using SmartTeaching.MotionSystem.Core;
using SmartTeaching.MotionSystem.IK;
using System.Linq;

namespace SmartTeaching.MotionSystem.Replay
{
    /// <summary>
    /// 모션 리플레이 엔진
    /// 녹화된 모션을 실시간으로 재생하고 제어합니다.
    /// </summary>
    public class MotionReplayEngine : MonoBehaviour
    {
        [Header("Replay Configuration")]
        public ReplayMode mode = ReplayMode.Normal;
        public float playbackSpeed = 1.0f;
        public bool autoLoop = false;
        public bool showTrajectory = true;
        
        [Header("Performance")]
        public int frameBufferSize = 300;
        public float interpolationQuality = 1.0f;
        
        [Header("Robot Reference")]
        public Transform robotBase;
        public ArticulationBody[] jointArticulations;
        
        // 재생 상태
        public enum PlaybackState
        {
            Stopped,
            Playing,
            Paused,
            Seeking,
            Buffering
        }
        
        public enum ReplayMode
        {
            Normal,        // 일반 재생
            Loop,          // 전체 반복
            PingPong,      // 왕복 재생
            Section,       // 구간 반복
            Frame          // 프레임 단위
        }
        
        // 이벤트
        public event Action<PlaybackState> OnStateChanged;
        public event Action<float> OnProgressChanged;
        public event Action<Core.MotionKeyframe> OnFrameChanged;
        public event Action OnPlaybackComplete;
        
        // 내부 상태
        private MotionDataJson currentMotion;
        private PlaybackState currentState = PlaybackState.Stopped;
        private float currentTime = 0f;
        private float sectionStartTime = 0f;
        private float sectionEndTime = 0f;
        private int currentFrameIndex = 0;
        private IKFKConverter ikfkConverter;
        private bool isPingPongForward = true;
        
        // 프로퍼티
        public float CurrentTime => currentTime;
        public float Duration => currentMotion?.motion?.duration ?? 0f;
        public PlaybackState State => currentState;
        public float Progress => Duration > 0 ? currentTime / Duration : 0f;
        
        void Awake()
        {
            // IK/FK 컨버터 초기화
            ikfkConverter = GetComponent<IKFKConverter>();
            if (ikfkConverter == null)
            {
                ikfkConverter = gameObject.AddComponent<IKFKConverter>();
            }
            
            // 조인트 참조 자동 설정
            if (jointArticulations == null || jointArticulations.Length == 0)
            {
                FindJointArticulations();
            }
        }
        
        void Start()
        {
            // 초기 상태 설정
            currentState = PlaybackState.Stopped;
        }
        
        /// <summary>
        /// 모션 데이터 로드
        /// </summary>
        public void LoadMotion(MotionDataJson motion)
        {
            if (motion == null)
            {
                Debug.LogError("[ReplayEngine] Cannot load null motion");
                return;
            }
            
            currentMotion = motion;
            currentTime = 0f;
            currentFrameIndex = 0;
            sectionStartTime = 0f;
            sectionEndTime = motion.motion?.duration ?? 0f;
            
            // 프레임 버퍼 준비
            PreloadFrames();
            
            // 시각화 업데이트
            UpdateVisualization();
            
            Debug.Log($"[ReplayEngine] Loaded motion: {motion.metadata?.description} " +
                     $"(Duration: {motion.motion?.duration:F2}s, Frames: {motion.motion?.keyframes?.Count})");
        }
        
        /// <summary>
        /// 재생 시작
        /// </summary>
        public void Play()
        {
            if (currentMotion == null)
            {
                Debug.LogWarning("[ReplayEngine] No motion loaded");
                return;
            }
            
            if (currentState == PlaybackState.Playing)
            {
                Debug.Log("[ReplayEngine] Already playing");
                return;
            }
            
            currentState = PlaybackState.Playing;
            OnStateChanged?.Invoke(currentState);
            
            StartCoroutine(PlaybackCoroutine());
            Debug.Log($"[ReplayEngine] Started playback at {playbackSpeed}x speed");
        }
        
        /// <summary>
        /// 재생 일시정지
        /// </summary>
        public void Pause()
        {
            if (currentState == PlaybackState.Playing)
            {
                currentState = PlaybackState.Paused;
                OnStateChanged?.Invoke(currentState);
                Debug.Log($"[ReplayEngine] Paused at {currentTime:F2}s");
            }
        }
        
        /// <summary>
        /// 재생 정지
        /// </summary>
        public void Stop()
        {
            StopAllCoroutines();
            
            currentState = PlaybackState.Stopped;
            currentTime = 0f;
            currentFrameIndex = 0;
            isPingPongForward = true;
            
            OnStateChanged?.Invoke(currentState);
            ResetRobotPose();
            
            Debug.Log("[ReplayEngine] Stopped");
        }
        
        /// <summary>
        /// 특정 시간으로 이동
        /// </summary>
        public void Seek(float time)
        {
            if (currentMotion == null) return;
            
            currentTime = Mathf.Clamp(time, 0f, currentMotion.motion.duration);
            currentFrameIndex = GetFrameIndexAtTime(currentTime);
            
            ApplyFrameAtTime(currentTime);
            OnProgressChanged?.Invoke(GetProgress());
            
            Debug.Log($"[ReplayEngine] Seeked to {currentTime:F2}s");
        }
        
        /// <summary>
        /// 재생 속도 설정
        /// </summary>
        public void SetPlaybackSpeed(float speed)
        {
            playbackSpeed = Mathf.Clamp(speed, 0.1f, 4.0f);
            Debug.Log($"[ReplayEngine] Playback speed: {playbackSpeed}x");
        }
        
        /// <summary>
        /// 구간 반복 설정
        /// </summary>
        public void SetLoopSection(float startTime, float endTime)
        {
            if (currentMotion == null) return;
            
            sectionStartTime = Mathf.Max(0f, startTime);
            sectionEndTime = Mathf.Min(currentMotion.motion.duration, endTime);
            
            if (sectionEndTime <= sectionStartTime)
            {
                Debug.LogWarning("[ReplayEngine] Invalid loop section");
                return;
            }
            
            mode = ReplayMode.Section;
            Debug.Log($"[ReplayEngine] Loop section: {sectionStartTime:F2}s - {sectionEndTime:F2}s");
        }
        
        /// <summary>
        /// 프레임 단위 이동
        /// </summary>
        public void StepFrame(int direction)
        {
            if (currentMotion == null || currentMotion.motion.keyframes == null) return;
            
            var frames = currentMotion.motion.keyframes;
            currentFrameIndex = Mathf.Clamp(currentFrameIndex + direction, 0, frames.Count - 1);
            
            if (currentFrameIndex >= 0 && currentFrameIndex < frames.Count)
            {
                var frame = frames[currentFrameIndex];
                currentTime = frame.time;
                ApplyFrameToRobot(frame);
                OnFrameChanged?.Invoke(frame);
                OnProgressChanged?.Invoke(GetProgress());
            }
        }
        
        /// <summary>
        /// 재생 코루틴
        /// </summary>
        private IEnumerator PlaybackCoroutine()
        {
            while (currentState == PlaybackState.Playing)
            {
                // 시간 업데이트
                float deltaTime = Time.deltaTime * playbackSpeed;
                
                // PingPong 모드 방향 처리
                if (mode == ReplayMode.PingPong)
                {
                    deltaTime *= isPingPongForward ? 1 : -1;
                }
                
                currentTime += deltaTime;
                
                // 모드별 처리
                switch (mode)
                {
                    case ReplayMode.Normal:
                        if (currentTime >= currentMotion.motion.duration)
                        {
                            if (autoLoop)
                            {
                                currentTime = 0f;
                            }
                            else
                            {
                                Stop();
                                OnPlaybackComplete?.Invoke();
                                yield break;
                            }
                        }
                        break;
                        
                    case ReplayMode.Loop:
                        if (currentTime >= currentMotion.motion.duration)
                        {
                            currentTime = 0f;
                        }
                        break;
                        
                    case ReplayMode.PingPong:
                        if (currentTime >= currentMotion.motion.duration)
                        {
                            currentTime = currentMotion.motion.duration;
                            isPingPongForward = false;
                        }
                        else if (currentTime <= 0f)
                        {
                            currentTime = 0f;
                            isPingPongForward = true;
                        }
                        break;
                        
                    case ReplayMode.Section:
                        if (currentTime >= sectionEndTime)
                        {
                            currentTime = sectionStartTime;
                        }
                        else if (currentTime < sectionStartTime)
                        {
                            currentTime = sectionStartTime;
                        }
                        break;
                        
                    case ReplayMode.Frame:
                        // 프레임 모드는 수동 제어만 가능
                        Pause();
                        yield break;
                }
                
                // 프레임 적용
                ApplyFrameAtTime(currentTime);
                
                // 진행률 업데이트
                OnProgressChanged?.Invoke(GetProgress());
                
                yield return null;
            }
        }
        
        /// <summary>
        /// 특정 시간의 프레임 적용
        /// </summary>
        private void ApplyFrameAtTime(float time)
        {
            if (currentMotion == null || currentMotion.motion.keyframes == null) return;
            
            var frame = GetInterpolatedFrame(time);
            
            if (frame != null)
            {
                ApplyFrameToRobot(frame);
                OnFrameChanged?.Invoke(frame);
            }
        }
        
        /// <summary>
        /// 프레임 보간
        /// </summary>
        private Core.MotionKeyframe GetInterpolatedFrame(float time)
        {
            var frames = currentMotion.motion.keyframes;
            if (frames == null || frames.Count == 0) return null;
            
            // 정확한 프레임 찾기
            for (int i = 0; i < frames.Count; i++)
            {
                if (Mathf.Approximately(frames[i].time, time))
                {
                    currentFrameIndex = i;
                    return frames[i];
                }
            }
            
            // 보간이 필요한 경우
            for (int i = 0; i < frames.Count - 1; i++)
            {
                if (time >= frames[i].time && time < frames[i + 1].time)
                {
                    currentFrameIndex = i;
                    return InterpolateFrames(frames[i], frames[i + 1], time);
                }
            }
            
            // 마지막 프레임
            if (time >= frames[frames.Count - 1].time)
            {
                currentFrameIndex = frames.Count - 1;
                return frames[frames.Count - 1];
            }
            
            // 첫 프레임
            currentFrameIndex = 0;
            return frames[0];
        }
        
        /// <summary>
        /// 두 프레임 사이 보간
        /// </summary>
        private Core.MotionKeyframe InterpolateFrames(Core.MotionKeyframe f1, Core.MotionKeyframe f2, float time)
        {
            float t = (time - f1.time) / (f2.time - f1.time);
            
            // 보간 타입에 따른 처리
            string interpolationType = currentMotion.motion?.interpolationType ?? "linear";
            
            switch (interpolationType)
            {
                case "cubic":
                    t = CubicInterpolation(t);
                    break;
                case "smooth":
                    t = SmoothstepInterpolation(t);
                    break;
                default: // linear
                    // t는 그대로 사용
                    break;
            }
            
            Core.MotionKeyframe interpolated = new Core.MotionKeyframe
            {
                time = time,
                ikData = InterpolateIKData(f1.ikData, f2.ikData, t),
                fkData = InterpolateFKData(f1.fkData, f2.fkData, t),
                speed = Mathf.Lerp(f1.speed, f2.speed, t)
            };
            
            return interpolated;
        }
        
        /// <summary>
        /// IK 데이터 보간
        /// </summary>
        private IKData InterpolateIKData(IKData ik1, IKData ik2, float t)
        {
            if (ik1 == null || ik2 == null) return ik1 ?? ik2;
            
            return new IKData
            {
                position = new Vector3Json(Vector3.Lerp(ik1.position.ToVector3(), ik2.position.ToVector3(), t)),
                rotation = new QuaternionJson(Quaternion.Slerp(
                    ik1.rotation.ToQuaternion(), 
                    ik2.rotation.ToQuaternion(), 
                    t))
            };
        }
        
        /// <summary>
        /// FK 데이터 보간
        /// </summary>
        private FKData InterpolateFKData(FKData fk1, FKData fk2, float t)
        {
            if (fk1 == null || fk2 == null) return fk1 ?? fk2;
            
            FKData interpolated = new FKData();
            
            // 조인트 각도 보간
            if (fk1.jointAngles != null && fk2.jointAngles != null)
            {
                for (int i = 0; i < 6 && i < fk1.jointAngles.Length && i < fk2.jointAngles.Length; i++)
                {
                    interpolated.jointAngles[i] = Mathf.LerpAngle(fk1.jointAngles[i], fk2.jointAngles[i], t);
                }
            }
            
            // 속도 보간
            if (fk1.jointVelocities != null && fk2.jointVelocities != null)
            {
                for (int i = 0; i < 6 && i < fk1.jointVelocities.Length && i < fk2.jointVelocities.Length; i++)
                {
                    interpolated.jointVelocities[i] = Mathf.Lerp(fk1.jointVelocities[i], fk2.jointVelocities[i], t);
                }
            }
            
            return interpolated;
        }
        
        /// <summary>
        /// 프레임을 로봇에 적용
        /// </summary>
        private void ApplyFrameToRobot(Core.MotionKeyframe frame)
        {
            if (frame == null) return;
            
            // FK 데이터 우선 적용
            if (frame.fkData != null && jointArticulations != null)
            {
                ApplyFKToRobot(frame.fkData);
            }
            // IK 데이터만 있는 경우 변환
            else if (frame.ikData != null && ikfkConverter != null)
            {
                var fkResult = ikfkConverter.ConvertIKToFK(frame.ikData);
                
                if (fkResult != null && fkResult.jointAngles != null)
                {
                    ApplyJointAnglesToRobot(fkResult.jointAngles);
                }
            }
        }
        
        /// <summary>
        /// FK 데이터를 로봇에 적용
        /// </summary>
        private void ApplyFKToRobot(FKData fkData)
        {
            if (fkData?.jointAngles == null || jointArticulations == null) return;
            
            for (int i = 0; i < jointArticulations.Length && i < fkData.jointAngles.Length; i++)
            {
                if (jointArticulations[i] != null)
                {
                    var drive = jointArticulations[i].xDrive;
                    drive.target = fkData.jointAngles[i];
                    jointArticulations[i].xDrive = drive;
                }
            }
        }
        
        /// <summary>
        /// 조인트 각도를 로봇에 적용
        /// </summary>
        private void ApplyJointAnglesToRobot(float[] jointAngles)
        {
            if (jointAngles == null || jointArticulations == null) return;
            
            for (int i = 0; i < jointArticulations.Length && i < jointAngles.Length; i++)
            {
                if (jointArticulations[i] != null)
                {
                    var drive = jointArticulations[i].xDrive;
                    drive.target = jointAngles[i];
                    jointArticulations[i].xDrive = drive;
                }
            }
        }
        
        /// <summary>
        /// 로봇 포즈 리셋
        /// </summary>
        private void ResetRobotPose()
        {
            if (jointArticulations == null) return;
            
            foreach (var joint in jointArticulations)
            {
                if (joint != null)
                {
                    var drive = joint.xDrive;
                    drive.target = 0f;
                    joint.xDrive = drive;
                }
            }
        }
        
        /// <summary>
        /// 조인트 ArticulationBody 자동 찾기
        /// </summary>
        private void FindJointArticulations()
        {
            if (robotBase == null)
            {
                robotBase = transform;
            }
            
            var articulations = robotBase.GetComponentsInChildren<ArticulationBody>()
                .Where(a => a.jointType != ArticulationJointType.FixedJoint)
                .ToArray();
                
            if (articulations.Length == 6)
            {
                jointArticulations = articulations;
                Debug.Log($"[ReplayEngine] Found {jointArticulations.Length} joint articulations");
            }
            else
            {
                Debug.LogWarning($"[ReplayEngine] Expected 6 joints, found {articulations.Length}");
            }
        }
        
        /// <summary>
        /// 프레임 프리로드
        /// </summary>
        private void PreloadFrames()
        {
            // 프레임 버퍼링 로직 (향후 구현)
            // 성능 최적화를 위한 프레임 미리 로드
        }
        
        /// <summary>
        /// 시각화 업데이트
        /// </summary>
        private void UpdateVisualization()
        {
            // 시각화 시스템과 연동 (별도 구현 필요)
            var visualizer = GetComponent<MotionVisualizationSystem>();
            if (visualizer != null && currentMotion != null)
            {
                visualizer.InitializeVisualization(currentMotion);
            }
        }
        
        /// <summary>
        /// 진행률 계산
        /// </summary>
        private float GetProgress()
        {
            if (currentMotion == null || currentMotion.motion.duration <= 0)
                return 0f;
                
            return currentTime / currentMotion.motion.duration;
        }
        
        /// <summary>
        /// 특정 시간의 프레임 인덱스 찾기
        /// </summary>
        private int GetFrameIndexAtTime(float time)
        {
            if (currentMotion?.motion?.keyframes == null) return 0;
            
            var frames = currentMotion.motion.keyframes;
            for (int i = 0; i < frames.Count - 1; i++)
            {
                if (time >= frames[i].time && time < frames[i + 1].time)
                {
                    return i;
                }
            }
            
            if (time >= frames[frames.Count - 1].time)
            {
                return frames.Count - 1;
            }
            
            return 0;
        }
        
        // 보간 함수들
        private float CubicInterpolation(float t)
        {
            return t * t * (3f - 2f * t);
        }
        
        private float SmoothstepInterpolation(float t)
        {
            return t * t * t * (t * (6f * t - 15f) + 10f);
        }
    }
}