using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

// What you see, hear and feel of a blast in an open pit: the holes go off one by one, dust, thuds and a shaking cabin.
// Sits on "Blasts", below "Machine effects". The clip of the mine only knows the holes from left to right, so this puts
// the holes and the rock in the order of the pattern that was chosen. Everything after that is the clip again.
[DefaultExecutionOrder(45)]   // after the clips have moved the model, before the effects
public class BlastShow : MonoBehaviour
{
    [Serializable]
    private class Loudness
    {
        [Range(0f, 1f)] public float Sound = 1f;
        [Range(0f, 1f)] public float Shake = 1f;
    }

    private const float HoleTime = 1.05f;    // seconds that rock flies out of a hole
    private const float SliceAfter = 0.4f;   // seconds after the last hole of a column until the rock there comes down
    private const float FallTime = 0.55f;
    private const float Hidden = 0.001f, Smallest = 0.01f;   // parts of their size
    private const int CloudMark = 100;       // so the cloud of a hole has a number of its own
    private const float JetSpread = 0.02f, JetSlowest = 0.72f;
    private const float LongestWait = 3f;    // seconds for the clip

    [SerializeField] private WorldController worldController;
    [SerializeField] private WorldModels models;
    [SerializeField] private MachineAnimations animations;
    [SerializeField] private MachineEffects effects;
    [SerializeField] private MachineShake shake;
    [SerializeField] private MachineOperating operating;
    [Tooltip("Copied, so several holes can sound at the same time.")]
    [SerializeField] private AudioSource voiceTemplate;
    [SerializeField, Range(1, 16)] private int voiceCount = 6;

    [Header("How strong")]
    [SerializeField] private Loudness byHand = new();
    [Tooltip("The ones the mine fires itself, every time it needs new ore.")]
    [SerializeField] private Loudness byItself = new() { Sound = 0.25f, Shake = 0.12f };
    [Tooltip("Metres up to which it is at its strongest, and where you don't notice it anymore.")]
    [SerializeField] private Vector2 distance = new(25f, 200f);

    [Header("Sound")]
    [SerializeField] private AudioClip thud;
    [SerializeField, Range(0f, 1f)] private float thudVolume = 0.9f;
    [SerializeField] private Vector2 thudPitch = new(0.5f, 0.72f);
    [Tooltip("The windows of the cabin, when somebody is in it.")]
    [SerializeField] private AudioClip rattle;
    [SerializeField, Range(0f, 1f)] private float rattleVolume = 0.25f;

    [Header("Dust")]
    [Tooltip("The dark jet of broken rock that comes first, steep and high.")]
    [SerializeField] private BuildEffect jet = new() { Kind = EffectKind.Dust, Size = 0.8f, Color = new Color(0.33f, 0.25f, 0.18f) };
    [SerializeField, Range(0, 80)] private int jetPerHole = 44;
    [Tooltip("Seconds it keeps coming out of the hole.")]
    [SerializeField, Min(0.01f)] private float jetTime = 0.36f;
    [Tooltip("Metres per second.")]
    [SerializeField, Min(0f)] private float jetSpeed = 22f;
    [Tooltip("Seconds between the jet and the cloud behind it.")]
    [SerializeField, Min(0f)] private float cloudDelay = 0.55f;
    [SerializeField] private BuildEffect holeDust = new() { Kind = EffectKind.Dust, Size = 1.6f, Color = new Color(0.66f, 0.56f, 0.45f) };
    [SerializeField, Range(0, 40)] private int dustPerHole = 5;
    [SerializeField] private BuildEffect rockDust = new() { Kind = EffectKind.Dust, Size = 3.6f, Color = new Color(0.6f, 0.5f, 0.4f) };
    [SerializeField, Range(0, 40)] private int dustPerRock = 7;
    [Tooltip("Metres per second that it is thrown up and out.")]
    [SerializeField] private Vector2 push = new(8f, 4f);
    [Tooltip("What rolls out of the pit when the rock is down, up to the windows of the cabin.")]
    [SerializeField] private BuildEffect rollingDust = new() { Kind = EffectKind.Dust, Size = 4f, Color = new Color(0.64f, 0.55f, 0.45f) };
    [SerializeField, Range(0, 20)] private int rollingPerRock = 5;
    [SerializeField, Min(0f)] private float rollingSpeed = 7f;

