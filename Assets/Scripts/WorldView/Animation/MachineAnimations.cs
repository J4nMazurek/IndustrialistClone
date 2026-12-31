using System.Collections.Generic;
using UnityEngine;

// Moves the models of all machines. Sits on "Machine animations" in the Hierarchy.
// Which clips a machine has (on its BuildDefinition) decides how it moves, see Create.
public class MachineAnimations : MonoBehaviour
{
    [SerializeField] private WorldController worldController;
    [SerializeField] private AnimationSettings settings = new();

    private readonly Dictionary<int, BuildAnimator> animators = new();   // by instance ID
    private readonly DarkMaterials darkMaterials = new();

    // Returns null for a building that has nothing to move, like the storage and depots
    public BuildAnimator Add(Build build, GameObject model)
    {
        BuildAnimator animator = Create(build, model);
        if (animator != null) animators.Add(build.InstanceID, animator);
        return animator;
    }

    public void Remove(int instanceID)
    {
        if (animators.Remove(instanceID, out BuildAnimator animator)) animator.Destroy();
    }

    private BuildAnimator Create(Build build, GameObject model)
    {
        if (build.Fixture != null) return new FixtureAnimator(build, model, settings);

        BuildClips clips = build.Definition.Clips;
        if (clips.CanRun) return new RunningAnimator(build, new ClipPlayer(model), settings);
        if (clips.Day != null) return new SolarAnimator(build, new ClipPlayer(model), settings);
        if (clips.Level != null && IsBattery(build)) return new BatteryAnimator(build, new ClipPlayer(model), settings);
        if (clips.Cycle == null) return null;

        // Only these don't switch their own lamps in the clips
        if (build.Definition.Recipes.Length > 0)
            return new JobAnimator(build, new ClipPlayer(model), settings, new BuildGlow(model, darkMaterials));
        if (build.IsGenerator)
            return new CrankAnimator(build, new ClipPlayer(model), settings, new BuildGlow(model, darkMaterials));
        return null;
    }

    private static bool IsBattery(Build build) => build.Definition.Power.Role == PowerRole.Battery;

    private void Update()
    {
        Weather weather = worldController.World.Weather;
        foreach (BuildAnimator animator in animators.Values) animator.Update(Time.deltaTime, weather);
    }

    private void OnDestroy()
    {
        foreach (BuildAnimator animator in animators.Values) animator.Destroy();
        darkMaterials.Destroy();
    }
}
