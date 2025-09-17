using UnityEngine;
using System.Collections.Generic;
using System.Linq;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Smooths TargetTransform movement to reduce jitter and sensitivity from tracker input
    /// Provides multiple filtering methods for position and rotation
    /// </summary>
    public class TargetTransformSmoother : MonoBehaviour
    {
        [Header("Target Settings")]
        [Tooltip("The transform to smooth (usually TargetTransform)")]
        public Transform targetTransform;
        
        [Tooltip("Raw input source (tracker or controller)")]
        public Transform inputSource;
        
        [Header("Smoothing Mode")]
        [Tooltip("Smoothing algorithm to use")]
        public SmoothingMode smoothingMode = SmoothingMode.ExponentialMovingAverage;
        
        public enum SmoothingMode
        {
            None,                      // No smoothing (direct pass-through)
            LinearInterpolation,       // Simple lerp/slerp
            ExponentialMovingAverage,  // EMA filter (recommended)
            MovingAverage,            // Rolling average
            KalmanFilter,             // Advanced noise filtering
            AdaptiveSmoothing         // Dynamic smoothing based on velocity
        }
        
        [Header("Position Smoothing")]
        [Tooltip("Enable position smoothing")]
        public bool smoothPosition = true;
        
        [Range(0.01f, 1f)]
        [Tooltip("Position smoothing factor (lower = smoother)")]
        public float positionSmoothingFactor = 0.15f;
        
        [Range(0.001f, 0.1f)]
        [Tooltip("Dead zone for position (ignore small movements)")]
        public float positionDeadZone = 0.005f;
        
        [Range(0.01f, 1f)]
        [Tooltip("Maximum position change per frame")]
        public float maxPositionDelta = 0.1f;
        
        [Header("Rotation Smoothing")]
        [Tooltip("Enable rotation smoothing")]
        public bool smoothRotation = true;
        
        [Range(0.01f, 1f)]
        [Tooltip("Rotation smoothing factor (lower = smoother)")]
        public float rotationSmoothingFactor = 0.2f;
        
        [Range(0.1f, 5f)]
        [Tooltip("Dead zone for rotation in degrees")]
        public float rotationDeadZone = 0.5f;
        
        [Range(1f, 90f)]
        [Tooltip("Maximum rotation change per frame in degrees")]
        public float maxRotationDelta = 10f;
        
        [Header("Advanced Filtering")]
        [Tooltip("Number of samples for moving average")]
        [Range(3, 30)]
        public int averageSamples = 10;
        
        [Tooltip("Kalman filter parameters")]
        public KalmanParameters kalmanParams = new KalmanParameters();
        
        [System.Serializable]
        public class KalmanParameters
        {
            [Range(0.001f, 1f)]
            public float processNoise = 0.01f;
            [Range(0.001f, 1f)]
            public float measurementNoise = 0.1f;
            [Range(0.001f, 1f)]
            public float estimatedError = 0.1f;
        }
        
        [Header("Adaptive Smoothing")]
        [Tooltip("Enable velocity-based adaptive smoothing")]
        public bool useAdaptiveSmoothing = false;
        
        [Tooltip("Velocity thresholds for adaptive smoothing")]
        public AdaptiveThresholds adaptiveThresholds = new AdaptiveThresholds();
        
        [System.Serializable]
        public class AdaptiveThresholds
        {
            [Range(0.01f, 1f)]
            public float lowVelocityThreshold = 0.05f;
            [Range(0.1f, 5f)]
            public float highVelocityThreshold = 1f;
            [Range(0.01f, 0.5f)]
            public float lowVelocitySmoothing = 0.05f;
            [Range(0.2f, 1f)]
            public float highVelocitySmoothing = 0.5f;
        }
        
        [Header("Jitter Reduction")]
        [Tooltip("Enable jitter detection and removal")]
        public bool enableJitterReduction = true;
        
        [Range(0.001f, 0.1f)]
        [Tooltip("Threshold for detecting jitter")]
        public float jitterThreshold = 0.01f;
        
        [Range(2, 10)]
        [Tooltip("Consecutive samples for jitter detection")]
        public int jitterWindowSize = 5;
        
        [Header("Output Limits")]
        [Tooltip("Clamp position to bounds")]
        public bool clampPosition = false;
        public Bounds positionBounds = new Bounds(Vector3.zero, Vector3.one * 2f);
        
        [Tooltip("Clamp rotation to limits")]
        public bool clampRotation = false;
        public Vector3 minRotation = new Vector3(-180f, -180f, -180f);
        public Vector3 maxRotation = new Vector3(180f, 180f, 180f);
        
        [Header("Debug")]
        public bool showDebugInfo = false;
        public bool visualizeSmoothing = true;
        
        // Private members
        private Vector3 smoothedPosition;
        private Quaternion smoothedRotation;
        private Vector3 previousPosition;
        private Quaternion previousRotation;
        private Vector3 velocity;
        private Vector3 angularVelocity;
        
        // Filtering data structures
        private Queue<Vector3> positionHistory;
        private Queue<Quaternion> rotationHistory;
        private List<Vector3> jitterBuffer;
        
        // Kalman filter state
        private Vector3 kalmanEstimate;
        private Vector3 kalmanErrorEstimate;
        
        // Performance metrics
        private float currentPositionJitter;
        private float currentRotationJitter;
        private int jitterDetectionCount;
        
        void Start()
        {
            Initialize();
        }
        
        void Initialize()
        {
            // Find targets if not assigned
            if (targetTransform == null)
            {
                GameObject targetObj = GameObject.Find("TargetTransform");
                if (targetObj != null)
                {
                    targetTransform = targetObj.transform;
                }
            }
            
            // Initialize position and rotation
            if (targetTransform != null)
            {
                smoothedPosition = targetTransform.position;
                smoothedRotation = targetTransform.rotation;
                previousPosition = smoothedPosition;
                previousRotation = smoothedRotation;
            }
            
            // Initialize data structures
            positionHistory = new Queue<Vector3>();
            rotationHistory = new Queue<Quaternion>();
            jitterBuffer = new List<Vector3>();
            
            // Initialize Kalman filter
            if (targetTransform != null)
            {
                kalmanEstimate = targetTransform.position;
                kalmanErrorEstimate = Vector3.one * kalmanParams.estimatedError;
            }
            
            Debug.Log("[TargetSmoother] Initialized with mode: " + smoothingMode);
        }
        
        void Update()
        {
            if (targetTransform == null) return;
            
            // Get input position and rotation
            Vector3 inputPosition = GetInputPosition();
            Quaternion inputRotation = GetInputRotation();
            
            // Apply smoothing
            if (smoothPosition)
            {
                smoothedPosition = SmoothPosition(inputPosition);
            }
            else
            {
                smoothedPosition = inputPosition;
            }
            
            if (smoothRotation)
            {
                smoothedRotation = SmoothRotation(inputRotation);
            }
            else
            {
                smoothedRotation = inputRotation;
            }
            
            // Apply output limits if enabled
            if (clampPosition)
            {
                smoothedPosition = ClampPositionToBounds(smoothedPosition);
            }
            
            if (clampRotation)
            {
                smoothedRotation = ClampRotationToLimits(smoothedRotation);
            }
            
            // Apply to target transform
            targetTransform.position = smoothedPosition;
            targetTransform.rotation = smoothedRotation;
            
            // Update velocity for next frame
            UpdateVelocity();
            
            // Debug output
            if (showDebugInfo && Time.frameCount % 30 == 0)
            {
                LogDebugInfo(inputPosition, inputRotation);
            }
        }
        
        Vector3 GetInputPosition()
        {
            if (inputSource != null)
            {
                return inputSource.position;
            }
            else if (targetTransform != null)
            {
                // If no input source, use target's current position (for testing)
                return targetTransform.position;
            }
            return Vector3.zero;
        }
        
        Quaternion GetInputRotation()
        {
            if (inputSource != null)
            {
                return inputSource.rotation;
            }
            else if (targetTransform != null)
            {
                return targetTransform.rotation;
            }
            return Quaternion.identity;
        }
        
        Vector3 SmoothPosition(Vector3 input)
        {
            // Apply dead zone
            if (Vector3.Distance(input, smoothedPosition) < positionDeadZone)
            {
                return smoothedPosition;
            }
            
            // Detect and reduce jitter
            if (enableJitterReduction)
            {
                input = ReducePositionJitter(input);
            }
            
            Vector3 result = smoothedPosition;
            
            switch (smoothingMode)
            {
                case SmoothingMode.None:
                    result = input;
                    break;
                    
                case SmoothingMode.LinearInterpolation:
                    float factor = useAdaptiveSmoothing ? 
                        GetAdaptiveSmoothingFactor(velocity.magnitude) : 
                        positionSmoothingFactor;
                    result = Vector3.Lerp(smoothedPosition, input, factor);
                    break;
                    
                case SmoothingMode.ExponentialMovingAverage:
                    result = ApplyEMAPosition(input);
                    break;
                    
                case SmoothingMode.MovingAverage:
                    result = ApplyMovingAveragePosition(input);
                    break;
                    
                case SmoothingMode.KalmanFilter:
                    result = ApplyKalmanFilterPosition(input);
                    break;
                    
                case SmoothingMode.AdaptiveSmoothing:
                    result = ApplyAdaptiveSmoothing(input);
                    break;
            }
            
            // Limit maximum delta
            Vector3 delta = result - smoothedPosition;
            if (delta.magnitude > maxPositionDelta)
            {
                delta = delta.normalized * maxPositionDelta;
                result = smoothedPosition + delta;
            }
            
            return result;
        }
        
        Quaternion SmoothRotation(Quaternion input)
        {
            // Apply dead zone
            float angle = Quaternion.Angle(input, smoothedRotation);
            if (angle < rotationDeadZone)
            {
                return smoothedRotation;
            }
            
            Quaternion result = smoothedRotation;
            
            switch (smoothingMode)
            {
                case SmoothingMode.None:
                    result = input;
                    break;
                    
                case SmoothingMode.LinearInterpolation:
                    float factor = useAdaptiveSmoothing ? 
                        GetAdaptiveSmoothingFactor(angularVelocity.magnitude) : 
                        rotationSmoothingFactor;
                    result = Quaternion.Slerp(smoothedRotation, input, factor);
                    break;
                    
                case SmoothingMode.ExponentialMovingAverage:
                    result = ApplyEMARotation(input);
                    break;
                    
                case SmoothingMode.MovingAverage:
                    result = ApplyMovingAverageRotation(input);
                    break;
                    
                case SmoothingMode.KalmanFilter:
                    // Convert to euler for filtering, then back to quaternion
                    Vector3 inputEuler = input.eulerAngles;
                    Vector3 smoothedEuler = ApplyKalmanFilterRotation(inputEuler);
                    result = Quaternion.Euler(smoothedEuler);
                    break;
                    
                case SmoothingMode.AdaptiveSmoothing:
                    float adaptiveFactor = GetAdaptiveSmoothingFactor(angularVelocity.magnitude);
                    result = Quaternion.Slerp(smoothedRotation, input, adaptiveFactor);
                    break;
            }
            
            // Limit maximum rotation delta
            float resultAngle = Quaternion.Angle(smoothedRotation, result);
            if (resultAngle > maxRotationDelta)
            {
                result = Quaternion.Slerp(smoothedRotation, result, maxRotationDelta / resultAngle);
            }
            
            return result;
        }
        
        Vector3 ApplyEMAPosition(Vector3 input)
        {
            // Exponential Moving Average
            float alpha = positionSmoothingFactor;
            return smoothedPosition * (1f - alpha) + input * alpha;
        }
        
        Quaternion ApplyEMARotation(Quaternion input)
        {
            float alpha = rotationSmoothingFactor;
            return Quaternion.Slerp(smoothedRotation, input, alpha);
        }
        
        Vector3 ApplyMovingAveragePosition(Vector3 input)
        {
            positionHistory.Enqueue(input);
            
            while (positionHistory.Count > averageSamples)
            {
                positionHistory.Dequeue();
            }
            
            if (positionHistory.Count == 0) return input;
            
            Vector3 sum = Vector3.zero;
            foreach (var pos in positionHistory)
            {
                sum += pos;
            }
            
            return sum / positionHistory.Count;
        }
        
        Quaternion ApplyMovingAverageRotation(Quaternion input)
        {
            rotationHistory.Enqueue(input);
            
            while (rotationHistory.Count > averageSamples)
            {
                rotationHistory.Dequeue();
            }
            
            if (rotationHistory.Count == 0) return input;
            
            // Average quaternions using SLERP
            Quaternion average = rotationHistory.First();
            float weight = 1f / rotationHistory.Count;
            
            foreach (var rot in rotationHistory.Skip(1))
            {
                average = Quaternion.Slerp(average, rot, weight);
            }
            
            return average;
        }
        
        Vector3 ApplyKalmanFilterPosition(Vector3 measurement)
        {
            // Apply Kalman filter to each component separately
            Vector3 result;
            
            // X component
            result.x = ApplyKalmanFilterComponent(
                measurement.x, 
                ref kalmanEstimate.x, 
                ref kalmanErrorEstimate.x,
                kalmanParams.processNoise,
                kalmanParams.measurementNoise
            );
            
            // Y component
            result.y = ApplyKalmanFilterComponent(
                measurement.y, 
                ref kalmanEstimate.y, 
                ref kalmanErrorEstimate.y,
                kalmanParams.processNoise,
                kalmanParams.measurementNoise
            );
            
            // Z component
            result.z = ApplyKalmanFilterComponent(
                measurement.z, 
                ref kalmanEstimate.z, 
                ref kalmanErrorEstimate.z,
                kalmanParams.processNoise,
                kalmanParams.measurementNoise
            );
            
            return result;
        }
        
        float ApplyKalmanFilterComponent(float measurement, ref float estimate, ref float errorEstimate, float processNoise, float measurementNoise)
        {
            // Prediction step
            float prediction = estimate;
            float predictionError = errorEstimate + processNoise;
            
            // Update step
            float kalmanGain = predictionError / (predictionError + measurementNoise);
            estimate = prediction + kalmanGain * (measurement - prediction);
            errorEstimate = (1f - kalmanGain) * predictionError;
            
            return estimate;
        }
        
        Vector3 ApplyKalmanFilterRotation(Vector3 eulerMeasurement)
        {
            // Apply Kalman filter to each euler angle component
            Vector3 filtered;
            filtered.x = ApplyKalmanFilterComponent(eulerMeasurement.x, ref kalmanEstimate.x, ref kalmanErrorEstimate.x, kalmanParams.processNoise, kalmanParams.measurementNoise);
            filtered.y = ApplyKalmanFilterComponent(eulerMeasurement.y, ref kalmanEstimate.y, ref kalmanErrorEstimate.y, kalmanParams.processNoise, kalmanParams.measurementNoise);
            filtered.z = ApplyKalmanFilterComponent(eulerMeasurement.z, ref kalmanEstimate.z, ref kalmanErrorEstimate.z, kalmanParams.processNoise, kalmanParams.measurementNoise);
            return filtered;
        }
        
        Vector3 ApplyAdaptiveSmoothing(Vector3 input)
        {
            float velocityMagnitude = velocity.magnitude;
            float smoothingFactor = GetAdaptiveSmoothingFactor(velocityMagnitude);
            return Vector3.Lerp(smoothedPosition, input, smoothingFactor);
        }
        
        float GetAdaptiveSmoothingFactor(float velocityMagnitude)
        {
            // Map velocity to smoothing factor
            if (velocityMagnitude < adaptiveThresholds.lowVelocityThreshold)
            {
                return adaptiveThresholds.lowVelocitySmoothing;
            }
            else if (velocityMagnitude > adaptiveThresholds.highVelocityThreshold)
            {
                return adaptiveThresholds.highVelocitySmoothing;
            }
            else
            {
                // Linear interpolation between thresholds
                float t = (velocityMagnitude - adaptiveThresholds.lowVelocityThreshold) /
                         (adaptiveThresholds.highVelocityThreshold - adaptiveThresholds.lowVelocityThreshold);
                return Mathf.Lerp(adaptiveThresholds.lowVelocitySmoothing, 
                                 adaptiveThresholds.highVelocitySmoothing, t);
            }
        }
        
        Vector3 ReducePositionJitter(Vector3 input)
        {
            jitterBuffer.Add(input);
            
            if (jitterBuffer.Count > jitterWindowSize)
            {
                jitterBuffer.RemoveAt(0);
            }
            
            if (jitterBuffer.Count < jitterWindowSize)
            {
                return input;
            }
            
            // Calculate variance in recent samples
            Vector3 mean = Vector3.zero;
            foreach (var sample in jitterBuffer)
            {
                mean += sample;
            }
            mean /= jitterBuffer.Count;
            
            float variance = 0f;
            foreach (var sample in jitterBuffer)
            {
                variance += (sample - mean).sqrMagnitude;
            }
            variance /= jitterBuffer.Count;
            
            currentPositionJitter = Mathf.Sqrt(variance);
            
            // If variance is high (jitter detected), use median instead
            if (currentPositionJitter > jitterThreshold)
            {
                jitterDetectionCount++;
                return mean; // Use mean as simple median approximation
            }
            
            return input;
        }
        
        Vector3 ClampPositionToBounds(Vector3 position)
        {
            return new Vector3(
                Mathf.Clamp(position.x, positionBounds.center.x - positionBounds.extents.x, 
                           positionBounds.center.x + positionBounds.extents.x),
                Mathf.Clamp(position.y, positionBounds.center.y - positionBounds.extents.y, 
                           positionBounds.center.y + positionBounds.extents.y),
                Mathf.Clamp(position.z, positionBounds.center.z - positionBounds.extents.z, 
                           positionBounds.center.z + positionBounds.extents.z)
            );
        }
        
        Quaternion ClampRotationToLimits(Quaternion rotation)
        {
            Vector3 euler = rotation.eulerAngles;
            
            // Convert to -180 to 180 range
            if (euler.x > 180f) euler.x -= 360f;
            if (euler.y > 180f) euler.y -= 360f;
            if (euler.z > 180f) euler.z -= 360f;
            
            // Clamp
            euler.x = Mathf.Clamp(euler.x, minRotation.x, maxRotation.x);
            euler.y = Mathf.Clamp(euler.y, minRotation.y, maxRotation.y);
            euler.z = Mathf.Clamp(euler.z, minRotation.z, maxRotation.z);
            
            return Quaternion.Euler(euler);
        }
        
        void UpdateVelocity()
        {
            // Calculate velocity
            velocity = (smoothedPosition - previousPosition) / Time.deltaTime;
            
            // Calculate angular velocity
            Quaternion deltaRotation = smoothedRotation * Quaternion.Inverse(previousRotation);
            deltaRotation.ToAngleAxis(out float angle, out Vector3 axis);
            angularVelocity = axis * (angle * Mathf.Deg2Rad / Time.deltaTime);
            
            // Store for next frame
            previousPosition = smoothedPosition;
            previousRotation = smoothedRotation;
        }
        
        void LogDebugInfo(Vector3 inputPos, Quaternion inputRot)
        {
            Debug.Log($"[TargetSmoother] Mode: {smoothingMode}");
            Debug.Log($"  Position Delta: {Vector3.Distance(inputPos, smoothedPosition):F4}");
            Debug.Log($"  Rotation Delta: {Quaternion.Angle(inputRot, smoothedRotation):F2}°");
            Debug.Log($"  Velocity: {velocity.magnitude:F3} m/s");
            Debug.Log($"  Jitter: Pos={currentPositionJitter:F4}, Count={jitterDetectionCount}");
        }
        
        void OnDrawGizmos()
        {
            if (!visualizeSmoothing || targetTransform == null) return;
            
            // Draw smoothed position
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(smoothedPosition, 0.05f);
            
            // Draw input position if available
            if (inputSource != null)
            {
                Gizmos.color = new Color(1f, 0f, 0f, 0.5f);
                Gizmos.DrawWireSphere(inputSource.position, 0.03f);
                
                // Draw line between input and smoothed
                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(inputSource.position, smoothedPosition);
            }
            
            // Draw position bounds if clamping
            if (clampPosition)
            {
                Gizmos.color = new Color(0f, 1f, 1f, 0.3f);
                Gizmos.DrawWireCube(positionBounds.center, positionBounds.size);
            }
            
            // Draw velocity vector
            if (velocity.magnitude > 0.01f)
            {
                Gizmos.color = Color.blue;
                Gizmos.DrawRay(smoothedPosition, velocity * 0.1f);
            }
        }
        
        [ContextMenu("Reset Smoothing")]
        public void ResetSmoothing()
        {
            if (targetTransform != null)
            {
                smoothedPosition = targetTransform.position;
                smoothedRotation = targetTransform.rotation;
                previousPosition = smoothedPosition;
                previousRotation = smoothedRotation;
                velocity = Vector3.zero;
                angularVelocity = Vector3.zero;
                
                positionHistory.Clear();
                rotationHistory.Clear();
                jitterBuffer.Clear();
                jitterDetectionCount = 0;
                
                kalmanEstimate = smoothedPosition;
                kalmanErrorEstimate = Vector3.one * kalmanParams.estimatedError;
            }
            
            Debug.Log("[TargetSmoother] Smoothing reset");
        }
        
        [ContextMenu("Test Smoothing Modes")]
        public void TestSmoothingModes()
        {
            Debug.Log("=== Testing Smoothing Modes ===");
            
            // Save current mode
            var originalMode = smoothingMode;
            
            // Test each mode
            foreach (SmoothingMode mode in System.Enum.GetValues(typeof(SmoothingMode)))
            {
                smoothingMode = mode;
                Debug.Log($"Testing mode: {mode}");
                
                // Simulate input
                Vector3 testInput = smoothedPosition + Random.insideUnitSphere * 0.1f;
                Vector3 result = SmoothPosition(testInput);
                
                float delta = Vector3.Distance(testInput, result);
                Debug.Log($"  Input delta: 0.1, Output delta: {delta:F4}");
            }
            
            // Restore mode
            smoothingMode = originalMode;
            Debug.Log("=== Test Complete ===");
        }
    }
}