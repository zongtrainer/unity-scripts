using UnityEngine;
using System;

#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Jacobian IK (Geometric Jacobian + Damped Least Squares) for a 6-DoF serial arm,
/// driving Unity ArticulationBody revolute joints.
///
/// Math
/// - Geometric Jacobian (world): J_i = [ z_i × (p_e − p_i) ; z_i ]
/// - DLS: dq = J^T (J J^T + λ^2 I)^(-1) [dp; dθ]
///
/// Features
/// 1) RB10 axis preset (applied once, inspector edits preserved)
/// 2) Target surface projection (optional)
/// 3) Predictive avoidance: slide position step along obstacle surface
/// 4) Self-collision avoidance: ComputePenetration (hard separation) + ClosestPoint (soft repulsion)
/// 5) Line-of-sight (LOS) reroute: if robot blocks TCP↔Target, create temporary waypoint and slide
/// 6) Per-iteration joint rotation clamp (deg)
/// 7) Workspace clamp to the maximum reach + orientation weighting that increases near the target
/// 8) TCP “forward axis” can be chosen (X/Y/Z ±) and is aligned to look at target
/// </summary>
public class JacobianIK : MonoBehaviour
{
    [Header("Kinematic Chain (Base -> Joint6)")]
    public ArticulationBody[] joints;    // 6 revolute joints in order
    public Transform endEffector;        // TCP / tool frame
    public Transform target;             // desired target pose

    [Header("Axes & Limits")]
    [Tooltip("Back-compat flag; preset is also controlled by 'preset' + 'applyPresetOnce'.")]
    public bool useRB10Preset = true;

    public enum PresetMode { None, RB10 }

    [Tooltip("Preset which is applied once on reset/validate if 'applyPresetOnce' is true.")]
    public PresetMode preset = PresetMode.RB10;

    [Tooltip("Geometric Jacobian axis per joint in the JOINT LOCAL frame. Flip sign if needed.")]
    public Vector3[] jointLocalAxes = new Vector3[6];

    [Tooltip("Joint limits used when 'useLimits' is true (degrees).")]
    public Vector2[] limitsDeg = new Vector2[6];

    [Tooltip("Clamp drive.target within limitsDeg when true.")]
    public bool useLimits = true;

    [Header("Solver")]
    [Range(1, 50)] public int iterations = 16;        // inner IK iterations per Update
    [Range(0.01f, 1f)] public float step = 0.5f;      // joint update scale
    public float posGain = 1.0f;                      // position error gain
    public float rotGain = 0.8f;                      // orientation error gain
    public float damping = 0.06f;                     // DLS λ (0.02~0.1 typical)
    public float positionTolerance = 1e-3f;           // convergence threshold (m)
    public float rotationToleranceDeg = 0.5f;         // convergence threshold (deg)

    [Header("Advanced")]
    [Tooltip("For ArticulationBody(Revolute), Unity uses local X as the motion axis.")]
    public bool useABLocalXAxis = true;
    public bool drawDebug = true;

    [Header("Preset Apply Control")]
    [SerializeField, Tooltip("Apply preset once then set this to false automatically.")]
    private bool applyPresetOnce = true;

    // ===================== Self-Collision Avoidance =====================
    [Header("Self-Collision Avoidance (EE vs Robot Links)")]
    [Tooltip("Link colliders to avoid. If empty, auto-collected (excluding EE children).")]
    public Collider[] avoidColliders;
    [Tooltip("Effective radius of TCP sphere approximation.")]
    public float tcpRadius = 0.03f;
    [Tooltip("Desired clearance between TCP and robot links.")]
    public float safeMargin = 0.01f;
    [Tooltip("Repulsion strength (linear offset per iteration).")]
    public float repelGain = 0.35f;
    [Tooltip("LayerMask used for predictive/avoidance casts.")]
    public LayerMask avoidLayerMask = ~0;
    // ===================================================================

    // ===================== Target Projection (optional) =================
    [Header("Target Projection (optional)")]
    [Tooltip("When blocked, project Target onto surface and keep a small offset.")]
    public bool projectTargetToSafeSurface = true;
    [Tooltip("0 -> Raycast, >0 -> SphereCast radius for projection check.")]
    public float targetCastRadius = 0.03f;
    [Tooltip("Offset distance from hit surface for projected Target.")]
    public float targetProjectMargin = 0.01f;
    [Tooltip("Layers used for surface projection (e.g., Robot + Environment).")]
    public LayerMask targetProjectMask = ~0;
    // ===================================================================

