using System;
using UnityEngine;

public enum PitSignal { None, Clear, Fire, AllClear }   // one long, two short, one long after the blast

// Firing a blast by hand, in the order it is really done: signal, wait until the pit is clear, test the circuit, arm,
// second signal, fire, all clear. Only what the player does wrong gives trouble, and all of it goes away by itself.
public class PitBlast
{
    private const float SignalTime = 10f, ShortSignal = 0.5f, AllClearTime = 4f;

    private readonly PitSettings settings;
    private readonly System.Random random;

    private float sinceSignal = float.PositiveInfinity;   // the first one
    private float sinceTone = float.PositiveInfinity;     // the last one that sounded
    private float armedFor, repairLeft, misfireLeft, triedTooEarly, tooLate, testedFor;
    private bool isLastWarningGiven;
    private float ohm;

    public HandControl Hands { get; }
    public PitAutomatic Automatic { get; }
    public Alarms Alarms { get; }
    public PitSettings Settings => settings;

    public BlastPattern Pattern { get; private set; }
    public bool IsCoverOpen { get; private set; }
    public bool IsArmed { get; private set; }
    public bool IsRadioOn { get; set; }
    public PitSignal Signal { get; private set; }

    // A player is getting a blast ready, so the next one waits for the handle
    public bool IsClaimed { get; private set; }
    public bool IsPitReady { get; set; }         // the holes are filled and the shovel stands still. The task says so.
    public bool IsClear => IsClaimed && IsPitReady && sinceSignal >= settings.ClearTime;
    public bool HasFired { get; private set; }   // by hand, and the all clear isn't given yet
    public bool IsTested { get; private set; }   // and it was good
    public bool IsOpen => repairLeft > 0f;       // a wire is loose

    // The last blast, by hand or not
    public int Number { get; private set; }
    public bool IsByHand { get; private set; }
    public BlastPattern FiredPattern { get; private set; }
    public float[] Delays { get; private set; } = BlastPatterns.GetDelays(BlastPattern.Row);   // seconds
    public int Misfired { get; private set; } = -1;    // the hole that stayed behind, or -1
    public bool HasLateHole { get; private set; }      // and went off later

    public PitBlast(PitSettings settings, int seed)
    {
        this.settings = settings;
        random = new System.Random(seed);
        Hands = new HandControl(settings.Hands);
        Automatic = new PitAutomatic(this, settings);
        ohm = 26f;
        Alarms = new Alarms(settings.AlarmTime, _ => { });
        Alarms.Add("CIRCUIT OPEN", "A wire is loose", () => IsOpen && repairLeft < settings.RepairTime);
        Alarms.Add("NOT CLEAR", "Somebody is still in the pit", () => triedTooEarly > 0f);
        Alarms.Add("MISFIRE", "A hole didn't go off", () => misfireLeft > 0f);
        Alarms.Add("TOO LATE", "It was armed for too long", () => tooLate > 0f);
    }

    // ---- What the player does ----

    public void SetPattern(BlastPattern pattern)
    {
        Hands.Touch();
        Pattern = pattern;
    }

    public void PressSiren()
    {
        Hands.Touch();
        if (HasFired) Finish();
        else if (!IsClaimed)
        {
            IsClaimed = true;
            sinceSignal = 0f;
            Sound(PitSignal.Clear);
            ohm = Mathf.Lerp(settings.GoodOhm.x + 2f, settings.GoodOhm.y - 2f, (float)random.NextDouble());
            IsTested = false;
        }
        else if (IsArmed && IsClear)
        {
            isLastWarningGiven = true;
            Sound(PitSignal.Fire);
        }
        else if (IsClear) Finish();   // never mind
        else Sound(PitSignal.Clear);
    }

    public string SirenText => HasFired ? "All clear" : !IsClaimed ? "Clear the pit: one long" : IsArmed && IsClear ? "Last warning: two short"
        : IsClear ? "Call it off" : "Clearing";

    // Every step the button is held. People who are still leaving trip over a wire that is being measured.
    public void Test(float deltaTime)
    {
        Hands.Touch();
        testedFor += deltaTime;
        if (IsClaimed && !IsClear && !IsOpen && testedFor > 0.3f) repairLeft = settings.RepairTime + 1f;
        if (testedFor > 0.8f && IsClear && !IsOpen) IsTested = true;
    }

