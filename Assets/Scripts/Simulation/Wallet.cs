// The money of the player. Depots put it in, nothing costs anything yet.
public class Wallet
{
    public long Money { get; private set; }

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
}
