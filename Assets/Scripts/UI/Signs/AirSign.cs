using UnityEngine;
using UnityEngine.UIElements;
using static HUDTexts;

// How dirty the air is, where that is going, and what it does to the prices. Hidden while nothing pollutes.
public class AirSign
{
    private const float Steady = 1f;   // %, less than this isn't worth an arrow

    private readonly VisualElement root;
    private readonly Label pollution, prices;
    private (int pollution, int target, int prices)? shown;

    public AirSign(VisualElement root)
    {
        this.root = root.Q("air-sign");
        pollution = root.Q<Label>("air-pollution");
        prices = root.Q<Label>("air-prices");
    }

    // Every frame
    public void Show(Air air, bool isHidden)
    {
        int now = Mathf.RoundToInt(air.Pollution), target = Mathf.RoundToInt(air.Target);
        int change = Mathf.RoundToInt((air.PriceFactor - 1f) * 100f);
        root.EnableInClassList("shown", !isHidden && (now != 0 || target != 0));
        if (shown == (now, target, change)) return;
        shown = (now, target, change);

        bool isSteady = Mathf.Abs(air.Target - air.Pollution) < Steady;
        pollution.text = isSteady ? $"Pollution {now}%" : $"Pollution {now}%, going to {target}%";
        prices.text = change == 0 ? "" : $"Prices {Change(change)}";
        root.EnableInClassList("lower", change < 0);
    }
}
