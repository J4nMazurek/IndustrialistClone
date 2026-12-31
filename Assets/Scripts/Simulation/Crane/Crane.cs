using System;
using UnityEngine;

// The bridge, the trolley, the hoist and what swings below them. It only knows its sticks and buttons, not who holds them.
public class Crane
{
    // Where everything is at one moment. The world runs in steps, so the view goes smoothly from the last one to this one.
    public struct Pose
    {
        public Vector2 Trolley;   // x = side, y = ahead
        public Vector2 Swing;     // of the hook, from right below the trolley
        public float Hook;        // height of the lower side of the magnet

        public Vector2 HookPlace => Trolley + Swing;

        public static Pose Lerp(Pose from, Pose to, float part) => new()
        {
            Trolley = Vector2.Lerp(from.Trolley, to.Trolley, part), Swing = Vector2.Lerp(from.Swing, to.Swing, part), Hook = Mathf.Lerp(from.Hook, to.Hook, part)
        };
    }

    private const float Gravity = 9.81f, SmallStep = 0.025f;
    private static readonly Vector2 magnetReach = new(0.3f, 0.3f);

    private readonly CraneSettings settings;
    private Pose pose;
    private Vector2 speed, swingSpeed;
    private float hoistSpeed;
    private Vector2 grip;        // from the magnet to the middle of the load
    private float stopFor;
    private bool isTripped;      // pulled up too hard: the hoist wants its stick back in the middle first

    public CraneYard Yard { get; }
    public Pose Now => pose;
    public Pose Before { get; private set; }
    public float StepTime { get; private set; } = 0.1f;   // seconds between Before and Now
    public int Steps { get; private set; }                // goes up with every step

    // From -1 to 1
    [field: NotSaved] public Vector2 Travel { get; set; }   // x = to the side, y = ahead
    [field: NotSaved] public float Lift { get; set; }

    public bool IsMagnetOn { get; private set; }
    public CraneYard.Load Load { get; private set; }
    public bool IsResting { get; private set; }   // what hangs on the rope stands on something
    public float Tonnes { get; private set; }     // what the gauge says
    public bool IsStopped => stopFor > 0f;
    public bool IsOverloaded => isTripped;
    public bool IsAtEnd { get; private set; }     // it's pushed against the end of its track
    public bool IsAtTop { get; private set; }
    public bool IsSwinging => pose.Swing.magnitude > settings.SwingLimit;
    public int Bumps { get; private set; }        // the load hit something, or was put down
    public int Clamps { get; private set; }       // the magnet took or let go of something

    // From 0 to 1, for the sound of the motors
    public float DriveSpeed => Mathf.Clamp01(Mathf.Max(Mathf.Abs(speed.x) / settings.TrolleySpeed, Mathf.Abs(speed.y) / settings.BridgeSpeed));
    public float HoistSpeed => Mathf.Clamp01(Mathf.Abs(hoistSpeed) / settings.HoistSpeed);

    public bool IsParked => pose.Trolley.magnitude < 0.01f && speed == Vector2.zero;
    public bool IsAboveTarget => Load != null && Load == Yard.Wanted && Yard.IsAbove(Load.Place);
    // Whether a load that hangs like this one can get there
    public bool CanReach(Vector2 place)
    {
        Vector2 trolley = place - grip;
        return Mathf.Abs(trolley.x) <= settings.TrolleyEnd && trolley.y >= 0f && trolley.y <= settings.BridgeEnd;
    }

    public string MagnetLock => IsMagnetOn && Load != null && !IsResting ? "The load hangs free" : null;

    public event Action PartPlaced;

    public Crane(CraneSettings settings, int seed)
    {
        this.settings = settings;
        Yard = new CraneYard(settings, seed);
        pose.Hook = settings.HookParked;
        Before = pose;
    }

    public void Stop() => stopFor = settings.StopTime;

    public void SwitchMagnet(bool isOn)
    {
        if (isOn == IsMagnetOn || (!isOn && MagnetLock != null)) return;
        IsMagnetOn = isOn;
        Clamps++;
        if (isOn) TryGrip();
        else if (Load != null)
        {
            CraneYard.Load load = Load;
            Load = null;
            Bumps++;   // it drops the last bit
            if (Yard.PutDown(load)) PartPlaced?.Invoke();
        }
    }

    private void TryGrip()
    {
        CraneYard.Load load = Yard.Find(pose.HookPlace, pose.Hook);
        if (load == null) return;
        Load = load;
        load.IsHeld = true;
        grip = load.Place - pose.HookPlace;
        Clamps++;
    }

    public void Tick(float deltaTime, bool hasPower)
    {
        Before = pose;
        StepTime = deltaTime;
        Steps++;
        stopFor = Mathf.Max(0f, stopFor - deltaTime);
        for (float left = deltaTime; left > 0.0001f; left -= SmallStep) Move(Mathf.Min(left, SmallStep), hasPower && !IsStopped);
        if (IsMagnetOn && Load == null) TryGrip();
        Yard.Tick(deltaTime);
        ShowWeight(deltaTime);
    }

