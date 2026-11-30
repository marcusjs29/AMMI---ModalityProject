using System.Collections.Generic;
using UnityEngine;
using Oculus.Haptics; // Meta XR Haptics SDK

/// <summary>
/// Leaf blower: while firing, plays an "air" effect + looping sound and shrinks
/// any water particles inside a cone in front of the nozzle. Particles that
/// shrink below a threshold are killed.
///
/// Setup:
///  1. Put this on the leaf blower object. Create an empty child at the nozzle
///     tip, with its blue (Z) axis pointing out of the nozzle, and assign it to "Nozzle".
///  2. Assign the water ParticleSystem(s) to "Water Systems".
///  3. (Optional) Add your "air" particle object (child of the nozzle) to "Active While On",
///     and assign an AudioClip (an AudioSource is added automatically).
///  4. (Optional) Assign a Meta Haptic Clip; it loops on the chosen hand while blowing.
///  5. Hook up input: with XR Grab Interactable, use the "Activated" event -> StartBlowing()
///     and the "Deactivated" event -> StopBlowing(). That gives you hold-to-spray.
/// </summary>
public class LeafBlower : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Mouth of the blower. Its forward (+Z) is the blow direction.")]
    public Transform nozzle;
    [Tooltip("Your comrade's water particle system(s).")]
    public ParticleSystem[] waterSystems;
    [Tooltip("Looping hair-dryer sound. Just drop the clip here.")]
    public AudioClip blowerClip;
    [Tooltip("Looping haptic clip played on the controller while blowing.")]
    public HapticClip hapticClip;
    public Controller hapticHand = Controller.Right;
    [Range(0f, 1f)] public float hapticAmplitude = 1f;
    AudioSource blowerAudio; // created automatically from Blower Clip
    HapticClipPlayer hapticPlayer;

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

    [Header("Audio")]
    public float audioFadeSpeed = 6f;
    public float maxVolume = 1f;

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
        foreach (var go in activeWhileOn)
            if (go != null) go.SetActive(isBlowing);

        if (blowerClip != null)
        {
            blowerAudio = gameObject.AddComponent<AudioSource>();
            blowerAudio.spatialBlend = 1f; // 3D sound, comes from the blower
            blowerAudio.clip = blowerClip;
            blowerAudio.loop = true;
            blowerAudio.playOnAwake = false;
            blowerAudio.volume = 0f;
        }

        if (hapticClip != null)
        {
            hapticPlayer = new HapticClipPlayer(hapticClip);
            hapticPlayer.isLooping = true;
        }
    }

    void OnDestroy()
    {
        if (hapticPlayer != null)
        {
            hapticPlayer.Dispose();
            hapticPlayer = null;
        }
    }

    void Update()
    {
        // Reacts to changes from code OR from ticking the checkbox in the inspector.
        if (isBlowing != appliedState) ApplyState();

        UpdateAudio();
        if (isBlowing) ShrinkWaterInCone(Time.deltaTime);
    }

    void ApplyState()
    {
        appliedState = isBlowing;

        foreach (var go in activeWhileOn)
            if (go != null) go.SetActive(isBlowing);

        if (isBlowing)
        {
            if (blowerAudio != null && !blowerAudio.isPlaying) blowerAudio.Play();
            if (hapticPlayer != null)
            {
                hapticPlayer.amplitude = hapticAmplitude;
                hapticPlayer.Play(hapticHand);
            }
        }
        else
        {
            if (hapticPlayer != null) hapticPlayer.Stop();
        }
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

    void UpdateAudio()
    {
        if (blowerAudio == null) return;
        float target = isBlowing ? maxVolume : 0f;
        blowerAudio.volume = Mathf.MoveTowards(blowerAudio.volume, target, audioFadeSpeed * Time.deltaTime);
        if (!isBlowing && blowerAudio.isPlaying && blowerAudio.volume <= 0f) blowerAudio.Stop();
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