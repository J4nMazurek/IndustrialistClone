using UnityEngine;
using UnityEngine.UIElements;
using static HUDTexts;

// How much money the player has, and for a moment what the last delivery earned. Or cost, if it was waste.
public class MoneySign
{
    private readonly Label money, earned;

    private (long money, long debt)? shown;
    private int seenDeliveries;
    private long seenEarned;
    private long total;         // of the deliveries on the sign
    private int deliveries;
    private float addUntil;     // in Time.time, later ones start a new total
    private float hideTime;     // in Time.time
    private bool isStarted;     // the HUD can be loaded again halfway a game

    public MoneySign(VisualElement root)
    {
        money = root.Q<Label>("money");
        earned = root.Q<Label>("money-earned");
    }

    // Every frame. Deliveries within the same moment are added up, so a busy factory doesn't make it flicker.
    public void Show(Wallet wallet, float seconds)
    {
        if (shown != (wallet.Money, wallet.Debt))
        {
            shown = (wallet.Money, wallet.Debt);
            money.text = Money(wallet.Money) + (wallet.Debt > 0 ? $", owes {Money(wallet.Debt)} for waste" : "");
        }

        if (isStarted && wallet.DeliveryCount != seenDeliveries) AddDeliveries(wallet, seconds);
        isStarted = true;
        seenDeliveries = wallet.DeliveryCount;
        seenEarned = wallet.Earned;
        earned.EnableInClassList("shown", Time.time < hideTime);
    }

    private void AddDeliveries(Wallet wallet, float seconds)
    {
        if (Time.time >= addUntil)
        {
            total = 0;
            deliveries = 0;
            addUntil = Time.time + seconds;
        }
        hideTime = Time.time + seconds;
        total += wallet.Earned - seenEarned;
        deliveries += wallet.DeliveryCount - seenDeliveries;
        // Money doesn't always come from a depot, for instance with the key for testing
        string from = deliveries > 1 ? deliveries + " deliveries" : wallet.LastDepot?.Definition.Title;
        earned.text = $"{(total < 0 ? "" : "+")}{Money(total)}  {from}";
        earned.EnableInClassList("costs", total < 0);
    }
}
