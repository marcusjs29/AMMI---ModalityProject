using UnityEngine;

/// <summary>
/// Shows the "Happy" object while the wall is dry, and the "Sad" object while any
/// water particle is touching the wall's collider.
///
/// Setup:
///  1. Put this on the object with your collider (Box, Sphere, Capsule, or a CONVEX Mesh collider).
///  2. Assign the water ParticleSystem.
///  3. Assign the Happy and Sad objects (e.g. your two TMP text objects).
///
/// Reads the particles directly, so the water system does NOT need its Collision
/// module or "Send Collision Messages" turned on.
/// </summary>
[RequireComponent(typeof(Collider))]
public class FloodWall : MonoBehaviour
{
    public ParticleSystem water;
    public GameObject happyObject;
    public GameObject sadObject;

    [Tooltip("Stays sad this long after the last touch, so it doesn't flicker between gaps in the water.")]
    public float sadLingerSeconds = 0.5f;
    [Tooltip("Extra reach around the collider, in meters, for what counts as touching.")]
    public float touchPadding = 0.02f;

    public bool IsFlooded { get; private set; }

    Collider wall;
    ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[1024];
    float lastTouchTime = float.NegativeInfinity;

    void Awake()
    {
        wall = GetComponent<Collider>();
        SetFace(false);
    }

    void Update()
    {
        if (WaterTouching()) lastTouchTime = Time.time;

        bool flooded = Time.time - lastTouchTime <= sadLingerSeconds;
        if (flooded != IsFlooded) SetFace(flooded);
    }

    void SetFace(bool flooded)
    {
        IsFlooded = flooded;
        if (happyObject != null) happyObject.SetActive(!flooded);
        if (sadObject != null) sadObject.SetActive(flooded);
    }

    bool WaterTouching()
    {
        if (water == null) return false;

        int max = water.main.maxParticles;
        if (buffer.Length < max) buffer = new ParticleSystem.Particle[max];

        int count = water.GetParticles(buffer);
        if (count == 0) return false;

        var main = water.main;
        bool local = main.simulationSpace != ParticleSystemSimulationSpace.World;
        Transform simSpace = main.simulationSpace == ParticleSystemSimulationSpace.Custom
            ? main.customSimulationSpace
            : water.transform;

        Bounds bounds = wall.bounds;

        for (int i = 0; i < count; i++)
        {
            Vector3 pos = buffer[i].position;
            if (local && simSpace != null) pos = simSpace.TransformPoint(pos);

            float reach = buffer[i].GetCurrentSize(water) * 0.5f + touchPadding;
            float reachSqr = reach * reach;

            // Cheap early-out: skip particles clearly away from the collider's box.
            if (bounds.SqrDistance(pos) > reachSqr) continue;

            // Exact check. A particle inside the collider gives a distance of 0.
            Vector3 closest = wall.ClosestPoint(pos);
            if ((closest - pos).sqrMagnitude <= reachSqr) return true;
        }
        return false;
    }
}