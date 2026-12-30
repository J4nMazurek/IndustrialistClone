using System;
using UnityEngine;
using Random = UnityEngine.Random;

// A sound and how loud it is compared to the others
[Serializable]
public struct ToolSound
{
    public AudioClip Clip;
    [Range(0f, 1f)] public float Volume;
}

// The same, for buildings of any size: a big one sounds lower and louder than a small one
[Serializable]
public struct SizedSound
{
    public AudioClip Clip;
    [Range(0f, 1f)] public float Volume;
    [Tooltip("How loud the smallest one is, compared to the biggest.")]
    [Range(0f, 1f)] public float SmallVolume;
    [Tooltip("The pitch of the smallest one. 1 = as recorded, higher = higher.")]
    [Range(0.5f, 2f)] public float SmallPitch;
    [Tooltip("The pitch of the biggest one.")]
    [Range(0.5f, 2f)] public float BigPitch;
}

// The short sounds of building and deleting. Sits on "Sounds", below "Placement effects".
// They have no place in the world, because the top-down camera is so far up that everything would be silent.
public class ToolSounds : MonoBehaviour
{
    [SerializeField] private AudioSource voiceTemplate;
    [Tooltip("How many sounds can play at the same time. Counts from the next start.")]
    [SerializeField, Range(1, 32)] private int voiceCount = 6;
    [Tooltip("Of all sounds together.")]
    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;

    [Header("Sounds")]
    [Tooltip("Placing a small building.")]
    [SerializeField] private SizedSound thudLight;
    [Tooltip("Placing a big one, from Heavy Size on.")]
    [SerializeField] private SizedSound thudHeavy;
    [Tooltip("Pipes.")]
    [SerializeField] private ToolSound clank;
    [Tooltip("Wires.")]
    [SerializeField] private ToolSound click;
    [Tooltip("Deleting buildings or pipes.")]
    [SerializeField] private SizedSound remove;
    [Tooltip("A click that can't do anything.")]
    [SerializeField] private ToolSound refuse;

    [Header("Size of the building, in metres along a side")]
    [Tooltip("From this size on it is the heavy thud.")]
    [SerializeField, Min(1.1f)] private float heavySize = 4.5f;
    [Tooltip("From this size on it doesn't get lower and louder anymore.")]
    [SerializeField, Min(1.1f)] private float biggestSize = 15f;

    [Header("Fast clicking")]
    [Tooltip("Seconds between two sounds at least, or fast clicking becomes a rattle.")]
    [SerializeField, Min(0f)] private float leastTime = 0.09f;
    [Tooltip("A sound that follows sooner than this many seconds is quieter.")]
    [SerializeField, Min(0.01f)] private float quietTime = 0.5f;
    [Tooltip("Random, so a repeated sound isn't exactly the same.")]
    [SerializeField, Range(0f, 0.5f)] private float pitchChange = 0.05f;

    [Header("Far away")]
    [Tooltip("How loud something is that happens outside the view, for example with undo.")]
    [SerializeField, Range(0f, 1f)] private float volumeOutsideView = 0.55f;

    private AudioSource[] voices;
    private int nextVoice;
    private float lastTime = -1f;

    private void Awake()
    {
        voices = new AudioSource[voiceCount];
        voices[0] = voiceTemplate;
        for (int i = 1; i < voices.Length; i++) voices[i] = Instantiate(voiceTemplate, transform);
    }

    // length is in metres along a side
    public void PlayPlaced(float length, float nearness)
    {
        if (length >= heavySize) Play(thudHeavy, Mathf.InverseLerp(heavySize, biggestSize, length), nearness);
        else Play(thudLight, Mathf.InverseLerp(1f, heavySize, length), nearness);
    }

    public void PlayRemoved(float length, float nearness) =>
        Play(remove, Mathf.InverseLerp(1f, biggestSize, length), nearness);

    public void PlayPipes(float nearness) => Play(clank, nearness, 1f);
    public void PlayWire() => Play(click, 1f, 1f);
    public void PlayWireRemoved() => Play(click, 0.7f, 0.75f);
    public void PlayRefused() => Play(refuse, 1f, 1f);

    // How loud something is at this place on the screen: 0 to 1 from the left and the bottom, z = in front of the camera
    public float GetNearness(Vector3 screenPlace)
    {
        bool isBehind = screenPlace.z <= 0f;
        float distance = isBehind ? 1f : Vector2.Distance(screenPlace, new Vector2(0.5f, 0.5f));
        return Mathf.Lerp(1f, volumeOutsideView, Mathf.InverseLerp(0.4f, 1f, distance));
    }

    // size: 0 = the smallest building for this sound, 1 = the biggest
    private void Play(SizedSound sound, float size, float nearness) =>
        Play(sound.Clip, sound.Volume * nearness * Mathf.Lerp(sound.SmallVolume, 1f, size),
            Mathf.Lerp(sound.SmallPitch, sound.BigPitch, size));

    private void Play(ToolSound sound, float loudness, float pitch) => Play(sound.Clip, sound.Volume * loudness, pitch);

    private void Play(AudioClip clip, float loudness, float pitch)
    {
        loudness *= volume;
        float timeSinceLast = Time.unscaledTime - lastTime;
        if (clip == null || loudness <= 0f || timeSinceLast < leastTime) return;

        lastTime = Time.unscaledTime;
        AudioSource voice = voices[nextVoice];
        nextVoice = (nextVoice + 1) % voices.Length;

        voice.clip = clip;
        voice.volume = loudness * Mathf.Lerp(0.6f, 1f, timeSinceLast / quietTime);
        voice.pitch = pitch * Random.Range(1f - pitchChange, 1f + pitchChange);
        voice.Play();
    }
}
