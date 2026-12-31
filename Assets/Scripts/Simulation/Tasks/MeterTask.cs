using UnityEngine;

// Counts the power that goes through its building, and remembers the last minutes for the paper
// of its recorder.
public class MeterTask : BuildTask
{
    private const float LeastRange = 100f;    // kW at the edge of the paper, so almost nothing also looks like that
    private const float PaperSpeed = 0.02f;   // of the wheels it runs over

    public double Total { get; private set; }     // kJ since the player last set it to 0
    public float Average { get; private set; }    // kW, over the last step of the graph
    public ValueGraph History { get; } = new();   // kW
    public float Range { get; private set; } = LeastRange;   // kW at the edge of the paper

    private readonly float step;   // seconds between two values of the graph
    private double counted;        // kJ since the last value
    private float time;

    public MeterTask(Build build, MeterTaskDefinition definition) : base(build) =>
        step = definition.GraphTime / ValueGraph.Length;

    public override void AddTo(ControlBoard board)
    {
        board.AddReading("Pen", () => 1f - Flow / Range);   // 0 kW is on the left, where the model has its end
        board.AddReading("Paper", () => PaperSpeed);
        board.AddReading("Roll", () => PaperSpeed);
    }

    public override string InteractText => "Set the counter to 0";

    public override BuildStatus Status => BuildStatus.Working;

    public override float Level => Flow / Build.Definition.Power.Kilowatts;   // for the pointers

    private float Flow => Build.PowerNodes[0].Leaves;

    public override void Tick(float deltaTime)
    {
        double passed = Flow * deltaTime;
        Total += passed;
        counted += passed;
        time += deltaTime;
        if (Flow > Range) FitRange();
        if (time < step) return;

        Average = (float)(counted / time);
        History.Add(Average);
        FitRange();
        counted = 0.0;
        time = 0f;
    }

    // 100 kW, 200 kW, 500 kW, 1 MW and so on, for the most that is on the paper
    private void FitRange()
    {
        float most = Flow;
        for (int i = 0; i < History.Count; i++) most = Mathf.Max(most, History.GetPast(i));

        float tens = LeastRange;
        while (tens * 10f < most) tens *= 10f;
        Range = most <= tens ? tens : most <= tens * 2f ? tens * 2f : most <= tens * 5f ? tens * 5f : tens * 10f;
    }

    public override void Interact() => Total = 0.0;
}
