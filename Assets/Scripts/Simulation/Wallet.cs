using System;

// The money of the player. Depots put it in and building takes it out.
public class Wallet
{
    public long Money { get; private set; }
    public bool IsFree { get; set; }   // building costs nothing in this factory, the player chooses that in the pause menu

    // For the sign that says what a delivery earned
    public int DeliveryCount { get; private set; }
    public long Earned { get; private set; }     // with all deliveries together
    public Build LastDepot { get; private set; }

    public Wallet(long startMoney) => Money = startMoney;

    public void Earn(long money, Build depot)
    {
        Money += money;
        Earned += money;
        LastDepot = depot;
        DeliveryCount++;
    }

    public bool CanPay(long cost) => IsFree || cost <= Money;

    // Less than 0 = the player gets something back
    public void Pay(long cost) => Money = Math.Max(0, Money - cost);
}
