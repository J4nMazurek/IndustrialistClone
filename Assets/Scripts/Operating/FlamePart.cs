using System;
using UnityEngine;

// How a fire looks with too little air, just enough and too much. On "Operating" in the Hierarchy.
[Serializable]
public class FlameLook
{
    [Serializable]
    public struct Stop
    {
        [Tooltip("0 = far too little, 0.5 = just right, 1 = far too much.")]
        [Range(0f, 1f)] public float Air;
        [ColorUsage(false, true)] public Color Edge, Body, Core;
        [Tooltip("Of what it shines on.")]
        public Color Light;
        [Tooltip("What is behind it, see Fire haze.")]
        [ColorUsage(false, true)] public Color Haze;
    }

    [Tooltip("From too little air to too much. In between it goes from one to the next.")]
    public Stop[] Stops =
    {
        new() { Air = 0f, Edge = new(0.1f, 0.008f, 0.002f), Body = new(0.4f, 0.045f, 0.004f), Core = new(0.85f, 0.17f, 0.012f), Light = new(1f, 0.34f, 0.08f), Haze = new(0.3f, 0.045f, 0.006f) },
        new() { Air = 0.5f, Edge = new(0.75f, 0.12f, 0.006f), Body = new(1.1f, 0.38f, 0.02f), Core = new(1.45f, 0.82f, 0.12f), Light = new(1f, 0.6f, 0.24f), Haze = new(0.6f, 0.18f, 0.02f) },
        new() { Air = 0.65f, Edge = new(0.6f, 0.15f, 0.012f), Body = new(0.85f, 0.37f, 0.05f), Core = new(1.02f, 0.6f, 0.15f), Light = new(1f, 0.68f, 0.36f), Haze = new(0.4f, 0.14f, 0.025f) },
        new() { Air = 0.82f, Edge = new(0.2f, 0.3f, 0.6f), Body = new(0.6f, 0.8f, 1f), Core = new(1.3f, 1.5f, 1.6f), Light = new(0.85f, 0.92f, 1f), Haze = new(0.25f, 0.25f, 0.27f) },
        new() { Air = 1f, Edge = new(0.02f, 0.06f, 0.4f), Body = new(0.08f, 0.26f, 0.95f), Core = new(0.4f, 0.75f, 1.5f), Light = new(0.55f, 0.72f, 1f), Haze = new(0.05f, 0.09f, 0.22f) }
    };
    [Tooltip("Times as wide in the middle, for a weak fire and for a full one.")]
    public Vector2 Width = new(1f, 6f);

    // air: 0 = far too little, 0.5 = just right, 1 = far too much
    public Stop Get(float air)
    {
        int next = Array.FindIndex(Stops, stop => stop.Air >= air);
        if (next == 0) return Stops[0];
        if (next < 0) return Stops[^1];
        Stop from = Stops[next - 1], to = Stops[next];
        float part = Mathf.InverseLerp(from.Air, to.Air, air);
        return new Stop
        {
            Air = air,
            Edge = Color.Lerp(from.Edge, to.Edge, part),
            Body = Color.Lerp(from.Body, to.Body, part),
            Core = Color.Lerp(from.Core, to.Core, part),
            Light = Color.Lerp(from.Light, to.Light, part),
            Haze = Color.Lerp(from.Haze, to.Haze, part)
        };
    }

    public Color GetLight(float air) => Get(air).Light;
    public Color GetHaze(float air) => Get(air).Haze;
}

// A fire in a building that burns as strong as a reading says: Glow_Fire follows "Fire". With a reading "Fire_Color"
// it also gets the colour of the air it has, and gets wider the harder it burns (FlameLook). The material stays the one everybody shares.
public class FlamePart
{
    private const string ShaderName = "Machines/Flame";
    private const string ColorReading = "_Color";
    private static readonly int StrengthId = Shader.PropertyToID("_Strength");
    private static readonly int WidenId = Shader.PropertyToID("_Widen");
    private static readonly int EdgeId = Shader.PropertyToID("_EdgeColor");
    private static readonly int BodyId = Shader.PropertyToID("_BodyColor");
    private static readonly int CoreId = Shader.PropertyToID("_CoreColor");

    private readonly Renderer renderer;
    private readonly Func<float> getStrength, getAir;   // getAir is null for a fire that always looks the same
    private readonly MaterialPropertyBlock block = new();

    private FlamePart(Renderer renderer, Func<float> getStrength, Func<float> getAir)
    {
        this.renderer = renderer;
        this.getStrength = getStrength;
        this.getAir = getAir;
    }

    // Null if it isn't a fire
    public static FlamePart Create(Renderer renderer, string name, ControlBoard board)
    {
        Material material = renderer.sharedMaterial;
        if (material == null || material.shader.name != ShaderName || !board.TryGetReading(name, out Func<float> strength)) return null;
        return new FlamePart(renderer, strength, FindAir(board, name));
    }

    // Also for the light of the fire, see RoomLights
    public static Func<float> FindAir(ControlBoard board, string name) =>
        board != null && board.TryGetReading(name + ColorReading, out Func<float> air) ? air : null;

    public void Update(FlameLook look)
    {
        float strength = getStrength();
        renderer.enabled = strength > 0.001f;
        if (!renderer.enabled) return;

        block.SetFloat(StrengthId, strength);
        if (getAir != null)
        {
            FlameLook.Stop now = look.Get(getAir());
            block.SetVector(EdgeId, now.Edge);
            block.SetVector(BodyId, now.Body);
            block.SetVector(CoreId, now.Core);
            block.SetFloat(WidenId, Mathf.Lerp(look.Width.x, look.Width.y, strength));
        }
        renderer.SetPropertyBlock(block);
    }
}
