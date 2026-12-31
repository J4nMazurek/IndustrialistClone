using System;
using UnityEngine;

// The countdown of the Launch Complex. The job of the building is the clip of its model, and this says how far that may
// go: by itself it runs straight through, and with somebody at the desk it waits for the desks, the key and the button.
// It knows nothing about the building, LaunchTask links the two.
public class LaunchCount
{
    private enum Trouble { None, Arm, Thrust }

    private readonly LaunchSettings settings;
    private readonly LaunchCountSettings count;
    private readonly System.Random random;
    private float job;                // seconds of the clip
    private float step = 1f;          // seconds between two looks at it
    private Trouble trouble;          // what is going to go wrong after the button
    private float refusedFor;         // seconds the alarm for a key that was turned too early stays on
    private float troubleFor;         // the same after the computer stopped the count

    public LaunchSettings Settings => settings;
    public LaunchSite Site { get; }
    public HandControl Hands { get; }
    public Alarms Alarms { get; }
    public LaunchDesk[] Desks { get; }

    public float Clock { get; private set; }                 // seconds to lift-off, below 0 after it
    public bool HasKey { get; private set; }                 // the sequencer is in LAUNCH
    public bool IsHeld { get; private set; }                 // by the handle
    public bool IsCoverOpen { get; private set; }            // the one over the button
    public bool IsCommitted { get; private set; }            // the button is pressed, the computer does the rest
    public bool IsByHand { get; private set; }               // by a player, so it pays more
    public bool IsGoingBack { get; private set; }            // after the computer stopped it
    public float FlightTime { get; private set; } = -1f;     // seconds since the last lift-off, below 0 = nothing flies
    public int Launches { get; private set; }

    public bool IsFull => Clock <= count.From - 0.001f;
    public bool IsFlying => FlightTime >= 0f;
    public bool IsAllGo => Array.TrueForAll(Desks, desk => desk.Answer == DeskAnswer.Go);
    public bool CanHold => Clock > count.Engines;
    public bool AreEnginesOn => IsCommitted && !IsGoingBack && Clock <= count.Engines;   // until the end of the flight
    public bool HasTrouble => troubleFor > 0f;               // the computer just stopped the count

    public LaunchCount(LaunchSettings settings, int seed)
    {
        this.settings = settings;
        count = settings.Count;
        random = new System.Random(seed);
        Site = new LaunchSite(settings, random);
        Hands = new HandControl(settings.Hands);
        Clock = count.From;
        Desks = new LaunchDesk[]
        {
            new("Fuel", Site.FindFuelProblem), new("Oxygen", Site.FindOxygenProblem), new("Guidance", () => null),
            new("Weather", Site.FindWeatherProblem), new("Range", Site.FindRangeProblem), new("Arms", Site.FindArmProblem)
        };
        Alarms = new Alarms(settings.Hands.WaitTime, _ => { });
        bool Watches() => Hands.IsByHand && Clock < count.From && !IsCommitted;
        Alarms.Add("NOT ALL GO", "The key was turned before every desk said GO", () => refusedFor > 0f);
        Alarms.Add("TANK PRESSURE", "The pressure in a tank is outside its normal range", () => Watches() && !Site.IsPressureGood);
        Alarms.Add("WIND TOO STRONG", "The wind at the top of the tower is too strong", () => Watches() && Site.IsTooWindy);
        Alarms.Add("ARM NOT CLEAR", "A service arm didn't swing away", () => troubleFor > 0f && trouble == Trouble.Arm);
        Alarms.Add("LOW THRUST", "An engine was too weak", () => troubleFor > 0f && trouble == Trouble.Thrust);
        Alarms.Add("COUNT ABORTED", "The computer stopped the launch", () => troubleFor > 0f);
    }

    // ---- The job ----

    // How fast it goes in the next step: 1 = normal, 0 = it waits for the player, below 0 = back
    public float Speed
    {
        get
        {
            if (IsGoingBack) return (settings.Times.FullAt - settings.Times.LiftOffAt) / count.BackTime;
            if (!Hands.IsByHand) return 1f;
            if (IsHeld && CanHold) return 0f;
            return IsCommitted ? 1f : Mathf.Clamp01((GetJob(GetWait()) - job) / step);
        }
    }

    // Where the clock waits for the player
    private float GetWait()
    {
        if (!IsAllGo && Clock >= count.Desks) return count.Desks;
        if (!HasKey && Clock >= count.Key) return count.Key;
        return count.Button;
    }

