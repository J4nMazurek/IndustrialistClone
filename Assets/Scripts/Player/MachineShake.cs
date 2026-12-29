using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// A very slight trembling of the view next to heavy machines that are working. The camera is only moved
// while the picture is drawn, so looking, walking and aiming never notice it.
public class MachineShake
{
    private const float MaxAngle = 0.15f;      // degrees
    private const float MaxOffset = 0.003f;    // metres
    private const float SearchTime = 0.25f;    // seconds between two looks for machines
    private const float RiseTime = 0.6f, FallTime = 1f;   // seconds, long enough to bridge the gap between two jobs

    private readonly Camera camera;
    private readonly WorldController worldController;
    private readonly Dictionary<BuildDefinition, float> strengths = new();

    private float nextSearch, goal, goalSpeed = 1f, amount, speed = 1f, time;
    private Vector3 turn, offset;
    private bool isMoved;
    private Vector3 restPosition;
    private Quaternion restRotation;

    public MachineShake(Camera camera, WorldController worldController)
    {
        this.camera = camera;
        this.worldController = worldController;
        FeelDefinition feel = worldController != null ? worldController.buildRegistry.Feel : null;
        if (feel == null) return;
        foreach (FeelDefinition.HeavyMachine machine in feel.HeavyMachines)
            if (machine.Definition != null) strengths[machine.Definition] = machine.Strength;
        RenderPipelineManager.beginCameraRendering += Move;
        RenderPipelineManager.endCameraRendering += MoveBack;
    }

    public void Dispose()
    {
        RenderPipelineManager.beginCameraRendering -= Move;
        RenderPipelineManager.endCameraRendering -= MoveBack;
    }

    // Every frame. strength is the player's setting, 0 to 1.
    public void Update(float strength, bool isFirstPerson, float deltaTime)
    {
        if (!isFirstPerson || strength <= 0f || strengths.Count == 0)
        {
            amount = goal = nextSearch = 0f;
            return;
        }

        if (Time.time >= nextSearch)
        {
            nextSearch = Time.time + SearchTime;
            Search(worldController.world, camera.transform.position);
        }

        amount = Mathf.MoveTowards(amount, goal, deltaTime / (goal > amount ? RiseTime : FallTime));
        speed = Mathf.MoveTowards(speed, goalSpeed, deltaTime);
        if (amount <= 0f) return;

        // A slow rumble with a little faster one on top. A slow machine rumbles slower.
        time += deltaTime * Mathf.Lerp(0.4f, 1f, speed);
        turn = GetNoise(0f) * (MaxAngle * amount * strength);
        offset = GetNoise(50f) * (MaxOffset * amount * strength);
    }

    private void Search(World world, Vector3 eye)
    {
        float reach = worldController.buildRegistry.Feel.ShakeReach, sum = 0f, speeds = 0f;
        foreach (Build build in world.BuildInstances.Values)
        {
            if (!strengths.TryGetValue(build.Definition, out float strength)) continue;
            Vector2Int min = build.Position, max = min + build.Size;
            float x = Mathf.Max(min.x - eye.x, eye.x - max.x, 0f), z = Mathf.Max(min.y - eye.z, eye.z - max.y, 0f);
            float near = 1f - Mathf.Sqrt(x * x + z * z) / reach;
            if (near <= 0f || build.GetStatus(out _) != BuildStatus.Working) continue;

            float working = build.NeedsPower ? build.Speed : 1f;
            float felt = strength * near * near * (3f - 2f * near) * working;
            sum += felt * felt;
            speeds += felt * felt * working;
        }
        goal = Mathf.Min(1f, Mathf.Sqrt(sum));
        if (sum > 0f) goalSpeed = speeds / sum;
    }

    // At most 1 long
    private Vector3 GetNoise(float seed) =>
        Vector3.ClampMagnitude(GetNoise(seed, 4f) + GetNoise(seed + 20f, 9f) * 0.35f, 1f);

    private Vector3 GetNoise(float seed, float rate) => new(
        Mathf.PerlinNoise(time * rate, seed + 0.5f) * 2f - 1f,
        (Mathf.PerlinNoise(time * rate, seed + 5.5f) * 2f - 1f) * 0.6f,
        Mathf.PerlinNoise(time * rate, seed + 10.5f) * 2f - 1f);

    private void Move(ScriptableRenderContext context, Camera drawn)
    {
        if (drawn != camera || amount <= 0f || isMoved) return;
        isMoved = true;
        Transform view = camera.transform;
        view.GetLocalPositionAndRotation(out restPosition, out restRotation);
        view.SetLocalPositionAndRotation(restPosition + restRotation * offset, restRotation * Quaternion.Euler(turn));
    }

    private void MoveBack(ScriptableRenderContext context, Camera drawn)
    {
        if (drawn != camera || !isMoved) return;
        isMoved = false;
        camera.transform.SetLocalPositionAndRotation(restPosition, restRotation);
    }
}
