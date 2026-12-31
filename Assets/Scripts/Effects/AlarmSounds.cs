using System.Collections.Generic;
using UnityEngine;

// The sound of the sirens that go off. Sits on "Alarm sounds" in the Hierarchy.
// How far it carries is on the child "Voice", which it copies for every siren.
public class AlarmSounds : MonoBehaviour
{
    [SerializeField] private WorldController worldController;
    [SerializeField] private AudioSource voiceTemplate;
    [Tooltip("Has to loop. There is no recording yet, and without one the sirens stay silent.")]
    [SerializeField] private AudioClip alarm;
    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;
    [SerializeField, Min(0f)] private float refreshTime = 0.2f;

    private readonly Dictionary<Build, AudioSource> voices = new();   // of the sirens that sound now
    private readonly List<Build> silent = new();
    private float nextRefresh;

    private void Update()
    {
        // Sounds don't stop by themselves while the game is paused
        foreach (AudioSource voice in voices.Values) voice.pitch = Time.timeScale;
        if (alarm == null || Time.time < nextRefresh) return;
        nextRefresh = Time.time + refreshTime;

        foreach (Build build in voices.Keys)
            if (!IsSounding(build)) silent.Add(build);
        foreach (Build build in silent) Stop(build);
        silent.Clear();
        foreach (Build build in worldController.World.Builds.Values)
            if (IsSounding(build) && !voices.ContainsKey(build)) Play(build);
    }

    private bool IsSounding(Build build) =>
        build.Task is AlarmTask { IsSounding: true } && worldController.World.Builds.ContainsKey(build.InstanceID);

    private void Play(Build build)
    {
        Vector3 place = GridMath.GetCenter(build.Position, build.Size) + voiceTemplate.transform.localPosition;
        AudioSource voice = Instantiate(voiceTemplate, place, Quaternion.identity, transform);
        voice.clip = alarm;
        voice.volume = volume;
        voice.loop = true;
        voice.Play();
        voices.Add(build, voice);
    }

    private void Stop(Build build)
    {
        Destroy(voices[build].gameObject);
        voices.Remove(build);
    }
}
