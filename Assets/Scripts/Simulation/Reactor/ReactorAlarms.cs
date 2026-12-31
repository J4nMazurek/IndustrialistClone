using System;
using System.Collections.Generic;

// Watches a reactor. Every warning is a tile on the wall that lights up, and for some there is a higher limit
// at which the reactor stops by itself.
public class ReactorAlarms
{
    public class Tile
    {
        public string Number;             // A1, A2 and so on: the same on the tile, in the events and in the manual
        public string Name;               // short, for the tile on the wall
        public string Text;               // for the list of events
        public ReactorAlertLevel Level;
        public Func<bool> IsWrong;
        public Func<bool> MustStop;       // null = only a warning

        public bool IsOn { get; set; }
        public float LastOn { get; set; } = float.NegativeInfinity;   // in Reactor.Time
        public float NewFor { get; set; }   // seconds it still blinks, unless somebody presses Silence
        public bool IsNew => NewFor > 0f;
    }

    private const float QuietTime = 30f;   // seconds. One that comes back sooner isn't news.

    private readonly Reactor reactor;
    private readonly float alarmTime;

    public List<Tile> Tiles { get; } = new();
    public bool IsLoud { get; private set; }   // something new and dangerous

    public ReactorAlarms(Reactor reactor, ReactorSafetySettings limits)
    {
        alarmTime = limits.AlarmTime;
        this.reactor = reactor;
        ReactorCore core = reactor.Core;
        ReactorWater water = reactor.Water;
        ReactorFuel fuel = reactor.Fuel;
        bool MakesPower() => core.Power > 0.05f;
        bool GrowsWithin(float seconds) => core.Power > 0.002f && core.Period > 0f && core.Period < seconds;

        Add("POWER HIGH", "Power is too high", () => core.Power > limits.HighPower, () => core.Power > limits.MostPower);
        Add("PERIOD SHORT", "Power grows too fast", () => GrowsWithin(limits.ShortPeriod), () => GrowsWithin(limits.ShortestPeriod));
        Add("FUEL HOT", "Fuel is too hot", () => core.HottestFuel > limits.HotFuel, () => core.HottestFuel > limits.HottestFuel);
        Add("WATER HOT", "Water is too hot", () => water.Temperature > limits.HotWater, () => water.Temperature > limits.HottestWater);
        Add("PRESSURE HIGH", "Pressure is too high", () => water.Pressure > limits.HighPressure, () => water.Pressure > limits.HighestPressure);
        Add("PRESSURE LOW", "Pressure is too low", () => MakesPower() && water.Pressure < limits.LowPressure,
            () => MakesPower() && water.Pressure < limits.LowestPressure);
        Add("LEVEL LOW", "Too little water in the reactor", () => water.Level < limits.LowLevel, () => water.Level < limits.LowestLevel);
        Add("LEVEL HIGH", "Too much water in the reactor", () => water.Level > limits.HighLevel);
        Add("FLOW LOW", "Pumps too slow for this power", () => core.Power > 0.25f && reactor.Flow < core.Power * 0.6f,
            () => core.Power > 0.25f && reactor.Flow < limits.LeastFlow);
        Add("PUMP FAULT", "A pump has trouble", () => Array.Exists(reactor.Pumps, pump => !pump.IsHealthy || pump.Heat > 0.6f));
        Add("NO COOLANT", "No fresh coolant takes the heat away", () => reactor.IsHeatStuck);
        Add("RODS UNEVEN", "Rod banks are too far apart", () => MakesPower() && reactor.Rods.HotSpot > 1f);
        Add("XENON HIGH", "Xenon slows the reactor down", () => core.Xenon > limits.HighXenon);
        Add("FUEL LOW", "Fuel is running out", () => core.Power > 0.02f && fuel.Filled < limits.LowFuel);
        Add("NO POWER", "The building has no power", () => !reactor.HasPower, () => !reactor.HasPower);
        Add("CORE DAMAGE", "The core is damaged", () => reactor.Damage > 0.005f);
        Tiles[2].Level = Tiles[6].Level = Tiles[14].Level = Tiles[15].Level = ReactorAlertLevel.Danger;
    }

    private void Add(string name, string text, Func<bool> isWrong, Func<bool> mustStop = null) =>
        Tiles.Add(new Tile { Number = $"A{Tiles.Count + 1}", Name = name, Text = text, Level = ReactorAlertLevel.Warning, IsWrong = isWrong, MustStop = mustStop });

    public void Tick(float deltaTime)
    {
        foreach (Tile tile in Tiles)
        {
            bool isWrong = tile.IsWrong();
            bool isRepeated = reactor.Time - tile.LastOn < QuietTime;
            if (isWrong) tile.LastOn = reactor.Time;
            if (isWrong && !tile.IsOn && !isRepeated)
            {
                tile.NewFor = alarmTime;
                IsLoud = true;
                reactor.Note($"{tile.Number} {tile.Text}", tile.Level);
            }
            else tile.NewFor = isWrong ? tile.NewFor - deltaTime : 0f;
            tile.IsOn = isWrong;
        }
        if (IsLoud && !Tiles.Exists(tile => tile.IsNew)) IsLoud = false;
    }

    // Why the reactor has to stop, or null
    public string FindStopReason()
    {
        foreach (Tile tile in Tiles)
            if (tile.MustStop != null && tile.MustStop()) return $"{tile.Number} {tile.Text}";
        return null;
    }

    public void Silence()
    {
        foreach (Tile tile in Tiles) tile.NewFor = 0f;
        IsLoud = false;
    }

    public bool IsOn(string name) => Tiles.Exists(tile => tile.IsOn && tile.Name == name);
    public bool HasAny => Tiles.Exists(tile => tile.IsOn);
}