    // ===================== Line of Sight (TCP<->Target) =================
    [Header("Line of Sight (TCP <-> Target)")]
    [Tooltip("If the robot occludes TCP↔Target, reroute via slide + temporary waypoint.")]
    public bool enforceLineOfSight = true;
    [Tooltip("SphereCast radius for LOS check (similar to tcpRadius).")]
    public float losCastRadius = 0.03f;
    [Tooltip("Layers used for LOS (usually Robot only).")]
    public LayerMask losMask = ~0;
    [Tooltip("When sliding, keep this fraction of normal component (0 = fully tangent).")]
    [Range(0f, 0.3f)] public float losKeepNormalFrac = 0.05f;
    [Tooltip("Extra offset along the normal for the waypoint.")]
    public float losWaypointExtra = 0.00f;
    [Tooltip("Frames to keep the waypoint after LOS is clear (hysteresis).")]
    public int losWaypointHoldFrames = 6;

    private Vector3? losWaypoint;  // cached temporary waypoint
    private int losHoldCounter = 0;
    // ===================================================================

    // ===================== Workspace (Reach) ============================
    [Header("Workspace (Reach)")]
    public Transform robotBase;         // link0 / base frame (for reach clamp)
    public float maxReach = 1.30f;      // approximate total reach
    public float reachMargin = 0.02f;   // keep a small buffer to the limit

    public enum TcpForwardAxis { PlusX, MinusX, PlusY, MinusY, PlusZ, MinusZ }
    [Tooltip("Which TCP axis is considered 'forward' and will look at the target.")]
    public TcpForwardAxis tcpForward = TcpForwardAxis.PlusZ;
    // ===================================================================

    // ===================== Rate Limit ==================================
    [Header("Rate Limit")]
    [Tooltip("Max rotation per joint per iteration (deg). Larger values can cause instability.")]
    public float maxDegPerIter = 5f;
    // ===================================================================

    // Internal query collider for penetration tests
    private SphereCollider querySphere;
    private Transform queryTf;

    int DoF => joints != null ? joints.Length : 0;

    [Header("Options")]
    [Tooltip("Ignore colliders that are children of the end effector.")]
    public bool ignoreEndEffectorChildren = true;

    void Awake()
    {
        // Create hidden sphere used only for ComputePenetration queries
        var go = new GameObject("EE_QuerySphere");
        go.hideFlags = HideFlags.HideAndDontSave;
        queryTf = go.transform;
        querySphere = go.AddComponent<SphereCollider>();
        querySphere.isTrigger = true;
    }

    void OnDestroy()
    {
        if (queryTf != null) DestroyImmediate(queryTf.gameObject);
    }

    void Reset()
    {
        EnsureArraySizes();
        if (applyPresetOnce && (preset == PresetMode.RB10 || useRB10Preset))
        {
            ApplyRB10Preset();
            applyPresetOnce = false;
        }
    }

    void OnValidate()
    {
        EnsureArraySizes();
        if (applyPresetOnce && (preset == PresetMode.RB10 || useRB10Preset))
        {
            ApplyRB10Preset();
            applyPresetOnce = false;
        }
    }

    void EnsureArraySizes()
    {
        int n = Mathf.Max(DoF, 6);
        if (jointLocalAxes == null || jointLocalAxes.Length != n)
            jointLocalAxes = new Vector3[n];
        if (limitsDeg == null || limitsDeg.Length != n)
            limitsDeg = new Vector2[n];
    }

    void ApplyRB10Preset()
    {
        // URDF-like axes: [Z, Y, Y, Y, Z, Y]
        Vector3 Z = Vector3.forward, Y = Vector3.up;

        for (int i = 0; i < jointLocalAxes.Length; i++) jointLocalAxes[i] = Z;
        if (jointLocalAxes.Length >= 6)
        {
            jointLocalAxes[0] = Z;
            jointLocalAxes[1] = Y;
            jointLocalAxes[2] = Y;
            jointLocalAxes[3] = Y;
            jointLocalAxes[4] = Z;
            jointLocalAxes[5] = Y;
        }

        for (int i = 0; i < limitsDeg.Length; i++)
            limitsDeg[i] = new Vector2(-180f, 180f);
    }

#if UNITY_EDITOR
    [ContextMenu("Reapply RB10 Preset (Overwrite All)")]
    private void ReapplyRB10Preset()
    {
        ApplyRB10Preset();
        EditorUtility.SetDirty(this);
    }
#endif