    public void StopTest() => testedFor = 0f;

    public string TestLock => IsArmed ? "Never with the key on ARMED" : null;

    public float Needle => testedFor <= 0f ? 0f : IsOpen ? settings.OpenOhm : ohm;

    public void SetCover(bool isOpen)
    {
        Hands.Touch();
        IsCoverOpen = isOpen;
        if (!isOpen) IsArmed = false;
    }

    public void SetKey(bool isArmed)
    {
        Hands.Touch();
        IsArmed = isArmed;
        armedFor = 0f;
        isLastWarningGiven = false;
    }

    public string KeyLock => !IsCoverOpen ? "Lift the red cover first" : IsArmed ? null
        : !IsClaimed ? "Give the first signal" : !IsClear ? "Wait for PIT CLEAR" : IsOpen ? "The circuit is open" : null;

    // Somebody tried to arm or fire too early
    public void Refuse()
    {
        Hands.Touch();
        if (!IsClear) triedTooEarly = settings.AlarmTime;
    }

    public string FireLock => HasFired ? "It went off" : !IsClaimed ? "Give the first signal" : !IsClear ? "Wait for PIT CLEAR"
        : !IsArmed ? "The key is on SAFE" : !isLastWarningGiven ? "Give the last warning, two short" : null;

    // The handle is all the way down
    public bool Fire()
    {
        if (FireLock != null) return false;
        Hands.Touch();
        IsClaimed = false;
        HasFired = true;
        IsArmed = false;
        Misfired = -1;
        if (!IsTested)
        {
            Misfired = BlastPatterns.Columns + random.Next(BlastPatterns.Columns);
            misfireLeft = settings.MisfireTime;
        }
        GoOff(true, Pattern);
        return true;
    }

    // ---- The pit ----

    // A blast that nobody has to fire
    public void FireByItself()
    {
        Misfired = -1;
        GoOff(false, BlastPattern.Row);
    }

    private void GoOff(bool isByHand, BlastPattern pattern)
    {
        Number++;
        IsByHand = isByHand;
        FiredPattern = pattern;
        HasLateHole = false;
        Delays = Array.ConvertAll(BlastPatterns.GetDelays(pattern), delay => delay * settings.BlastTime);
    }

    public void Tick(float deltaTime)
    {
        sinceSignal += deltaTime;
        sinceTone += deltaTime;
        repairLeft -= deltaTime;
        triedTooEarly -= deltaTime;
        tooLate -= deltaTime;
        if (misfireLeft > 0f && (misfireLeft -= deltaTime) <= 0f) HasLateHole = true;

        if (IsArmed && (armedFor += deltaTime) > settings.ArmedTime)
        {
            tooLate = settings.AlarmTime;
            Finish();
        }
        Hands.Tick(deltaTime, false);
        if (!Hands.IsByHand && (IsClaimed || HasFired || IsCoverOpen)) Finish();
        Alarms.Tick(deltaTime);
    }

    // Everything back the way it was, with the last long tone
    private void Finish()
    {
        if (IsClaimed || HasFired) Sound(PitSignal.AllClear);
        IsClaimed = HasFired = IsArmed = IsCoverOpen = isLastWarningGiven = IsTested = false;
        sinceSignal = float.PositiveInfinity;
        Hands.Release();
    }

    private void Sound(PitSignal signal)
    {
        Signal = signal;
        sinceTone = 0f;
    }

    // 0 to 1
    public float Siren => Signal switch
    {
        PitSignal.Clear => sinceTone < SignalTime ? 1f : 0f,
        PitSignal.Fire => sinceTone < ShortSignal || (sinceTone > ShortSignal * 1.7f && sinceTone < ShortSignal * 2.7f) ? 1f : 0f,
        PitSignal.AllClear => sinceTone < AllClearTime ? 1f : 0f,
        _ => 0f
    };

    public float ClearIn => Mathf.Max(0f, settings.ClearTime - sinceSignal);
}
