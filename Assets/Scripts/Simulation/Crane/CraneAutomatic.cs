using UnityEngine;

// Works the sticks and the magnet of a crane that somebody left: puts down what hangs on it and drives home.
// It uses nothing that a player or their logic couldn't use too.
public class CraneAutomatic
{
    private const float Close = 0.12f;

    private readonly Crane crane;
    private readonly CraneSettings settings;

    public CraneAutomatic(Crane crane, CraneSettings settings)
    {
        this.crane = crane;
        this.settings = settings;
    }

    public void Tick()
    {
        if (crane.Load != null) PutDown(crane.Load);
        else if (crane.IsMagnetOn) crane.SwitchMagnet(false);
        else GoHome();
    }

    private void PutDown(CraneYard.Load load)
    {
        Vector2 place = crane.Yard.FindFreePlace(load, crane.CanReach), left = place - load.Place;
        if (left.magnitude < Close * 1.5f && crane.Now.Swing.magnitude < Close)
        {
            crane.Travel = Vector2.zero;
            if (crane.IsResting) crane.SwitchMagnet(false);
            else crane.Lift = -0.6f;
            return;
        }
        // Over everything else first
        float safe = Mathf.Min(settings.HookTop, load.Info.Height + 2.2f);
        float lift = GetStick(safe - crane.Now.Hook, settings.HoistSpeed, settings.HoistAcceleration * 0.5f);
        crane.Lift = crane.IsOverloaded ? 0f : Mathf.Min(lift, 0.6f);
        crane.Travel = crane.Now.Hook > safe - 0.3f ? GetTravel(place - (load.Place - crane.Now.Swing)) : Vector2.zero;
    }

    private void GoHome()
    {
        crane.Lift = GetStick(settings.HookParked - crane.Now.Hook, settings.HoistSpeed, settings.HoistAcceleration * 0.5f);
        bool isHigh = crane.Now.Hook > settings.HookParked - 1f;
        crane.Travel = isHigh && !crane.IsParked ? GetTravel(-crane.Now.Trolley) : Vector2.zero;
    }

    private Vector2 GetTravel(Vector2 left) => new(
        GetStick(left.x, settings.TrolleySpeed, settings.DriveAcceleration * 0.4f), GetStick(left.y, settings.BridgeSpeed, settings.DriveAcceleration * 0.4f));

    // As fast as it can still stop in time
    private static float GetStick(float left, float topSpeed, float brake)
    {
        if (Mathf.Abs(left) < 0.004f) return 0f;
        float speed = Mathf.Min(Mathf.Sqrt(2f * brake * Mathf.Abs(left)), Mathf.Abs(left) * 3f);
        return Mathf.Sign(left) * Mathf.Clamp(speed / topSpeed, 0.008f, 1f);
    }
}
