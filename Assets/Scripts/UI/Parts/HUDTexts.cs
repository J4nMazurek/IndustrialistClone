using System;
using System.Globalization;
using UnityEngine;

// Turns numbers and definitions into the texts of the HUD: "1.5 MW", "60 °C", "uses 40 kW".
public static class HUDTexts
{
    public static string Number(float value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    public static string Count(long amount) => amount.ToString("N0", CultureInfo.InvariantCulture);   // 12,500

    public static string Money(long amount) => (amount < 0 ? "-$" : "$") + Count(Math.Abs(amount));

    // "$950", "$12.5K", "$3.2M", for where there is little room
    public static string ShortMoney(long amount) => Math.Abs(amount) switch
    {
        >= 999_950_000 => Short(amount, 1e9, "B"),
        >= 999_950 => Short(amount, 1e6, "M"),
        >= 10_000 => Short(amount, 1e3, "K"),
        _ => Money(amount)
    };

    private static string Short(long amount, double unit, string letter) =>
        (amount < 0 ? "-$" : "$") + (Math.Abs(amount) / unit).ToString("0.##", CultureInfo.InvariantCulture) + letter;

    public static string Price(float price) =>
        (price < 0f ? "-$" : "$") + Mathf.Abs(price).ToString(Mathf.Abs(price) >= 100f ? "N0" : "0.##", CultureInfo.InvariantCulture);

    // What a depot asks for one of it. Null for what isn't waste.
    public static string WastePrice(ResourceDefinition resource) => resource.IsWaste ? Price(-resource.Price) + " each" : null;

    public static string Rate(float perSecond) =>
        perSecond.ToString(perSecond >= 100f ? "0" : "G3", CultureInfo.InvariantCulture) + "/s";

    public static string Degrees(float temperature) =>
        temperature.ToString("0", CultureInfo.InvariantCulture) + " °C";

    public static string Power(float kilowatts) => Scale(kilowatts, "kW", "MW", "GW");
    public static string Energy(float kilojoules) => Scale(kilojoules, "kJ", "MJ", "GJ");

    private static string Scale(float value, string small, string big, string huge)
    {
        if (Mathf.Abs(value) >= 999950f) return Number(value / 1000000f) + " " + huge;
        if (Mathf.Abs(value) >= 999.5f)   // less than that isn't rounded to 1000
            return Number(value / 1000f) + " " + big;
        return value.ToString("0", CultureInfo.InvariantCulture) + " " + small;
    }

    // "+4.5%" or "-30%"
    public static string Change(float percent) => (percent > 0f ? "+" : "") + Number(Mathf.Round(percent * 10f) / 10f) + "%";

    public static string DescribePollution(BuildDefinition building) => building.Pollution == 0f ? null
        : building.Pollution > 0f ? $"{Change(building.Pollution)} pollution" : $"{Change(building.Pollution)} pollution, cleans the air";

    // What a building does with power in one line. Null if it does nothing with it.
    public static string DescribePower(PowerDefinition power) => power.Role switch
    {
        PowerRole.Consumer when power.Kilowatts > 0f => $"uses {Power(power.Kilowatts)}",
        PowerRole.Generator when power.Source is PowerSource.Sun or PowerSource.Wind =>
            $"makes up to {Power(power.Kilowatts)}",
        PowerRole.Generator when power.Source == PowerSource.Nothing => "makes endless power",
        PowerRole.Generator => $"makes {Power(power.Kilowatts)}",
        PowerRole.Battery => $"stores {Energy(power.Stores)}, up to {Power(power.Kilowatts)}",
        PowerRole.Pole when power.HasWays => $"splits up to {Power(power.Kilowatts)} over {power.NodeCount - 1} lines",
        PowerRole.Pole => $"carries {DescribeNodes(power)}, reaches {power.Reach:0} m" + DescribeHighVoltage(power),
        _ => null
    };

    private static string DescribeNodes(PowerDefinition pole) =>
        pole.NodeCount == 1 ? Power(pole.Kilowatts) : $"{pole.NodeCount} × {Power(pole.Kilowatts)}";

    private static string DescribeHighVoltage(PowerDefinition pole)
    {
        if (!pole.HasHigh) return "";
        return pole.HasNormal ? ", joins high voltage to the rest" : ", needs a Substation";
    }

    // What the wires of a pole can go to
    public static string DescribeWires(PowerDefinition pole)
    {
        if (pole.HasHigh)
            return pole.HasNormal ? "Joins high voltage to the rest" : "Only connects to high voltage";
        return pole.NodeCount == 1 ? "Connects to every color" : "Colors only connect to the same color";
    }

    public static string GetName(NodeColor color) => color switch
    {
        NodeColor.Red => "red",
        NodeColor.Blue => "blue",
        NodeColor.White => "white",
        _ => "any color"
    };

    // Its color, or what it is for in a building with a way in and ways out
    public static string GetName(PowerNode node)
    {
        if (node.CanPassOn) return GetName(node.Color);
        return node.CanTake ? "the way in" : $"output {node.Index}";
    }

    public static bool Matches(string name, string query) =>
        name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
}
