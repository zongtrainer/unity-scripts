using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Target pose preprocessing (Collision avoidance + workspace clamp + smoothing) - Enhanced version
/// - Workspace clamping
/// - ComputePenetration-based separation (push) + ClosestPoint proximity repulsion
/// - Multiple tool-forward samples (0/3/6 cm) check
/// - Option to exclude robot colliders (layer/hierarchy)
/// - EMWA smoothing, weakened rotation near singularity
/// </summary>
[DisallowMultipleComponent]
public class TargetAvoidanceFilter : MonoBehaviour
{
    [Header("Robot References")]
    public Transform robotBase;           // usually link0
    public Transform robotRoot;           // root of the entire robot (for excluding its colliders)

    [Header("Robot Exclusion for Target")]
    [Tooltip("Completely exclude robot colliders from target preprocessing.")]
    public bool excludeRobotForTarget = true;
    [Tooltip("Layers used by the robot (can be multiple). If set, exclusion also applies by layer.")]
    public LayerMask robotLayers;

    [Header("Workspace Limits")]
    [Tooltip("Robot maximum reach length (approximate sum of link lengths). Recommended to use with margin.")]
    public float maxReach = 1.30f;
    public float reachMargin = 0.02f;
    

    [Header("Obstacle Avoidance (ENV ONLY recommended)")]
    [Tooltip("Layers to avoid (environment/obstacles). Exclude robot layers here.")]
    public LayerMask avoidLayers = ~0;
    [Tooltip("Search radius around target (meters).")]
    public float probeRadius = 0.06f;             // 6 cm
    [Tooltip("Preferred minimum clearance (meters); repulsion applies when closer.")]
    public float preferredClearance = 0.04f;      // 4 cm
    [Tooltip("Proximity repulsion gain (recommended 0.5 ~ 3).")]
    public float repulseGain = 1.2f;
    [Tooltip("Maximum push per frame (meters).")]
    public float maxPushPerFrame = 0.02f;         // 2 cm
    
    [Header("Tool-Forward Samples")]
    [Tooltip("Sample forward direction (+Z local) to prevent scraping.")]
    public bool useForwardSamples = true;
    [Tooltip("Forward sample offsets (meters).")]
    public float[] forwardSampleOffsets = new float[] { 0.00f, 0.03f, 0.06f };

    [Header("Smoothing (EMWA)")]
    [Tooltip("Position smoothing strength (0=disabled).")]
    public float posSmooth = 14f;
    [Tooltip("Rotation smoothing strength (0=disabled).")]
    public float rotSmooth = 12f;

    [Header("Far Target Handling")]
    [Tooltip("Rotation tracking fade starts at this ratio of Lmax (position priority).")]
    [Range(0.7f, 1.0f)] public float rotFadeStartRatio = 0.95f;

    // Internal state (optional: used when raw pose is set externally)
    Vector3 rawPos;
    Quaternion rawRot;
    bool hasRaw;

    // ---- Query sphere (for ComputePenetration) ----
    SphereCollider probeSphere;
    Transform probeTf;

    public void SetRawPose(Vector3 position, Quaternion rotation)
    {
        rawPos = position;
        rawRot = rotation;
        hasRaw = true;
    }

    void Awake()
    {
        if (!robotBase) robotBase = transform;
        if (!robotRoot && robotBase) robotRoot = robotBase.root;

        // Hidden query object creation (small sphere to approximate a point)
        var go = new GameObject("TargetAvoidance_ProbeSphere");
        go.hideFlags = HideFlags.HideAndDontSave;
        probeTf = go.transform;
        probeSphere = go.AddComponent<SphereCollider>();
        probeSphere.isTrigger = true;    // no physics reaction
        probeSphere.enabled = true;
        // Optionally set layer if needed: go.layer = LayerMask.NameToLayer("Ignore Raycast");
    }

    void OnDestroy()
    {
        if (probeTf != null) DestroyImmediate(probeTf.gameObject);
    }

    void Reset()
    {
        if (!robotBase) robotBase = transform;
        if (!robotRoot && robotBase) robotRoot = robotBase.root;
        rawPos = transform.position;
        rawRot = transform.rotation;
        hasRaw = true;
    }

