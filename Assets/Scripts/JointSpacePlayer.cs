using UnityEngine;
using System.Collections;
using System.IO;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;
using SmartTeaching.Motion.Yaml.JointSpace; // 1단계에서 만든 클래스가 있는 네임스페이스
using System.Linq;

public class JointSpacePlayer : MonoBehaviour
{
    [Header("설정")]
    [Tooltip("재생할 YAML 파일의 전체 경로")]
    public string yamlFilePath;

    [Tooltip("재생 속도 배율")]
    [Range(0.1f, 4f)]
    public float playbackSpeed = 1.0f;

    [Header("관절 연결")]
    [Tooltip("움직이는 관절 Transform을 순서대로 할당 (link1 ~ link6)")]
    public Transform[] robotJoints = new Transform[6];

    [Tooltip("각 관절의 회전 축 (Unity 좌표계 기준)")]
    public Vector3[] jointAxes = { Vector3.up, Vector3.forward, Vector3.forward, Vector3.forward, Vector3.up, Vector3.forward };

    private Coroutine motionCoroutine;
    private JointSpaceRoot loadedData;
    private Quaternion[] initialJointRotations;

    void Awake()
    {
        initialJointRotations = new Quaternion[robotJoints.Length];
        for (int i = 0; i < robotJoints.Length; i++)
        {
            if (robotJoints[i] != null)
                initialJointRotations[i] = robotJoints[i].localRotation;
        }
    }

    void Start()
    {
        LoadFileAndPlay();
    }

    public void LoadFileAndPlay()
    {
        LoadFile();
        if (loadedData != null)
            Play();
    }

    private void LoadFile()
    {
        if (!File.Exists(yamlFilePath))
        {
            Debug.LogError($"파일을 찾을 수 없습니다: {yamlFilePath}");
            return;
        }
        try
        {
            string yamlText = File.ReadAllText(yamlFilePath);
            var deserializer = new DeserializerBuilder()
                .WithNamingConvention(UnderscoredNamingConvention.Instance) // joint_speed_deg_s 등
                .IgnoreUnmatchedProperties()
                .Build();
            loadedData = deserializer.Deserialize<JointSpaceRoot>(yamlText);
            Debug.Log($"'{loadedData.motions[0].name}' 모션 로드 완료. 웨이포인트: {loadedData.motions[0].waypoints.Count}");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"YAML 파싱 오류: {e.Message}");
            loadedData = null;
        }
    }

    public void Play()
    {
        if (loadedData == null || loadedData.motions.Count == 0) return;
        if (motionCoroutine != null) StopCoroutine(motionCoroutine);
        motionCoroutine = StartCoroutine(PlayMotion(loadedData.motions[0]));
    }

    private IEnumerator PlayMotion(JointSpaceMotion motion)
    {
        var waypoints = motion.waypoints;
        if (waypoints == null || waypoints.Count < 2) yield break;

        Debug.Log("조인트 공간 경로 재생을 시작합니다...");

        for (int i = 0; i < waypoints.Count - 1; i++)
        {
            var startWp = waypoints[i];
            var endWp = waypoints[i + 1];

            // --- 두 웨이포인트 사이의 이동 시간 계산 ---
            float maxAngleChange = 0f;
            for (int j = 0; j < robotJoints.Length; j++)
            {
                float angleChange = Mathf.Abs(endWp.joints[j] - startWp.joints[j]);
                if (angleChange > maxAngleChange)
                    maxAngleChange = angleChange;
            }

            float speed = startWp.speed > 0 ? startWp.speed : motion.parameters.joint_speed_deg_s;
            if (speed <= 0) speed = 1f; // 속도가 0이면 안되므로 최소값 보정
            float duration = maxAngleChange / speed;

            // --- 보간 및 재생 ---
            float elapsedTime = 0f;
            while (elapsedTime < duration)
            {
                elapsedTime += Time.deltaTime * playbackSpeed;
                float t = elapsedTime / duration;

                for (int j = 0; j < robotJoints.Length; j++)
                {
                    if (robotJoints[j] == null) continue;

                    float startAngle = startWp.joints[j];
                    float endAngle = endWp.joints[j];
                    float currentAngle = Mathf.Lerp(startAngle, endAngle, t);
                    
                    Quaternion jointRotation = Quaternion.AngleAxis(currentAngle, jointAxes[j]);
                    robotJoints[j].localRotation = initialJointRotations[j] * jointRotation;
                }
                yield return null;
            }
        }
        
        // 마지막 웨이포인트 각도로 정확히 맞춰주기
        var lastWp = waypoints.Last();
        for (int i = 0; i < robotJoints.Length; i++)
        {
            if (robotJoints[i] != null)
            {
                Quaternion finalRotation = Quaternion.AngleAxis(lastWp.joints[i], jointAxes[i]);
                robotJoints[i].localRotation = initialJointRotations[i] * finalRotation;
            }
        }
        Debug.Log("재생 완료!");
    }
}