using UnityEngine;

// What the x-ray view shows inside one pipe network: which resources, how much and how fast they go.
// Pipes really share their contents and machines hand things over in bursts, so everything here is evened out.
// The arrows of PipeArrows decide where it goes. The shader does the moving, this only counts how far.
public class PipeContents
{
    private const float LargestSize = 0.999f;       // just below 1, so it stays the fractional part in Pack
    private const float LeastColorPresence = 0.1f;  // a fluid that only just appears doesn't blend its colour

    public float Phase { get; private set; }      // cells it has moved along the arrows, up to ItemPlaces.Count
    public float Strength { get; private set; }   // 0 = stands still, 1 = moves
    public int ValueCount => items != null ? ItemPlaces.Count : 1;   // how many values Write needs

    private readonly PipeContentsSettings settings;
    private readonly FlowMeter meter;
    private readonly ResourceMix mix;
    private readonly ItemPlaces items;   // null for fluids
    private float speed;                 // cells per second
    private bool wasSkipped;

    private Color fluidColor;
    private FluidLook fluidLook;

    public PipeContents(ResourceKind kind, PipeContentsSettings settings)
    {
        this.settings = settings;
        meter = new FlowMeter(settings);
        mix = new ResourceMix(kind, settings);
        if (kind == ResourceKind.Item) items = new ItemPlaces(settings);
    }

    // For the second half when a network is cut in two
    public PipeContents(PipeContents other)
    {
        settings = other.settings;
        meter = other.meter.Copy();
        mix = other.mix.Copy();
        items = other.items?.Copy();
        Phase = other.Phase;
        Strength = other.Strength;
        speed = other.speed;
        fluidColor = other.fluidColor;
        fluidLook = other.fluidLook;
    }

    // The steps along the arrows start somewhere else after a change. This keeps everything where it was.
    public void Shift(float cells) => Phase = Mathf.Repeat(Phase + cells, ItemPlaces.Count);

    // While the x-ray view is off. What passes doesn't count, and afterwards it shows right away what is inside.
    public void Skip()
    {
        meter.Pause();
        wasSkipped = true;
    }

    // Every frame. The network is null until the next step of the world if all its pipes are new.
    public void Update(PipeNetwork network, float deltaTime)
    {
        if (network == null || deltaTime <= 0f) return;
        meter.Measure(network, deltaTime);
        Move(deltaTime);
        mix.Update(network, meter.IsMoving, deltaTime, wasSkipped);
        if (items != null) items.Update(mix, network.Pipes.Count, deltaTime, wasSkipped);
        else UpdateFluid(deltaTime);
        wasSkipped = false;
    }

    private void Move(float deltaTime)
    {
        // From a hand pump to a tier 2 pipe is a factor of thousands, so every ten times as much is one step faster
        float wantedSpeed = meter.IsMoving
            ? Mathf.Lerp(settings.SlowestSpeed, settings.FastestSpeed, Mathf.Log(1f + meter.Rate, 1f + settings.FullRate))
            : 0f;
        speed = Mathf.Lerp(speed, wantedSpeed, 1f - Mathf.Exp(-settings.SpeedSmoothing * deltaTime));
        Strength = Mathf.Clamp01(speed / settings.SlowestSpeed);

        if (wantedSpeed > 0f || speed > settings.StoppingSpeed) Phase += speed * deltaTime;
        else
        {
            // Stops with the items in the middle of the cells, where the arrows don't cover them
            float end = Mathf.Ceil(Phase - 0.001f);
            Phase = Mathf.MoveTowards(Phase, end, settings.StoppingSpeed * deltaTime);
            speed = Phase < end ? settings.StoppingSpeed : 0f;
        }
        Phase = Mathf.Repeat(Phase, ItemPlaces.Count);
    }

    private void UpdateFluid(float deltaTime)
    {
        if (mix.Shares.Count == 0) return;
        ResourceMix.Share fluid = mix.Shares[0];   // fluids don't mix
        fluidLook = fluid.Resource.PipeLook;

        Color color = GetFluidColor(fluid).linear;
        bool isInstant = wasSkipped || mix.Presence < LeastColorPresence;
        float blend = 1f - Mathf.Exp(-settings.ColorSmoothing * deltaTime);
        fluidColor = isInstant ? color : Color.Lerp(fluidColor, color, blend);
    }

    private Color GetFluidColor(ResourceMix.Share fluid)
    {
        ResourceDefinition resource = fluid.Resource;
        if (string.IsNullOrEmpty(resource.HotName)) return resource.PipeColor;

        float hotFrom = GameRules.Heat.HotFrom;
        float heat = Mathf.InverseLerp(hotFrom - settings.HotColorRange, hotFrom + settings.HotColorRange, fluid.Temperature);
        return Color.Lerp(resource.PipeColor, resource.HotPipeColor, heat);
    }

    // What the shader needs to know. Fills as many values as ValueCount says.
    public void Write(Vector4[] values, int start, ResourcePictures pictures)
    {
        if (items != null) items.Write(values, start, pictures);
        else values[start] = Pack(fluidColor, (int)fluidLook, GetFluidSize());
    }

    private float GetFluidSize()
    {
        if (mix.Shares.Count == 0) return 0f;
        float thickness = Mathf.Lerp(settings.LeastFluid, 1f, Mathf.Clamp01(mix.Fullness));
        return Mathf.SmoothStep(0f, 1f, mix.Presence) * thickness;
    }

    // The colour, and a whole number with a size from 0 to 1 as the fractional part. For items the number is
    // the picture, for fluids it is the FluidLook.
    public static Vector4 Pack(Color color, int number, float size) =>
        new(color.r, color.g, color.b, number + size * LargestSize);
}
