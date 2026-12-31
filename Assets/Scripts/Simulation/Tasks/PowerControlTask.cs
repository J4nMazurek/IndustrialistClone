using System;
using UnityEngine;

// Shares the power that comes in over its outputs, each with a limit that the player sets. In order, the output that
// the player puts first gets all it can take, then output 1, 2 and so on. Otherwise they all get the same.
// Its first power node is the way in and the others are the outputs. The wires do the rest, like everywhere else.
public class PowerControlTask : BuildTask
{
    private const double Tiny = 0.000001;   // kJ, less counts as nothing

    public int OutputCount => Build.PowerNodes.Length - 1;
    public bool IsInOrder { get; set; } = true;
    public int First { get; set; }   // counts from 0

    private readonly float[] dials;    // 0 to 1, how far each is open
    private readonly double[] rooms;   // kJ, what each output can still take in this step

    public PowerControlTask(Build build) : base(build)
    {
        dials = new float[OutputCount];
        rooms = new double[OutputCount];
        for (int i = 0; i < OutputCount; i++) SetDial(i, 1f);
    }

    public override BuildStatus Status => BuildStatus.Working;

    public override void AddTo(ControlBoard board)
    {
        int last = OutputCount - 1;
        board.Add("First", new ControlBoard.Control   // up is output 1
        {
            Label = "Which output comes first",
            Get = () => 1f - (float)First / last,
            Set = value =>
            {
                First = Mathf.RoundToInt((1f - value) * last);
                IsInOrder = true;
            },
            GetText = () => IsInOrder ? $"Output {First + 1} gets power before the others" : "All outputs get the same",
            Step = 1f / last
        });
        for (int i = 0; i < OutputCount; i++)
        {
            int index = i;   // for the lambdas
            board.Add($"Output_{i + 1:00}", new ControlBoard.Control
            {
                Label = $"The most output {i + 1} gives",
                Get = () => dials[index], Set = value => SetDial(index, value),
                GetText = () => $"{HUDTexts.Power(GetOutput(index).Limit)}, now {HUDTexts.Power(GetOutput(index).Leaves)}"
            });
            board.AddReading($"Output_{i + 1:00}", () => GetUse(index));
        }
    }

    public bool IsOpen(int index) => GetOutput(index).Limit > 0f;

    // 0 to 1, how much an output gives of what it could: its limit, or all that comes in
    private float GetUse(int index)
    {
        float most = Mathf.Min(GetOutput(index).Limit, Build.PowerNodes[0].Arrives);
        return most > 0f ? GetOutput(index).Leaves / most : 0f;
    }

    public override string InteractText => IsInOrder ? "Share the power evenly" : $"Give power in order, output {First + 1} first";

    public override void Interact() => IsInOrder = !IsInOrder;

    public override object CopySettings() => (IsInOrder, First, (float[])dials.Clone());

    public override void PasteSettings(object settings)
    {
        (bool isInOrder, int first, float[] values) = ((bool, int, float[]))settings;
        IsInOrder = isInOrder;
        First = first;
        for (int i = 0; i < OutputCount; i++) SetDial(i, values[i]);
    }

    // The limits, because they also depend on what the building can carry
    public override void FinishLoading()
    {
        for (int i = 0; i < OutputCount; i++) SetDial(i, dials[i]);
    }

    public PowerNode GetOutput(int index) => Build.PowerNodes[index + 1];

    public float GetDial(int index) => dials[index];

    public void SetDial(int index, float value)
    {
        dials[index] = value;
        GetOutput(index).Limit = GetLimit(value);
    }

    // kW. The first half of a dial is for single machines, and only the end for whole factories.
    private float GetLimit(float dial)
    {
        float limit = Build.Definition.Power.Kilowatts * dial * dial * dial;
        if (limit <= 0f || dial >= 1f) return limit;
        float step = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(limit)) - 1f);
        return Mathf.Round(limit / step) * step;   // two digits are enough to read
    }

    public override void Tick(float deltaTime)
    {
        float hop = Mathf.Max(GameRules.Power.StepsPerHop * GameRules.Steps.Seconds, deltaTime);
        int open = 0;
        for (int i = 0; i < OutputCount; i++)
        {
            PowerNode output = GetOutput(i);
            rooms[i] = output.HasWireOut ? Math.Max(0.0, output.GetSupply(hop) - output.Stored) : 0.0;
            if (rooms[i] > Tiny) open++;
        }

        if (IsInOrder)
        {
            Give(First, double.MaxValue);
            for (int i = 0; i < OutputCount; i++) Give(i, double.MaxValue);   // the first one has no room left
        }
        else
            while (open > 0 && Build.PowerNodes[0].Stored > Tiny) open = ShareEvenly(open);
    }

    // Returns how many still have room. They can divide what the others didn't need.
    private int ShareEvenly(int open)
    {
        double share = Build.PowerNodes[0].Stored / open;
        int left = 0;
        for (int i = 0; i < OutputCount; i++)
        {
            if (rooms[i] <= Tiny) continue;
            Give(i, share);
            if (rooms[i] > Tiny) left++;
        }
        return left;
    }

    private void Give(int index, double most)
    {
        PowerNode input = Build.PowerNodes[0];
        double amount = Math.Min(most, Math.Min(rooms[index], input.Stored));
        if (amount <= 0.0) return;
        input.HandOver(GetOutput(index), amount);
        rooms[index] -= amount;
    }
}
