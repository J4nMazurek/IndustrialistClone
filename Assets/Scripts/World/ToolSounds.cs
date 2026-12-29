using UnityEngine;

// Plays the short sounds of the tools with a few shared AudioSources. They have no place in the world,
// because the top-down camera is so far up that everything would be silent.
public class ToolSounds
{
    private const int Voices = 6;
    private const float LeastTime = 0.09f;    // seconds between two sounds, or fast clicking becomes a rattle
    private const float QuietTime = 0.5f;     // one that follows sooner than this is quieter
    private const float PitchChange = 0.05f;  // up or down, so a repeated sound isn't exactly the same

    private readonly AudioSource[] sources = new AudioSource[Voices];
    private int played;
    private float lastTime = -1f;

    public ToolSounds(Transform parent)
    {
        GameObject holder = new("Tool sounds");
        holder.transform.SetParent(parent, false);
        for (int i = 0; i < Voices; i++)
        {
            sources[i] = holder.AddComponent<AudioSource>();
            sources[i].playOnAwake = false;
            sources[i].spatialBlend = 0f;
        }
        if (Object.FindAnyObjectByType<AudioListener>() == null && Camera.main != null)
            Camera.main.gameObject.AddComponent<AudioListener>();
    }

    public void Play(ToolSound sound, float volume, float pitch = 1f)
    {
        float since = Time.unscaledTime - lastTime;
        volume *= sound.Volume;
        if (sound.Clip == null || volume <= 0f || since < LeastTime) return;
        lastTime = Time.unscaledTime;

        AudioSource source = sources[played++ % Voices];
        source.clip = sound.Clip;
        source.volume = volume * Mathf.Lerp(0.6f, 1f, since / QuietTime);
        source.pitch = pitch * Random.Range(1f - PitchChange, 1f + PitchChange);
        source.Play();
    }
}
