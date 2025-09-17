using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using SmartTeaching.MotionSystem.Core;
using SmartTeaching.MotionSystem.Serialization;
using SmartTeaching.Motion.Yaml;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SmartTeaching.MotionSystem.Migration
{
    /// <summary>
    /// YAML 모션 데이터를 JSON 포맷으로 마이그레이션하는 도구
    /// </summary>
    public class YamlToJsonMigrator : MonoBehaviour
    {
        [Header("Migration Settings")]
        public string yamlDirectory = "Assets/yamlmotion";
        public string jsonDirectory = "Assets/MotionData/JSON";
        public bool backupOriginal = true;
        public bool validateAfterConversion = true;
        
        [Header("Progress")]
        [SerializeField] private int totalFiles;
        [SerializeField] private int convertedFiles;
        [SerializeField] private int failedFiles;
        [SerializeField] private float progress;
        
        [Header("Migration Report")]
        [SerializeField] private List<string> successfulFiles = new List<string>();
        [SerializeField] private List<string> failedFilesList = new List<string>();
        
        private JsonMotionSerializer jsonSerializer;
        private YamlMotionSerializer yamlSerializer;
        
        public event Action<float> OnProgressChanged;
        public event Action<string> OnFileConverted;
        public event Action<string> OnConversionError;
        public event Action OnMigrationComplete;
        
        void Awake()
        {
            // 시리얼라이저 초기화
            jsonSerializer = JsonMotionSerializer.Instance;
            yamlSerializer = GetComponent<YamlMotionSerializer>();
            if (yamlSerializer == null)
            {
                yamlSerializer = gameObject.AddComponent<YamlMotionSerializer>();
            }
        }
        
        /// <summary>
        /// 모든 YAML 파일을 JSON으로 마이그레이션
        /// </summary>
        public async Task MigrateAllFiles()
        {
            Debug.Log("=== Starting YAML to JSON Migration ===");
            
            // 초기화
            ResetProgress();
            
            // YAML 파일 검색
            string[] yamlFiles = ScanYamlFiles();
            if (yamlFiles.Length == 0)
            {
                Debug.LogWarning($"[Migrator] No YAML files found in {yamlDirectory}");
                OnMigrationComplete?.Invoke();
                return;
            }
            
            totalFiles = yamlFiles.Length;
            Debug.Log($"[Migrator] Found {totalFiles} YAML files to migrate");
            
            // JSON 디렉토리 생성
            if (!Directory.Exists(jsonDirectory))
            {
                Directory.CreateDirectory(jsonDirectory);
            }
            
            // 백업 디렉토리 생성 (필요시)
            string backupDir = "";
            if (backupOriginal)
            {
                backupDir = Path.Combine(yamlDirectory, $"backup_{DateTime.Now:yyyyMMdd_HHmmss}");
                Directory.CreateDirectory(backupDir);
                Debug.Log($"[Migrator] Backup directory created: {backupDir}");
            }
            
            // 각 파일 변환
            for (int i = 0; i < yamlFiles.Length; i++)
            {
                string yamlFile = yamlFiles[i];
                string fileName = Path.GetFileNameWithoutExtension(yamlFile);
                
                UpdateProgress((float)i / totalFiles);
                
                Debug.Log($"[Migrator] Converting {i + 1}/{totalFiles}: {fileName}");
                
                bool success = await ConvertSingleFile(yamlFile, backupDir);
                
                if (success)
                {
                    convertedFiles++;
                    successfulFiles.Add(fileName);
                    OnFileConverted?.Invoke(fileName);
                }
                else
                {
                    failedFiles++;
                    failedFilesList.Add(fileName);
                }
            }
            
            UpdateProgress(1.0f);
            
            // 마이그레이션 완료 보고
            GenerateMigrationReport();
            
            #if UNITY_EDITOR
            AssetDatabase.Refresh();
            #endif
            
            OnMigrationComplete?.Invoke();
        }
        
        /// <summary>
        /// 단일 YAML 파일 변환
        /// </summary>
        private async Task<bool> ConvertSingleFile(string yamlPath, string backupDir)
        {
            try
            {
                string fileName = Path.GetFileNameWithoutExtension(yamlPath);
                
                // 1. YAML 파일 로드
                string yamlContent = await File.ReadAllTextAsync(yamlPath);
                YamlMotionData yamlData = yamlSerializer.DeserializeFromYaml(yamlContent);
                
                if (yamlData == null)
                {
                    Debug.LogError($"[Migrator] Failed to deserialize YAML file: {fileName}");
                    OnConversionError?.Invoke($"Failed to read {fileName}");
                    return false;
                }
                
                // 2. JSON으로 변환
                MotionDataJson jsonData = jsonSerializer.ConvertFromYaml(yamlData);
                
                if (jsonData == null)
                {
                    Debug.LogError($"[Migrator] Failed to convert to JSON: {fileName}");
                    OnConversionError?.Invoke($"Failed to convert {fileName}");
                    return false;
                }
                
                // 3. 유효성 검사 (선택적)
                if (validateAfterConversion)
                {
                    var validation = jsonSerializer.ValidateJsonData(jsonData);
                    if (!validation.isValid)
                    {
                        Debug.LogWarning($"[Migrator] Validation failed for {fileName}: {string.Join(", ", validation.errors)}");
                        // 계속 진행하되 경고만 표시
                    }
                }
                
                // 4. JSON 파일 저장
                string jsonPath = Path.Combine(jsonDirectory, fileName + ".json");
                bool saved = await jsonSerializer.SaveMotionFile(jsonData, jsonPath, JsonMotionSerializer.SerializationFormat.Pretty);
                
                if (!saved)
                {
                    Debug.LogError($"[Migrator] Failed to save JSON file: {fileName}");
                    OnConversionError?.Invoke($"Failed to save {fileName}");
                    return false;
                }
                
                // 5. 원본 백업 (선택적)
                if (backupOriginal && !string.IsNullOrEmpty(backupDir))
                {
                    string backupPath = Path.Combine(backupDir, Path.GetFileName(yamlPath));
                    File.Copy(yamlPath, backupPath, true);
                }
                
                Debug.Log($"[Migrator] Successfully converted: {fileName}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Migrator] Error converting {yamlPath}: {e.Message}\n{e.StackTrace}");
                OnConversionError?.Invoke($"Exception in {Path.GetFileName(yamlPath)}: {e.Message}");
                return false;
            }
        }
        
        /// <summary>
        /// YAML 파일 스캔
        /// </summary>
        private string[] ScanYamlFiles()
        {
            if (!Directory.Exists(yamlDirectory))
            {
                Debug.LogWarning($"[Migrator] Directory not found: {yamlDirectory}");
                return new string[0];
            }
            
            var files = Directory.GetFiles(yamlDirectory, "*.yaml", SearchOption.AllDirectories);
            
            // 백업 폴더 제외
            var filteredFiles = new List<string>();
            foreach (var file in files)
            {
                if (!file.Contains("backup_"))
                {
                    filteredFiles.Add(file);
                }
            }
            
            return filteredFiles.ToArray();
        }
        
        /// <summary>
        /// 진행률 업데이트
        /// </summary>
        private void UpdateProgress(float value)
        {
            progress = Mathf.Clamp01(value);
            OnProgressChanged?.Invoke(progress);
        }
        
        /// <summary>
        /// 진행률 초기화
        /// </summary>
        private void ResetProgress()
        {
            totalFiles = 0;
            convertedFiles = 0;
            failedFiles = 0;
            progress = 0;
            successfulFiles.Clear();
            failedFilesList.Clear();
        }
        
        /// <summary>
        /// 마이그레이션 보고서 생성
        /// </summary>
        private void GenerateMigrationReport()
        {
            Debug.Log("=== YAML to JSON Migration Complete ===");
            Debug.Log($"Total Files: {totalFiles}");
            Debug.Log($"Successfully Converted: {convertedFiles} ({(float)convertedFiles / totalFiles * 100:F1}%)");
            Debug.Log($"Failed: {failedFiles}");
            
            if (successfulFiles.Count > 0)
            {
                Debug.Log("Successful conversions:");
                foreach (var file in successfulFiles)
                {
                    Debug.Log($"  ✓ {file}");
                }
            }
            
            if (failedFilesList.Count > 0)
            {
                Debug.LogWarning("Failed conversions:");
                foreach (var file in failedFilesList)
                {
                    Debug.LogWarning($"  ✗ {file}");
                }
            }
            
            // 보고서 파일 저장
            SaveMigrationReport();
        }
        
        /// <summary>
        /// 마이그레이션 보고서를 파일로 저장
        /// </summary>
        private void SaveMigrationReport()
        {
            try
            {
                string reportPath = Path.Combine(jsonDirectory, $"migration_report_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
                
                var report = new System.Text.StringBuilder();
                report.AppendLine("YAML to JSON Migration Report");
                report.AppendLine($"Date: {DateTime.Now}");
                report.AppendLine($"Total Files: {totalFiles}");
                report.AppendLine($"Converted: {convertedFiles}");
                report.AppendLine($"Failed: {failedFiles}");
                report.AppendLine();
                
                if (successfulFiles.Count > 0)
                {
                    report.AppendLine("Successfully Converted:");
                    foreach (var file in successfulFiles)
                    {
                        report.AppendLine($"  - {file}");
                    }
                    report.AppendLine();
                }
                
                if (failedFilesList.Count > 0)
                {
                    report.AppendLine("Failed Conversions:");
                    foreach (var file in failedFilesList)
                    {
                        report.AppendLine($"  - {file}");
                    }
                }
                
                File.WriteAllText(reportPath, report.ToString());
                Debug.Log($"[Migrator] Migration report saved: {reportPath}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[Migrator] Failed to save migration report: {e.Message}");
            }
        }
        
        /// <summary>
        /// 단일 파일 마이그레이션 (수동)
        /// </summary>
        public async Task<bool> MigrateSingleFile(string yamlFileName)
        {
            string yamlPath = Path.Combine(yamlDirectory, yamlFileName);
            if (!yamlPath.EndsWith(".yaml"))
            {
                yamlPath += ".yaml";
            }
            
            if (!File.Exists(yamlPath))
            {
                Debug.LogError($"[Migrator] File not found: {yamlPath}");
                return false;
            }
            
            ResetProgress();
            totalFiles = 1;
            
            bool success = await ConvertSingleFile(yamlPath, "");
            
            if (success)
            {
                convertedFiles = 1;
                Debug.Log($"[Migrator] Successfully migrated: {yamlFileName}");
            }
            else
            {
                failedFiles = 1;
                Debug.LogError($"[Migrator] Failed to migrate: {yamlFileName}");
            }
            
            return success;
        }
    }
    
    #if UNITY_EDITOR
    /// <summary>
    /// Unity Editor용 마이그레이션 도구 UI
    /// </summary>
    [CustomEditor(typeof(YamlToJsonMigrator))]
    public class YamlToJsonMigratorEditor : UnityEditor.Editor
    {
        private YamlToJsonMigrator migrator;
        private bool isMigrating = false;
        
        void OnEnable()
        {
            migrator = (YamlToJsonMigrator)target;
        }
        
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Migration Control", EditorStyles.boldLabel);
            
            // 스캔 버튼
            if (GUILayout.Button("Scan YAML Files", GUILayout.Height(30)))
            {
                ScanAndDisplayFiles();
            }
            
            // 마이그레이션 버튼
            EditorGUI.BeginDisabledGroup(isMigrating);
            if (GUILayout.Button("Start Migration", GUILayout.Height(40)))
            {
                StartMigration();
            }
            EditorGUI.EndDisabledGroup();
            
            // 진행률 표시
            if (isMigrating)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Migration Progress:");
                var progressValue = migrator.GetType().GetField("progress", 
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    ?.GetValue(migrator);
                float progress = progressValue != null ? (float)progressValue : 0f;
                    
                EditorGUI.ProgressBar(GUILayoutUtility.GetRect(200, 20), progress, $"{progress * 100:F1}%");
            }
        }
        
        private void ScanAndDisplayFiles()
        {
            string yamlDir = migrator.yamlDirectory;
            if (!Directory.Exists(yamlDir))
            {
                EditorUtility.DisplayDialog("Error", $"Directory not found: {yamlDir}", "OK");
                return;
            }
            
            var files = Directory.GetFiles(yamlDir, "*.yaml", SearchOption.AllDirectories);
            var filteredFiles = files.Where(f => !f.Contains("backup_")).ToArray();
            
            string message = $"Found {filteredFiles.Length} YAML files in:\n{yamlDir}\n\n";
            if (filteredFiles.Length > 0)
            {
                message += "Files to migrate:\n";
                for (int i = 0; i < Mathf.Min(10, filteredFiles.Length); i++)
                {
                    message += $"• {Path.GetFileNameWithoutExtension(filteredFiles[i])}\n";
                }
                if (filteredFiles.Length > 10)
                {
                    message += $"... and {filteredFiles.Length - 10} more";
                }
            }
            
            EditorUtility.DisplayDialog("YAML Files", message, "OK");
        }
        
        private async void StartMigration()
        {
            isMigrating = true;
            
            try
            {
                await migrator.MigrateAllFiles();
                EditorUtility.DisplayDialog("Success", "Migration completed successfully!", "OK");
            }
            catch (Exception e)
            {
                EditorUtility.DisplayDialog("Error", $"Migration failed: {e.Message}", "OK");
            }
            finally
            {
                isMigrating = false;
                Repaint();
            }
        }
    }
    #endif
}