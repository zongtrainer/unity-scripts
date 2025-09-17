using UnityEngine;
using SmartTeaching.Robot;
using SmartTeaching.Motion.Yaml;
using System.Linq;
using System.Collections;
using System.Collections.Generic;

namespace SmartTeaching.Tests
{
    /// <summary>
    /// FK 레코딩 문제를 실시간으로 디버깅하는 스크립트
    /// </summary>
    public class FKDebugger : MonoBehaviour
    {
        [Header("=== 참조 컴포넌트 ===")]
        public OptimizedRB10IKController ikController;
        public MotionRecorder motionRecorder;
        public Transform tcpTransform;
        
        [Header("=== 로봇 조인트 ===")]
        public List<ArticulationBody> jointBodies = new List<ArticulationBody>();
        
        [Header("=== 실시간 조인트 값 ===")]
        [SerializeField] private float[] currentJointAngles = new float[6];
        [SerializeField] private float[] ikControllerAngles = new float[6];
        [SerializeField] private float[] articulationAngles = new float[6];
        [SerializeField] private float[] xDriveTargets = new float[6];
        
        [Header("=== 디버그 설정 ===")]
        public bool enableRealtimeMonitoring = false;
        public float monitoringInterval = 0.5f;
        
        private GameObject robot;
        
        void Start()
        {
            FindComponents();
            StartCoroutine(MonitorJointValues());
        }
        
        void FindComponents()
        {
            // 로봇 찾기
            robot = GameObject.Find("rb10_1300e");
            if (robot == null) robot = GameObject.Find("RB10-1300e");
            if (robot == null) robot = GameObject.Find("Robot");
            
            if (robot == null)
            {
                Debug.LogError("[FKDebugger] 로봇을 찾을 수 없습니다!");
                return;
            }
            
            Debug.Log($"[FKDebugger] 로봇 발견: {robot.name}");
            
            // IK Controller 찾기
            if (ikController == null)
                ikController = robot.GetComponentInChildren<OptimizedRB10IKController>();
            
            if (ikController != null)
                Debug.Log("[FKDebugger] IK Controller 발견");
            else
                Debug.LogWarning("[FKDebugger] IK Controller를 찾을 수 없습니다");
            
            // Motion Recorder 찾기
            if (motionRecorder == null)
                motionRecorder = FindObjectOfType<MotionRecorder>();
            
            if (motionRecorder != null)
                Debug.Log("[FKDebugger] Motion Recorder 발견");
            else
                Debug.LogWarning("[FKDebugger] Motion Recorder를 찾을 수 없습니다");
            
            // TCP Transform 찾기
            if (tcpTransform == null)
            {
                tcpTransform = FindDeepChild(robot.transform, "tcp");
                if (tcpTransform == null) tcpTransform = FindDeepChild(robot.transform, "TCP");
                if (tcpTransform == null) tcpTransform = FindDeepChild(robot.transform, "tool0");
                if (tcpTransform == null) tcpTransform = FindDeepChild(robot.transform, "link6");
            }
            
            if (tcpTransform != null)
                Debug.Log($"[FKDebugger] TCP Transform 발견: {tcpTransform.name}");
            else
                Debug.LogWarning("[FKDebugger] TCP Transform을 찾을 수 없습니다");
            
            // ArticulationBody 조인트 찾기
            FindArticulationJoints();
        }
        
        void FindArticulationJoints()
        {
            jointBodies.Clear();
            
            for (int i = 1; i <= 6; i++)
            {
                Transform link = FindDeepChild(robot.transform, $"link{i}");
                if (link != null)
                {
                    ArticulationBody ab = link.GetComponent<ArticulationBody>();
                    if (ab != null)
                    {
                        jointBodies.Add(ab);
                        Debug.Log($"[FKDebugger] Joint {i} 발견: {link.name} (ArticulationBody 있음)");
                    }
                    else
                    {
                        Debug.LogWarning($"[FKDebugger] Joint {i} ({link.name})에 ArticulationBody가 없습니다");
                    }
                }
                else
                {
                    Debug.LogWarning($"[FKDebugger] link{i}를 찾을 수 없습니다");
                }
            }
            
            Debug.Log($"[FKDebugger] 총 {jointBodies.Count}개의 조인트 발견");
        }
        
