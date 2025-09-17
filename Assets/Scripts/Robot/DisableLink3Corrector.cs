using UnityEngine;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Disables Link3AngleCorrector to prevent incorrect angle corrections
    /// The ArticulationBody already provides correct angles, no correction needed
    /// </summary>
    public class DisableLink3Corrector : MonoBehaviour
    {
        void Start()
        {
            // Find and disable all Link3AngleCorrector components
            Link3AngleCorrector[] correctors = FindObjectsOfType<Link3AngleCorrector>();
            
            foreach (var corrector in correctors)
            {
                Debug.Log($"[DisableLink3Corrector] Disabling Link3AngleCorrector on {corrector.gameObject.name}");
                corrector.enableCorrection = false;
                corrector.enabled = false;
            }
            
            // Also disable in CorrectedAngleRecorder
            CorrectedAngleRecorder[] recorders = FindObjectsOfType<CorrectedAngleRecorder>();
            
            foreach (var recorder in recorders)
            {
                Debug.Log($"[DisableLink3Corrector] Disabling Link3 correction in CorrectedAngleRecorder");
                recorder.enableLink3Correction = false;
            }
            
            Debug.Log("[DisableLink3Corrector] All Link3 angle corrections have been disabled");
        }
    }
}