    [Header("Stones that are thrown out")]
    [SerializeField] private ParticleSystem stones;
    [SerializeField, Range(0, 40)] private int stonesPerHole = 12;
    [Tooltip("Metres per second up, and to the side of the pit, at most.")]
    [SerializeField] private Vector2 throwSpeed = new(17f, 6.5f);
    [Tooltip("Metres, from the smallest to the largest.")]
    [SerializeField] private Vector2 stoneSize = new(0.06f, 0.3f);

    [Header("The flash in the dust")]
    [SerializeField] private Light flash;
    [SerializeField, Min(0f)] private float flashStrength = 420f;
    [SerializeField, Min(0.01f)] private float flashTime = 0.3f;
    [Tooltip("How bright the dust around it gets, and how far away.")]
    [SerializeField, Min(0f)] private float dustGlow = 7f;
    [SerializeField, Min(0f)] private float dustReach = 11f;

    [Header("After the flash")]
    [Tooltip("Seconds until the ground shakes.")]
    [SerializeField, Min(0f)] private float shakeDelay = 0.14f;
    [Tooltip("What hangs loose in the cabin and swings along.")]
    [SerializeField] private string hangingPart = "Manual_Card";
    [Tooltip("Degrees that one hole pushes it, at most.")]
    [SerializeField, Min(0f)] private float swing = 7f;

    private readonly Dictionary<int, PitModel> pits = new();   // by instance ID
    private readonly List<int> gone = new();
    private readonly Queue<(float time, float force)> shakes = new();   // on their way
    private AudioSource[] voices;
    private int nextVoice;
    private float nextSearch;

    private void Awake()
    {
        voices = new AudioSource[voiceCount];
        voices[0] = voiceTemplate;
        for (int i = 1; i < voiceCount; i++) voices[i] = Instantiate(voiceTemplate, voiceTemplate.transform.parent);
    }

    private void LateUpdate()
    {
        if (Time.time >= nextSearch)
        {
            nextSearch = Time.time + 0.5f;
            FindPits();
        }
        foreach (PitModel pit in pits.Values)
        {
            Show(pit);
            pit.HideShrunk();
        }
        while (shakes.Count > 0 && shakes.Peek().time <= Time.time) shake.Kick(shakes.Dequeue().force);
        flash.intensity = Mathf.MoveTowards(flash.intensity, 0f, flashStrength / flashTime * Time.deltaTime);
        flash.enabled = flash.intensity > 0f;
        if (flash.enabled) effects.Flash(flash.transform.position, dustReach, flash.color * (dustGlow * flash.intensity / flashStrength));
    }

    private void Throw(Vector3 place, Vector3 way)
    {
        for (int i = 0; i < stonesPerHole; i++)
        {
            Vector2 aside = Random.insideUnitCircle * (throwSpeed.y * 0.35f);
            float size = Mathf.Lerp(stoneSize.x, stoneSize.y, Mathf.Pow(Random.value, 2.5f));   // mostly small ones
            stones.Emit(new ParticleSystem.EmitParams
            {
                position = place + Random.insideUnitSphere * 0.4f,
                velocity = Vector3.up * (throwSpeed.x * Random.Range(0.35f, 1f)) + way * (throwSpeed.y * Random.Range(0.1f, 1f)) + new Vector3(aside.x, 0f, aside.y),
                startSize3D = new Vector3(size, size * Random.Range(0.5f, 0.9f), size * Random.Range(0.6f, 1.2f)),
                rotation3D = Random.insideUnitSphere * 180f,
                angularVelocity3D = Random.insideUnitSphere * 400f
            }, 1);
        }
    }

