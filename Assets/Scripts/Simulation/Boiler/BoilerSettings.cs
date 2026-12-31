using System;
using UnityEngine;

// All numbers of a boiler. They are on the Coal Power Plant asset in Definitions/Tasks.
// What it needs and gives at full load is its recipe.
[Serializable]
public class BoilerSettings
{
    public BoilerFlowSettings Flow = new();
    public BoilerFireSettings Fire = new();
    public BoilerSteamSettings Steam = new();
    public BoilerDrumSettings Drum = new();
    public BoilerSafetySettings Safety = new();
    public BoilerAutomaticSettings Automatic = new();
    public HandControlSettings Hands = new();
}

[Serializable]
public class BoilerFlowSettings
{
    [Tooltip("Tons per hour with the coal wheel all the way open.")]
    [Min(1f)] public float MostCoal = 30f;
    [Tooltip("Tons per hour the recipe is for.")]
    [Min(1f)] public float FullCoal = 25f;
    [Tooltip("Tons per hour with the air wheel closed and open, as long as the fans run.")]
    public Vector2 Air = new(40f, 300f);
    [Tooltip("Tons of steam per hour at full load.")]
    [Min(1f)] public float FullSteam = 200f;
    [Tooltip("Seconds the mills and the fans take to follow the wheels.")]
    [Min(0.1f)] public float CoalTime = 1.4f;
    [Min(0.1f)] public float AirTime = 0.9f;
    [Tooltip("Millimetres the draught rises when the fans in front give a ton per hour more than the ones behind take away.")]
    [Min(0f)] public float AirPushes = 0.016f;
}

[Serializable]
public class BoilerFireSettings
{
    [Tooltip("Tons of air that a ton of coal needs to burn completely, without any to spare.")]
    [Min(1f)] public float LeastAir = 7.03f;
    [Tooltip("Percent CO2 in the flue gas with exactly that much air.")]
    [Min(1f)] public float MostCO2 = 18.5f;
    [Tooltip("Percent CO2 of a fire that is just right.")]
    public Vector2 GoodCO2 = new(12f, 14f);
    [Tooltip("Tons of air per ton of coal below which it starts to smoke.")]
    [Min(1f)] public float SmokesBelow = 9.3f;
    [Tooltip("Heat that is lost for every ton of air more than the automatic gives.")]
    [Range(0f, 0.2f)] public float ExtraAirCosts = 0.04f;
    [Tooltip("The fire blows out with more air than this for a ton of coal.")]
    [Min(1f)] public float BlowsOutAbove = 19f;
    [Tooltip("Tons of coal per hour that burn without the oil burners.")]
    [Min(0f)] public float BurnsAlone = 10f;
    [Tooltip("Seconds it hangs on before it goes out.")]
    [Min(0f)] public float HangsOn = 3f;
    [Tooltip("The oil burners count as this much coal.")]
    [Min(0f)] public float Oil = 2.5f;
    [Tooltip("Seconds between two oil burners that light.")]
    [Min(0.05f)] public float LightTime = 0.6f;
    [Tooltip("Seconds the fire is behind the coal.")]
    [Min(0.1f)] public float Lag = 2.4f;
    [Tooltip("How much better or worse the coal can be, so a good fire has to be looked after.")]
    [Range(0f, 0.3f)] public float CoalVaries = 0.13f;
    [Tooltip("Seconds in which that changes.")]
    [Min(1f)] public float VariesTime = 130f;

    [Header("Just right")]
    [Tooltip("More steam from the same coal.")]
    [Range(0f, 1f)] public float Bonus = 0.2f;
    [Tooltip("Seconds until all of that is there.")]
    [Min(0.1f)] public float BonusTime = 12f;
    [Tooltip("Seconds it stays when the fire isn't right anymore.")]
    [Min(0f)] public float BonusStays = 60f;
}

[Serializable]
public class BoilerSteamSettings
{
    [Tooltip("Bar at which steam starts to leave, and at which all of it can.")]
    public Vector2 Leaves = new(58f, 63f);
    [Tooltip("Bar per second when nothing leaves at full fire: until steam leaves, and after that.")]
    public Vector2 Rises = new(6f, 2.2f);
    [Tooltip("Bar per second without a fire.")]
    [Min(0f)] public float Cools = 0.06f;
    [Tooltip("The normal temperature at full load, in °C.")]
    [Min(100f)] public float Temperature = 480f;
    [Tooltip("°C more for every ton of air more than the fire needs, per ton of coal.")]
    [Min(0f)] public float AirHeats = 14f;
}

[Serializable]
public class BoilerDrumSettings
{
    [Tooltip("Millimetres per second when water comes in at full load and no steam leaves.")]
    [Min(0.1f)] public float Fills = 8f;
    [Tooltip("How hard the pump works against a wrong level: part of full load per millimetre.")]
    [Min(0f)] public float PumpPull = 0.012f;
    [Tooltip("Seconds the pump takes to follow.")]
    [Min(0.1f)] public float PumpTime = 1.5f;
    [Tooltip("Millimetres the water swells up when the pressure falls a bar per second.")]
    [Min(0f)] public float Swells = 12f;
}

[Serializable]
public class BoilerSafetySettings
{
    [Tooltip("Seconds the fans blow through the furnace before it may be lit.")]
    [Min(0f)] public float PurgeTime = 10f;
    [Tooltip("Bar at which the alarm goes, the safety valves open and the safety valves close again.")]
    public Vector3 HighPressure = new(68f, 72f, 69f);
    [Tooltip("The part of full load that leaves through the safety valves.")]
    [Min(0f)] public float ValveFlow = 0.7f;
    [Tooltip("Millimetres at which the alarm for the drum goes, below and above.")]
    [Min(0f)] public float WrongLevel = 60f;
    [Tooltip("The boiler trips when the drum is this far below the middle.")]
    [Min(0f)] public float TripLevel = 100f;
    [Tooltip("°C")]
    [Min(0f)] public float HotSteam = 510f;
    [Tooltip("Percent.")]
    [Range(0f, 100f)] public float BlackSmoke = 40f;
    [Tooltip("Seconds after a stop until it starts again by itself.")]
    [Min(0f)] public float RestartTime = 12f;
    [Tooltip("Seconds a new alarm blinks and sounds.")]
    [Min(0f)] public float AlarmTime = 8f;
}

[Serializable]
public class BoilerAutomaticSettings
{
    [Tooltip("Tons of air it gives for a ton of coal. More than is best, so it never smokes.")]
    [Min(1f)] public float AirPerCoal = 11.3f;
    [Tooltip("How much of a wheel it turns in a second, 1 = from closed to open.")]
    [Min(0.01f)] public float WheelSpeed = 0.14f;
    [Tooltip("Seconds of coal, water or room below which it makes a smaller fire, so that it doesn't have to go out.")]
    [Min(0.1f)] public float Careful = 5f;
    [Tooltip("Millimetres below the middle of the drum at which it makes a smaller fire, and at which there is hardly any left.")]
    public Vector2 SavesWater = new(35f, 80f);
    [Tooltip("Seconds without anything to do until it lets the fire go out.")]
    [Min(0f)] public float IdleTime = 40f;
}
