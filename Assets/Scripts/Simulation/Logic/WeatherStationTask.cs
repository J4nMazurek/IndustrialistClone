// Tells logic about the world: the time, the weather, the pollution and what depots pay.
public class WeatherStationTask : BuildTask
{
    public WeatherStationTask(Build build) : base(build) { }

    public override bool CanSwitchOff => false;
    public override bool TellsStatus => false;
    public override BuildStatus Status => BuildStatus.Working;

    public override void AddTo(ControlBoard board)
    {
        board.AddOnOff("Night", "It is night", () => World.Weather.Clock.IsNight);
        board.AddNumber("Hour", () => "Time", "h", 0f, 24f, () => World.Weather.Clock.Hour);
        board.AddPercent("Sun", () => "Sun", () => World.Weather.Sun);
        board.AddPercent("Wind", () => "Wind", () => World.Weather.Wind);
        board.AddPercent("Rain", () => "Rain", () => World.Weather.Rain);
        board.AddNumber("Pollution", () => "Pollution", "%", -100f, 200f, () => World.Air.Pollution);
        board.AddPercent("Prices", () => "What depots pay", () => World.Air.PriceFactor);
        board.AddNumber("Money", () => "Money", "$", 0f, 1000000f, () => World.Wallet.Money);
    }

    public override void Tick(float deltaTime) { }
}
