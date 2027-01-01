using System;

// The money of the player. Depots put it in and building takes it out.
public class Wallet
{
    public long Money { get; private set; }
    public bool IsFree { get; set; }   // Sandbox mode, see World.IsSandbox. Factories are saved with this name.

    // For waste that was on its way when the player spent the money for it. The next earnings pay it, and until then no
    // depot takes more. So nobody gets rid of waste for free, and money never goes below 0.
    public long Debt { get; private set; }

    // For the sign that says what a delivery earned
    public int DeliveryCount { get; private set; }
    public long Earned { get; private set; }     // with all deliveries together
    public Build LastDepot { get; private set; }

    public Wallet(long startMoney) => Money = startMoney;

    // Less than 0 is for a load of waste, which costs money
    public void Earn(long money, Build depot)
    {
        long left = Money - Debt + money;
        Money = Math.Max(0, left);
        Debt = Math.Max(0, -left);
        Earned += money;
        LastDepot = depot;
        DeliveryCount++;
    }

    public bool CanPay(long cost) => IsFree || cost <= Money;

    // Less than 0 = the player gets something back. That doesn't go to the debt, so selling a building always helps.
    public void Pay(long cost) => Money = Math.Max(0, Money - cost);

    public void ForgetDebt() => Debt = 0;
}
