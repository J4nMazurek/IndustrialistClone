using System;
using UnityEngine;

// The hum of a big building and its alarm. Sits on "Room sounds", below "Operating".
// A building has them if its ControlBoard has the readings Sound_Hum and Sound_Alarm. They say how loud they are.
public class RoomSounds : MonoBehaviour
{
    [Serializable]
    private class Loop
    {
        [Tooltip("The reading it follows.")]
        public string Reading;
        public AudioSource Voice;
        [Range(0f, 1f)] public float Volume = 0.3f;
        [Tooltip("What you hear of it right outside the building.")]
        [Range(0f, 1f)] public float Outside = 0.3f;
        [Tooltip("Metres outside the building from where it is silent. 0 = the same as the others.")]
        [Min(0f)] public float Distance;
        [Tooltip("The pitch when the reading is 0 and when it is 1.")]
        public Vector2 Pitch = Vector2.one;
    }

    [SerializeField] private MachineOperating operating;
    [SerializeField] private Loop[] loops = Array.Empty<Loop>();
    [Tooltip("Metres outside the building from where it is silent.")]
    [SerializeField, Min(1f)] private float distance = 30f;
    [Tooltip("How much the volume can change per second.")]
    [SerializeField, Min(0.1f)] private float changeSpeed = 2f;

    private void Update()
    {
        Camera view = Camera.main;
        foreach (Loop loop in loops)
        {
            float volume = 0f, strength = 0f;
            foreach (OperatedModel machine in operating.Near)
            {
                ControlBoard board = machine.Build.Board;
                if (view == null || board == null || !board.TryGetReading(loop.Reading, out Func<float> get)) continue;
                float heard = operating.Inside == machine ? 1f
                    : loop.Outside * (1f - MachineOperating.GetDistance(machine, view.transform.position) / (loop.Distance > 0f ? loop.Distance : distance));
                if (get() * heard <= volume) continue;
                strength = get();
                volume = strength * heard;
            }
            Play(loop, Mathf.Clamp01(volume) * loop.Volume, strength);
        }
    }

    private void Play(Loop loop, float volume, float strength)
    {
        AudioSource voice = loop.Voice;
        if (voice.clip == null) return;   // there is no sound for it yet
        voice.volume = Mathf.MoveTowards(voice.volume, volume, changeSpeed * loop.Volume * Time.deltaTime);
        if (strength > 0f) voice.pitch = Mathf.Lerp(loop.Pitch.x, loop.Pitch.y, strength);
        if (voice.volume > 0f && !voice.isPlaying) voice.Play();
        else if (voice.volume <= 0f && voice.isPlaying) voice.Stop();
    }
}
