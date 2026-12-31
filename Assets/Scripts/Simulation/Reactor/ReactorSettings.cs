using System;
using UnityEngine;

// All numbers of a reactor. They are on the Nuclear Reactor asset in Definitions/Tasks.
// Power, flow and level are parts of normal: 1 = 100 %. Reactivity is in dollars ($): above 0 the power goes up,
// below 0 it goes down, and at 1 it would run away. The rods are the gas pedal, all the rest pushes back.
[Serializable]
public class ReactorSettings
{
    public ReactorCoreSettings Core = new();
    public ReactorRodSettings Rods = new();
    public ReactorPumpSettings Pumps = new();
    public ReactorWaterSettings Water = new();
    public ReactorFuelSettings Fuel = new();
    public ReactorSafetySettings Safety = new();
    public ReactorAutopilotSettings Autopilot = new();
    [Tooltip("Seconds between two points of the graphs. They show the last 100 points.")]
    [Min(0.1f)] public float GraphStep = 3f;
    [Tooltip("Minutes from cold until its turbines run. Only for the texts, so change it when the start takes longer.")]
    [Min(1f)] public float StartMinutes = 6f;
}

[Serializable]
public class ReactorCoreSettings
{
    [Tooltip("MW of heat at 100 %. Only for the screens, how much steam that makes is Coolant Per Second.")]
    [Min(1f)] public float Megawatts = 72f;
    [Tooltip("How quickly the power changes. Lower = a longer period, so calmer to control.")]
    [Range(0.02f, 0.5f)] public float Quickness = 0.1f;
    [Tooltip("The little that always goes on in the core, so there is something to start from.")]
    [Min(0f)] public float Source = 0.003f;
    [Tooltip("$ that is missing with fresh fuel, all rods in and everything cold.")]
    [Min(0f)] public float ShutdownMargin = 4f;
    [Tooltip("$ that hot fuel takes away at 100 %. It is what keeps the reactor steady.")]
    [Min(0f)] public float HotFuelCosts = 1.2f;
    [Tooltip("$ that hot water takes away at 100 %.")]
    [Min(0f)] public float HotWaterCosts = 0.8f;
    [Tooltip("$ that steam bubbles in the core take away.")]
    [Min(0f)] public float BoilingCosts = 1.5f;

    [Header("Xenon, a waste gas that slows the reactor down")]
    [Tooltip("$ it takes away after running at 100 % for a while.")]
    [Min(0f)] public float XenonCosts = 1f;
    [Tooltip("Seconds until about two thirds of what is on its way has turned into xenon.")]
    [Min(1f)] public float XenonComesIn = 240f;
    [Tooltip("Seconds until about two thirds of the xenon is gone by itself.")]
    [Min(1f)] public float XenonGoesIn = 330f;
    [Tooltip("How much faster a reactor at 100 % burns it away than it goes by itself. Higher = a bigger peak after a stop.")]
    [Min(0f)] public float XenonBurns = 3f;

    [Header("Heat")]
    [Tooltip("The part of the heat that goes on for a while after a stop.")]
    [Range(0f, 0.3f)] public float LateHeat = 0.07f;
    [Tooltip("Seconds that takes to build up, and to go away again.")]
    [Min(1f)] public float LateHeatTime = 120f;
    [Tooltip("°C the fuel is hotter than the water at 100 % with all pumps on.")]
    [Min(10f)] public float FuelAboveWater = 580f;
    [Tooltip("Seconds the fuel needs to warm up or cool down.")]
    [Min(0.5f)] public float FuelTime = 5f;
}

[Serializable]
public class ReactorRodSettings
{
    [Tooltip("$ that all rods together are worth.")]
    [Min(0.1f)] public float Worth = 8f;
    [Tooltip("Percent of their length per second.")]
    [Min(0.1f)] public float Speed = 1.3f;
    [Tooltip("Steps from all the way in to all the way out. Only for the screens and the buttons.")]
    [Min(1)] public int Steps = 228;
    [Tooltip("Seconds to drop all the way in at an emergency stop.")]
    [Min(0.1f)] public float DropTime = 2f;
    [Tooltip("From this difference between two groups on, the core heats up unevenly. 0.25 = 25 % of their length.")]
    [Range(0f, 1f)] public float MostUneven = 0.25f;
    [Tooltip("How much hotter the hottest fuel gets when one group is all the way out and another all the way in. 1 = twice as hot.")]
    [Min(0f)] public float UnevenHeat = 0.8f;
}

[Serializable]
public class ReactorPumpSettings
{
    [Tooltip("Speed they gain per second, 0.1 = 10 %.")]
    [Min(0.01f)] public float SpeedUp = 0.12f;
    [Tooltip("Speed they lose per second when they stop. They are heavy, so they keep going for a while.")]
    [Min(0.01f)] public float SlowDown = 0.06f;
    [Tooltip("The flow with all pumps off, because warm water rises.")]
    [Range(0f, 0.5f)] public float NaturalFlow = 0.06f;
    [Tooltip("A pump can run at this speed forever. Any faster and it gets hot.")]
    [Range(0f, 1f)] public float SafeSpeed = 0.9f;
    [Tooltip("Seconds at 100 % until it is too hot and stops.")]
    [Min(1f)] public float OverheatTime = 240f;
    [Tooltip("Seconds to cool down again.")]
    [Min(1f)] public float CoolTime = 90f;
    [Tooltip("Minutes until a pump gets trouble with its bearings and runs hot, on average, while the reactor makes power. " +
        "Switching it off for a while helps. 0 = never.")]
    [Min(0f)] public float TroubleEvery = 25f;
}

