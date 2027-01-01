using System;

// The sections of the build menu in the order they are shown, with their names.
// The enum can't have this order, because its numbers are saved.
public static class MenuSections
{
    private static readonly (BuildSection Section, string Name)[] all =
    {
        (BuildSection.Tier1, "Tier 1"),
        (BuildSection.Tier2, "Tier 2"),
        (BuildSection.Tier3, "Tier 3"),
        (BuildSection.SunAndWind, "Sun, wind and hands"),
        (BuildSection.Engines, "Engines"),
        (BuildSection.Steam, "Steam and heat"),
        (BuildSection.Batteries, "Batteries"),
        (BuildSection.Metal, "Metal"),
        (BuildSection.Goods, "Goods"),
        (BuildSection.Oil, "Oil"),
        (BuildSection.Chemistry, "Chemistry"),
        (BuildSection.Products, "Products"),
        (BuildSection.Air, "Clean air"),
        (BuildSection.Nuclear, "Nuclear"),
        (BuildSection.Storage, "Storage"),
        (BuildSection.PowerLines, "Power lines"),
        (BuildSection.Depots, "Depots"),
        (BuildSection.Junctions, "Junctions"),
        (BuildSection.Fixtures, "Fixtures"),
        (BuildSection.Control, "Control"),
        (BuildSection.Gates, "Gates"),
        (BuildSection.Boards, "Circuit boards"),
        (BuildSection.Panels, "Control panels"),
        (BuildSection.Buttons, "Buttons, lamps and displays"),
        (BuildSection.Sensors, "Sensors, meters and breakers"),
        (BuildSection.Memory, "Memory"),
        (BuildSection.Time, "Time"),
        (BuildSection.Numbers, "Numbers"),
        (BuildSection.Bus, "Bus of 8 bits"),
        (BuildSection.Sandbox, "Sandbox")
    };

    public static int GetOrder(BuildSection section) => Array.FindIndex(all, entry => entry.Section == section);

    public static string GetName(BuildSection section) => all[GetOrder(section)].Name;
}