    private void Move(float deltaTime, bool canDrive)
    {
        Drive(deltaTime, canDrive, out Vector2 acceleration);
        Swing(deltaTime, acceleration);
        Hoist(deltaTime, canDrive);
        if (Load == null) return;
        Load.Place = pose.HookPlace + grip;
        Load.Foot = pose.Hook - Load.Info.Height;
    }

    private void Drive(float deltaTime, bool canDrive, out Vector2 acceleration)
    {
        Vector2 stick = canDrive ? Vector2.ClampMagnitude(Travel, 1f) : Vector2.zero;
        float change = (canDrive ? settings.DriveAcceleration : settings.EmergencyBrake) * deltaTime;
        Vector2 old = speed;
        speed.x = Mathf.MoveTowards(speed.x, stick.x * settings.TrolleySpeed, change);
        speed.y = Mathf.MoveTowards(speed.y, stick.y * settings.BridgeSpeed, change);

        Vector2 next = pose.Trolley + speed * deltaTime;
        Vector2 fits = new(Mathf.Clamp(next.x, -settings.TrolleyEnd, settings.TrolleyEnd), Mathf.Clamp(next.y, 0f, settings.BridgeEnd));
        IsAtEnd = (fits.x != next.x && Mathf.Abs(stick.x) > 0.1f) || (fits.y != next.y && Mathf.Abs(stick.y) > 0.1f);
        if (fits.x != next.x) speed.x = 0f;
        if (fits.y != next.y) speed.y = 0f;
        pose.Trolley = fits;
        acceleration = (speed - old) / deltaTime;
    }

    private void Swing(float deltaTime, Vector2 acceleration)
    {
        float rope = Mathf.Max(1f, settings.RopeTop - pose.Hook);
        Vector2 stays = pose.HookPlace - speed * deltaTime;   // where the hook was before the trolley moved
        if (IsResting)
        {
            // It stands still while the trolley moves away, until the rope drags it along
            Vector2 dragged = Vector2.ClampMagnitude(stays - pose.Trolley, settings.SwingLimit * 1.4f);
            swingSpeed = Vector2.zero;
            if (GetGround(pose.Trolley + dragged) > GetBottom() + 0.02f) HoldAt(stays);
            else pose.Swing = dragged;
            return;
        }
        swingSpeed += (-Gravity / rope * pose.Swing - settings.Damping * swingSpeed - acceleration) * deltaTime;
        Vector2 next = Vector2.ClampMagnitude(pose.Swing + swingSpeed * deltaTime, settings.MostSwing);
        if (GetGround(pose.Trolley + next) > GetBottom() + 0.02f)
        {
            // Against the side of something: it bounces back, and holds the crane if that goes on
            if (swingSpeed.magnitude > 0.3f) Bumps++;
            swingSpeed *= -0.3f;
            next = Vector2.ClampMagnitude(stays - pose.Trolley, settings.MostSwing);
            if (next.magnitude >= settings.MostSwing * 0.9f)
            {
                HoldAt(stays);
                return;
            }
        }
        pose.Swing = next;
    }

    // The rope is stretched and what hangs on it can't go on, so the crane can't either
    private void HoldAt(Vector2 place)
    {
        pose.Trolley = place - pose.Swing;
        speed = Vector2.zero;
    }

    private void Hoist(float deltaTime, bool canDrive)
    {
        float stick = canDrive ? Mathf.Clamp(Lift, -1f, 1f) : 0f;
        if (Mathf.Abs(stick) < 0.05f || Load == null) isTripped = false;
        if (isTripped) stick = Mathf.Min(stick, 0f);
        float push = Mathf.Max(0.3f, Mathf.Abs(stick)), old = hoistSpeed;
        hoistSpeed = Mathf.MoveTowards(hoistSpeed, stick * settings.HoistSpeed, (canDrive ? settings.HoistAcceleration * push : settings.EmergencyBrake) * deltaTime);

        bool wasResting = IsResting;
        float next = pose.Hook + hoistSpeed * deltaTime, height = Load?.Info.Height ?? 0f, ground = GetGround(pose.HookPlace) + height;
        IsAtTop = next >= settings.HookTop;
        if (IsAtTop) (next, hoistSpeed) = (settings.HookTop, 0f);
        IsResting = next <= ground;
        if (IsResting)
        {
            if (!wasResting && hoistSpeed < -0.2f) Bumps++;
            (next, hoistSpeed) = (ground, 0f);
        }
        pose.Hook = next;

        if (Load == null || IsResting) return;
        float pull = Load.Info.Tonnes * (1f + Mathf.Max(0f, (hoistSpeed - old) / deltaTime) / Gravity * settings.Jerk);
        if (pull > settings.SafeLoad) isTripped = true;
    }

    private void ShowWeight(float deltaTime)
    {
        float weight = Load == null || IsResting ? 0f : Load.Info.Tonnes;
        if (isTripped) weight = Mathf.Max(weight, settings.SafeLoad * 1.08f);
        Tonnes = Mathf.Lerp(Tonnes, weight, 1f - Mathf.Exp(-6f * deltaTime));
    }

    private float GetBottom() => pose.Hook - (Load?.Info.Height ?? 0f);

    private float GetGround(Vector2 hook) =>
        Load == null ? Yard.GetGround(hook, magnetReach) : Yard.GetGround(hook + grip, Load.Info.Reach, Load);
}
