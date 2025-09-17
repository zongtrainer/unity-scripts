using UnityEngine;

public class JointRotationLimiter : MonoBehaviour
{
    public enum Mode { Hinge, ThreeAxis }
    public enum Axis { X, Y, Z }

    [Header("공통")]
    public Mode mode = Mode.Hinge;
    [Tooltip("초기 로컬 회전(레스트 포즈)을 기준으로 제한하는 게 일반적으로 안정적입니다.")]
    public bool relativeToRestPose = true;
    private Quaternion _restLocalRotation;

    [Header("Hinge 설정")]
    public Axis hingeAxis = Axis.Y;
    [Range(-360f, 360f)] public float minAngle = -90f;
    [Range(-360f, 360f)] public float maxAngle =  90f;

    [Header("ThreeAxis 설정 (각 축 클램프)")]
    [Range(-360f, 360f)] public float minX = -5f;
    [Range(-360f, 360f)] public float maxX =  5f;
    [Range(-360f, 360f)] public float minY = -120f;
    [Range(-360f, 360f)] public float maxY =  120f;
    [Range(-360f, 360f)] public float minZ = -180f;
    [Range(-360f, 360f)] public float maxZ =  180f;

    void Awake()
    {
        _restLocalRotation = transform.localRotation;
    }

    void LateUpdate()
    {
        // ChainIK가 만든 포즈 이후에 실행되어야 함
        if (mode == Mode.Hinge)
            LimitHinge();
        else
            LimitThreeAxis();
    }

    void LimitHinge()
    {
        // 기준 회전 보정
        Quaternion q = relativeToRestPose ? Quaternion.Inverse(_restLocalRotation) * transform.localRotation
                                          : transform.localRotation;

        Vector3 e = ToSignedEuler(q.eulerAngles);

        switch (hingeAxis)
        {
            case Axis.X:
                e.x = Mathf.Clamp(e.x, minAngle, maxAngle);
                e.y = 0f; e.z = 0f; // 1축 힌지면 나머지는 0으로 고정
                break;
            case Axis.Y:
                e.y = Mathf.Clamp(e.y, minAngle, maxAngle);
                e.x = 0f; e.z = 0f;
                break;
            case Axis.Z:
                e.z = Mathf.Clamp(e.z, minAngle, maxAngle);
                e.x = 0f; e.y = 0f;
                break;
        }

        Quaternion limited = Quaternion.Euler(e);
        transform.localRotation = relativeToRestPose ? _restLocalRotation * limited : limited;
    }

    void LimitThreeAxis()
    {
        Quaternion q = relativeToRestPose ? Quaternion.Inverse(_restLocalRotation) * transform.localRotation
                                          : transform.localRotation;

        Vector3 e = ToSignedEuler(q.eulerAngles);
        e.x = Mathf.Clamp(e.x, minX, maxX);
        e.y = Mathf.Clamp(e.y, minY, maxY);
        e.z = Mathf.Clamp(e.z, minZ, maxZ);

        Quaternion limited = Quaternion.Euler(e);
        transform.localRotation = relativeToRestPose ? _restLocalRotation * limited : limited;
    }

    static Vector3 ToSignedEuler(Vector3 euler0_360)
    {
        // 0~360 → -180~180 로 변환
        float sx = (euler0_360.x > 180f) ? euler0_360.x - 360f : euler0_360.x;
        float sy = (euler0_360.y > 180f) ? euler0_360.y - 360f : euler0_360.y;
        float sz = (euler0_360.z > 180f) ? euler0_360.z - 360f : euler0_360.z;
        return new Vector3(sx, sy, sz);
    }
}

