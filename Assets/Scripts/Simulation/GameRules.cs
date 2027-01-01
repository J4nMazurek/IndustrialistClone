using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

// All numbers the rules of the game run on. They are on "Game rules" in the Hierarchy.
// The rest of the code reads them as GameRules.Heat.HotFrom, GameRules.Power.DefaultReach and so on.
[DefaultExecutionOrder(-100)]   // before anything uses them
public class GameRules : MonoBehaviour
{
    [SerializeField] private StepRules steps = new();
    [SerializeField] private HeatRules heat = new();
    [SerializeField] private PipeRules pipes = new();
    [SerializeField] private PowerRules power = new();
    [SerializeField] private WeatherRules weather = new();
    [SerializeField] private DayRules day = new();
    [SerializeField] private LogicRules logic = new();
    [SerializeField] private MoneyRules money = new();
    [SerializeField] private AirRules air = new();

    // Awake sets them, so they don't have to be cleaned up between two play sessions
    [NoAutoStaticsCleanup] public static StepRules Steps { get; private set; } = new();
    [NoAutoStaticsCleanup] public static HeatRules Heat { get; private set; } = new();
    [NoAutoStaticsCleanup] public static PipeRules Pipes { get; private set; } = new();
    [NoAutoStaticsCleanup] public static PowerRules Power { get; private set; } = new();
    [NoAutoStaticsCleanup] public static WeatherRules Weather { get; private set; } = new();
    [NoAutoStaticsCleanup] public static DayRules Day { get; private set; } = new();
    [NoAutoStaticsCleanup] public static LogicRules Logic { get; private set; } = new();
    [NoAutoStaticsCleanup] public static MoneyRules Money { get; private set; } = new();
    [NoAutoStaticsCleanup] public static AirRules Air { get; private set; } = new();

    private void Awake()
    {
        Steps = steps;
        Heat = heat;
        Pipes = pipes;
        Power = power;
        Weather = weather;
        Day = day;
        Logic = logic;
        Money = money;
        Air = air;
    }
}

[Serializable]
public class StepRules
{
    [Tooltip("How often per second machines, pipes and power move on. More is smoother and slower.")]
    [Range(2, 50)] public int PerSecond = 10;
    [Tooltip("The most steps it catches up with in one frame, so a hitch doesn't cause the next one.")]
    [Range(1, 20)] public int MostPerFrame = 5;

    public float Seconds => 1f / PerSecond;
}

[Serializable]
public class HeatRules
{
    [Tooltip("°C that every fluid slowly drifts towards.")]
    public float Surroundings = 21f;
    [Tooltip("°C from which Water is called Hot Water. Only its name, picture and colour: what a machine accepts is on its " +
        "recipe (Needs Above and Needs Below), so change those along with it.")]
    public float HotFrom = 60f;
    [Tooltip("Seconds until a fluid that stands still in a machine has lost about two thirds of its heat.")]
    [Min(1f)] public float CoolingTime = 600f;
    [Tooltip("A pipe with this much fluid in every cell cools as fast as a machine. With less it cools faster.")]
    [Min(1f)] public float PipeAmount = 40f;
}

[Serializable]
public class PipeRules
{
    [Tooltip("Flow meters show the average of this many seconds. Longer is steadier, shorter reacts quicker.")]
    [Min(0.1f)] public float MeterTime = 5f;
    [Tooltip("°C that a heat gate can be set to. Every click goes to the next one.")]
    public float[] GateTemperatures = { 60f, 100f, 150f, 200f, 300f };
}

[Serializable]
public class PowerRules
{
    [Tooltip("Metres a wire can go from a building without a reach of its own.")]
    [Min(1f)] public float DefaultReach = 20f;
    [Tooltip("How many steps of the world power takes from one building to the next. A second has as many steps as Per Second " +
        "above says. With 1 step and 10 per second it gets through 20 poles in 2 seconds.")]
    [Range(1, 20)] public int StepsPerHop = 1;
    [Tooltip("A battery takes in less the fuller it is. This is the part of its kW that is left when it is almost full. " +
        "Lower = it fills up more slowly at the end.")]
    [Range(0.001f, 1f)] public float SlowestCharge = 0.05f;
    [Tooltip("Seconds of its own power that a machine holds. Longer = it speeds up and slows down more gently.")]
    [Min(0.01f)] public float MachineHolds = 0.25f;
    [Tooltip("Seconds of its own power that a generator holds, because steam comes in bursts.")]
    [Min(0.1f)] public float GeneratorHolds = 2f;
    [Tooltip("Seconds without any power until a machine counts as having none, so its sign doesn't flicker.")]
    [Min(0.01f)] public float DryTime = 1f;
    [Tooltip("Seconds a node still counts as full after it carried all it can, so its sign doesn't flicker.")]
    [Min(0f)] public float FullTime = 1f;
    [Tooltip("How quickly a machine is seen to speed up or slow down when its power changes. Higher = quicker.")]
    [Min(0.1f)] public float SpeedChange = 3f;
    [Tooltip("How far a wire hangs down in the middle, as a part of its length. Counts for wires you place from then on.")]
    [Range(0f, 0.2f)] public float WireSag = 0.06f;
    [Tooltip("Metres between the wires of a pole in the middle. They bow to the side when its nodes are in line with them, so you can still tell them apart.")]
    [Min(0f)] public float WireGap = 0.6f;
    [Tooltip("Metres between the nodes of a pole in the x-ray view, so you can point at each of them.")]
    [Min(0.1f)] public float NodeSpacing = 1f;
    [Tooltip("Seconds a hand crank keeps turning after the player lets go.")]
    [Min(0.05f)] public float CrankTime = 0.3f;
}

