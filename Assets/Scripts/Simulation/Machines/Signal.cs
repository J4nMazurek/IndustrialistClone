using System;
using UnityEngine;

public enum SignalKind { Switch, Number, Options, Button, Resource }

// Who set something last. Nobody = it is still the way it was placed.
public enum SetBy { Nobody, Hand, Logic }

// One thing of a building that can be read, and often also set, by the hand of the player and by logic alike. The last
// one that sets it wins. They are on the ControlBoard of the building, and nothing is worked out before it's asked.
public class Signal
{
    public string Key;                  // never shown and never changed, because saved factories will use it
    public Func<string> GetName;        // for the player
    public SignalKind Kind = SignalKind.Number;
    public string Unit = "";
    public float Min, Max = 1f;         // its normal range. A reading can go beyond it.
    public string[] Options;            // the words for 0, 1, 2 and so on

    public Func<float> Get;             // in its unit. A switch is 0 or 1. Null for a resource
    public Action<float> Change;        // null = it can only be read
    public Func<ResourceDefinition> GetResource;
    public Action<ResourceDefinition> ChangeResource;
    public Func<string> GetLock;        // why it can't be set now, null = it can
    public bool IsInput;                // a pin of a gate or board: only data cables set it, and it has nothing to tell
    public bool IsWired { get; set; }   // a data cable leads to it. DataWires keeps this up to date

    private float beforeLogic;          // what it was when logic took over
    private ResourceDefinition resourceBeforeLogic;
    private float? fromLogic;           // what logic said last
    private bool hasResourceFromLogic;
    private ResourceDefinition resourceFromLogic;

    public string Name => GetName();
    public float Value => Get?.Invoke() ?? 0f;
    public bool IsOn => Value > 0.5f;
    public ResourceDefinition Resource => GetResource?.Invoke();
    public bool CanSet => Change != null || ChangeResource != null;
    public string Lock => GetLock?.Invoke();
    public SetBy LastSetBy { get; private set; }

    // What a copy of the building should have. A copy has no logic of its own, so what that did doesn't count.
    public float ValueWithoutLogic => LastSetBy == SetBy.Logic ? beforeLogic : Value;
    public ResourceDefinition ResourceWithoutLogic => LastSetBy == SetBy.Logic ? resourceBeforeLogic : Resource;

    // False if it can't be set now. Logic can call this in every step: as long as it says the same, it did nothing new,
    // so a hand that changed it in the meantime isn't overruled.
    public bool Set(float value, SetBy by)
    {
        if (Change == null || Lock != null) return false;
        if (by == SetBy.Logic)
        {
            if (fromLogic == value) return true;
            fromLogic = value;
        }
        if (Kind == SignalKind.Button && value < 0.5f) return true;   // only pressing it does something
        if (by == SetBy.Logic && LastSetBy != SetBy.Logic) beforeLogic = Value;
        LastSetBy = by;
        Change(Fit(value));
        return true;
    }

    public bool Set(ResourceDefinition resource, SetBy by)
    {
        if (ChangeResource == null || Lock != null) return false;
        if (by == SetBy.Logic)
        {
            if (hasResourceFromLogic && resourceFromLogic == resource) return true;
            hasResourceFromLogic = true;
            resourceFromLogic = resource;
            if (LastSetBy != SetBy.Logic) resourceBeforeLogic = Resource;
        }
        LastSetBy = by;
        ChangeResource(resource);
        return true;
    }

    // The last cable to it is gone: everything is again as it was before
    public void LoseLogic()
    {
        fromLogic = null;
        if (LastSetBy != SetBy.Logic) return;
        LastSetBy = SetBy.Nobody;
        if (Kind != SignalKind.Button) Change?.Invoke(beforeLogic);
    }

    // When a factory is loaded. Its value comes back with the building itself.
    public void Restore(SetBy by) => LastSetBy = by;

    // What it has to remember about logic, for a save or another version of its building
    public (float before, float last)? LogicState => fromLogic is float last ? (beforeLogic, last) : null;

    public void RestoreLogic((float before, float last) state) => (beforeLogic, fromLogic) = (state.before, state.last);

    private float Fit(float value) => Kind switch
    {
        SignalKind.Switch => value > 0.5f ? 1f : 0f,
        SignalKind.Options => Mathf.Clamp(Mathf.Round(value), 0f, Options.Length - 1),
        _ => Mathf.Clamp(value, Min, Max)
    };

    // For a sign or a screen
    public string Text => Kind switch
    {
        SignalKind.Switch => IsOn ? "On" : "Off",
        SignalKind.Options => Options[Mathf.Clamp(Mathf.RoundToInt(Value), 0, Options.Length - 1)],
        SignalKind.Resource => Resource != null ? Resource.DisplayName : "Nothing",
        SignalKind.Button => "",
        _ => $"{HUDTexts.Number(Value)} {Unit}".TrimEnd()
    };
}
