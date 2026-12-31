using UnityEngine;

// Links the hot cell to the recipe of its building. The recipe never waits for it: the cell sorts by itself, and what
// a player sorts gives a bit extra.
public class HotCellTask : BuildTask
{
    private readonly HotCellSettings settings;
    private readonly HotCellAutomatic automatic;
    private float leftAlone;
    private int owed;   // extra products that didn't fit in the output yet

    public HotCell Cell { get; }
    public HotCellSettings Settings => settings;
    public GameObject Prefab => Build.Definition.Prefab;
    public World Place => World;
    public Build Owner => Build;
    public override Alarms Alarms { get; }
    public int SortedByHand { get; private set; }

    private bool IsRunning => Build.GetStatus(out _) == BuildStatus.Working;
    private bool IsHeld => Cell.Arms[0].IsHeld || Cell.Arms[1].IsHeld;

    public HotCellTask(Build build, HotCellSettings settings) : base(build)
    {
        this.settings = settings;
        Cell = new HotCell(settings);
        Cell.PieceSorted += piece =>
        {
            if (!piece.IsByHand) return;
            SortedByHand++;
            owed += settings.Bonus;
        };
        automatic = new HotCellAutomatic(Cell);
        leftAlone = settings.WaitTime;

        Alarms = new Alarms(20f, _ => { });
        Alarms.Add("CELL PRESSURE", $"Above {settings.HighPressure:0} Pa in the cell", () => Cell.Pressure > settings.HighPressure);
        Alarms.Add("GALLERY DOSE", $"More than {settings.HighGalleryDose:0} µSv/h in the gallery", () => Cell.GalleryDose > settings.HighGalleryDose);
        Alarms.Add("PIECE DROPPED", "A piece lies on the floor of the cell", () => Cell.HasDropped);
        Alarms.Add("WRONG SLOT", "A piece is in the slot of another colour", () => Cell.HasWrong);
    }

    // An arm was moved, by a hand or by logic
    public void Touch(CellArm arm)
    {
        leftAlone = 0f;
        automatic.Stop();
        arm.IsByHand = true;
    }

    public void Hold(CellArm arm, bool isHeld)
    {
        Touch(arm);
        arm.IsHeld = isHeld;
        if (!isHeld)
        {
            arm.Wanted = Vector3.zero;   // back to its place, with what it holds
            return;
        }
        arm.Wanted = arm.Hand - arm.Rest;
        foreach (CellArm other in Cell.Arms)
            if (other != arm) other.GoAside();
    }

    public string TrayLock => !IsRunning ? "Nothing comes in to sort" : Cell.TrayLock;

    public override void Tick(float deltaTime)
    {
        leftAlone = IsHeld ? 0f : leftAlone + deltaTime;
        if (leftAlone >= settings.WaitTime)
        {
            if (IsRunning) automatic.Tick(deltaTime);
            else automatic.GoHome();
        }
        Cell.Tick(deltaTime);
        Alarms.Tick(deltaTime);
        GiveExtra();
    }

    private void GiveExtra()
    {
        if (owed == 0 || Build.ActiveRecipe == null) return;
        ResourceDefinition product = Build.ActiveRecipe.Outputs[0].Resource;
        NodeState output = Build.GetOutput(0);
        int more = Mathf.Min(owed, Build.GetOutputCapacity(0) - output.Amount);
        if (more <= 0) return;
        output.Add(product, more, product.Temperature);
        owed -= more;
    }

    public override void AddTo(ControlBoard board) => HotCellBoard.AddTo(board, this);

    public override string StateText => IsHeld && IsRunning ? "Somebody sorts the pieces by hand" : null;
}
