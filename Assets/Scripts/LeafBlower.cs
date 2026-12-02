using UnityEngine;

/// <summary>
/// Leaf blower: while firing, enables "Active While On" objects, starts looping
/// audio + haptics via HapticAudioFeedback, and shrinks water particles inside a cone.
/// </summary>
public class LeafBlower : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Mouth of the blower. Its forward (+Z) is the blow direction.")]
    public Transform nozzle;
    [Tooltip("Your comrade's water particle system(s).")]
    public ParticleSystem[] waterSystems;
    [Tooltip("Handles looping sound and haptics while blowing.")]
    public HapticAudioFeedback feedback;

    [Header("Cone")]
    [Tooltip("Rotates the cone relative to the nozzle, in degrees (X = pitch, Y = yaw, Z = roll). 0,0,0 = straight out of the nozzle's +Z.")]
    public Vector3 directionOffsetEuler = Vector3.zero;
    public float range = 3f;
    [Range(1f, 90f)] public float coneHalfAngle = 20f;

    [Header("Shrinking")]
    [Tooltip("Size units lost per second (at point-blank range).")]
    public float shrinkPerSecond = 0.05f;
    [Tooltip("Particle is killed once its size drops to this.")]
    public float killThreshold = 0.005f;
    [Tooltip("Shrink is weaker at the far end of the cone. 0 = uniform, 1 = fades to nothing at max range.")]
    [Range(0f, 1f)] public float distanceFalloff = 0.5f;

    [Header("State")]
    [Tooltip("On/off. Tick it in the inspector to test without a controller. " +
             "StartBlowing()/StopBlowing() set this too, so input and the checkbox stay in sync.")]
    public bool isBlowing = false;

    [Tooltip("These objects are enabled only while the blower is on (e.g. extra lights, an exhaust glow, a spinning fan).")]
    public GameObject[] activeWhileOn;

    bool appliedState = false;
    ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[1024];

    // Hook these to your input / XR events -----------------------------------
    public void StartBlowing() { isBlowing = true; }
    public void StopBlowing() { isBlowing = false; }
    public void SetBlowing(bool on) { isBlowing = on; }
    // ------------------------------------------------------------------------

    void Awake()
    {
        if (feedback == null)
            feedback = GetComponent<HapticAudioFeedback>();

        foreach (var go in activeWhileOn)
            if (go != null) go.SetActive(isBlowing);
    }

    void Update()
    {
        // Reacts to changes from code OR from ticking the checkbox in the inspector.
        if (isBlowing != appliedState) ApplyState();

        if (isBlowing) ShrinkWaterInCone(Time.deltaTime);
    }

    void ApplyState()
    {
        appliedState = isBlowing;

        foreach (var go in activeWhileOn)
            if (go != null) go.SetActive(isBlowing);

        if (feedback == null) return;

        if (isBlowing)
            feedback.StartLoop(ResolveFeedbackHand());
        else
            feedback.StopLoop();
    }

    HapticAudioFeedback.Hand ResolveFeedbackHand()
    {
        if (feedback == null) return HapticAudioFeedback.Hand.Right;
        return feedback.hand switch
        {
            HapticAudioFeedback.HandMode.Left => HapticAudioFeedback.Hand.Left,
            HapticAudioFeedback.HandMode.Right => HapticAudioFeedback.Hand.Right,
            HapticAudioFeedback.HandMode.Both => HapticAudioFeedback.Hand.Both,
            _ => feedback.LastHand
        };
    }

    void OnDisable()
    {
        // If the blower object is disabled mid-blow, make sure everything shuts off cleanly.
        if (appliedState)
        {
            isBlowing = false;
            ApplyState();
        }
    }

    void ShrinkWaterInCone(float dt)
    {
        Transform n = nozzle != null ? nozzle : transform;
        Vector3 origin = n.position;
        Vector3 dir = ConeRotation(n) * Vector3.forward;
        float cosHalf = Mathf.Cos(coneHalfAngle * Mathf.Deg2Rad);
        float rangeSqr = range * range;

        foreach (var ps in waterSystems)
        {
            if (ps == null) continue;

            int max = ps.main.maxParticles;
            if (buffer.Length < max) buffer = new ParticleSystem.Particle[max];

            int count = ps.GetParticles(buffer);
            if (count == 0) continue;

            var main = ps.main;
            bool local = main.simulationSpace != ParticleSystemSimulationSpace.World;
            Transform simSpace = main.simulationSpace == ParticleSystemSimulationSpace.Custom
                ? main.customSimulationSpace
                : ps.transform;

            bool changed = false;

            for (int i = 0; i < count; i++)
            {
                Vector3 pos = buffer[i].position;
                if (local && simSpace != null) pos = simSpace.TransformPoint(pos);

                Vector3 to = pos - origin;
                float sqr = to.sqrMagnitude;
                if (sqr > rangeSqr) continue;

                float dist = Mathf.Sqrt(sqr);
                // Particle right at the nozzle counts as in the cone.
                if (dist > 0.0001f && Vector3.Dot(to / dist, dir) < cosHalf) continue;

                float strength = 1f - distanceFalloff * (dist / range);
                float size = buffer[i].startSize - shrinkPerSecond * strength * dt;

                if (size <= killThreshold)
                {
                    buffer[i].remainingLifetime = 0f; // dies this frame
                }
                else
                {
                    buffer[i].startSize = size;
                }
                changed = true;
            }

            if (changed) ps.SetParticles(buffer, count);
        }
    }

    Quaternion ConeRotation(Transform n)
    {
        return n.rotation * Quaternion.Euler(directionOffsetEuler);
    }

    void OnDrawGizmosSelected()
    {
        Transform n = nozzle != null ? nozzle : transform;
        Quaternion rot = ConeRotation(n);
        Vector3 fwd = rot * Vector3.forward;
        Vector3 up = rot * Vector3.up;
        Vector3 right = rot * Vector3.right;

        Gizmos.color = Color.cyan;
        float r = Mathf.Tan(coneHalfAngle * Mathf.Deg2Rad) * range;
        Vector3 end = n.position + fwd * range;
        Gizmos.DrawLine(n.position, end);
        foreach (Vector3 d in new[] { up, -up, right, -right })
            Gizmos.DrawLine(n.position, end + d * r);
    }
}