    void Update()
    {
        if (target == null || endEffector == null || joints == null || DoF == 0) return;

        // Optionally project target onto safe surface if blocked
        ProjectTargetIfUnsafe();

        // Auto-collect robot link colliders if not provided
        if (avoidColliders == null || avoidColliders.Length == 0)
            AutoCollectAvoidColliders();

        for (int it = 0; it < iterations; it++)
        {
            // --- Current EE/Target states ---
            Vector3 pE = endEffector.position;
            Quaternion qE = endEffector.rotation;
            Vector3 pT = target.position;
            Quaternion qT = target.rotation;

            // --- Position goal: clamp the target to reachable workspace ---
            Vector3 pGoal = ClampToReach(pT);

            // --- Primary position objective (EE -> pGoal) ---
            Vector3 dp = (pGoal - pE) * posGain;

            // Predictive avoidance: if dp would hit something, slide along surface
            PredictAndAdjustDp(ref dp, pE, tcpRadius, safeMargin, avoidLayerMask);

            // LOS reroute: if robot blocks TCP->Target ray, slide + set temporary waypoint
            float dSafe = Mathf.Max(tcpRadius + safeMargin, targetProjectMargin);
            bool occluded = EnsureLineOfSight(ref dp, pE, pT, dSafe);

            // If we have a waypoint, bias motion towards it (position first)
            if (losWaypoint.HasValue)
            {
                Vector3 toWp = losWaypoint.Value - pE;
                if (toWp.magnitude > 1e-4f) dp = toWp * posGain;
            }

            // --- Orientation objective: align chosen TCP forward axis to look at Target ---
            Vector3 pE_predict = pE + dp;
            Vector3 lookDir = (pT - pE_predict);
            if (lookDir.sqrMagnitude < 1e-10f) lookDir = (pT - pE);

            Vector3 tcpFwdNow = GetTcpForwardWorld();
            Quaternion qLook = Quaternion.FromToRotation(tcpFwdNow, lookDir.normalized) * qE;

            // Weight orientation more as we get closer to the goal
            float distErr = (pGoal - pE).magnitude;
            float rotWeight = 1f - Mathf.Clamp01(distErr / (Mathf.Max(0.001f, maxReach) * 0.4f));
            float rotGainScaled = rotGain * (0.25f + 0.75f * rotWeight);
            if (occluded) rotGainScaled *= 0.5f; // soften while occluded

            Quaternion dqRot = qLook * Quaternion.Inverse(qE);
            dqRot.ToAngleAxis(out float angDeg, out Vector3 axisW);
            if (float.IsNaN(axisW.x)) axisW = Vector3.zero;
            if (angDeg > 180f) angDeg -= 360f;
            Vector3 dtheta = axisW.sqrMagnitude > 1e-12f
                ? axisW.normalized * Mathf.Deg2Rad * angDeg * rotGainScaled
                : Vector3.zero;

            // Add self-collision repulsion to position step
            dp += ComputeRepulsiveOffset(pE);

            // Convergence check
            if (dp.magnitude <= positionTolerance && Mathf.Abs(angDeg) <= rotationToleranceDeg)
                break;

            // --- Build geometric Jacobian J (6 x n) ---
            int n = DoF;
            float[,] J = new float[6, n];

            for (int i = 0; i < n; i++)
            {
                var ji = joints[i];
                if (ji == null) continue;

                Vector3 pi = ji.transform.position;

                // AB(Revolute) uses local X axis
                Vector3 axisLocal = useABLocalXAxis ? Vector3.right : jointLocalAxes[i];
                Vector3 zi = ji.transform.TransformDirection(axisLocal).normalized;

                Vector3 Jlin = Vector3.Cross(zi, (pE - pi));
                Vector3 Jang = zi;

                J[0, i] = Jlin.x;  J[1, i] = Jlin.y;  J[2, i] = Jlin.z;
                J[3, i] = Jang.x;  J[4, i] = Jang.y;  J[5, i] = Jang.z;
            }

            // rhs b = [dp; dθ]
            float[] b = new float[6] { dp.x, dp.y, dp.z, dtheta.x, dtheta.y, dtheta.z };

            // DLS solve
            float[] dq = SolveDLS(J, b, damping);

            // Apply joint deltas (with per-iteration clamp)
            for (int i = 0; i < DoF; i++)
            {
                float delta = dq[i] * step; // radians
                float deltaDeg = Mathf.Clamp(delta * Mathf.Rad2Deg, -maxDegPerIter, maxDegPerIter);
                ApplyJointDeltaToAB(joints[i], jointLocalAxes[i], deltaDeg * Mathf.Deg2Rad);
            }
        }

        if (drawDebug)
            Debug.DrawLine(endEffector.position, target.position, Color.yellow); // visual helper only
    }