    private void FindPits()
    {
        gone.Clear();
        foreach (int id in pits.Keys)
            if (!worldController.World.Builds.ContainsKey(id)) gone.Add(id);
        foreach (int id in gone) pits.Remove(id);

        foreach (Build build in worldController.World.Builds.Values)
            if (build.Task is PitTask task && !pits.ContainsKey(build.InstanceID)
                && models.TryGetModel(build.InstanceID, out GameObject model) && animations.TryGet(build.InstanceID, out BuildAnimator animator))
                pits.Add(build.InstanceID, new PitModel(build, task, model.transform, animator));
    }

    private void Show(PitModel pit)
    {
        PitBlast blast = pit.Task.Blast;
        if (blast.Number != pit.Number)
        {
            pit.Start(blast.Number, -blast.Settings.Fuse);
            pit.IsLateHoleDone = true;
        }
        if (blast.Misfired >= 0 && !blast.HasLateHole) pit.IsLateHoleDone = false;
        if (blast.HasLateHole && !pit.IsLateHoleDone)
        {
            pit.IsLateHoleDone = true;
            pit.LateSince = 0f;
            GoOff(pit, blast.Misfired, blast.IsByHand);
            PutJet(pit, blast.Misfired, jetTime);
            PutCloud(pit, blast.Misfired);
        }
        ShowLateHole(pit, blast);
        pit.Swing(Time.deltaTime);
        if (!pit.IsPlaying) return;

        // A clock of its own: the clip is always a bit behind, and a blast has to answer the handle at once
        float time = pit.Time += Time.deltaTime, end = blast.Settings.BlastTime + SliceAfter + FallTime + 0.5f;
        if (time > end)
        {
            // Then the clip takes over, as soon as its own blast is done too
            float clip = pit.Animator.JobPart * pit.Build.Definition.Recipes[0].Duration - blast.Settings.FirstHole;
            if (clip > end || time > end + LongestWait)
            {
                pit.IsPlaying = false;
                return;
            }
        }
        for (int hole = 0; hole < BlastPatterns.Holes; hole++)
        {
            float since = time - blast.Delays[hole];
            bool goesOff = hole != blast.Misfired;
            pit.ShowHole(hole, goesOff ? since / HoleTime : -1f);
            if (goesOff && since >= 0f && pit.TryMark(hole)) GoOff(pit, hole, blast.IsByHand);
            if (goesOff && since >= 0f) PutJet(pit, hole, since);
            if (goesOff && since >= cloudDelay && pit.TryMark(CloudMark + hole)) PutCloud(pit, hole);
        }
        for (int column = 0; column < BlastPatterns.Columns; column++)
        {
            float since = time - Mathf.Max(blast.Delays[column], blast.Delays[column + BlastPatterns.Columns]) - SliceAfter;
            pit.ShowRock(column, since / FallTime);
            if (since < 0f || !pit.TryMark(BlastPatterns.Holes + column)) continue;
            effects.Burst(rockDust, pit.GetRock(column), dustPerRock, pit.Out * push.y);
            effects.Burst(rollingDust, pit.GetRock(column) + pit.Out * 2f, rollingPerRock, (pit.Out + Vector3.up * 0.25f) * rollingSpeed);
        }
    }

    private void ShowLateHole(PitModel pit, PitBlast blast)
    {
        if (pit.LateSince < 0f) return;
        pit.LateSince += Time.deltaTime;
        pit.ShowHole(blast.Misfired < 0 ? 0 : blast.Misfired, pit.LateSince / HoleTime);
        if (pit.LateSince > HoleTime) pit.LateSince = -1f;
    }

    // Some of it every frame, so it stands above the hole like a column
    private void PutJet(PitModel pit, int hole, float since)
    {
        int count = pit.TakeJet(hole, Mathf.CeilToInt(Mathf.Clamp01(since / jetTime) * jetPerHole));
        if (count > 0) effects.Burst(jet, pit.GetHole(hole), count, Vector3.up * jetSpeed, JetSpread, JetSlowest);
    }

