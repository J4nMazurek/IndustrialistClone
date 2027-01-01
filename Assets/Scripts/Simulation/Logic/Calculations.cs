using System;

// Everything the Math gate can work out. The setting is saved as the place in this list, so new ones go at the end.
// The list on screen shows them by their group.
public static class Calculations
{
    [Serializable]   // like GateType, so it is never saved along with a gate
    public class Calculation
    {
        public string Group, Name;
        public string Symbol;      // short, for on the gate itself
        public bool UsesB;
        public Func<double, double, double> Work;
    }

    private const double Biggest = 1e12;
    private const int TurnDecimals = 6;   // or the sine of 180 degrees isn't quite 0, and a wire with that lights up

    private const string Two = "With A and B", One = "Only with A", Which = "Which of the two", Rounding = "Rounding",
        Percent = "Percent", Limits = "Keep within limits", Logarithms = "Logarithms", Angles = "Angles in degrees";

    private static readonly string[] groupOrder = { Two, Which, Percent, One, Rounding, Limits, Logarithms, Angles };

    public static readonly Calculation[] All =
    {
        WithB(Two, "A + B", "A + B", (a, b) => a + b),
        WithB(Two, "A − B", "A − B", (a, b) => a - b),
        WithB(Two, "A × B", "A × B", (a, b) => a * b),
        WithB(Two, "A ÷ B", "A ÷ B", (a, b) => b == 0 ? 0 : a / b),
        WithB(Two, "Rest of A ÷ B", "Rest A ÷ B", (a, b) => b == 0 ? 0 : a - b * Math.Floor(a / b)),
        WithB(Which, "The smallest", "Smallest", Math.Min),
        WithB(Which, "The biggest", "Biggest", Math.Max),
        WithB(Which, "How far apart", "|A − B|", (a, b) => Math.Abs(a - b)),
        OnlyA(Rounding, "A rounded", "Round A", Math.Round),

        WithB(Two, "A ÷ B without the rest", "Whole A ÷ B", (a, b) => b == 0 ? 0 : Math.Floor(a / b)),
        WithB(Two, "A to the power of B", "A ^ B", Math.Pow),
        WithB(Two, "B-th root of A", "B root A", (a, b) => b == 0 ? 0 : Math.Pow(a, 1 / b)),
        WithB(Which, "The average", "Average", (a, b) => (a + b) / 2),
        WithB(Percent, "A percent of B", "A% of B", (a, b) => a / 100 * b),
        WithB(Percent, "How many percent A is of B", "A in % of B", (a, b) => b == 0 ? 0 : a / b * 100),
        WithB(Percent, "A with B percent added", "A + B%", (a, b) => a * (1 + b / 100)),

        OnlyA(One, "Minus A", "−A", a => -a),
        OnlyA(One, "A without its minus", "|A|", Math.Abs),
        OnlyA(One, "Sign of A: −1, 0 or 1", "Sign A", a => Math.Sign(a)),
        OnlyA(One, "A squared", "A²", a => a * a),
        OnlyA(One, "Square root of A", "Root A", Math.Sqrt),
        OnlyA(One, "1 ÷ A", "1 ÷ A", a => a == 0 ? 0 : 1 / a),

        OnlyA(Rounding, "A rounded down", "Down A", Math.Floor),
        OnlyA(Rounding, "A rounded up", "Up A", Math.Ceiling),
        WithB(Rounding, "A rounded to steps of B", "Steps of B", (a, b) => b == 0 ? a : Math.Round(a / b) * b),

        WithB(Limits, "A, from 0 to B", "A in 0 to B", (a, b) => Math.Clamp(a, Math.Min(0, b), Math.Max(0, b))),
        WithB(Limits, "A, from −B to B", "A in ±B", (a, b) => Math.Clamp(a, -Math.Abs(b), Math.Abs(b))),

        OnlyA(Logarithms, "Logarithm of A, base 10", "Log A", Math.Log10),
        OnlyA(Logarithms, "Natural logarithm of A", "Ln A", a => Math.Log(a)),
        WithB(Logarithms, "Logarithm of A, base B", "Log B of A", Math.Log),
        OnlyA(Logarithms, "e to the power of A", "e ^ A", Math.Exp),

        OnlyA(Angles, "Sine of A", "Sin A", a => Turn(Math.Sin(a * Math.PI / 180))),
        OnlyA(Angles, "Cosine of A", "Cos A", a => Turn(Math.Cos(a * Math.PI / 180))),
        OnlyA(Angles, "Tangent of A", "Tan A", a => Turn(Math.Cos(a * Math.PI / 180)) == 0 ? 0 : Turn(Math.Tan(a * Math.PI / 180))),
        OnlyA(Angles, "Angle with the sine A", "Asin A", a => Turn(Math.Asin(a) * 180 / Math.PI)),
        OnlyA(Angles, "Angle with the cosine A", "Acos A", a => Turn(Math.Acos(a) * 180 / Math.PI)),
        OnlyA(Angles, "Angle with the tangent A", "Atan A", a => Turn(Math.Atan(a) * 180 / Math.PI))
    };

    public static GateSetting CreateSetting(string name)
    {
        GateSetting setting = GateSetting.Choice(name, Array.ConvertAll(All, one => one.Name));
        setting.Groups = Array.ConvertAll(All, one => one.Group);
        setting.GroupOrder = groupOrder;
        return setting;
    }

    // What can't be worked out, like the root of a number below 0, gives 0
    public static float Get(int which, float a, float b)
    {
        double result = All[which].Work(a, b);
        return double.IsNaN(result) || double.IsInfinity(result) ? 0f : (float)Math.Clamp(result, -Biggest, Biggest);
    }

    private static double Turn(double value) => Math.Round(value, TurnDecimals);

    private static Calculation WithB(string group, string name, string symbol, Func<double, double, double> work) =>
        new() { Group = group, Name = name, Symbol = symbol, UsesB = true, Work = work };

    private static Calculation OnlyA(string group, string name, string symbol, Func<double, double> work) =>
        new() { Group = group, Name = name, Symbol = symbol, Work = (a, _) => work(a) };
}
