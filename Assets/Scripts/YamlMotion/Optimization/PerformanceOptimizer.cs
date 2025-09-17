using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace SmartTeaching.Motion.Yaml.Optimization
{
    /// <summary>
    /// Transform 기반 FK 계산의 성능 최적화 시스템
    /// 캐싱, 배치 처리, 메모리 관리를 통한 최적화
    /// </summary>
    public class PerformanceOptimizer : MonoBehaviour
    {
        [Header("Performance Settings")]
        [Tooltip("최대 캐시 크기 (MB)")]
        public float maxCacheSizeMB = 10f;
        
        [Tooltip("캐시 유효 시간 (초)")]
        public float cacheExpirationTime = 5f;
        
        [Tooltip("배치 처리 크기")]
        public int batchSize = 6;
        
        [Tooltip("성능 모니터링 활성화")]
        public bool enablePerformanceMonitoring = true;
        
        [Header("Optimization Strategies")]
        public OptimizationStrategy currentStrategy = OptimizationStrategy.Balanced;
        
        public enum OptimizationStrategy
        {
            Performance,    // 최대 성능 (더 많은 메모리 사용)
            Balanced,       // 균형잡힌 최적화
            Memory,         // 메모리 절약 우선
            Accuracy        // 정확도 우선 (성능 희생)
        }
        
        [Header("Performance Metrics")]
        public PerformanceMetrics currentMetrics;
        
        [System.Serializable]
        public class PerformanceMetrics
        {
            public float averageCalculationTimeMs;
            public float peakCalculationTimeMs;
            public int cacheHits;
            public int cacheMisses;
            public float cacheHitRate;
            public float memoryUsageMB;
            public int calculationsPerSecond;
            
            private Queue<float> recentCalculationTimes = new Queue<float>();
            private const int maxSamples = 100;
            
            public void RecordCalculation(float timeMs)
            {
                recentCalculationTimes.Enqueue(timeMs);
                if (recentCalculationTimes.Count > maxSamples)
                {
                    recentCalculationTimes.Dequeue();
                }
                
                if (recentCalculationTimes.Count > 0)
                {
                    float sum = 0f;
                    foreach (float time in recentCalculationTimes)
                    {
                        sum += time;
                    }
                    averageCalculationTimeMs = sum / recentCalculationTimes.Count;
                }
                
                peakCalculationTimeMs = Mathf.Max(peakCalculationTimeMs, timeMs);
            }
            
            public void UpdateCacheStats(bool hit)
            {
                if (hit) cacheHits++;
                else cacheMisses++;
                
                int total = cacheHits + cacheMisses;
                if (total > 0)
                {
                    cacheHitRate = (float)cacheHits / total;
                }
            }
        }
        
        // 캐시 시스템
        private Dictionary<int, CachedCalculation> calculationCache;
        private Queue<int> cacheOrder;
        
        [System.Serializable]
        private class CachedCalculation
        {
            public float[] angles;
            public float timestamp;
            public int hashCode;
            
            public bool IsExpired(float expirationTime)
            {
                return Time.time - timestamp > expirationTime;
            }
        }
        
        // 성능 측정용
        private Stopwatch stopwatch;
        private int frameCounter;
        private float lastFrameCountTime;
        
        void Awake()
        {
            InitializeOptimizer();
        }
        
        void InitializeOptimizer()
        {
            calculationCache = new Dictionary<int, CachedCalculation>();
            cacheOrder = new Queue<int>();
            currentMetrics = new PerformanceMetrics();
            stopwatch = new Stopwatch();
            
            ApplyOptimizationStrategy(currentStrategy);
        }
        
        /// <summary>
        /// 최적화 전략 적용
        /// </summary>
        public void ApplyOptimizationStrategy(OptimizationStrategy strategy)
        {
            currentStrategy = strategy;
            
            switch (strategy)
            {
                case OptimizationStrategy.Performance:
                    maxCacheSizeMB = 50f;
                    cacheExpirationTime = 30f;
                    batchSize = 12;
                    break;
                    
                case OptimizationStrategy.Balanced:
                    maxCacheSizeMB = 10f;
                    cacheExpirationTime = 5f;
                    batchSize = 6;
                    break;
                    
                case OptimizationStrategy.Memory:
                    maxCacheSizeMB = 2f;
                    cacheExpirationTime = 1f;
                    batchSize = 3;
                    break;
                    
                case OptimizationStrategy.Accuracy:
                    maxCacheSizeMB = 5f;
                    cacheExpirationTime = 0.5f;
                    batchSize = 6;
                    break;
            }
        }
        
        /// <summary>
        /// 계산 최적화 수행
        /// </summary>
        public void OptimizeCalculation(float[] angles, List<TransformBasedFKCalculator.JointCalibrationData> jointData)
        {
            if (!enablePerformanceMonitoring) return;
            
            // 성능 메트릭 업데이트
            UpdatePerformanceMetrics();
            
            // 캐시 관리
            ManageCache();
            
            // 메모리 최적화
            if (currentMetrics.memoryUsageMB > maxCacheSizeMB * 0.9f)
            {
                TrimCache();
            }
            
            // 배치 처리 최적화
            if (jointData != null && jointData.Count > batchSize)
            {
                OptimizeBatchProcessing(jointData);
            }
        }
        
        /// <summary>
        /// 캐시된 계산 결과 가져오기
        /// </summary>
        public bool TryGetCachedAngles(int configHash, out float[] angles)
        {
            angles = null;
            
            if (calculationCache.TryGetValue(configHash, out CachedCalculation cached))
            {
                if (!cached.IsExpired(cacheExpirationTime))
                {
                    angles = (float[])cached.angles.Clone();
                    currentMetrics.UpdateCacheStats(true);
                    return true;
                }
                else
                {
                    // 만료된 캐시 제거
                    calculationCache.Remove(configHash);
                }
            }
            
            currentMetrics.UpdateCacheStats(false);
            return false;
        }
        
        /// <summary>
        /// 계산 결과 캐싱
        /// </summary>
        public void CacheCalculation(int configHash, float[] angles)
        {
            var cached = new CachedCalculation
            {
                angles = (float[])angles.Clone(),
                timestamp = Time.time,
                hashCode = configHash
            };
            
            // 캐시 크기 관리
            if (calculationCache.Count >= GetMaxCacheEntries())
            {
                RemoveOldestCacheEntry();
            }
            
            calculationCache[configHash] = cached;
            cacheOrder.Enqueue(configHash);
        }
        
        /// <summary>
        /// 설정 해시 생성 (캐시 키용)
        /// </summary>
        public int GenerateConfigHash(List<TransformBasedFKCalculator.JointCalibrationData> jointData)
        {
            int hash = 17;
            
            foreach (var joint in jointData)
            {
                if (joint.jointTransform != null)
                {
                    hash = hash * 31 + joint.jointTransform.rotation.GetHashCode();
                    hash = hash * 31 + joint.calibratedOffset.GetHashCode();
                }
            }
            
            return hash;
        }
        
        /// <summary>
        /// 캐시 관리
        /// </summary>
        void ManageCache()
        {
            List<int> expiredKeys = new List<int>();
            
            foreach (var kvp in calculationCache)
            {
                if (kvp.Value.IsExpired(cacheExpirationTime))
                {
                    expiredKeys.Add(kvp.Key);
                }
            }
            
            foreach (int key in expiredKeys)
            {
                calculationCache.Remove(key);
            }
        }
        
        /// <summary>
        /// 캐시 크기 축소
        /// </summary>
        void TrimCache()
        {
            int targetSize = GetMaxCacheEntries() / 2;
            
            while (calculationCache.Count > targetSize && cacheOrder.Count > 0)
            {
                RemoveOldestCacheEntry();
            }
            
            Debug.Log($"[PerformanceOptimizer] Cache trimmed to {calculationCache.Count} entries");
        }
        
        /// <summary>
        /// 가장 오래된 캐시 엔트리 제거
        /// </summary>
        void RemoveOldestCacheEntry()
        {
            if (cacheOrder.Count > 0)
            {
                int oldestKey = cacheOrder.Dequeue();
                calculationCache.Remove(oldestKey);
            }
        }
        
        /// <summary>
        /// 최대 캐시 엔트리 수 계산
        /// </summary>
        int GetMaxCacheEntries()
        {
            // 각 엔트리당 약 100 바이트로 추정
            float bytesPerEntry = 100f;
            float maxBytes = maxCacheSizeMB * 1024 * 1024;
            return Mathf.Max(10, (int)(maxBytes / bytesPerEntry));
        }
        
        /// <summary>
        /// 배치 처리 최적화
        /// </summary>
        void OptimizeBatchProcessing(List<TransformBasedFKCalculator.JointCalibrationData> jointData)
        {
            // 관절을 배치로 나누어 처리
            for (int i = 0; i < jointData.Count; i += batchSize)
            {
                int endIndex = Mathf.Min(i + batchSize, jointData.Count);
                
                // 배치별 최적화 적용
                for (int j = i; j < endIndex; j++)
                {
                    // 캐시 무효화 플래그 설정
                    jointData[j].cacheValid = false;
                }
            }
        }
        
        /// <summary>
        /// 성능 메트릭 업데이트
        /// </summary>
        void UpdatePerformanceMetrics()
        {
            // 프레임 레이트 계산
            frameCounter++;
            float deltaTime = Time.time - lastFrameCountTime;
            
            if (deltaTime >= 1f)
            {
                currentMetrics.calculationsPerSecond = Mathf.RoundToInt(frameCounter / deltaTime);
                frameCounter = 0;
                lastFrameCountTime = Time.time;
            }
            
            // 메모리 사용량 추정
            float cacheMemory = calculationCache.Count * 100f / (1024f * 1024f); // MB
            currentMetrics.memoryUsageMB = cacheMemory;
        }
        
        /// <summary>
        /// 계산 시간 측정 시작
        /// </summary>
        public void StartMeasurement()
        {
            if (enablePerformanceMonitoring)
            {
                stopwatch.Restart();
            }
        }
        
        /// <summary>
        /// 계산 시간 측정 종료
        /// </summary>
        public void EndMeasurement()
        {
            if (enablePerformanceMonitoring && stopwatch.IsRunning)
            {
                stopwatch.Stop();
                float elapsedMs = (float)stopwatch.Elapsed.TotalMilliseconds;
                currentMetrics.RecordCalculation(elapsedMs);
            }
        }
        
        /// <summary>
        /// 성능 보고서 생성
        /// </summary>
        public string GeneratePerformanceReport()
        {
            System.Text.StringBuilder report = new System.Text.StringBuilder();
            
            report.AppendLine("=== FK Calculation Performance Report ===");
            report.AppendLine($"Strategy: {currentStrategy}");
            report.AppendLine($"Average Calculation Time: {currentMetrics.averageCalculationTimeMs:F2}ms");
            report.AppendLine($"Peak Calculation Time: {currentMetrics.peakCalculationTimeMs:F2}ms");
            report.AppendLine($"Cache Hit Rate: {currentMetrics.cacheHitRate:P1}");
            report.AppendLine($"Cache Entries: {calculationCache.Count}");
            report.AppendLine($"Memory Usage: {currentMetrics.memoryUsageMB:F2}MB");
            report.AppendLine($"Calculations/Second: {currentMetrics.calculationsPerSecond}");
            
            return report.ToString();
        }
        
        /// <summary>
        /// 성능 최적화 제안
        /// </summary>
        public List<string> GetOptimizationSuggestions()
        {
            List<string> suggestions = new List<string>();
            
            // 캐시 히트율이 낮은 경우
            if (currentMetrics.cacheHitRate < 0.5f)
            {
                suggestions.Add("Consider increasing cache expiration time for better hit rate");
            }
            
            // 평균 계산 시간이 높은 경우
            if (currentMetrics.averageCalculationTimeMs > 5f)
            {
                suggestions.Add("Enable caching or switch to Performance optimization strategy");
            }
            
            // 메모리 사용량이 높은 경우
            if (currentMetrics.memoryUsageMB > maxCacheSizeMB * 0.8f)
            {
                suggestions.Add("Cache memory usage high. Consider trimming cache more aggressively");
            }
            
            // 피크 시간이 너무 높은 경우
            if (currentMetrics.peakCalculationTimeMs > 16f) // 60 FPS 기준
            {
                suggestions.Add("Peak calculation time exceeds frame budget. Consider async processing");
            }
            
            return suggestions;
        }
        
        void OnDestroy()
        {
            // 정리
            if (calculationCache != null)
            {
                calculationCache.Clear();
            }
            
            if (enablePerformanceMonitoring)
            {
                Debug.Log(GeneratePerformanceReport());
            }
        }
    }
}