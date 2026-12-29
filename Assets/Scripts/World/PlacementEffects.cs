using System.Collections.Generic;
using UnityEngine;

// The sound, the dust and the little drop when something is placed or deleted. WorldController tells it about
// every change. All changes of one frame make one sound together and share the dust, so a row, a paste or
// an undo of fifty buildings is still one thud.
public class PlacementEffects
{
    private const int MostSettling = 200;
    private const float HeavySize = 4.5f, BiggestSize = 15f;   // metres, as if the building were square

    private struct Changed
    {
        public Vector2 Min, Size;
        public bool IsNew;
    }

    private struct Settling
    {
        public Transform Model;
        public Vector3 Rest;       // its place on the grid
        public float Height, Time;
    }

    // Set by the tools. The dust is drawn after the scene gets darker, so it has to be darker by itself.
    public bool InXRay { get; set; }

    private readonly FeelDefinition feel;
    private readonly ToolSounds sounds;
    private readonly DustPuffs dust;

    private readonly List<Changed> changes = new();   // of this frame
    private readonly List<Settling> settling = new();
    private bool placedPipes, placedWire, removedWire, refused;
    private bool isReady;   // what is there from the start is silent

    public PlacementEffects(BuildRegistry registry, Transform parent)
    {
        feel = registry.Feel;
        if (feel == null) return;
        sounds = new ToolSounds(parent);
        if (registry.SmokeMaterial != null) dust = new DustPuffs(registry.SmokeMaterial, parent);
    }

    public void Destroy() => dust?.Destroy();

    public void Placed(Build build, Transform model)
    {
        if (!isReady) return;
        changes.Add(new Changed { Min = build.Position, Size = build.Size, IsNew = true });
        if (feel.SettleTime <= 0f || settling.Count >= MostSettling) return;
        float height = Mathf.Lerp(feel.SettleHeight.x, feel.SettleHeight.y, GetWeight(GetLength(build.Size)));
        settling.Add(new Settling { Model = model, Rest = model.position, Height = height });
    }

    public void Placed(Wire wire) => placedWire = true;
    public void PlacedPipes() => placedPipes = true;

    public void Removed(Build build) => AddRemoved(build.Position, build.Size);
    public void Removed(Pipe pipe) => AddRemoved(pipe.Position, Vector2.one);
    public void Removed(Wire wire) => removedWire = true;

    // For a click that couldn't do anything
    public void Refuse() => refused = true;

    private void AddRemoved(Vector2 min, Vector2 size)
    {
        if (isReady) changes.Add(new Changed { Min = min, Size = size });
    }

    // Once per frame, after everything that can change the world
    public void Update(float deltaTime)
    {
        if (feel == null) return;
        if (isReady)
        {
            PlaySound();
            EmitDust();
            Settle(deltaTime);
        }
        changes.Clear();
        placedPipes = placedWire = removedWire = refused = false;
        isReady = true;
    }

    // Only the most important thing makes a sound: buildings before pipes, and pipes before wires
    private void PlaySound()
    {
        float placed = 0f, removed = 0f;   // size of the biggest one
        Vector2 middle = Vector2.zero;
        foreach (Changed change in changes)
        {
            float length = GetLength(change.Size);
            if (change.IsNew) placed = Mathf.Max(placed, length);
            else removed = Mathf.Max(removed, length);
            middle += (change.Min + change.Size * 0.5f) / changes.Count;
        }

        float volume = feel.Volume;
        if (changes.Count > 0) volume *= GetNearness(middle);
        if (placed >= HeavySize)
        {
            float weight = Mathf.InverseLerp(HeavySize, BiggestSize, placed);
            sounds.Play(feel.ThudHeavy, volume * Mathf.Lerp(0.7f, 1f, weight), Mathf.Lerp(1.2f, 0.88f, weight));
        }
        else if (placed > 0f)
        {
            float weight = Mathf.InverseLerp(1f, HeavySize, placed);
            sounds.Play(feel.ThudLight, volume * Mathf.Lerp(0.55f, 1f, weight), Mathf.Lerp(1.15f, 0.85f, weight));
        }
        else if (placedPipes) sounds.Play(feel.Clank, volume);
        else if (removed > 0f)
        {
            float weight = GetWeight(removed);
            sounds.Play(feel.Remove, volume * Mathf.Lerp(0.6f, 1f, weight), Mathf.Lerp(1.25f, 0.85f, weight));
        }
        else if (placedWire) sounds.Play(feel.Click, volume);
        else if (removedWire) sounds.Play(feel.Click, volume * 0.7f, 0.75f);
        else if (refused) sounds.Play(feel.Refuse, volume);
    }

    private void EmitDust()
    {
        if (dust == null || changes.Count == 0) return;
        float wanted = 0f;
        foreach (Changed change in changes) wanted += GetDust(change);
        if (wanted <= 0f) return;

        float share = Mathf.Min(1f, feel.MostDust / wanted);
        Color color = feel.DustColor * (InXRay ? feel.DustInXRay : 1f);
        dust.SetOpacity(feel.DustOpacity);
        foreach (Changed change in changes)
            dust.Emit(change.Min, change.Size, GetDust(change) * share, change.IsNew ? 1f : 0.75f, color);
    }

    private float GetDust(Changed change) =>
        (change.Size.x + change.Size.y) * 2f * feel.DustPerMetre * (change.IsNew ? 1f : 0.5f);

    // Falls onto its place and stays there. The animations move a child of this model, so they don't notice.
    private void Settle(float deltaTime)
    {
        for (int i = settling.Count - 1; i >= 0; i--)
        {
            Settling item = settling[i];
            if (item.Model)
            {
                float part = item.Time / feel.SettleTime;
                bool isDown = part >= 1f;
                item.Model.position = isDown ? item.Rest : item.Rest + Vector3.up * (item.Height * (1f - part * part));
                item.Time += Mathf.Min(deltaTime, 0.05f);
                settling[i] = item;
                if (!isDown) continue;
            }
            settling[i] = settling[settling.Count - 1];   // down, or deleted meanwhile
            settling.RemoveAt(settling.Count - 1);
        }
    }

    // Quieter when it happens outside the view, for example with undo
    private static float GetNearness(Vector2 middle)
    {
        if (Camera.main == null) return 1f;
        Vector3 place = Camera.main.WorldToViewportPoint(new Vector3(middle.x, 0f, middle.y));
        float distance = place.z <= 0f ? 1f : Vector2.Distance(place, new Vector2(0.5f, 0.5f));
        return Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(0.4f, 1f, distance));
    }

    private static float GetLength(Vector2 size) => Mathf.Sqrt(size.x * size.y);
    private static float GetWeight(float length) => Mathf.InverseLerp(1f, BiggestSize, length);
}
