using UnityEngine;
using SmartTeaching.Motion.Yaml;
using System.Linq;
using System.Collections.Generic;

namespace SmartTeaching.Tests
{
    /// <summary>
    /// ArticulationBody.jointPosition이 업데이트되지 않는 경우를 위한 대체 레코더
    /// xDrive.target 값을 직접 사용하여 FK를 기록
    /// </summary>
    public class ForceXDriveTargetRecorder : MonoBehaviour
    {
        [Header("Recording Settings")]
        public float recordingInterval = 0.1f;
        public string outputFileName = "fk_xdrive_test.yaml";
        
        [Header("Robot References")]
        private GameObject robot;
        private List<ArticulationBody> jointBodies = new List<ArticulationBody>();
        private Transform tcpTransform;
        
        [Header("Recording State")]
        public bool isRecording = false;
        private List<Waypoint> recordedWaypoints = new List<Waypoint>();
        private int waypointIdCounter = 0;
        private float lastRecordTime = 0f;
        
        void Start()
        {
            FindRobotComponents();
        }
        
        void FindRobotComponents()
        {
            // 로봇 찾기
            robot = GameObject.Find("rb10_1300e");
            if (robot == null) robot = GameObject.Find("RB10-1300e");
            if (robot == null) robot = GameObject.Find("Robot");
            
            if (robot == null)
            {
                Debug.LogError("[ForceXDriveRecorder] 로봇을 찾을 수 없습니다!");
                return;
            }
            
            // TCP 찾기
            tcpTransform = FindDeepChild(robot.transform, "tcp");
            if (tcpTransform == null) tcpTransform = FindDeepChild(robot.transform, "TCP");
            if (tcpTransform == null) tcpTransform = FindDeepChild(robot.transform, "link6");
            
            // 조인트 찾기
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
                        Debug.Log($"[ForceXDriveRecorder] Joint {i} 발견: {link.name}");
                    }
                }
            }
            
            Debug.Log($"[ForceXDriveRecorder] 초기화 완료: {jointBodies.Count}개 조인트");
        }
        
        void Update()
        {
            if (isRecording && Time.time - lastRecordTime >= recordingInterval)
            {
                RecordWaypoint();
                lastRecordTime = Time.time;
            }
        }
        
        void RecordWaypoint()
        {
            float[] jointAngles = GetJointAnglesFromXDrive();
            
            var waypoint = new Waypoint
            {
                Id = waypointIdCounter++,
                Type = "joint",
                Speed = 40.0f,
                BlendRadius = 10.0f
            };
            
            waypoint.SetJointAngles(jointAngles);
            
            // TCP 위치도 기록 (참고용)
            if (tcpTransform != null)
            {
                Vector3 pos = tcpTransform.position;
                Vector3 robotPos = new Vector3(pos.x * 1000f, pos.z * 1000f, pos.y * 1000f);
                Vector3 euler = tcpTransform.rotation.eulerAngles;
                
                waypoint.Pose = new PoseData
                {
                    Position = new PositionData(robotPos.x, robotPos.y, robotPos.z),
                    Orientation = new OrientationData(euler.x, euler.y, euler.z)
                };
            }
            
            recordedWaypoints.Add(waypoint);
            
            // 로그
            string angleString = string.Join(", ", jointAngles.Select(a => a.ToString("F2")));
            Debug.Log($"[ForceXDriveRecorder] Waypoint {waypoint.Id}: [{angleString}]");
        }
        
        float[] GetJointAnglesFromXDrive()
        {
            float[] angles = new float[6];
            
            for (int i = 0; i < jointBodies.Count && i < 6; i++)
            {
                if (jointBodies[i] != null && jointBodies[i].jointType == ArticulationJointType.RevoluteJoint)
                {
                    // xDrive.target을 직접 사용
                    angles[i] = jointBodies[i].xDrive.target;
                    
                    // 비교를 위해 실제 위치도 로그
                    if (jointBodies[i].jointPosition.dofCount > 0)
                    {
                        float actualPos = jointBodies[i].jointPosition[0] * Mathf.Rad2Deg;
                        float diff = Mathf.Abs(angles[i] - actualPos);
                        if (diff > 1.0f)
                        {
                            Debug.LogWarning($"[ForceXDriveRecorder] Joint {i+1}: Target={angles[i]:F2}°, Actual={actualPos:F2}°, Diff={diff:F2}°");
                        }
                    }
                }
                else
                {
                    angles[i] = 0f;
                }
            }
            
            return angles;
        }
        
        [ContextMenu("Start Recording")]
        public void StartRecording()
        {
            recordedWaypoints.Clear();
            waypointIdCounter = 0;
            isRecording = true;
            lastRecordTime = Time.time;
            
            Debug.Log("[ForceXDriveRecorder] 레코딩 시작 (xDrive.target 사용)");
        }
        
        [ContextMenu("Stop Recording")]
        public void StopRecording()
        {
            isRecording = false;
            Debug.Log($"[ForceXDriveRecorder] 레코딩 중지. {recordedWaypoints.Count}개 웨이포인트");
        }
        
        [ContextMenu("Save YAML")]
        public void SaveYaml()
        {
            if (recordedWaypoints.Count == 0)
            {
                Debug.LogWarning("[ForceXDriveRecorder] 저장할 웨이포인트가 없습니다!");
                return;
            }
            
            var yamlData = new YamlMotionData();
            var motion = new MotionDefinition
            {
                Name = "xdrive_target_motion",
                MotionType = "joint_path",
                ExecutionMode = "j_add",
                CoordinateFrame = "robot_base_frame",
                Parameters = new MotionParameters
                {
                    BlendOption = "RADIUS",
                    BlendType = "INTENDED"
                },
                Waypoints = new List<Waypoint>(recordedWaypoints)
            };
            
            // 마지막 웨이포인트 속도 조정
            if (motion.Waypoints.Count >= 2)
            {
                motion.Waypoints[motion.Waypoints.Count - 1].Speed = 10.0f;
                motion.Waypoints[motion.Waypoints.Count - 1].BlendRadius = 0.0f;
            }
            
            yamlData.Motions.Add(motion);
            
            // YAML 저장
            var serializer = GetComponent<YamlMotionSerializer>();
            if (serializer == null)
            {
                serializer = gameObject.AddComponent<YamlMotionSerializer>();
            }
            
            string fileName = System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_xdrive.yaml";
            var task = serializer.SaveYamlFileAsync(yamlData, fileName, SaveContext.Recorded);
            
            Debug.Log($"[ForceXDriveRecorder] YAML 파일 저장 중: {fileName}");
        }
        
        [ContextMenu("Test Read Joint Values")]
        public void TestReadJointValues()
        {
            Debug.Log("[ForceXDriveRecorder] ===== 조인트 값 테스트 =====");
            
            for (int i = 0; i < jointBodies.Count && i < 6; i++)
            {
                if (jointBodies[i] != null && jointBodies[i].jointType == ArticulationJointType.RevoluteJoint)
                {
                    float target = jointBodies[i].xDrive.target;
                    float actual = 0f;
                    bool hasActual = false;
                    
                    if (jointBodies[i].jointPosition.dofCount > 0)
                    {
                        actual = jointBodies[i].jointPosition[0] * Mathf.Rad2Deg;
                        hasActual = true;
                    }
                    
                    if (hasActual)
                    {
                        Debug.Log($"  Joint {i+1}: Target={target:F2}°, Actual={actual:F2}°, Diff={Mathf.Abs(target - actual):F2}°");
                    }
                    else
                    {
                        Debug.LogWarning($"  Joint {i+1}: Target={target:F2}° (실제 위치 없음)");
                    }
                }
            }
            
            Debug.Log("[ForceXDriveRecorder] ===== 테스트 완료 =====");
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
        
        void OnGUI()
        {
            if (!isRecording) return;
            
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = 16;
            style.fontStyle = FontStyle.Bold;
            style.normal.textColor = Color.red;
            
            GUI.Label(new Rect(10, 10, 300, 30), $"● RECORDING ({recordedWaypoints.Count} waypoints)", style);
        }
    }
}