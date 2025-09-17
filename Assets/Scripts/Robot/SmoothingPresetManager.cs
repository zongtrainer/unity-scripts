using UnityEngine;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Manages smoothing presets for TargetTransformSmoother
    /// Provides quick access to optimized settings for different scenarios
    /// </summary>
    [RequireComponent(typeof(TargetTransformSmoother))]
    public class SmoothingPresetManager : MonoBehaviour
    {
        [Header("Preset Selection")]
        [Tooltip("Current active preset")]
        public SmoothingPreset currentPreset = SmoothingPreset.Balanced;
        
        public enum SmoothingPreset
        {
            None,           // No smoothing
            Minimal,        // Very light smoothing
            Light,          // Light smoothing for responsive tracking
            Balanced,       // Balanced smoothing (recommended)
            Heavy,          // Heavy smoothing for very jittery input
            UltraSmooth,    // Maximum smoothing
            Precision,      // For precise operations
            Fast,           // For quick movements
            Custom          // User-defined settings
        }
        
        [Header("Preset Configurations")]
        [Tooltip("Automatically apply preset on start")]
        public bool autoApplyOnStart = true;
        
        [Header("Custom Preset")]
        [Tooltip("Custom preset settings (used when preset is Custom)")]
        public PresetConfiguration customSettings = new PresetConfiguration();
        
        [System.Serializable]
        public class PresetConfiguration
        {
            [Header("Mode")]
            public TargetTransformSmoother.SmoothingMode mode = TargetTransformSmoother.SmoothingMode.ExponentialMovingAverage;
            
            [Header("Position")]
            public bool smoothPosition = true;
            public float positionSmoothingFactor = 0.15f;
            public float positionDeadZone = 0.005f;
            public float maxPositionDelta = 0.1f;
            
            [Header("Rotation")]
            public bool smoothRotation = true;
            public float rotationSmoothingFactor = 0.2f;
            public float rotationDeadZone = 0.5f;
            public float maxRotationDelta = 10f;
            
            [Header("Advanced")]
            public int averageSamples = 10;
            public bool enableJitterReduction = true;
            public float jitterThreshold = 0.01f;
            
            [Header("Adaptive")]
            public bool useAdaptive = false;
            public float lowVelocitySmoothing = 0.05f;
            public float highVelocitySmoothing = 0.5f;
        }
        
        [Header("Runtime Control")]
        [Tooltip("Smoothing intensity multiplier")]
        [Range(0f, 2f)]
        public float globalIntensity = 1f;
        
        [Tooltip("Position sensitivity adjustment")]
        [Range(0.1f, 10f)]
        public float positionSensitivity = 1f;
        
        [Tooltip("Rotation sensitivity adjustment")]
        [Range(0.1f, 10f)]
        public float rotationSensitivity = 1f;
        
        [Header("Quick Adjustments")]
        [Tooltip("Quick smoothing level adjustment")]
        [Range(0f, 1f)]
        public float quickSmoothingLevel = 0.5f;
        
        [Header("Debug")]
        public bool showPresetInfo = false;
        
        // Private members
        private TargetTransformSmoother smoother;
        private PresetConfiguration lastAppliedConfig;
        
        void Awake()
        {
            smoother = GetComponent<TargetTransformSmoother>();
            if (smoother == null)
            {
                Debug.LogError("[SmoothingPresetManager] TargetTransformSmoother not found!");
                enabled = false;
            }
        }
        
        void Start()
        {
            if (autoApplyOnStart)
            {
                ApplyPreset(currentPreset);
            }
        }
        
        void Update()
        {
            // Apply global intensity and sensitivity adjustments
            if (smoother != null && globalIntensity != 1f)
            {
                ApplyGlobalAdjustments();
            }
        }
        
        public void ApplyPreset(SmoothingPreset preset)
        {
            if (smoother == null) return;
            
            PresetConfiguration config = GetPresetConfiguration(preset);
            ApplyConfiguration(config);
            
            currentPreset = preset;
            lastAppliedConfig = config;
            
            if (showPresetInfo)
            {
                Debug.Log($"[SmoothingPreset] Applied preset: {preset}");
            }
        }
        
        PresetConfiguration GetPresetConfiguration(SmoothingPreset preset)
        {
            PresetConfiguration config = new PresetConfiguration();
            
            switch (preset)
            {
                case SmoothingPreset.None:
                    config.mode = TargetTransformSmoother.SmoothingMode.None;
                    config.smoothPosition = false;
                    config.smoothRotation = false;
                    break;
                    
                case SmoothingPreset.Minimal:
                    config.mode = TargetTransformSmoother.SmoothingMode.LinearInterpolation;
                    config.smoothPosition = true;
                    config.smoothRotation = true;
                    config.positionSmoothingFactor = 0.8f;
                    config.rotationSmoothingFactor = 0.85f;
                    config.positionDeadZone = 0.001f;
                    config.rotationDeadZone = 0.1f;
                    config.maxPositionDelta = 1f;
                    config.maxRotationDelta = 45f;
                    config.enableJitterReduction = false;
                    break;
                    
                case SmoothingPreset.Light:
                    config.mode = TargetTransformSmoother.SmoothingMode.ExponentialMovingAverage;
                    config.smoothPosition = true;
                    config.smoothRotation = true;
                    config.positionSmoothingFactor = 0.4f;
                    config.rotationSmoothingFactor = 0.5f;
                    config.positionDeadZone = 0.003f;
                    config.rotationDeadZone = 0.3f;
                    config.maxPositionDelta = 0.3f;
                    config.maxRotationDelta = 20f;
                    config.enableJitterReduction = true;
                    config.jitterThreshold = 0.005f;
                    break;
                    
                case SmoothingPreset.Balanced:
                    config.mode = TargetTransformSmoother.SmoothingMode.ExponentialMovingAverage;
                    config.smoothPosition = true;
                    config.smoothRotation = true;
                    config.positionSmoothingFactor = 0.15f;
                    config.rotationSmoothingFactor = 0.2f;
                    config.positionDeadZone = 0.005f;
                    config.rotationDeadZone = 0.5f;
                    config.maxPositionDelta = 0.1f;
                    config.maxRotationDelta = 10f;
                    config.averageSamples = 10;
                    config.enableJitterReduction = true;
                    config.jitterThreshold = 0.01f;
                    break;
                    
                case SmoothingPreset.Heavy:
                    config.mode = TargetTransformSmoother.SmoothingMode.MovingAverage;
                    config.smoothPosition = true;
                    config.smoothRotation = true;
                    config.positionSmoothingFactor = 0.08f;
                    config.rotationSmoothingFactor = 0.1f;
                    config.positionDeadZone = 0.01f;
                    config.rotationDeadZone = 1f;
                    config.maxPositionDelta = 0.05f;
                    config.maxRotationDelta = 5f;
                    config.averageSamples = 20;
                    config.enableJitterReduction = true;
                    config.jitterThreshold = 0.02f;
                    break;
                    
                case SmoothingPreset.UltraSmooth:
                    config.mode = TargetTransformSmoother.SmoothingMode.KalmanFilter;
                    config.smoothPosition = true;
                    config.smoothRotation = true;
                    config.positionSmoothingFactor = 0.05f;
                    config.rotationSmoothingFactor = 0.05f;
                    config.positionDeadZone = 0.02f;
                    config.rotationDeadZone = 2f;
                    config.maxPositionDelta = 0.03f;
                    config.maxRotationDelta = 3f;
                    config.averageSamples = 30;
                    config.enableJitterReduction = true;
                    config.jitterThreshold = 0.03f;
                    break;
                    
                case SmoothingPreset.Precision:
                    config.mode = TargetTransformSmoother.SmoothingMode.KalmanFilter;
                    config.smoothPosition = true;
                    config.smoothRotation = true;
                    config.positionSmoothingFactor = 0.25f;
                    config.rotationSmoothingFactor = 0.3f;
                    config.positionDeadZone = 0.002f;
                    config.rotationDeadZone = 0.2f;
                    config.maxPositionDelta = 0.08f;
                    config.maxRotationDelta = 8f;
                    config.averageSamples = 15;
                    config.enableJitterReduction = true;
                    config.jitterThreshold = 0.005f;
                    break;
                    
                case SmoothingPreset.Fast:
                    config.mode = TargetTransformSmoother.SmoothingMode.AdaptiveSmoothing;
                    config.smoothPosition = true;
                    config.smoothRotation = true;
                    config.positionSmoothingFactor = 0.3f;
                    config.rotationSmoothingFactor = 0.35f;
                    config.positionDeadZone = 0.001f;
                    config.rotationDeadZone = 0.1f;
                    config.maxPositionDelta = 0.5f;
                    config.maxRotationDelta = 30f;
                    config.useAdaptive = true;
                    config.lowVelocitySmoothing = 0.1f;
                    config.highVelocitySmoothing = 0.7f;
                    config.enableJitterReduction = false;
                    break;
                    
                case SmoothingPreset.Custom:
                    config = customSettings;
                    break;
            }
            
            return config;
        }
        
        void ApplyConfiguration(PresetConfiguration config)
        {
            if (smoother == null) return;
            
            // Apply mode
            smoother.smoothingMode = config.mode;
            
            // Apply position settings
            smoother.smoothPosition = config.smoothPosition;
            smoother.positionSmoothingFactor = config.positionSmoothingFactor;
            smoother.positionDeadZone = config.positionDeadZone;
            smoother.maxPositionDelta = config.maxPositionDelta;
            
            // Apply rotation settings
            smoother.smoothRotation = config.smoothRotation;
            smoother.rotationSmoothingFactor = config.rotationSmoothingFactor;
            smoother.rotationDeadZone = config.rotationDeadZone;
            smoother.maxRotationDelta = config.maxRotationDelta;
            
            // Apply advanced settings
            smoother.averageSamples = config.averageSamples;
            smoother.enableJitterReduction = config.enableJitterReduction;
            smoother.jitterThreshold = config.jitterThreshold;
            
            // Apply adaptive settings
            smoother.useAdaptiveSmoothing = config.useAdaptive;
            if (config.useAdaptive)
            {
                smoother.adaptiveThresholds.lowVelocitySmoothing = config.lowVelocitySmoothing;
                smoother.adaptiveThresholds.highVelocitySmoothing = config.highVelocitySmoothing;
            }
        }
        
        void ApplyGlobalAdjustments()
        {
            if (smoother == null) return;
            
            // Apply intensity multiplier
            smoother.positionSmoothingFactor = Mathf.Clamp01(lastAppliedConfig.positionSmoothingFactor * globalIntensity);
            smoother.rotationSmoothingFactor = Mathf.Clamp01(lastAppliedConfig.rotationSmoothingFactor * globalIntensity);
            
            // Apply sensitivity adjustments
            smoother.positionDeadZone = lastAppliedConfig.positionDeadZone / positionSensitivity;
            smoother.rotationDeadZone = lastAppliedConfig.rotationDeadZone / rotationSensitivity;
            
            smoother.maxPositionDelta = lastAppliedConfig.maxPositionDelta * positionSensitivity;
            smoother.maxRotationDelta = lastAppliedConfig.maxRotationDelta * rotationSensitivity;
        }
        
        public void SetQuickSmoothingLevel(float level)
        {
            quickSmoothingLevel = Mathf.Clamp01(level);
            
            if (smoother != null)
            {
                // Map 0-1 to smoothing factor range
                smoother.positionSmoothingFactor = Mathf.Lerp(0.8f, 0.05f, quickSmoothingLevel);
                smoother.rotationSmoothingFactor = Mathf.Lerp(0.85f, 0.05f, quickSmoothingLevel);
                
                // Adjust dead zones
                smoother.positionDeadZone = Mathf.Lerp(0.001f, 0.02f, quickSmoothingLevel);
                smoother.rotationDeadZone = Mathf.Lerp(0.1f, 2f, quickSmoothingLevel);
            }
        }
        
        [ContextMenu("Apply Light Smoothing")]
        public void ApplyLightSmoothing()
        {
            ApplyPreset(SmoothingPreset.Light);
        }
        
        [ContextMenu("Apply Balanced Smoothing")]
        public void ApplyBalancedSmoothing()
        {
            ApplyPreset(SmoothingPreset.Balanced);
        }
        
        [ContextMenu("Apply Heavy Smoothing")]
        public void ApplyHeavySmoothing()
        {
            ApplyPreset(SmoothingPreset.Heavy);
        }
        
        [ContextMenu("Cycle Presets")]
        public void CyclePresets()
        {
            int nextPreset = ((int)currentPreset + 1) % System.Enum.GetValues(typeof(SmoothingPreset)).Length;
            ApplyPreset((SmoothingPreset)nextPreset);
            Debug.Log($"[SmoothingPreset] Switched to: {currentPreset}");
        }
        
        [ContextMenu("Log Current Settings")]
        public void LogCurrentSettings()
        {
            if (smoother == null) return;
            
            Debug.Log("=== Current Smoothing Settings ===");
            Debug.Log($"Preset: {currentPreset}");
            Debug.Log($"Mode: {smoother.smoothingMode}");
            Debug.Log($"Position: Factor={smoother.positionSmoothingFactor:F3}, " +
                     $"DeadZone={smoother.positionDeadZone:F4}, " +
                     $"MaxDelta={smoother.maxPositionDelta:F3}");
            Debug.Log($"Rotation: Factor={smoother.rotationSmoothingFactor:F3}, " +
                     $"DeadZone={smoother.rotationDeadZone:F2}°, " +
                     $"MaxDelta={smoother.maxRotationDelta:F1}°");
            Debug.Log($"Jitter Reduction: {smoother.enableJitterReduction}, " +
                     $"Threshold={smoother.jitterThreshold:F4}");
            Debug.Log($"Global Intensity: {globalIntensity:F2}");
            Debug.Log($"Sensitivity: Pos={positionSensitivity:F2}, Rot={rotationSensitivity:F2}");
            Debug.Log("==================================");
        }
        
        public void SaveCustomPreset()
        {
            if (smoother == null) return;
            
            // Save current settings to custom preset
            customSettings.mode = smoother.smoothingMode;
            customSettings.smoothPosition = smoother.smoothPosition;
            customSettings.positionSmoothingFactor = smoother.positionSmoothingFactor;
            customSettings.positionDeadZone = smoother.positionDeadZone;
            customSettings.maxPositionDelta = smoother.maxPositionDelta;
            customSettings.smoothRotation = smoother.smoothRotation;
            customSettings.rotationSmoothingFactor = smoother.rotationSmoothingFactor;
            customSettings.rotationDeadZone = smoother.rotationDeadZone;
            customSettings.maxRotationDelta = smoother.maxRotationDelta;
            customSettings.averageSamples = smoother.averageSamples;
            customSettings.enableJitterReduction = smoother.enableJitterReduction;
            customSettings.jitterThreshold = smoother.jitterThreshold;
            customSettings.useAdaptive = smoother.useAdaptiveSmoothing;
            
            Debug.Log("[SmoothingPreset] Custom preset saved");
        }
    }
}