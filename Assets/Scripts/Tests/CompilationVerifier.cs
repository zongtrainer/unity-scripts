using UnityEngine;
using SmartTeaching.Robot;
using SmartTeaching.Motion.Yaml;
using SmartTeaching.Motion.Yaml.Recording;

namespace SmartTeaching.Tests
{
    /// <summary>
    /// Simple script to verify that all the namespace fixes are working
    /// </summary>
    public class CompilationVerifier : MonoBehaviour
    {
        // Test references to ensure all types can be found
        private CorrectedAngleRecorder correctedRecorder;
        private Link3AngleCorrector link3Corrector;
        private AdvancedJointReader jointReader;
        private Waypoint waypoint;
        private MotionDefinition motionDef;
        private YamlMotionData yamlData;
        
        void Start()
        {
            Debug.Log("[CompilationVerifier] All types resolved successfully!");
            
            // Test creating instances
            waypoint = new Waypoint();
            motionDef = new MotionDefinition();
            yamlData = new YamlMotionData();
            
            Debug.Log("[CompilationVerifier] Successfully created instances of YAML types");
        }
        
        [ContextMenu("Verify Link3 Correction Setup")]
        public void VerifyLink3CorrectionSetup()
        {
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot == null)
            {
                Debug.LogError("[CompilationVerifier] Robot not found!");
                return;
            }
            
            // Check for CorrectedAngleRecorder
            correctedRecorder = robot.GetComponent<CorrectedAngleRecorder>();
            if (correctedRecorder == null)
            {
                Debug.LogWarning("[CompilationVerifier] CorrectedAngleRecorder not found on robot - adding it");
                correctedRecorder = robot.AddComponent<CorrectedAngleRecorder>();
            }
            
            // Check for Link3AngleCorrector
            Transform link3 = FindDeepChild(robot.transform, "link3");
            if (link3 != null)
            {
                link3Corrector = link3.GetComponent<Link3AngleCorrector>();
                if (link3Corrector == null)
                {
                    Debug.LogWarning("[CompilationVerifier] Link3AngleCorrector not found on link3 - adding it");
                    link3Corrector = link3.gameObject.AddComponent<Link3AngleCorrector>();
                }
                
                jointReader = link3.GetComponent<AdvancedJointReader>();
                if (jointReader == null)
                {
                    Debug.LogWarning("[CompilationVerifier] AdvancedJointReader not found on link3 - adding it");
                    jointReader = link3.gameObject.AddComponent<AdvancedJointReader>();
                }
            }
            
            Debug.Log("[CompilationVerifier] Verification complete!");
            Debug.Log($"  - CorrectedAngleRecorder: {(correctedRecorder != null ? "Found" : "Missing")}");
            Debug.Log($"  - Link3AngleCorrector: {(link3Corrector != null ? "Found" : "Missing")}");
            Debug.Log($"  - AdvancedJointReader: {(jointReader != null ? "Found" : "Missing")}");
        }
        
        Transform FindDeepChild(Transform parent, string name)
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
    }
}