    private void PutCloud(PitModel pit, int hole) =>
        effects.Burst(holeDust, pit.GetHole(hole), dustPerHole, Vector3.up * push.x + pit.Out * push.y * 0.4f);

    private void GoOff(PitModel pit, int hole, bool isByHand)
    {
        Vector3 place = pit.GetHole(hole);
        Throw(place, pit.Out);
        flash.transform.position = place + Vector3.up * 1.5f + pit.Out * 3f;   // in front of the wall, or that stays dark
        flash.intensity = flashStrength;
        flash.enabled = true;

        Camera view = Camera.main;
        if (view == null) return;
        Loudness loudness = isByHand ? byHand : byItself;
        float nearness = 1f - Mathf.InverseLerp(distance.x, distance.y, Vector3.Distance(view.transform.position, place));
        nearness *= nearness;
        Play(thud, thudVolume * loudness.Sound * nearness * Random.Range(0.75f, 1f), Random.Range(thudPitch.x, thudPitch.y));
        shakes.Enqueue((Time.time + shakeDelay, loudness.Shake * nearness));
        pit.Push(swing * loudness.Shake * nearness * Random.Range(-0.4f, 1f), hangingPart);
        if (isByHand && operating.Inside?.Build == pit.Build && hole % 3 == 0) Play(rattle, rattleVolume, Random.Range(0.9f, 1.3f));
    }

    private void Play(AudioClip clip, float volume, float pitch)
    {
        if (clip == null || volume < 0.01f) return;
        AudioSource voice = voices[nextVoice];
        nextVoice = (nextVoice + 1) % voices.Length;
        voice.clip = clip;
        voice.volume = volume;
        voice.pitch = pitch;
        voice.Play();
    }

    // The holes, the rock that is still in the wall and the heaps it becomes, of one mine
    private class PitModel
    {
        private readonly MovedPart[] holes = new MovedPart[BlastPatterns.Holes];
        private readonly MovedPart[] walls = new MovedPart[BlastPatterns.Columns];
        private readonly MovedPart[] heaps = new MovedPart[BlastPatterns.Columns];
        private readonly HashSet<int> done = new();
        private readonly int[] jets = new int[BlastPatterns.Holes];   // how much came out already

        private readonly Transform model;
        private HangingPart hanging;

        public Build Build { get; }
        public PitTask Task { get; }
        public BuildAnimator Animator { get; }
        public Vector3 Out { get; }               // from the wall into the pit
        public int Number { get; private set; }   // of the blast it shows
        public bool IsPlaying { get; set; }
        public float Time { get; set; }           // seconds since the first hole
        public bool IsLateHoleDone { get; set; } = true;
        public float LateSince { get; set; } = -1f;

        public PitModel(Build build, PitTask task, Transform model, BuildAnimator animator)
        {
            this.model = model;
            Build = build;
            Task = task;
            Animator = animator;
            Number = task.Blast.Number;
            Transform[] parts = model.GetComponentsInChildren<Transform>(true);
            Transform[] rest = build.Definition.Prefab.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < holes.Length; i++) holes[i] = new MovedPart(parts, rest, $"Hole_{i + 1:00}");
            for (int i = 0; i < walls.Length; i++)
            {
                walls[i] = new MovedPart(parts, rest, $"Slice{i + 1}");
                heaps[i] = new MovedPart(parts, rest, $"Rubble{i + 1}");
            }
            Vector3 way = holes[BlastPatterns.Columns].Place - holes[0].Place;
            way.y = 0f;
            Out = way.normalized;
        }

        public void Push(float degrees, string part)
        {
            hanging ??= new HangingPart(model, part);
            hanging.Push(degrees);
        }

        public void Swing(float deltaTime) => hanging?.Swing(deltaTime);