    // -------------------- Workspace Clamp --------------------
    Vector3 ClampToReach(Vector3 pTarget)
    {
        if (!robotBase) return pTarget;
        Vector3 p0 = robotBase.position;
        float Lmax = Mathf.Max(0.0001f, maxReach - reachMargin);
        Vector3 v = pTarget - p0;
        float L = v.magnitude;
        return (L <= Lmax) ? pTarget : p0 + v / Mathf.Max(L, 1e-6f) * Lmax;
    }

    // -------------------- TCP Forward (world) --------------------
    Vector3 GetTcpForwardWorld()
    {
        switch (tcpForward)
        {
            case TcpForwardAxis.PlusX:  return endEffector.right;
            case TcpForwardAxis.MinusX: return -endEffector.right;
            case TcpForwardAxis.PlusY:  return endEffector.up;
            case TcpForwardAxis.MinusY: return -endEffector.up;
            case TcpForwardAxis.MinusZ: return -endEffector.forward;
            default:                    return endEffector.forward; // PlusZ
        }
    }

    // -------------------- Target Surface Projection --------------------
    void ProjectTargetIfUnsafe()
    {
        if (!projectTargetToSafeSurface || target == null || endEffector == null) return;

        Vector3 pE = endEffector.position;
        Vector3 toT = target.position - pE;
        float dist = toT.magnitude;
        if (dist < 1e-4f) return;

        Vector3 dir = toT / dist;
        bool hitSomething;
        RaycastHit hit;

        if (targetCastRadius > 1e-5f)
            hitSomething = Physics.SphereCast(pE, targetCastRadius, dir, out hit, dist, targetProjectMask, QueryTriggerInteraction.Ignore);
        else
            hitSomething = Physics.Raycast(pE, dir, out hit, dist, targetProjectMask, QueryTriggerInteraction.Ignore);

        if (hitSomething)
        {
            float dSafe = Mathf.Max(tcpRadius + safeMargin, targetProjectMargin);
            target.position = hit.point + hit.normal * dSafe;
#if UNITY_EDITOR
            if (drawDebug) Debug.DrawLine(pE, hit.point, Color.cyan);
#endif
        }
    }

    // -------------------- Predictive Avoidance (dp slide) --------------------
    Vector3 SlideAlongSurface(Vector3 dp, Vector3 hitNormal, float keepNormalFrac = 0.0f)
    {
        Vector3 n = hitNormal.normalized;
        Vector3 tangential = dp - Vector3.Dot(dp, n) * n;
        return tangential + keepNormalFrac * Vector3.Project(dp, n);
    }

    bool PredictAndAdjustDp(ref Vector3 dp, Vector3 pE, float sphereRadius, float margin, LayerMask mask)
    {
        float moveDist = dp.magnitude;
        if (moveDist < 1e-5f) return false;

        Vector3 dir = dp / moveDist;
        float castRadius = Mathf.Max(1e-4f, sphereRadius);

        if (Physics.SphereCast(pE, castRadius, dir, out RaycastHit hit, moveDist + margin, mask, QueryTriggerInteraction.Ignore))
        {
            float stopDist = Mathf.Max(0f, hit.distance - margin);
            Vector3 dpStop = dir * stopDist;

            Vector3 dpRemain = dp - dpStop;
            Vector3 dpSlide  = SlideAlongSurface(dpRemain, hit.normal, keepNormalFrac: 0.05f);

            dp = dpStop + dpSlide;
#if UNITY_EDITOR
            if (drawDebug) Debug.DrawRay(hit.point, hit.normal * 0.05f, Color.green);
#endif
            return true;
        }
        return false;
    }

