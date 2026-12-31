using UnityEngine;
using UnityEngine.UIElements;
using static HUDTexts;

// How much money the player has, and for a moment what the last delivery earned.
public class MoneySign
{
    private readonly Label money, earned;

    private long shownMoney = -1;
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
        if (wallet.Money != shownMoney)
        {
            shownMoney = wallet.Money;
            money.text = Money(shownMoney);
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
        earned.text = $"+{Money(total)}  {from}";
    }
}