        IEnumerator MonitorJointValues()
        {
            while (true)
            {
                if (enableRealtimeMonitoring)
                {
                    UpdateJointValues();
                }
                
                yield return new WaitForSeconds(monitoringInterval);
            }
        }
        
        void UpdateJointValues()
        {
            // ArticulationBody에서 직접 읽기
            for (int i = 0; i < jointBodies.Count && i < 6; i++)
            {
                if (jointBodies[i] != null && jointBodies[i].jointType == ArticulationJointType.RevoluteJoint)
                {
                    articulationAngles[i] = jointBodies[i].jointPosition[0] * Mathf.Rad2Deg;
                    xDriveTargets[i] = jointBodies[i].xDrive.target;
                }
            }
            
            // IK Controller에서 읽기
            if (ikController != null)
            {
                ikControllerAngles = ikController.GetCurrentJointAngles();
            }
            
            // 현재 사용되는 값 (MotionRecorder가 읽는 값)
            currentJointAngles = GetCurrentJointAnglesLikeRecorder();
        }
        
        float[] GetCurrentJointAnglesLikeRecorder()
        {
            // MotionRecorder와 동일한 로직으로 읽기
            if (ikController != null && ikController.IsIKActive())
            {
                return ikController.GetCurrentJointAngles();
            }
            
            // ArticulationBody에서 직접 읽기
            float[] angles = new float[6];
            for (int i = 0; i < jointBodies.Count && i < 6; i++)
            {
                if (jointBodies[i] != null && jointBodies[i].jointType == ArticulationJointType.RevoluteJoint)
                {
                    angles[i] = jointBodies[i].jointPosition[0] * Mathf.Rad2Deg;
                }
            }
            return angles;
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
        
        [ContextMenu("테스트 FK 읽기")]
        public void TestReadFK()
        {
            Debug.Log("[FKDebugger] ===== FK 읽기 테스트 =====");
            
            UpdateJointValues();
            
            Debug.Log($"[FKDebugger] ArticulationBody 실제 위치: [{string.Join(", ", articulationAngles.Select(a => a.ToString("F2")))}]");
            Debug.Log($"[FKDebugger] xDrive Target 값: [{string.Join(", ", xDriveTargets.Select(a => a.ToString("F2")))}]");
            Debug.Log($"[FKDebugger] IK Controller 반환값: [{string.Join(", ", ikControllerAngles.Select(a => a.ToString("F2")))}]");
            Debug.Log($"[FKDebugger] 최종 사용값 (Recorder): [{string.Join(", ", currentJointAngles.Select(a => a.ToString("F2")))}]");
            
            // 값 비교
            bool allZero = currentJointAngles.All(a => Mathf.Abs(a) < 0.01f);
            if (allZero)
            {
                Debug.LogError("[FKDebugger] ❌ 모든 조인트 값이 0입니다!");
            }
            else
            {
                Debug.Log("[FKDebugger] ✅ 조인트 값이 정상적으로 읽히고 있습니다.");
            }
        }
        
        [ContextMenu("MotionRecorder 설정 확인")]
        public void CheckMotionRecorderSetup()
        {
            Debug.Log("[FKDebugger] ===== MotionRecorder 설정 확인 =====");
            
            if (motionRecorder == null)
            {
                Debug.LogError("[FKDebugger] ❌ MotionRecorder가 없습니다!");
                Debug.Log("[FKDebugger] GameObject를 생성하고 MotionRecorder 컴포넌트를 추가하세요.");
                return;
            }
            
            Debug.Log("[FKDebugger] ✅ MotionRecorder 존재");
            
            // TCP Transform 확인
            if (motionRecorder.tcpTransform == null)
            {
                Debug.LogError("[FKDebugger] ❌ MotionRecorder의 TCP Transform이 설정되지 않았습니다!");
                
                // 자동 설정 시도
                if (tcpTransform != null)
                {
                    motionRecorder.tcpTransform = tcpTransform;
                    Debug.Log("[FKDebugger] TCP Transform을 자동으로 설정했습니다.");
                }
            }
            else
            {
                Debug.Log($"[FKDebugger] ✅ TCP Transform 설정됨: {motionRecorder.tcpTransform.name}");
            }
            
            // FK 모드 확인
            if (motionRecorder.recordFKCoordinates)
            {
                Debug.Log("[FKDebugger] ✅ FK 레코딩 모드 활성화");
            }
            else
            {
                Debug.LogWarning("[FKDebugger] ⚠️ FK 레코딩 모드가 비활성화되어 있습니다!");
                motionRecorder.recordFKCoordinates = true;
                Debug.Log("[FKDebugger] FK 레코딩 모드를 활성화했습니다.");
            }
            
            // 레코딩 간격 확인
            Debug.Log($"[FKDebugger] 레코딩 간격: {motionRecorder.recordingInterval}초");
            Debug.Log($"[FKDebugger] Blend Radius: {motionRecorder.blendRadiusThreshold}");
        }
        
        [ContextMenu("테스트 레코딩 시작")]
        public void StartTestRecording()
        {
            if (motionRecorder == null)
            {
                Debug.LogError("[FKDebugger] MotionRecorder가 없습니다!");
                return;
            }
            
            CheckMotionRecorderSetup();
            
            Debug.Log("[FKDebugger] 테스트 레코딩을 시작합니다...");
            motionRecorder.StartRecording();
            
            StartCoroutine(MonitorRecording());
        }
        
        IEnumerator MonitorRecording()
        {
            int count = 0;
            while (motionRecorder.isRecording && count < 10)
            {
                yield return new WaitForSeconds(1f);
                count++;
                
                TestReadFK();
                Debug.Log($"[FKDebugger] 레코딩 중... {motionRecorder.recordedWaypointCount}개 웨이포인트");
            }
            
            if (motionRecorder.isRecording)
            {
                motionRecorder.StopRecording();
                Debug.Log($"[FKDebugger] 테스트 레코딩 완료. 총 {motionRecorder.recordedWaypointCount}개 웨이포인트");
            }
        }
        
        void OnGUI()
        {
            if (!enableRealtimeMonitoring) return;
            
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = 14;
            style.normal.textColor = Color.white;
            
            int y = 10;
            int lineHeight = 20;
            
            GUI.Label(new Rect(10, y, 800, lineHeight), "=== FK 디버거 실시간 모니터링 ===", style);
            y += lineHeight;
            
            style.normal.textColor = Color.yellow;
            GUI.Label(new Rect(10, y, 800, lineHeight), 
                $"ArticulationBody: [{string.Join(", ", articulationAngles.Select(a => a.ToString("F1")))}]", style);
            y += lineHeight;
            
            style.normal.textColor = Color.cyan;
            GUI.Label(new Rect(10, y, 800, lineHeight), 
                $"xDrive Targets: [{string.Join(", ", xDriveTargets.Select(a => a.ToString("F1")))}]", style);
            y += lineHeight;
            
            style.normal.textColor = Color.green;
            GUI.Label(new Rect(10, y, 800, lineHeight), 
                $"IK Controller: [{string.Join(", ", ikControllerAngles.Select(a => a.ToString("F1")))}]", style);
            y += lineHeight;
            
            style.normal.textColor = Color.white;
            GUI.Label(new Rect(10, y, 800, lineHeight), 
                $"최종 값 (Recorder): [{string.Join(", ", currentJointAngles.Select(a => a.ToString("F1")))}]", style);
        }
    }
}