    // -------------------- Line of Sight (TCP<->Target) --------------------
    bool EnsureLineOfSight(ref Vector3 dp, Vector3 pE, Vector3 pT, float dSafe)
    {
        if (!enforceLineOfSight) return false;

        Vector3 dir = pT - pE;
        float dist = dir.magnitude;
        if (dist < 1e-5f) return false;
        dir /= dist;

        if (Physics.SphereCast(pE, Mathf.Max(1e-4f, losCastRadius), dir,
                               out RaycastHit hit, dist, losMask, QueryTriggerInteraction.Ignore))
        {
            // Slide tangentially; reduce inward component if any
            Vector3 dpSlide = SlideAlongSurface(dp, hit.normal, keepNormalFrac: losKeepNormalFrac);
            float towardWall = Mathf.Max(0f, Vector3.Dot(dp, -hit.normal));
            if (towardWall > 0f) dpSlide -= hit.normal * towardWall * 0.7f;
            dp = dpSlide;

            // Create/refresh waypoint above the obstacle
            Vector3 wp = hit.point + hit.normal * (dSafe + losWaypointExtra);
            losWaypoint = wp;
            losHoldCounter = losWaypointHoldFrames;

#if UNITY_EDITOR
            if (drawDebug)
            {
                Debug.DrawLine(pE, hit.point, Color.blue);
                Debug.DrawRay(hit.point, hit.normal * 0.05f, Color.cyan);
                Debug.DrawLine(hit.point, wp, Color.green);
            }
#endif
            return true;
        }
        else
        {
            // Hysteresis for smoother clearing
            if (losHoldCounter > 0) losHoldCounter--;
            else losWaypoint = null;
            return false;
        }
    }

    // -------------------- Self-Collision Repulsion --------------------
    Vector3 ComputeRepulsiveOffset(Vector3 pE)
    {
        if (avoidColliders == null) return Vector3.zero;

        float dSafe = Mathf.Max(0f, tcpRadius + safeMargin);
        Vector3 total = Vector3.zero;

        // Setup query sphere pose
        queryTf.position = pE;
        queryTf.rotation = Quaternion.identity;
        querySphere.radius = tcpRadius;

        foreach (var col in avoidColliders)
        {
            if (col == null) continue;

            // Layer filter
            if (((1 << col.gameObject.layer) & avoidLayerMask) == 0)
                continue;

            // Ignore EE child colliders
            if (ignoreEndEffectorChildren && endEffector != null && col.transform.IsChildOf(endEffector))
                continue;

            // (1) If overlapping, separate using ComputePenetration (hard)
            if (Physics.ComputePenetration(
                querySphere, queryTf.position, queryTf.rotation,
                col, col.transform.position, col.transform.rotation,
                out Vector3 dir, out float dist))
            {
                float push = dist + (dSafe - 1e-4f); // small buffer
                total += repelGain * push * dir;
#if UNITY_EDITOR
                if (drawDebug) Debug.DrawRay(pE, repelGain * push * dir, Color.magenta);
#endif
                continue;
            }

            // (2) If near but not overlapping, push softly away from ClosestPoint (soft)
            Vector3 closest = col.ClosestPoint(pE);
            Vector3 v = pE - closest;
            float dd = v.magnitude;
            if (dd < dSafe)
            {
                Vector3 n = (dd > 1e-5f) ? (v / dd) : GuessNormal(col, pE);
                float pen = dSafe - dd;
                total += repelGain * pen * n;
#if UNITY_EDITOR
                if (drawDebug) Debug.DrawLine(closest, pE, Color.red);
#endif
            }
        }
        return total;
    }

    // Fallback normal guess when pE is numerically at the closest point
    Vector3 GuessNormal(Collider col, Vector3 pE)
    {
        Vector3 c = col.bounds.center;
        Vector3 n = (pE - c);
        if (n.sqrMagnitude < 1e-8f) n = Vector3.up;
        return n.normalized;
    }