[Serializable]
public class ReactorWaterSettings
{
    [Header("The coolant from the pipes, which takes the heat away")]
    [Tooltip("How much goes through at 100 %.")]
    [Min(1f)] public float CoolantPerSecond = 200f;
    [Tooltip("°C from which the reactor gives off its heat.")]
    public float GivesHeatFrom = 290f;
    [Tooltip("°C at 100 %, with the flow below.")]
    public float Normal = 325f;
    [Tooltip("The flow it needs for 100 %, 0.9 = all pumps at 90 %. With more flow it stays colder, so there is room for more power.")]
    [Range(0.1f, 1f)] public float NormalFlow = 0.9f;
    [Tooltip("°C the coolant that comes out is colder than the reactor.")]
    [Min(0f)] public float OutletColder = 5f;
    [Tooltip("The most heat it can give off, 1.3 = 130 %.")]
    [Min(0.1f)] public float MostHeatOut = 1.3f;
    [Tooltip("°C per second the reactor warms up at 100 % when nothing takes the heat away.")]
    [Min(0.1f)] public float WarmsUp = 2.5f;
    [Tooltip("The part of its heat that it always loses to the air.")]
    [Range(0f, 0.2f)] public float LosesToAir = 0.004f;

    [Header("Pressure in MPa")]
    [Min(1f)] public float NormalPressure = 15.5f;
    [Tooltip("What the heaters add per second. They also warm up a cold reactor.")]
    [Min(0f)] public float HeaterPressure = 0.6f;
    [Tooltip("°C per second the heaters and the pumps warm up a cold reactor together.")]
    [Min(0f)] public float HeaterWarmth = 13f;
    [Tooltip("°C they warm it up to.")]
    public float WarmStart = 285f;
    [Tooltip("What the spray takes away per second.")]
    [Min(0f)] public float SprayPressure = 0.8f;
    [Tooltip("What the relief valve lets off per second.")]
    [Min(0f)] public float ReliefPressure = 0.8f;
    [Tooltip("The part of the water that goes along with it per second.")]
    [Min(0f)] public float ReliefWater = 0.004f;
    [Tooltip("The relief valve opens by itself from here.")]
    [Min(1f)] public float ReliefOpensAt = 17.8f;
    [Tooltip("What it loses per second without the heaters.")]
    [Min(0f)] public float PressureLeak = 0.008f;
    [Tooltip("What one °C more or less does to it.")]
    [Min(0f)] public float PressurePerDegree = 0.05f;

    [Header("Water level")]
    [Tooltip("The coolant that a full reactor holds.")]
    [Min(1f)] public float Holds = 4000f;
    [Tooltip("Metres of a full one, only for the screens.")]
    [Min(1f)] public float Metres = 12f;
    [Tooltip("The part it uses up per second at 100 %.")]
    [Min(0f)] public float UsesUp = 0.0004f;
    [Tooltip("The part that the feed valve lets in per second when it is all the way open.")]
    [Min(0f)] public float FeedSpeed = 0.0025f;
    [Tooltip("Below this level the top of the core is dry.")]
    [Range(0f, 1f)] public float CoreDryBelow = 0.5f;

    [Header("Boron (boric acid) in ppm, slows the reactor down")]
    [Tooltip("The most that goes in.")]
    [Min(1f)] public float MostBoron = 2000f;
    [Tooltip("$ that takes away.")]
    [Min(0f)] public float BoronCosts = 4f;
    [Tooltip("Per second with the lever all the way open.")]
    [Min(0f)] public float BoronIn = 20f;
    [Tooltip("The part that goes out per second with the lever all the way open.")]
    [Min(0f)] public float BoronOut = 0.015f;
}

// One of the things the reactor burns
[Serializable]
public class ReactorFuelKind
{
    public ResourceDefinition Rod;
    [Tooltip("How long it lasts. 1 = as long as a uranium rod.")]
    [Min(0.1f)] public float Lasts = 1f;
}

[Serializable]
public class ReactorFuelSettings
{
    [Tooltip("What can be burned in it. The first one is in its recipe.")]
    public ReactorFuelKind[] Kinds = Array.Empty<ReactorFuelKind>();
    [Tooltip("Rods that fit in the core.")]
    [Min(1)] public int Rods = 12;
    [Tooltip("Seconds one rod lasts at 100 %.")]
    [Min(1f)] public float RodLasts = 60f;
    [Tooltip("Seconds to put one in. That also works while it runs.")]
    [Min(0.1f)] public float LoadTime = 2f;
    [Tooltip("The part of the core that has to be filled before it can start.")]
    [Range(0f, 1f)] public float LeastToStart = 0.3f;
    [Tooltip("$ that an empty core misses. A half empty one misses a quarter of it.")]
    [Min(0f)] public float EmptyCosts = 8f;
}

