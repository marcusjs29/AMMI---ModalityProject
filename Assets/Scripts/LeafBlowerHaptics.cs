using Oculus.Haptics; // Meta XR Haptics SDK
using UnityEngine;

/// <summary>
/// Plays a looping haptic clip while the leaf blower is on.
///
/// Setup:
///  1. Add this to the leaf blower object and assign your Haptic Clip.
///  2. On the LeafBlower component, add this object to the "On Turned On" event
///     and pick LeafBlowerHaptics > StartHaptics, and for "On Turned Off" pick StopHaptics.
///  3. Set "Hand" to the controller that holds the blower.
///
/// Uses the Meta XR Haptics SDK (Oculus.Haptics). If your clip isn't a Meta .haptic file,
/// tell me what format it is and I'll adapt this.
/// </summary>
public class LeafBlowerHaptics : MonoBehaviour
{
    public HapticClip hapticClip;
    public Controller hand = Controller.Right;
    [Range(0f, 1f)] public float amplitude = 1f;
    public bool loop = true;

    HapticClipPlayer player;
    bool playing; // tracked here, since HapticClipPlayer has no isPlaying property

    void Awake()
    {
        if (hapticClip == null) return;
        player = new HapticClipPlayer(hapticClip);
        player.isLooping = loop;
        player.amplitude = amplitude;
    }

    public void StartHaptics()
    {
        if (player == null) return;
        player.isLooping = loop;
        player.amplitude = amplitude;
        player.Play(hand);
        playing = true;
    }

    public void StopHaptics()
    {
        if (player != null) player.Stop();
        playing = false;
    }

    // Lets you switch hands at runtime, e.g. from the grab event of whichever hand picks it up.
    public void SetHand(bool left)
    {
        if (playing) player.Stop();
        hand = left ? Controller.Left : Controller.Right;
        if (playing) player.Play(hand);
    }

    void OnDisable()
    {
        StopHaptics();
    }

    void OnDestroy()
    {
        if (player != null)
        {
            player.Dispose();
            player = null;
        }
    }
}