    void LateUpdate()
    {
        // 1) Raw pose
        Vector3 desiredPos = hasRaw ? rawPos : transform.position;
        Quaternion desiredRot = hasRaw ? rawRot : transform.rotation;

        // 2) Workspace clamp
        Vector3 basePos = robotBase ? robotBase.position : Vector3.zero;
        float Lmax = Mathf.Max(0.0001f, maxReach - reachMargin);
        Vector3 vBase = desiredPos - basePos;
        float L = vBase.magnitude;
        if (L > Lmax) desiredPos = basePos + vBase.normalized * Lmax;

        // 3) Collision avoidance (environment only)
        Vector3 pushAccum = Vector3.zero;

        // Check points: target position + (optional) tool-forward offsets
        List<Vector3> samplePoints = new List<Vector3>(4) { desiredPos };
        if (useForwardSamples && forwardSampleOffsets != null && forwardSampleOffsets.Length > 0)
        {
            Vector3 fwd = desiredRot * Vector3.forward;
            foreach (float ofs in forwardSampleOffsets)
                samplePoints.Add(desiredPos + fwd * ofs);
        }

        // Configure query sphere (small sphere approximating a point)
        float queryRadius = Mathf.Max(0.005f, probeRadius * 0.35f); // prevent excessive push
        if (probeSphere != null) probeSphere.radius = queryRadius;

        foreach (var p in samplePoints)
        {
            // Collect nearby colliders (environment layers only recommended)
            Collider[] hits = Physics.OverlapSphere(p, probeRadius, avoidLayers, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) continue;

            // Move query sphere to position p
            if (probeTf != null)
            {
                probeTf.position = p;
                probeTf.rotation = Quaternion.identity;
            }

            foreach (var h in hits)
            {
                // --- Safety guards ---
                if (h == null) continue;
                if (!h.enabled) continue;
                if (!h.gameObject.activeInHierarchy) continue;

                // ✅ Exclude robot (hierarchy)
                if (excludeRobotForTarget && robotRoot && h.transform.IsChildOf(robotRoot))
                    continue;

                // ✅ Exclude robot (layers)
                if (excludeRobotForTarget && ((1 << h.gameObject.layer) & robotLayers) != 0)
                    continue;

                // 3-a) Penetration → use ComputePenetration to get minimal separation vector
                if (probeSphere != null && probeTf != null)
                {
                    if (Physics.ComputePenetration(
                        probeSphere, probeTf.position, probeTf.rotation, // colliderA (our small sphere)
                        h, h.transform.position, h.transform.rotation,   // colliderB (environment)
                        out Vector3 penDir, out float penDist))
                    {
                        if (penDist > 0f)
                        {
                            float push = Mathf.Min(penDist + preferredClearance, maxPushPerFrame);
                            pushAccum += penDir.normalized * push;
                            continue;
                        }
                    }
                }

                // 3-b) Not penetrating, but too close → repulsion based on ClosestPoint
                Vector3 cp = h.ClosestPoint(p);
                Vector3 d = (p - cp);
                float len = d.magnitude;

                if (len < preferredClearance && len > 1e-4f)
                {
                    float k = repulseGain * (preferredClearance - len) / Mathf.Max(preferredClearance, 1e-6f);
                    pushAccum += d.normalized * (k * preferredClearance);
                }
            }
        }

        // Frame-wise push limit + apply
        if (pushAccum.sqrMagnitude > 1e-12f)
        {
            pushAccum = Vector3.ClampMagnitude(pushAccum, maxPushPerFrame);
            desiredPos += pushAccum;
        }

        // 4) Weaken rotation tracking near singularity (position priority)
        float rotScale = 1f;
        if (Lmax > 0f)
        {
            float start = rotFadeStartRatio * Lmax;
            float currentL = (desiredPos - basePos).magnitude; // after push/clamp
            if (currentL > start)
            {
                float t = Mathf.InverseLerp(start, Lmax, Mathf.Min(currentL, Lmax));
                rotScale = 1f - t; // closer to 0 as distance increases
            }
        }
        Quaternion blendedRot = Quaternion.Slerp(transform.rotation, desiredRot, rotScale);

        // 5) EMWA smoothing
        float aPos = posSmooth > 0f ? (1f - Mathf.Exp(-posSmooth * Time.deltaTime)) : 1f;
        float aRot = rotSmooth > 0f ? (1f - Mathf.Exp(-rotSmooth * Time.deltaTime)) : 1f;

        transform.position = Vector3.Lerp(transform.position, desiredPos, aPos);
        transform.rotation = Quaternion.Slerp(transform.rotation, blendedRot, aRot);

        hasRaw = false; // reset: if no external update next frame, keep current transform
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.25f);
        Gizmos.DrawSphere(transform.position, probeRadius);

        if (robotBase)
        {
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.25f);
            Gizmos.DrawWireSphere(robotBase.position, Mathf.Max(0.0001f, maxReach - reachMargin));
        }

        if (useForwardSamples && forwardSampleOffsets != null && forwardSampleOffsets.Length > 0)
        {
            Gizmos.color = new Color(0.3f, 1f, 0.3f, 0.5f);
            Vector3 fwd = transform.rotation * Vector3.forward;
            foreach (float ofs in forwardSampleOffsets)
                Gizmos.DrawWireSphere(transform.position + fwd * ofs, probeRadius * 0.5f);
        }
    }
#endif
}