        public void Start(int number, float time)
        {
            Time = time;
            Number = number;
            IsPlaying = true;
            done.Clear();
            Array.Clear(jets, 0, jets.Length);
        }

        public int TakeJet(int hole, int total)
        {
            int more = total - jets[hole];
            jets[hole] = Mathf.Max(jets[hole], total);
            return more;
        }

        // The clip makes what isn't there very small, but it would still be drawn: 32 meshes with several materials
        public void HideShrunk()
        {
            foreach (MovedPart hole in holes) hole.HideShrunk();
            foreach (MovedPart wall in walls) wall.HideShrunk();
            foreach (MovedPart heap in heaps) heap.HideShrunk();
        }

        // True the first time
        public bool TryMark(int number) => done.Add(number);

        public Vector3 GetHole(int hole) => holes[hole].Place;
        public Vector3 GetRock(int column) => walls[column].Place;

        // part: 0 = goes off, 1 = everything is down again
        public void ShowHole(int hole, float part)
        {
            if (part is <= 0f or >= 1f)
            {
                holes[hole].Show(Hidden, Hidden, Vector3.zero);
                return;
            }
            float shrink = 1f - 0.75f * Mathf.SmoothStep(0f, 1f, (part - 0.7f) / 0.3f);
            float wide = (0.55f + 1.1f * part) * shrink;
            float high = (0.25f + 1.25f * Mathf.Min(1f, part * 1.6f)) * shrink;
            holes[hole].Show(wide, high, Vector3.up * (4.4f * part - 4.2f * part * part));
        }

        // part: 0 = the wall gives way, 1 = it lies in the pit
        public void ShowRock(int column, float part)
        {
            const float slide = 2.3f, height = 2.6f;
            if (part < 0f)
            {
                float loose = Mathf.Clamp01(1f + part * 2.75f);
                walls[column].Show(1f, 1f, Out * (0.35f * loose) + Vector3.down * (0.25f * loose));
                heaps[column].Show(Hidden, Hidden, Vector3.zero);
                return;
            }
            float fallen = Mathf.Min(1f, part), size = 0.75f + 0.25f * fallen;
            walls[column].Show(Hidden, Hidden, Vector3.zero);
            heaps[column].Show(size, size, Out * (-slide * (1f - fallen)) + Vector3.up * (height * (1f - fallen * fallen)));
        }
    }

    // A part of the model that is moved from its place in the prefab
    private readonly struct MovedPart
    {
        private readonly Transform part;
        private readonly Vector3 restPosition, restScale;
        private readonly int upright;   // which of its own axes points up: 0 = x, 1 = y, 2 = z
        private readonly Renderer[] renderers;

        public Vector3 Place => part.parent.TransformPoint(restPosition);

        public MovedPart(Transform[] parts, Transform[] rest, string name)
        {
            part = Array.Find(parts, one => one.name == name);
            Transform still = Array.Find(rest, one => one.name == name);
            restPosition = still.localPosition;
            // What only shows during a blast is shrunk to nothing in the prefab
            restScale = still.localScale.x < Smallest ? Vector3.one : still.localScale;
            renderers = part.GetComponentsInChildren<Renderer>(true);
            Vector3 up = still.InverseTransformDirection(Vector3.up);
            upright = Mathf.Abs(up.x) > 0.7f ? 0 : Mathf.Abs(up.y) > 0.7f ? 1 : 2;
        }

        public void HideShrunk()
        {
            bool isSeen = part.localScale.x > restScale.x * Smallest;
            foreach (Renderer renderer in renderers)
                if (renderer.enabled != isSeen) renderer.enabled = isSeen;
        }

        public void Show(float wide, float high, Vector3 moved)
        {
            Vector3 scale = restScale * wide;
            scale[upright] = restScale[upright] * high;
            part.localScale = scale;
            part.localPosition = restPosition + part.parent.InverseTransformVector(moved);
        }
    }
}
