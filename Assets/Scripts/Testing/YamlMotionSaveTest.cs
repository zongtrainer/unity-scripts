using System.Threading.Tasks;
using UnityEngine;
using SmartTeaching.Motion.Yaml;

namespace SmartTeaching.Testing
{
    public class YamlMotionSaveTest : MonoBehaviour
    {
        private YamlMotionManager yamlManager;

        async void Start()
        {
            yamlManager = YamlMotionManager.Instance;
            
            // 약간의 대기 후 테스트 실행
            await Task.Delay(2000);
            await TestSaveToSubfolders();
        }

        async Task TestSaveToSubfolders()
        {
            Debug.Log("===== YAML Motion Save Test Started =====");
            
            // 테스트 데이터 생성
            var testData = YamlMotionSerializer.CreateSampleData();
            string timestamp = System.DateTime.Now.ToString("HHmmss");
            
            // 1. Recorded 폴더에 저장 테스트
            string recordedFileName = $"test_recorded_{timestamp}";
            bool recordedSuccess = await yamlManager.SaveMotionToYaml(testData, recordedFileName, SaveContext.Recorded);
            
            if (recordedSuccess)
            {
                Debug.Log($"✅ [TEST] Successfully saved to recorded folder: {recordedFileName}.yaml");
            }
            else
            {
                Debug.LogError($"❌ [TEST] Failed to save to recorded folder");
            }
            
            // 2. Edited 폴더에 저장 테스트
            string editedFileName = $"test_edited_{timestamp}";
            bool editedSuccess = await yamlManager.SaveMotionToYaml(testData, editedFileName, SaveContext.Edited);
            
            if (editedSuccess)
            {
                Debug.Log($"✅ [TEST] Successfully saved to edited folder: {editedFileName}.yaml");
            }
            else
            {
                Debug.LogError($"❌ [TEST] Failed to save to edited folder");
            }
            
            // 3. Exported 폴더에 저장 테스트
            string exportedFileName = $"test_exported_{timestamp}";
            bool exportedSuccess = await yamlManager.SaveMotionToYaml(testData, exportedFileName, SaveContext.Exported);
            
            if (exportedSuccess)
            {
                Debug.Log($"✅ [TEST] Successfully saved to exported folder: {exportedFileName}.yaml");
            }
            else
            {
                Debug.LogError($"❌ [TEST] Failed to save to exported folder");
            }
            
            // 4. 파일 로드 테스트
            await Task.Delay(500); // AssetDatabase.Refresh를 기다림
            
            var loadedData = await yamlManager.LoadMotionFromYaml(recordedFileName);
            if (loadedData != null)
            {
                Debug.Log($"✅ [TEST] Successfully loaded file from subfolders: {loadedData.Version}");
            }
            else
            {
                Debug.LogError($"❌ [TEST] Failed to load file from subfolders");
            }
            
            Debug.Log("===== YAML Motion Save Test Completed =====");
            
            // 테스트 결과 요약
            int successCount = 0;
            if (recordedSuccess) successCount++;
            if (editedSuccess) successCount++;
            if (exportedSuccess) successCount++;
            if (loadedData != null) successCount++;
            
            Debug.Log($"📊 Test Results: {successCount}/4 tests passed");
            
            if (successCount == 4)
            {
                Debug.Log("🎉 All tests passed! YAML files are now saving to correct subfolders.");
            }
            else
            {
                Debug.LogWarning("⚠️ Some tests failed. Please check the console for details.");
            }
        }
    }
}