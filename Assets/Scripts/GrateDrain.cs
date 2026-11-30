using UnityEngine;

/// <summary>
/// A grate that drains water, unless it's clogged with leaves.
///
/// Every frame it looks for colliders tagged "Leaf" inside a box above the grate.
/// If there are enough, isCovered is true and the grate does nothing.
/// If not, water particles inside that same box shrink and get deleted.
///
/// Setup:
///  1. Put this on the grate. Make sure the tag "Leaf" exists and the leaves have colliders
///     (they can be triggers, and don't need rigidbodies).
///  2. Assign the water ParticleSystem.
///  3. Select the grate to see the check area as a box in the Scene view, then adjust
///     Area Center / Area Size so it covers the grate surface and a bit of space above it.
/// </summary>
public class GrateDrain : MonoBehaviour
{
    public ParticleSystem water;

    [Header("Leaf check + drain area (local space)")]
    public string leafTag = "Leaf";
    [Tooltip("How many leaf colliders must be in the area for the grate to count as covered.")]
    public int leavesToCover = 1;
    public Vector3 areaCenter = new Vector3(0f, 0.25f, 0f);
    public Vector3 areaSize = new Vector3(1f, 0.5f, 1f);

    [Header("Draining")]
    [Tooltip("Size units lost per second by water inside the area.")]
    public float shrinkPerSecond = 0.05f;
    [Tooltip("Particle is deleted once its size drops to this.")]
    public float killThreshold = 0.005f;

    [Header("State (set by the script)")]
    public bool isCovered;

    ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[1024];
    readonly Collider[] hits = new Collider[128];

    void Update()
    {
        isCovered = CountLeaves() >= leavesToCover;
        if (!isCovered) DrainWater(Time.deltaTime);
    }

    int CountLeaves()
    {
        Vector3 center = transform.TransformPoint(areaCenter);
        Vector3 s = transform.lossyScale;
        Vector3 half = new Vector3(
            Mathf.Abs(areaSize.x * s.x),
            Mathf.Abs(areaSize.y * s.y),
            Mathf.Abs(areaSize.z * s.z)) * 0.5f;

        int n = Physics.OverlapBoxNonAlloc(center, half, hits, transform.rotation,
                                           ~0, QueryTriggerInteraction.Collide);
        int leaves = 0;
        for (int i = 0; i < n; i++)
            if (hits[i].CompareTag(leafTag)) leaves++;
        return leaves;
    }

    void DrainWater(float dt)
    {
        if (water == null) return;

        int max = water.main.maxParticles;
        if (buffer.Length < max) buffer = new ParticleSystem.Particle[max];

        int count = water.GetParticles(buffer);
        if (count == 0) return;

        var main = water.main;
        bool local = main.simulationSpace != ParticleSystemSimulationSpace.World;
        Transform simSpace = main.simulationSpace == ParticleSystemSimulationSpace.Custom
            ? main.customSimulationSpace
            : water.transform;

        Vector3 halfSize = areaSize * 0.5f;
        bool changed = false;

        for (int i = 0; i < count; i++)
        {
            Vector3 pos = buffer[i].position;
            if (local && simSpace != null) pos = simSpace.TransformPoint(pos);

            Vector3 lp = transform.InverseTransformPoint(pos) - areaCenter;
            if (Mathf.Abs(lp.x) > halfSize.x ||
                Mathf.Abs(lp.y) > halfSize.y ||
                Mathf.Abs(lp.z) > halfSize.z) continue;

            float size = buffer[i].startSize - shrinkPerSecond * dt;
            if (size <= killThreshold) buffer[i].remainingLifetime = 0f;
            else buffer[i].startSize = size;
            changed = true;
        }

        if (changed) water.SetParticles(buffer, count);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = isCovered ? Color.red : Color.green;
        Gizmos.DrawWireCube(areaCenter, areaSize);
    }
}
