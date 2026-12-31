// Blasts without a player: a job of the mine starts with the blast, so it only has to let the next job go on.
// It never takes the switches away from somebody in the cabin. When nobody touched them for a while it puts them back,
// and the pit makes up for the time it stood waiting.
public class PitAutomatic
{
    private readonly PitBlast blast;
    private readonly PitSettings settings;

    public float Behind { get; private set; }   // seconds the pit waited and still has to make up for. Below 0 = it is ahead.

    public PitAutomatic(PitBlast blast, PitSettings settings)
    {
        this.blast = blast;
        this.settings = settings;
    }

    // How fast the pit works now, 1 = normal and 0 = it waits
    public float GetSpeed(bool isBeforeBlast, bool isBlasting)
    {
        if (isBeforeBlast) return blast.IsClaimed || Behind < -0.1f ? 0f : 1f;
        if (isBlasting) return 1f;   // or it wouldn't fit what you see and hear
        return blast.IsClaimed || Behind > 0.1f ? settings.CatchUp : 1f;
    }

    public void Tick(float deltaTime, float speed) => Behind += (1f - speed) * deltaTime;
}
