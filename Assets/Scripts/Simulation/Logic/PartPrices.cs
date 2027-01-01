using System.Collections.Generic;

// What every part costs when it goes on a circuit board or a control panel, in dollars, and how much room it takes there.
// All in one list, so they are easy to compare. On a board a gate is about a third of the price of the building, so
// what is drawn close together is cheaper than what stands in the factory. Those prices are on the definitions.
public static class PartPrices
{
    private static readonly Dictionary<string, int> prices = new()
    {
        // Logic
        ["Not"] = 800, ["And"] = 1500, ["Or"] = 1500, ["Nand"] = 1500, ["Nor"] = 1500, ["Xor"] = 2500, ["Xnor"] = 2500, ["Relay"] = 1500,
        // Memory
        ["Toggle"] = 3500, ["Memory"] = 4000, ["Counter"] = 7000, ["Storage"] = 120000,
        // Time
        ["Delay"] = 5000, ["Timer"] = 4000, ["Pulse"] = 3000, ["Clock"] = 4000,
        // Numbers
        ["Number"] = 500, ["Compare"] = 5000, ["Keeper"] = 5000, ["Math"] = 12000, ["Random"] = 5000, ["Select"] = 9000,
        // Bus
        ["Joiner"] = 6000, ["Splitter"] = 6000, ["Adder"] = 10000, ["Decoder"] = 8000, ["Encoder"] = 8000, ["Digits"] = 7000,
        // Buttons and displays
        ["Button"] = 700, ["Switch"] = 700, ["Lamp"] = 700, ["ColorLamp"] = 2000, ["Display"] = 4000, ["TextDisplay"] = 9000,

        // On a control panel
        ["PanelButton"] = 1000, ["PanelToggle"] = 1000, ["PanelKey"] = 2000, ["PanelEmergency"] = 2500, ["PanelSelector"] = 3000,
        ["PanelLever"] = 4000, ["PanelSlider"] = 3000, ["PanelKnob"] = 3000, ["PanelNumber"] = 6000, ["PanelCover"] = 500,
        ["PanelLamp"] = 1000, ["PanelGauge"] = 4000, ["PanelBar"] = 3000, ["PanelDigits"] = 5000, ["PanelText"] = 9000,
        ["PanelGraph"] = 12000, ["PanelLabel"] = 100
    };

    // 256 numbers are a lot more than one gate. Everything that isn't here takes the room of one.
    private static readonly Dictionary<string, int> rooms = new() { ["Storage"] = 16 };

    public static int GetPrice(string type) => prices.GetValueOrDefault(type);
    public static int GetRoom(string type) => rooms.GetValueOrDefault(type, 1);
}