    // -------------------- Apply joint delta to ArticulationBody --------------------
    void ApplyJointDeltaToAB(ArticulationBody ab, Vector3 localAxis, float deltaRad)
    {
        if (ab == null) return;

        float currentDeg = 0f;
        if (ab.jointPosition.dofCount > 0)
            currentDeg = ab.jointPosition[0] * Mathf.Rad2Deg;

        float newTargetDeg = currentDeg + deltaRad * Mathf.Rad2Deg;

        if (useLimits)
        {
            int idx = System.Array.IndexOf(joints, ab);
            if (idx >= 0 && idx < limitsDeg.Length)
                newTargetDeg = Mathf.Clamp(newTargetDeg, limitsDeg[idx].x, limitsDeg[idx].y);
        }

        var drive = ab.xDrive;  // revolute uses xDrive
        drive.target = newTargetDeg;
        ab.xDrive = drive;
    }

    // -------------------- DLS solver --------------------
    float[] SolveDLS(float[,] J, float[] b, float lambda)
    {
        int m = 6;
        int n = J.GetLength(1);

        // A = J J^T + λ^2 I (6x6)
        float[,] A = new float[m, m];
        for (int r = 0; r < m; r++)
        {
            for (int c = 0; c < m; c++)
            {
                float s = 0f;
                for (int k = 0; k < n; k++)
                    s += J[r, k] * J[c, k];
                A[r, c] = s + ((r == c) ? (lambda * lambda) : 0f);
            }
        }

        // Solve A y = b
        float[] y = SolveLinearSystem(A, b);

        // dq = J^T y
        float[] dq = new float[n];
        for (int i = 0; i < n; i++)
        {
            float s = 0f;
            for (int r = 0; r < m; r++)
                s += J[r, i] * y[r];
            dq[i] = s;
        }
        return dq;
    }

    // Small 6x6 Gaussian elimination (no pivoting beyond row swaps)
    float[] SolveLinearSystem(float[,] A, float[] b)
    {
        int n = b.Length;
        float[,] M = new float[n, n + 1];
        for (int r = 0; r < n; r++)
        {
            for (int c = 0; c < n; c++) M[r, c] = A[r, c];
            M[r, n] = b[r];
        }

        for (int i = 0; i < n; i++)
        {
            // partial pivoting
            int piv = i;
            float maxA = Mathf.Abs(M[i, i]);
            for (int r = i + 1; r < n; r++)
            {
                float v = Mathf.Abs(M[r, i]);
                if (v > maxA) { maxA = v; piv = r; }
            }
            if (piv != i)
            {
                for (int c = i; c <= n; c++)
                {
                    float tmp = M[i, c]; M[i, c] = M[piv, c]; M[piv, c] = tmp;
                }
            }

            float diag = M[i, i];
            if (Mathf.Abs(diag) < 1e-8f) diag = 1e-8f; // avoid divide-by-zero
            for (int c = i; c <= n; c++) M[i, c] /= diag;

            for (int r = i + 1; r < n; r++)
            {
                float f = M[r, i];
                for (int c = i; c <= n; c++)
                    M[r, c] -= f * M[i, c];
            }
        }

        float[] x = new float[n];
        for (int i = n - 1; i >= 0; i--)
        {
            float sum = M[i, n];
            for (int c = i + 1; c < n; c++)
                sum -= M[i, c] * x[c];
            x[i] = sum;
        }
        return x;
    }

    // -------------------- Utilities --------------------
    void AutoCollectAvoidColliders()
    {
        if (joints == null || joints.Length == 0) return;

        var list = new System.Collections.Generic.List<Collider>();
        for (int i = 0; i < joints.Length; i++)
        {
            if (joints[i] == null) continue;
            var cols = joints[i].GetComponentsInChildren<Collider>(true);
            foreach (var c in cols)
            {
                if (c == null) continue;
                if (ignoreEndEffectorChildren && endEffector != null && c.transform.IsChildOf(endEffector))
                    continue;
                if (((1 << c.gameObject.layer) & avoidLayerMask) == 0)
                    continue;
                if (!list.Contains(c)) list.Add(c);
            }
        }
        avoidColliders = list.ToArray();
    }
}
