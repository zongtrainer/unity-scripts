using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using SmartTeaching.RobotMotion.Presets;

namespace SmartTeaching.RobotMotion.Editor
{
    /// <summary>
    /// Motion editor system manager
    /// </summary>
    public class MotionEditorManager : MonoBehaviour
    {
        // Singleton Instance
        private static MotionEditorManager instance;
        public static MotionEditorManager Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindFirstObjectByType<MotionEditorManager>();
                    if (instance == null)
                    {
                        GameObject go = new GameObject("MotionEditorManager");
                        instance = go.AddComponent<MotionEditorManager>();
                    }
                }
                return instance;
            }
        }
        
        void Awake()
        {
            if (instance == null)
            {
                instance = this;
            }
            else if (instance != this)
            {
                Destroy(gameObject);
            }
        }
        [Header("Editor Configuration")]
        [SerializeField] private float timelineZoom = 1.0f;
        [SerializeField] public float gridSnapInterval = 0.1f;
        [SerializeField] private bool autoKeyframe = true;
        
        [Header("Preview Settings")]
        [SerializeField] public float playbackSpeed = 1.0f;
        [SerializeField] private bool loopPreview = true;
        [SerializeField] private GameObject previewRobot;
        
        // Editor State
        private EditableMotion currentMotion;
        public EditableMotion CurrentMotion => currentMotion;
        private int selectedKeyframeIndex = -1;
        private float currentTime = 0f;
        private bool isPlaying = false;
        public bool IsPlaying => isPlaying;
        private Stack<EditCommand> undoStack = new Stack<EditCommand>();
        private Stack<EditCommand> redoStack = new Stack<EditCommand>();
        
        // Events
        public event Action<MotionPreset> OnMotionLoaded;
        public event Action<int> OnKeyframeSelected;
        public event Action<float> OnTimeChanged;
        public event Action OnMotionModified;
        public event Action<bool> OnPlaybackStateChanged;
        
        #region Motion Loading/Saving
        
        public void LoadMotion(MotionPreset preset)
        {
            currentMotion = new EditableMotion(preset);
            currentTime = 0f;
            selectedKeyframeIndex = -1;
            
            ClearUndoHistory();
            OnMotionLoaded?.Invoke(preset);
            UpdatePreview();
        }
        
        public MotionPreset SaveMotion()
        {
            if (currentMotion == null) return null;
            
            OptimizeKeyframes();
            
            return currentMotion.ToPreset();
        }
        
        #endregion
        
        #region Keyframe Operations
        
        public void SelectKeyframe(int index)
        {
            if (IsValidKeyframeIndex(index))
            {
                selectedKeyframeIndex = index;
                OnKeyframeSelected?.Invoke(index);
            }
        }
        
        public void RemoveKeyframe(int index)
        {
            if (currentMotion == null) return;
            
            var command = new RemoveKeyframeCommand(currentMotion, index);
            ExecuteCommand(command);
        }
        
        public void AddKeyframe(float time)
        {
            if (currentMotion == null) return;
            
            var keyframe = new MotionKeyframe
            {
                time = SnapToGrid(time),
                jointValues = GetCurrentJointValues(),
                tcpPosition = previewRobot.transform.position,
                tcpRotation = previewRobot.transform.rotation,
                speed = 1.0f
            };
            
            var command = new AddKeyframeCommand(currentMotion, keyframe);
            ExecuteCommand(command);
        }
        
        public void UpdateKeyframe(int index, MotionKeyframe keyframe)
        {
            if (!IsValidKeyframeIndex(index)) return;
            
            var command = new UpdateKeyframeCommand(currentMotion, index, keyframe);
            ExecuteCommand(command);
        }
        
        public void DeleteKeyframe(int index)
        {
            if (!IsValidKeyframeIndex(index)) return;
            
            var command = new DeleteKeyframeCommand(currentMotion, index);
            ExecuteCommand(command);
        }
        
        public void MoveKeyframe(int index, float newTime)
        {
            if (!IsValidKeyframeIndex(index)) return;
            
            newTime = SnapToGrid(newTime);
            var command = new MoveKeyframeCommand(currentMotion, index, newTime);
            ExecuteCommand(command);
        }
        
        public void DuplicateKeyframe(int index)
        {
            if (!IsValidKeyframeIndex(index)) return;
            
            var original = currentMotion.GetKeyframe(index);
            var duplicate = original.Clone();
            duplicate.time += gridSnapInterval;
            
            var command = new AddKeyframeCommand(currentMotion, duplicate);
            ExecuteCommand(command);
        }
        
        #endregion
        
        #region Interpolation Control
        
        public void SetInterpolationType(InterpolationType type)
        {
            if (currentMotion == null) return;
            
            currentMotion.interpolationType = type;
            OnMotionModified?.Invoke();
            UpdatePreview();
        }
        
        public void SetKeyframeEasing(int index, EasingType easing)
        {
            if (!IsValidKeyframeIndex(index)) return;
            
            var keyframe = currentMotion.GetKeyframe(index);
            var command = new UpdateKeyframeCommand(currentMotion, index, keyframe);
            ExecuteCommand(command);
        }
        
        #endregion
        
        #region Motion Modification
        
        public void ScaleTime(float factor)
        {
            if (currentMotion == null || factor <= 0) return;
            
            var command = new ScaleTimeCommand(currentMotion, factor);
            ExecuteCommand(command);
        }
        
        public void ReverseMotion()
        {
            if (currentMotion == null) return;
            
            var command = new ReverseMotionCommand(currentMotion);
            ExecuteCommand(command);
        }
        
        public void SmoothMotion(float smoothness)
        {
            if (currentMotion == null) return;
            
            var smoother = new MotionSmoother();
            var smoothedKeyframes = smoother.Smooth(
                currentMotion.GetAllKeyframes(),
                smoothness
            );
            
            var command = new ReplaceKeyframesCommand(currentMotion, smoothedKeyframes);
            ExecuteCommand(command);
        }
        
        public void OptimizeKeyframes()
        {
            if (currentMotion == null) return;
            
            var optimizer = new MotionOptimizer();
            var optimizedKeyframes = optimizer.Optimize(
                currentMotion.GetAllKeyframes(),
                0.01f
            );
            
            var command = new ReplaceKeyframesCommand(currentMotion, optimizedKeyframes);
            ExecuteCommand(command);
        }
        
        public void OptimizeKeyframes(float threshold)
        {
            if (currentMotion == null) return;
            
            var optimizer = new MotionOptimizer();
            var optimizedKeyframes = optimizer.Optimize(
                currentMotion.GetAllKeyframes(),
                threshold
            );
            
            var command = new ReplaceKeyframesCommand(currentMotion, optimizedKeyframes);
            ExecuteCommand(command);
        }
        
        #endregion
        
        #region Playback Control
        
        public void Play()
        {
            isPlaying = true;
        }
        
        public void Pause()
        {
            isPlaying = false;
        }
        
        public void Stop()
        {
            isPlaying = false;
            currentTime = 0f;
            OnTimeChanged?.Invoke(currentTime);
            UpdatePreview();
        }
        
        // Additional playback methods for UI
        public void StartPreview()
        {
            isPlaying = true;
            OnPlaybackStateChanged?.Invoke(true);
        }
        
        public void PausePreview()
        {
            isPlaying = false;
            OnPlaybackStateChanged?.Invoke(false);
        }
        
        public void StopPreview()
        {
            isPlaying = false;
            currentTime = 0f;
            OnTimeChanged?.Invoke(currentTime);
            UpdatePreview();
            OnPlaybackStateChanged?.Invoke(false);
        }
        
        public void PreviewAtTime(float time)
        {
            SetTime(time);
        }
        
        public void PreviewKeyframe(MotionKeyframe keyframe)
        {
            if (previewRobot != null)
            {
                ApplyKeyframeToRobot(keyframe);
            }
        }
        
        public void SaveCurrentMotion()
        {
            if (currentMotion == null) return;
            
            // Save motion back to preset
            var presetManager = PresetManager.Instance;
            if (presetManager != null && currentMotion.sourcePreset != null)
            {
                currentMotion.sourcePreset.motionData = currentMotion.ToMotionData();
                _ = presetManager.UpdatePreset(currentMotion.sourcePreset);
            }
        }
        
        public void TrimMotion(float startTime, float endTime)
        {
            if (currentMotion == null) return;
            
            var keyframes = currentMotion.GetAllKeyframes();
            var trimmedKeyframes = keyframes.Where(k => k.time >= startTime && k.time <= endTime).ToList();
            
            // Adjust times
            float offset = trimmedKeyframes.Count > 0 ? trimmedKeyframes[0].time : 0f;
            foreach (var kf in trimmedKeyframes)
            {
                kf.time -= offset;
            }
            
            var command = new ReplaceKeyframesCommand(currentMotion, trimmedKeyframes);
            ExecuteCommand(command);
        }
        
        public void SetTime(float time)
        {
            currentTime = Mathf.Clamp(time, 0f, currentMotion?.duration ?? 0f);
            OnTimeChanged?.Invoke(currentTime);
            UpdatePreview();
        }
        
        public void SetPlaybackSpeed(float speed)
        {
            playbackSpeed = Mathf.Clamp(speed, 0.1f, 4.0f);
        }
        
        #endregion
        
        #region Undo/Redo
        
        public void Undo()
        {
            if (undoStack.Count == 0) return;
            
            var command = undoStack.Pop();
            command.Undo();
            redoStack.Push(command);
            
            OnMotionModified?.Invoke();
            UpdatePreview();
        }
        
        public void Redo()
        {
            if (redoStack.Count == 0) return;
            
            var command = redoStack.Pop();
            command.Execute();
            undoStack.Push(command);
            
            OnMotionModified?.Invoke();
            UpdatePreview();
        }
        
        private void ExecuteCommand(EditCommand command)
        {
            command.Execute();
            undoStack.Push(command);
            redoStack.Clear();
            
            OnMotionModified?.Invoke();
            UpdatePreview();
        }
        
        private void ClearUndoHistory()
        {
            undoStack.Clear();
            redoStack.Clear();
        }
        
        #endregion
        
        #region Helper Methods
        
        private float SnapToGrid(float time)
        {
            return Mathf.Round(time / gridSnapInterval) * gridSnapInterval;
        }
        
        private bool IsValidKeyframeIndex(int index)
        {
            return currentMotion != null &&
                   index >= 0 &&
                   index < currentMotion.KeyframeCount;
        }
        
        private float[] GetCurrentJointValues()
        {
            var joints = previewRobot.GetComponentsInChildren<ArticulationBody>();
            return joints.Select(j => j.xDrive.target).ToArray();
        }
        
        private void UpdatePreview()
        {
            if (currentMotion == null || previewRobot == null) return;
            
            var interpolatedValues = currentMotion.GetInterpolatedValues(currentTime);
            
            ApplyToRobot(interpolatedValues);
        }
        
        private void ApplyKeyframeToRobot(MotionKeyframe keyframe)
        {
            if (previewRobot == null) return;
            
            var joints = previewRobot.GetComponentsInChildren<ArticulationBody>();
            for (int i = 0; i < Mathf.Min(joints.Length, keyframe.jointValues.Length); i++)
            {
                if (joints[i] != null && joints[i].jointType == ArticulationJointType.RevoluteJoint)
                {
                    var drive = joints[i].xDrive;
                    drive.target = keyframe.jointValues[i];
                    joints[i].xDrive = drive;
                }
            }
        }
        
        private void ApplyToRobot(InterpolatedFrame frame)
        {
            var joints = previewRobot.GetComponentsInChildren<ArticulationBody>();
            
            for (int i = 0; i < Mathf.Min(joints.Length, frame.jointValues.Length); i++)
            {
                var drive = joints[i].xDrive;
                drive.target = frame.jointValues[i];
                joints[i].xDrive = drive;
            }
            
            var tcpTransform = previewRobot.transform.Find("TCP");
            if (tcpTransform != null)
            {
                tcpTransform.position = frame.position;
                tcpTransform.rotation = frame.rotation;
            }
        }
        
        #endregion
        
        void Update()
        {
            if (isPlaying && currentMotion != null)
            {
                currentTime += Time.deltaTime * playbackSpeed;
                
                if (currentTime >= currentMotion.duration)
                {
                    if (loopPreview)
                    {
                        currentTime = 0f;
                    }
                    else
                    {
                        currentTime = currentMotion.duration;
                        isPlaying = false;
                    }
                }
                
                OnTimeChanged?.Invoke(currentTime);
                UpdatePreview();
            }
        }
    }
    
    #region Data Classes
    
    public enum EasingType
    {
        Linear,
        EaseIn,
        EaseOut,
        EaseInOut,
        EaseInSine,
        EaseOutSine,
        EaseInOutSine
    }
    
    public class InterpolatedFrame
    {
        public float[] jointValues;
        public Vector3 position;
        public Quaternion rotation;
    }
    
    #endregion
}