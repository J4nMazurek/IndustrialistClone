using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Parts of a machine that go back to where they started do so within one frame. Without this they would sometimes be
// seen halfway for a moment, because Unity blends between the two frames. Runs by itself when a model is imported.
public class StepJumps : AssetPostprocessor
{
    private const string Folder = "Assets/Prefabs/Models/Machines/";
    private const float FurthestInFrame = 0.5f;     // metres. Nothing on a machine really moves this fast.
    private const float MostGrowthInFrame = 0.5f;   // a part that appears or disappears

    public override uint GetVersion() => 1;

    private void OnPostprocessAnimation(GameObject root, AnimationClip clip)
    {
        if (!assetPath.StartsWith(Folder)) return;

        foreach (IGrouping<string, EditorCurveBinding> part in AnimationUtility.GetCurveBindings(clip).GroupBy(binding => binding.path))
        {
            Dictionary<EditorCurveBinding, AnimationCurve> curves =
                part.ToDictionary(binding => binding, binding => AnimationUtility.GetEditorCurve(clip, binding));
            HashSet<float> jumps = new();
            AddJumps(curves, "m_LocalPosition", FurthestInFrame, clip.frameRate, jumps);
            AddJumps(curves, "m_LocalScale", MostGrowthInFrame, clip.frameRate, jumps);
            if (jumps.Count == 0) continue;

            foreach (KeyValuePair<EditorCurveBinding, AnimationCurve> curve in curves)
                if (Step(curve.Value, jumps)) AnimationUtility.SetEditorCurve(clip, curve.Key, curve.Value);
        }
    }

    // The times of the last frame before each jump
    private static void AddJumps(Dictionary<EditorCurveBinding, AnimationCurve> curves, string property, float limit,
        float frameRate, HashSet<float> jumps)
    {
        AnimationCurve[] axes = curves.Where(curve => curve.Key.propertyName.StartsWith(property)).Select(curve => curve.Value).ToArray();
        float frame = 1f / frameRate;
        foreach (float time in axes.SelectMany(axis => axis.keys).Select(key => key.time).Distinct())
        {
            float distance = Mathf.Sqrt(axes.Sum(axis => Square(axis.Evaluate(time + frame) - axis.Evaluate(time))));
            if (distance > limit) jumps.Add(time);
        }
    }

    private static float Square(float value) => value * value;

    private static bool Step(AnimationCurve curve, HashSet<float> jumps)
    {
        bool isChanged = false;
        for (int i = 0; i < curve.length - 1; i++)
        {
            if (!jumps.Contains(curve[i].time)) continue;
            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Constant);
            isChanged = true;
        }
        return isChanged;
    }
}
