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

    // Returns null for a building that has nothing to move
    public BuildAnimator Add(Build build, GameObject model)
    {
        BuildAnimator animator = Create(build, model);
        if (animator != null) animators.Add(build.InstanceID, animator);
        return animator;
    }

    public bool TryGet(int instanceID, out BuildAnimator animator) => animators.TryGetValue(instanceID, out animator);

    public void Remove(int instanceID)
    {
        if (animators.Remove(instanceID, out BuildAnimator animator)) animator.Destroy();
    }

    private BuildAnimator Create(Build build, GameObject model)
    {
        if (build.Fixture != null) return new FixtureAnimator(build, model, settings);

        if (build.Task is PowerControlTask control) return new BreakerAnimator(build, control, model, settings);

        BuildClips clips = build.Definition.Clips;
        if (clips.CanRun) return new RunningAnimator(build, new ClipPlayer(model), settings);
        if (clips.Day != null) return new SolarAnimator(build, new ClipPlayer(model), settings);
        if (clips.Level != null && build.Task is MeterTask meter)
            return new MeterAnimator(build, meter, model, new ClipPlayer(model), settings);
        if (clips.Level != null) return new LevelAnimator(build, new ClipPlayer(model), settings);
        switch (build.Task)
        {
            case DepotTask depot:
                return new DepotAnimator(build, depot, new ClipPlayer(model), settings);
            case AlarmTask alarm:
                return new AlarmAnimator(build, alarm, new ClipPlayer(model), settings);
            case IHasWays ways:
                return new WaysAnimator(build, ways, new ClipPlayer(model), settings, new BuildGlow(model, darkMaterials));
            case FloodlightTask:
                return new LampAnimator(build, new ClipPlayer(model), settings, new BuildGlow(model, darkMaterials));
        }
        if (clips.Cycle == null) return build.Definition.Effects.Length > 0 ? new StillAnimator(build, settings) : null;

        // Only these don't switch their own lamps in the clips
        if (build.IsGenerator && build.Definition.Recipes.Length == 0)
            return new CrankAnimator(build, new ClipPlayer(model), settings, new BuildGlow(model, darkMaterials));
        if (build.Definition.Recipes.Length > 0 || build.Task != null)
            return new JobAnimator(build, new ClipPlayer(model), settings, new BuildGlow(model, darkMaterials));
        return null;
    }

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
