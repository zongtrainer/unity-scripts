using UnityEngine;
using System.Collections;
using System.IO;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;
using SmartTeaching.Motion.Yaml.Preset;

public class PresetPlayer : MonoBehaviour
{
    [Header("설정")]
    [Tooltip("재생할 PRESET 파일의 전체 경로")]
    public string presetFilePath;

    [Tooltip("재생 속도 배율")]
    [Range(0.1f, 4f)]
    public float playbackSpeed = 1.0f;

    [Header("관절 연결 (매우 중요!)")]
    [Tooltip("움직이는 관절 Transform을 순서대로 할당 (link1 ~ link6)")]
    public Transform[] robotJoints = new Transform[6];

    [Tooltip("각 관절의 회전 축 (Unity 좌표계 기준). 순서대로 할당.")]
    public Vector3[] jointAxes = new Vector3[6]
    {
        Vector3.up,    // Joint 1 (link1)은 보통 Y축 회전
        Vector3.forward, // Joint 2 (link2)는 보통 Z축 회전
        Vector3.forward, // Joint 3 (link3)는 보통 Z축 회전
        Vector3.forward, // Joint 4 (link4)는 보통 Z축 회전
        Vector3.up,    // Joint 5 (link5)는 보통 Y축 회전
        Vector3.forward  // Joint 6 (link6)는 보통 Z축 회전
    };

    private Coroutine motionCoroutine;
    private PresetMotionFile loadedPreset;
    private Quaternion[] initialJointRotations; // 초기 회전 값을 저장할 배열

    void Awake()
    {
        // 스크립트 시작 시, 각 관절의 초기 로컬 회전 값을 저장합니다.
        // 이는 원본 프리팹의 자세를 기준으로 삼기 위함입니다.
        initialJointRotations = new Quaternion[robotJoints.Length];
        for (int i = 0; i < robotJoints.Length; i++)
        {
            if (robotJoints[i] != null)
            {
                initialJointRotations[i] = robotJoints[i].localRotation;
            }
        }
    }

    void Start()
    {
        LoadPresetFileAndPlay();
    }

    public async void LoadPresetFileAndPlay()
    {
        await System.Threading.Tasks.Task.Run(() => LoadPresetFile());
        if (loadedPreset != null)
        {
            Play();
        }
    }

    private void LoadPresetFile()
    {
        if (!File.Exists(presetFilePath))
        {
            Debug.LogError($"파일을 찾을 수 없습니다: {presetFilePath}");
            return;
        }
        try
        {
            string yamlText = File.ReadAllText(presetFilePath);
            var deserializer = new DeserializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();
            loadedPreset = deserializer.Deserialize<PresetMotionFile>(yamlText);
        }
        catch (System.Exception e)
        {
            Debug.LogError($"YAML 파싱 오류: {e.Message}");
            loadedPreset = null;
        }
    }

    public void Play()
    {
        if (loadedPreset == null) return;
        if (motionCoroutine != null) StopCoroutine(motionCoroutine);
        motionCoroutine = StartCoroutine(PlayMotion());
    }

    private IEnumerator PlayMotion()
    {
        var keyframes = loadedPreset.motionData.keyframes;
        if (keyframes == null || keyframes.Count < 2) yield break;

        Debug.Log("정교한 FK 방식으로 프리셋 재생을 시작합니다...");

        float elapsedTime = 0f;
        float totalDuration = loadedPreset.motionData.totalDuration;
        int currentKeyframeIndex = 0;

        while (elapsedTime < totalDuration)
        {
            elapsedTime += Time.deltaTime * playbackSpeed;
            while (currentKeyframeIndex < keyframes.Count - 1 && keyframes[currentKeyframeIndex + 1].time <= elapsedTime)
            {
                currentKeyframeIndex++;
            }
            if (currentKeyframeIndex >= keyframes.Count - 1) break;

            var startKeyframe = keyframes[currentKeyframeIndex];
            var endKeyframe = keyframes[currentKeyframeIndex + 1];
            float segmentDuration = endKeyframe.time - startKeyframe.time;
            float timeInSegment = elapsedTime - startKeyframe.time;
            float t = (segmentDuration > 0.001f) ? timeInSegment / segmentDuration : 1f;

            for (int i = 0; i < robotJoints.Length; i++)
            {
                if (robotJoints[i] == null) continue;

                float startAngle = startKeyframe.jointValues[i];
                float endAngle = endKeyframe.jointValues[i];
                float currentAngle = Mathf.Lerp(startAngle, endAngle, t);
                
                // --- 핵심 로직 ---
                // 1. YAML에서 읽어온 각도만큼의 회전을 계산합니다. (AngleAxis 사용)
                Quaternion jointRotation = Quaternion.AngleAxis(currentAngle, jointAxes[i]);
                
                // 2. 이 회전 값을 관절의 '초기 회전 값'에 곱해줍니다.
                // 이렇게 해야 원본 모델의 기본 자세 위에 움직임이 더해집니다.
                robotJoints[i].localRotation = initialJointRotations[i] * jointRotation;
            }
            yield return null;
        }

        // 마지막 키프레임 각도로 정확히 맞춰주기
        var lastKeyframe = keyframes[keyframes.Count - 1];
        for (int i = 0; i < robotJoints.Length; i++)
        {
            if (robotJoints[i] != null)
            {
                Quaternion finalRotation = Quaternion.AngleAxis(lastKeyframe.jointValues[i], jointAxes[i]);
                robotJoints[i].localRotation = initialJointRotations[i] * finalRotation;
            }
        }
        Debug.Log("프리셋 재생 완료!");
    }
}