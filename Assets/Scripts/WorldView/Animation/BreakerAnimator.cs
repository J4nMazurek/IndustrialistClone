using System.Collections.Generic;
using UnityEngine;

// For the Power Control: every output has a breaker (..._Breaker1) with an arm that lies on the bar and a flag
// (..._Flag1) that is green. When the player sets the limit to 0 the arm goes up and the flag turns red, as in the model.
// It does without the clips of the model, because in those all four move together.
public class BreakerAnimator : BuildAnimator
{
    private readonly struct Part
    {
        public readonly Transform Model;
        public readonly Quaternion Rest;
        public readonly int Output;
        public readonly bool IsFlag;

        public Part(Transform model, int output, bool isFlag)
        {
            Model = model;
            Rest = model.localRotation;
            Output = output;
            IsFlag = isFlag;
        }
    }

    private readonly PowerControlTask task;
    private readonly List<Part> parts = new();
    private readonly float[] shut;   // 0 to 1 for each output
    private readonly Transform greenLamp, redLamp;   // one of them is shrunk to nothing
    private readonly Vector3 lampSize;

    public BreakerAnimator(Build build, PowerControlTask task, GameObject model, AnimationSettings settings) : base(build, null, settings)
    {
        this.task = task;
        shut = new float[task.OutputCount];
        for (int i = 0; i < shut.Length; i++)
            foreach (Transform part in model.GetComponentsInChildren<Transform>())
            {
                if (part.name.EndsWith($"_Breaker{i + 1}")) parts.Add(new Part(part, i, false));
                if (part.name.EndsWith($"_Flag{i + 1}")) parts.Add(new Part(part, i, true));
            }
        greenLamp = Find(model, "LampGreen1");
        redLamp = Find(model, "LampRed1");
        if (greenLamp != null && redLamp != null) lampSize = Vector3.Max(greenLamp.localScale, redLamp.localScale);
    }

    private static Transform Find(GameObject model, string name) =>
        System.Array.Find(model.GetComponentsInChildren<Transform>(), part => part.name == name);

    protected override void Move(float deltaTime, Weather weather)
    {
        for (int i = 0; i < shut.Length; i++)
            shut[i] = Mathf.MoveTowards(shut[i], task.IsOpen(i) ? 1f : 0f, deltaTime / settings.BreakerTime);
        foreach (Part part in parts)
        {
            float degrees = part.IsFlag ? 180f * shut[part.Output] : settings.BreakerTurn * shut[part.Output];
            part.Model.localRotation = part.Rest * Quaternion.Euler(degrees, 0f, 0f);
        }
        if (greenLamp == null || redLamp == null) return;

        bool hasPower = build.PowerNodes[0].Arrives > 0f;
        greenLamp.localScale = hasPower ? lampSize : Vector3.zero;
        redLamp.localScale = hasPower ? Vector3.zero : lampSize;
    }
}
