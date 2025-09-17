using UnityEngine;
using System.Collections;
using System.Threading.Tasks;
using SmartTeaching.Motion.Yaml; // 네임스페이스가 맞는지 확인하세요.

public class MotionReplayer : MonoBehaviour
{
    [Header("설정")]
    [Tooltip("재생할 YAML 파일 이름 (확장자 포함)")]
    public string fileNameToPlay = "your_motion_file.yaml";

    [Header("오브젝트 연결")]
    [Tooltip("움직임을 적용할 대상 오브젝트 (IK Target)")]
    public Transform targetObject;

    [Tooltip("로봇 베이스 좌표계 역할을 할 오브젝트")]
    public Transform robotBaseFrame;
    
    private YamlMotionSerializer serializer;
    private Coroutine motionCoroutine;

    async void Start()
    {
        if (targetObject == null || robotBaseFrame == null)
        {
            Debug.LogError("Target Object 또는 Robot Base Frame이 할당되지 않았습니다!");
            return;
        }

        serializer = FindObjectOfType<YamlMotionSerializer>();
        if (serializer == null)
        {
            Debug.LogError("씬에 YamlMotionSerializer 컴포넌트가 존재하지 않습니다!");
            return;
        }

        await LoadAndPlayMotion();
    }

    public async Task LoadAndPlayMotion()
    {
        // YamlMotionSerializer를 사용해 비동기로 파일 로드
        YamlMotionData motionDataWrapper = await serializer.LoadYamlFileAsync(fileNameToPlay);
        
        // 실제 모션 데이터는 MotionPreset 클래스 안에 있을 수 있습니다.
        // PresetUI.cs를 보면 MotionPreset이라는 클래스를 사용합니다.
        // 하지만 여기서는 우선 YAML 파일의 구조에 직접 접근한다고 가정합니다.
        // 만약 YamlMotionData 안에 keyframes가 없다면, 데이터 구조를 확인해야 합니다.
        // 여기서는 사용자가 보여준 YAML 구조를 직접 파싱한다고 가정합니다.
        
        // (이 부분은 실제 데이터 구조에 따라 변경이 필요할 수 있습니다)
        // 여기서는 예시로 첫번째 MotionDefinition을 사용합니다.
        if (motionDataWrapper != null && motionDataWrapper.Motions.Count > 0)
        {
            // 이전에 보여주신 keyframe 기반 YAML은 MotionPreset 클래스와 더 유사해 보입니다.
            // 우선 V2 스크립트의 Waypoint 구조를 사용한다고 가정하고 다시 확인하겠습니다.
            // 만약 여기서도 멈춘다면, 데이터 구조가 Waypoint가 아닌 Keyframe일 확률이 높습니다.
            // 그 경우를 대비해 PlayKeyframeMotion 코루틴을 사용합니다.
            
            // TODO: motionDataWrapper.Motions[0] 안에 keyframes가 있는지, Waypoints가 있는지 확인 필요
            // 여기서는 `PresetUI.cs`와 같이 Keyframe 구조라고 가정하고 진행합니다.
            // MotionDefinition에 Keyframes 리스트가 있다고 가정하겠습니다.
            
            // MotionDefinition 클래스에 Keyframes 리스트가 있다고 가정하고,
            // 없으면 Waypoints를 사용하도록 합니다.
            // 이 부분은 실제 데이터 클래스 정의를 봐야 정확합니다.
            
            // --- 이 부분을 실제 프로젝트의 데이터 구조에 맞게 수정해야 합니다. ---
            // 여기서는 사용자가 보여준 `PresetUI`의 `MotionPreset` 구조를 따릅니다.
            // 로드된 데이터가 실제로는 `MotionPreset` 객체여야 할 수 있습니다.
            // 우선은 이전에 보여주신 keyframe YAML을 직접 파싱한다고 가정합니다.

            // 현재 구조에서는 `PlayKeyframeMotion`을 직접 호출하기 어렵습니다.
            // `PresetUI`와 `PresetManager`의 역할을 다시 확인해야 합니다.
            
            // 가장 간단한 방법은 이전에 제공된 V2 스크립트의 로직을 다시 점검하는 것입니다.
            Debug.Log($"Loaded motion with {motionDataWrapper.Motions[0].Waypoints.Count} waypoints.");
            StartMotion(motionDataWrapper.Motions[0]);
        }
    }

    public void StartMotion(MotionDefinition motion)
    {
        if (motionCoroutine != null)
        {
            StopCoroutine(motionCoroutine);
        }
        motionCoroutine = StartCoroutine(PlayWaypointMotion(motion));
    }

    // V2에서 사용했던 Waypoint + 속도/거리 기반 재생 로직
    private IEnumerator PlayWaypointMotion(MotionDefinition motion)
    {
        Debug.Log($"'{motion.Name}' 모션 재생 (Waypoint 방식) 시작...");
        if (motion.Waypoints.Count < 2)
        {
            Debug.LogWarning("Waypoint가 2개 미만이라 경로를 만들 수 없습니다.");
            yield break;
        }

        // 시작 지점으로 이동
        targetObject.position = GetWorldPosition(motion.Waypoints[0].Pose.Position);
        targetObject.rotation = GetWorldRotation(motion.Waypoints[0].Pose.Orientation);
        yield return null;


        for (int i = 0; i < motion.Waypoints.Count - 1; i++)
        {
            Waypoint currentWp = motion.Waypoints[i];
            Waypoint nextWp = motion.Waypoints[i + 1];

            Vector3 startPos = GetWorldPosition(currentWp.Pose.Position);
            Quaternion startRot = GetWorldRotation(currentWp.Pose.Orientation);
            Vector3 endPos = GetWorldPosition(nextWp.Pose.Position);
            Quaternion endRot = GetWorldRotation(nextWp.Pose.Orientation);

            float distance = Vector3.Distance(startPos, endPos);
            float speed = currentWp.Speed > 0 ? currentWp.Speed : motion.Parameters.LinearSpeed;
            if (speed <= 0) speed = 0.1f;
            
            float duration = distance / speed;

            Debug.Log($"Segment {i}: duration = {duration}");

            float elapsedTime = 0f;
            while (elapsedTime < duration)
            {
                float t = elapsedTime / duration;
                targetObject.position = Vector3.Lerp(startPos, endPos, t);
                targetObject.rotation = Quaternion.Slerp(startRot, endRot, t);
                elapsedTime += Time.deltaTime;
                yield return null;
            }

            targetObject.position = endPos;
            targetObject.rotation = endRot;
        }

        Debug.Log("모션 재생 완료!");
    }
    
    private Vector3 GetWorldPosition(PositionData localPos)
    {
        Vector3 localPos_m = new Vector3(localPos.X, localPos.Y, localPos.Z);
        return robotBaseFrame.TransformPoint(localPos_m);
    }
    
    private Quaternion GetWorldRotation(OrientationData localRot_deg)
    {
        Quaternion localRotation = Quaternion.Euler(localRot_deg.Rx, localRot_deg.Ry, localRot_deg.Rz);
        return robotBaseFrame.rotation * localRotation;
    }
}