[Serializable]
public class ReactorSafetySettings
{
    [Header("The reactor stops by itself")]
    [Tooltip("Seconds. The power grows this fast.")]
    [Min(0f)] public float ShortestPeriod = 7f;
    [Min(0f)] public float MostPower = 1.25f;
    [Tooltip("°C")]
    public float HottestFuel = 1150f;
    [Tooltip("°C")]
    public float HottestWater = 345f;
    [Tooltip("MPa")]
    public float HighestPressure = 17.4f;
    [Tooltip("MPa, only counts while it makes power.")]
    public float LowestPressure = 10f;
    [Range(0f, 1f)] public float LowestLevel = 0.7f;
    [Tooltip("With less flow than this it may only make a quarter of its power.")]
    [Range(0f, 1f)] public float LeastFlow = 0.25f;

    [Header("It warns before that")]
    [Tooltip("Seconds. While the power grows faster than this, the rods don't go further out. Off together with the automatic stops.")]
    [Min(0f)] public float HoldsRodsBelow = 25f;
    [Min(0f)] public float ShortPeriod = 13f;
    [Min(0f)] public float HighPower = 1.1f;
    public float HotFuel = 1030f;
    public float HotWater = 336f;
    public float HighPressure = 16.6f;
    public float LowPressure = 13f;
    [Range(0f, 1f)] public float LowLevel = 0.85f;
    [Tooltip("Too much water is a problem too, because the steam has no room.")]
    [Min(1f)] public float HighLevel = 1.08f;
    [Tooltip("Seconds a new alarm blinks and sounds. After that its tile stays lit until it's over.")]
    [Min(0f)] public float AlarmTime = 8f;
    [Range(0f, 1f)] public float LowFuel = 0.35f;
    [Min(0f)] public float HighXenon = 1.5f;

    [Header("A damaged core")]
    [Tooltip("°C from which the fuel gets damaged. Only possible with the automatic stops switched off, or without water.")]
    public float DamageFrom = 1300f;
    [Tooltip("Damage per second for every 100 °C above that, 0.01 = 1 %.")]
    [Min(0f)] public float DamageSpeed = 0.003f;
    [Tooltip("From here on the reactor stops, and only starts again after a repair. On automatic any damage does that, and it repairs itself.")]
    [Range(0.01f, 1f)] public float BreaksAt = 0.25f;
    [Tooltip("°C per second a broken reactor is cooled.")]
    [Min(0.1f)] public float EmergencyCooling = 2f;
    [Tooltip("°C. The core has to be colder than this to repair it.")]
    public float RepairBelow = 90f;
    [Tooltip("Seconds of holding the repair button for a core that is damaged all the way.")]
    [Min(1f)] public float RepairTime = 60f;
    [Tooltip("The part of the fuel that is lost with a repair.")]
    [Range(0f, 1f)] public float FuelLost = 0.5f;
}

[Serializable]
public class ReactorAutopilotSettings
{
    [Tooltip("The most power it holds. It has to be 1, because a machine always gives its full output by itself. A player at the controls can do more.")]
    [Range(0.05f, 1f)] public float MostPower = 1f;
    [Range(0.02f, 1f)] public float LeastPower = 0.1f;
    [Tooltip("What a new reactor holds, from its least (0) to its most power (1).")]
    [Range(0f, 1f)] public float StartsAt = 1f;
    [Tooltip("Speed of the pumps. When one of them has to rest the others go to 100 % for a while.")]
    [Range(0f, 1f)] public float PumpSpeed = 0.9f;
    [Tooltip("How fast it raises the power, 0.004 = 0.4 % per second.")]
    [Min(0.0001f)] public float RaisesPower = 0.006f;
    [Tooltip("Seconds. It never lets the power grow faster than this.")]
    [Min(5f)] public float ShortestPeriod = 35f;
    [Tooltip("How hard it corrects with the rods. Too high makes it swing.")]
    [Min(0.1f)] public float Strength = 10f;
    [Tooltip("Percent of their length per second that it moves the rods at most.")]
    [Min(0.01f)] public float RodSpeed = 0.5f;
    [Tooltip("°C between which it lowers the power, because nothing takes the heat away.")]
    public Vector2 LowersBetween = new(333f, 342f);
    [Tooltip("Seconds it waits after a stop before it starts again.")]
    [Min(0f)] public float WaitsAfterStop = 30f;
    [Tooltip("Seconds it waits for fresh fuel when what it has is too weak, before it tries again.")]
    [Min(0f)] public float TriesAgainAfter = 300f;
    [Tooltip("Seconds between two fresh fuel rods while it runs, so the power doesn't jump.")]
    [Min(0f)] public float FuelPause = 20f;
    [Tooltip("How fast it repairs the core, 1 = as fast as a player.")]
    [Range(0.05f, 1f)] public float RepairSpeed = 0.5f;
}