[Serializable]
public class WeatherRules
{
    [Tooltip("Seconds to go all the way from no sun or wind to full.")]
    [Min(0.1f)] public float ChangeTime = 30f;
    [Tooltip("The shortest and the longest that one kind of weather lasts, in seconds.")]
    public Vector2 LastsBetween = new(90f, 240f);
    [Tooltip("Seconds from dry to the heaviest rain.")]
    [Min(0.1f)] public float RainTime = 15f;
    [Tooltip("The clouds come first: it only starts to rain when they let through less sun than this. 1 = all of it.")]
    [Range(0f, 1f)] public float RainStartsBelow = 0.6f;
    [Tooltip("It rains as hard as it is going to when the clouds let through this much sun or less.")]
    [Range(0f, 1f)] public float FullRainBelow = 0.3f;
    [Tooltip("How often it stays dry while it is overcast. 1 = always.")]
    [Range(0f, 1f)] public float DryOvercast = 0.5f;
    [Tooltip("The way clouds, rain and smoke drift: X is right and Y is up in the top-down view.")]
    public Vector2 WindDirection = new(1f, 0.35f);
    [Tooltip("What each kind of weather does. The next one is picked at random.")]
    public WeatherStrength[] Kinds =
    {
        new(WeatherKind.Sunny, 1f, 0.5f, 0f),
        new(WeatherKind.Calm, 0.95f, 0.15f, 0f),
        new(WeatherKind.Cloudy, 0.55f, 0.5f, 0f),
        new(WeatherKind.Windy, 0.8f, 0.95f, 0f),
        new(WeatherKind.Overcast, 0.25f, 0.35f, 0.3f),
        new(WeatherKind.Storm, 0.1f, 1f, 1f)
    };

    // No sun, wind or rain if this kind isn't in the list
    public WeatherStrength Get(WeatherKind kind)
    {
        foreach (WeatherStrength strength in Kinds)
            if (strength.Kind == kind) return strength;
        return default;
    }
}

[Serializable]
public struct WeatherStrength
{
    public WeatherKind Kind;
    [Tooltip("What the clouds let through. It is the part of their power that solar panels make, and also how bright and " +
        "blue the sky is, how far you can see and when it starts to rain.")]
    [Range(0f, 1f)] public float Sun;
    [Tooltip("The part of their power that wind turbines make.")]
    [Range(0f, 1f)] public float Wind;
    [Tooltip("How hard it rains. Only for looks.")]
    [Range(0f, 1f)] public float Rain;
    [Tooltip("The chance that it is next, compared to the others. 2 = twice as often as one with 1, 0 = never.")]
    [Min(0f)] public float HowOften;

    public WeatherStrength(WeatherKind kind, float sun, float wind, float rain)
    {
        Kind = kind;
        Sun = sun;
        Wind = wind;
        HowOften = 1f;
        Rain = rain;
    }
}

[Serializable]
public class DayRules
{
    [Tooltip("Minutes for a day and a night together. 0 = always noon, and solar panels never stop.")]
    [Min(0f)] public float Minutes = 20f;
    [Tooltip("The part of that which is night.")]
    [Range(0.05f, 0.95f)] public float NightPart = 0.25f;
    [Tooltip("The hour the sun comes up. It goes down twelve hours later.")]
    [Range(0f, 12f)] public float Sunrise = 6f;
    [Tooltip("The hour at which a new game starts.")]
    [Range(0f, 24f)] public float StartHour = 8f;
    [Tooltip("Higher = the sun is at full strength for a longer part of the day.")]
    [Min(1f)] public float FullSun = 1.6f;
    [Tooltip("The part of the night it takes to get dark, and to get light again.")]
    [Range(0.01f, 0.5f)] public float DuskPart = 0.2f;
}

[Serializable]
public class LogicRules
{
    [Tooltip("Metres of data cable between two buildings, along the grid. A building can have a longer reach of its own, like the Relay.")]
    [Min(1f)] public float Reach = 25f;
}

[Serializable]
public class MoneyRules
{
    [Tooltip("What a new game starts with. What things sell for is the Price on every resource.")]
    [Min(0f)] public int Start = 20000;
    [Tooltip("The part of the price that deleting something gives back. Undo gives back everything.")]
    [Range(0f, 1f)] public float Refund = 0.75f;
    [Tooltip("Dollars for a metre of wire.")]
    [Min(0f)] public float WirePrice = 5f;
    [Tooltip("The same for high voltage.")]
    [Min(0f)] public float HighWirePrice = 80f;
    [Tooltip("Dollars for a metre of data cable.")]
    [Min(0f)] public float DataWirePrice = 50f;
}

// How much every machine pollutes is on its definition
[Serializable]
public class AirRules
{
    [Tooltip("The part of its price that everything loses at 100% pollution. Below 0% it gains as much.")]
    [Range(0f, 1f)] public float PriceDrop = 0.4f;
    [Tooltip("Minutes until the air has gone about two thirds of the way to what the machines make of it.")]
    [Min(0.1f)] public float Minutes = 8f;
    [Tooltip("%. It never gets cleaner than this, and every percent on the way there is harder.")]
    [Range(-200f, -1f)] public float Cleanest = -100f;
    [Tooltip("%")]
    [Min(1f)] public float Dirtiest = 200f;
}
