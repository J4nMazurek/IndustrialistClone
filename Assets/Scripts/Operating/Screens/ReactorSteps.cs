using UnityEngine;

// The six steps to start the reactor by hand. The board shows them, and the big screen says which one is next.
public static class ReactorSteps
{
    public readonly struct Step
    {
        public readonly string Title, Text;
        public readonly bool IsDone;

        public Step(string title, string text, bool isDone)
        {
            Title = title;
            Text = text;
            IsDone = isDone;
        }
    }

    // How far it is counts, not what was pressed. So a step can also be undone again.
    public static Step[] Get(ReactorTask task)
    {
        Reactor reactor = task.Reactor;
        ReactorCore core = reactor.Core;
        bool isRunning = core.Power > 0.1f && !reactor.IsStopped;
        bool hasStarted = core.Power > 0.01f && !reactor.IsStopped;
        return new[]
        {
            new Step("Power and fuel", $"{GetStartPower(task)} and fuel rods in the core", task.HasPower && reactor.Fuel.CanStart),
            new Step("Pumps", "Switch on all four, sliders to 80%", reactor.Flow > 0.45f),
            new Step("Heaters", $"Switch on. Wait for {reactor.Settings.Water.GivesHeatFrom - 15f:0}°C and {reactor.Settings.Water.NormalPressure - 1.5f:0} MPa",
                reactor.Water.IsWarm),
            new Step("Reset", "Press reset if there was a stop", !reactor.IsStopped),
            new Step("Rods out", "To 50%, then 1% at a time. Keep the period above 20 s", hasStarted),
            new Step("Raise the power", "Slowly to what you want. Level and pressure stay green", isRunning)
        };
    }

    // Its own turbines can't help yet, so a battery that is too small runs dry halfway
    public static string GetStartPower(ReactorTask task) =>
        $"{HUDTexts.Power(task.NeedsKilowatts)} from outside for about {task.Reactor.Settings.StartMinutes:0} minutes";

    // For the big screen, when somebody is in control
    public static string GetAdvice(ReactorTask task)
    {
        Reactor reactor = task.Reactor;
        if (reactor.IsBroken) return reactor.CanRepair ? "Repair the core at the pool" : "Wait until the core is cold, then repair it at the pool";
        if (reactor.Rods.AreHeld) return "Power grows fast. The rods wait until it slows down";
        if (reactor.Core.Power > 0.1f && !reactor.IsStopped) return GetRunningAdvice(reactor);
        Step[] steps = Get(task);
        for (int i = 0; i < steps.Length; i++)
            if (!steps[i].IsDone) return $"Step {i + 1}: {steps[i].Text}";
        return "";
    }

    private static string GetRunningAdvice(Reactor reactor)
    {
        ReactorCore core = reactor.Core;
        ReactorWater water = reactor.Water;
        ReactorSafetySettings limits = reactor.Settings.Safety;
        if (core.Period > 0f && core.Period < 20f) return "Too fast. Rods in a little";
        if (reactor.IsHeatStuck) return "No coolant takes the heat. Rods in";
        if (reactor.Flow < core.Power * 0.75f) return "More pump speed, or less power";
        if (water.Pressure > limits.HighPressure - 0.3f) return "Pressure rises. Use the spray";
        if (water.Pressure < limits.LowPressure) return "Pressure drops. Heaters on, spray off";
        if (water.Level < 0.93f) return "Open the feed valve a little";
        if (water.Level > 1.05f) return "Close the feed valve";
        if (reactor.Fuel.Filled < limits.LowFuel) return "Bring fuel rods";
        return Mathf.Abs(core.Period) < 200f ? "Power is changing" : "Steady";
    }
}