    // Everything after the job moved. job is in seconds of the clip.
    public void Tick(float deltaTime, float job, float weatherWind)
    {
        this.job = job;
        step = deltaTime;
        if (job <= settings.Times.FullAt) IsGoingBack = false;
        float before = Clock;
        Clock = GetClock(job);
        Site.Tick(deltaTime, Mathf.InverseLerp(settings.Times.FillsFrom, settings.Times.FullAt, job), weatherWind);
        foreach (LaunchDesk desk in Desks) desk.Tick(deltaTime);
        refusedFor = Mathf.Max(0f, refusedFor - deltaTime);
        troubleFor = Mathf.Max(0f, troubleFor - deltaTime);
        FlightTime = IsFlying && FlightTime < settings.Flight.ShownFor ? FlightTime + deltaTime : -1f;

        bool isNowFull = before >= count.From && Clock < count.From;
        if (Hands.IsByHand && isNowFull)
        {
            Hands.Touch();   // there was nothing to do until now
            Site.MakeTrouble();
        }
        Hands.Tick(deltaTime, Clock >= count.From);
        if (Hands.IsAutomatic) RunByItself();
        if (!IsGoingBack) Watch(before);
        Alarms.Tick(deltaTime);
    }

    // The same switches as the player, only a machine doesn't hesitate
    private void RunByItself()
    {
        IsHeld = false;
        if (Clock >= count.From || IsCommitted) return;
        float perDesk = (count.From - count.Key) / (Desks.Length + 1);
        for (int i = 0; i < Desks.Length; i++)
            if (Clock < count.From - perDesk * (i + 1)) Desks[i].SayGo();
        if (Clock <= count.Key && IsAllGo) HasKey = true;
        if (Clock <= count.Button) Commit(false);
    }

    private void Watch(float before)
    {
        if (trouble == Trouble.Arm && Passes(count.Arms * 0.6f)) Abort();
        else if (trouble == Trouble.Thrust && Passes(count.Thrust)) Abort();
        else if (Passes(0f))
        {
            FlightTime = 0f;
            Launches++;
        }

        bool Passes(float at) => IsCommitted && before > at && Clock <= at;
    }

    private void Abort()
    {
        IsGoingBack = true;
        troubleFor = count.TroubleFor;
        ResetDesk();
        Hands.Touch();
    }

    // The rocket is gone, the next one comes
    public void Finish()
    {
        ResetDesk();
        IsByHand = false;
        trouble = Trouble.None;
        Clock = count.From;
    }

    private void ResetDesk()
    {
        foreach (LaunchDesk desk in Desks) desk.Reset();
        HasKey = IsHeld = IsCommitted = IsCoverOpen = false;
    }

    // ---- The controls ----

    public void SwitchDesk(LaunchDesk desk, bool isOn)
    {
        if (isOn == desk.IsAsked) return;
        Hands.Touch();
        if (isOn) desk.Ask(Mathf.Lerp(settings.Desks.AnswersIn.x, settings.Desks.AnswersIn.y, (float)random.NextDouble()));
        else desk.Reset();
    }

    public void TurnKey(bool isOn)
    {
        Hands.Touch();
        HasKey = isOn && IsAllGo;
    }

    // Somebody tried it too early
    public void RefuseKey()
    {
        Hands.Touch();
        refusedFor = IsAllGo ? 0f : count.TooEarlyFor;
    }

    public void LiftCover(bool isOpen)
    {
        Hands.Touch();
        IsCoverOpen = isOpen;
    }

    public void Hold(bool isHeld)
    {
        Hands.Touch();
        IsHeld = isHeld;
    }

    public string DeskLock => IsCommitted ? "The computer is counting" : null;
    public string KeyLock => DeskLock ?? (IsAllGo || HasKey ? null : "Not every desk says GO");
    public string HoldLock => CanHold ? null : "Too late, the engines are running";

    public string ButtonLock
    {
        get
        {
            if (IsCommitted) return "The computer is counting";
            if (!IsAllGo) return "Not every desk says GO";
            if (!HasKey) return "Turn the key first";
            if (IsHeld) return "The count is on hold";
            if (Clock > count.Button + 0.5f) return "Wait for T-0:10";
            if (Site.IsTooWindy) return "Too much wind, wait for a lull";
            return Site.IsPressureGood ? null : "Wait for the pressure in the tanks";
        }
    }

    public void PressButton()
    {
        if (ButtonLock != null) return;
        Hands.Touch();
        Commit(true);
    }

    private void Commit(bool isByHand)
    {
        IsCommitted = true;
        IsByHand = isByHand;
        trouble = Trouble.None;
        if (!isByHand) return;
        double luck = random.NextDouble();
        if (luck < count.ArmStays) trouble = Trouble.Arm;
        else if (luck < count.ArmStays + count.LowThrust) trouble = Trouble.Thrust;
    }

    // ---- The clock ----

    private float GetClock(float job)
    {
        LaunchTimes times = settings.Times;
        if (job >= times.LiftOffAt - count.Button) return times.LiftOffAt - job;
        return Mathf.Lerp(count.From, count.Button, Mathf.InverseLerp(times.FullAt, times.LiftOffAt - count.Button, job));
    }

    private float GetJob(float clock)
    {
        LaunchTimes times = settings.Times;
        if (clock <= count.Button) return times.LiftOffAt - clock;
        return Mathf.Lerp(times.FullAt, times.LiftOffAt - count.Button, Mathf.InverseLerp(count.From, count.Button, clock));
    }
}
