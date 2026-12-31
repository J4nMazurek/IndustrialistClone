using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// A machine that makes the ground tremble
[Serializable]
public struct HeavyMachine
{
    public BuildDefinition Definition;
    [Tooltip("1 = as much as below. More only for something like a launch.")]
    [Range(0f, 6f)] public float Strength;
    [Tooltip("Metres. 0 = the same as the others.")]
    [Min(0f)] public float Reach;
}

// A very slight trembling of the view next to heavy machines that are working. Sits on the Camera.
// CameraController turns it on in first person, so it is off in the Inspector. The camera is only moved while the picture is drawn,
// so looking, walking and aiming never notice it.
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(50)]   // after the camera has moved
public class MachineShake : MonoBehaviour
{
    [SerializeField] private WorldController worldController;
    [Tooltip("0 = off.")]
    [SerializeField, Range(0f, 1f)] private float strength = 1f;
    [Tooltip("Metres from the side of a machine where you start to feel it.")]
    [SerializeField, Min(0.1f)] private float reach = 6f;
    [Tooltip("Machines that aren't in the list don't shake. Changes count from the next start.")]
    [SerializeField] private HeavyMachine[] heavyMachines = Array.Empty<HeavyMachine>();

    [Header("Movement, right next to the heaviest machine")]
    [Tooltip("Degrees.")]
    [SerializeField, Min(0f)] private float mostTurn = 0.15f;
    [Tooltip("Metres.")]
    [SerializeField, Min(0f)] private float mostMove = 0.003f;
    [Tooltip("Higher = a faster rumble, about this many shakes per second.")]
    [SerializeField, Min(0f)] private float rumbleSpeed = 4f;

    [Header("One blow, like a blast")]
    [Tooltip("Degrees.")]
    [SerializeField, Min(0f)] private float kickTurn = 0.7f;
    [Tooltip("Metres.")]
    [SerializeField, Min(0f)] private float kickMove = 0.025f;
    [Tooltip("Seconds until most of it is gone.")]
    [SerializeField, Min(0.01f)] private float kickTime = 0.4f;

    [Header("Times in seconds")]
    [Tooltip("Until you feel all of it.")]
    [SerializeField, Min(0.01f)] private float riseTime = 0.6f;
    [Tooltip("Long enough to bridge the gap between two jobs.")]
    [SerializeField, Min(0.01f)] private float fallTime = 1f;
    [Tooltip("Between two looks for machines nearby.")]
    [SerializeField, Min(0f)] private float searchTime = 0.25f;

    private readonly Dictionary<BuildDefinition, HeavyMachine> heavy = new();
    private Camera view;

    private float nextSearch;
    private float amount;        // 0 to 1, what you feel now
    private float goalAmount;
    private float kick;          // the same, of a blow
    private float speed = 1f;    // a slow machine rumbles slower
    private float goalSpeed = 1f;
    private float noiseTime;

    // What the camera is moved by while it draws
    private Vector3 turn;
    private Vector3 move;
    private bool isMoved;
    private Vector3 restPosition;
    private Quaternion restRotation;

    private void Awake()
    {
        view = GetComponent<Camera>();
        foreach (HeavyMachine machine in heavyMachines)
            if (machine.Definition != null) heavy[machine.Definition] = machine;
    }

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += MoveCamera;
        RenderPipelineManager.endCameraRendering += MoveCameraBack;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= MoveCamera;
        RenderPipelineManager.endCameraRendering -= MoveCameraBack;
        amount = 0f;
        goalAmount = 0f;
        kick = 0f;
        nextSearch = 0f;
    }

    private void LateUpdate()
    {
        if (Time.time >= nextSearch)
        {
            nextSearch = Time.time + searchTime;
            FindMachines();
        }

        amount = Mathf.MoveTowards(amount, goalAmount, Time.deltaTime / (goalAmount > amount ? riseTime : fallTime));
        speed = Mathf.MoveTowards(speed, goalSpeed, Time.deltaTime);
        kick = kick < 0.005f ? 0f : kick * Mathf.Exp(-Time.deltaTime / kickTime);
        if (amount > 0f || kick > 0f) UpdateMovement();
    }

    // One blow, 0 to 1. A few after each other don't add up to more than 1.
    public void Kick(float force)
    {
        if (isActiveAndEnabled) kick = Mathf.Max(kick, Mathf.Clamp01(force));
    }

    private void FindMachines()
    {
        float sum = 0f;
        float speeds = 0f;
        float strongest = 0f;
        foreach (Build build in worldController.World.Builds.Values)
        {
            if (!heavy.TryGetValue(build.Definition, out HeavyMachine machine)) continue;
            float nearness = 1f - GetDistance(build) / (machine.Reach > 0f ? machine.Reach : reach);
            if (nearness <= 0f || build.GetStatus(out _) != BuildStatus.Working) continue;

            float machineSpeed = build.Speed;
            float felt = machine.Strength * Mathf.SmoothStep(0f, 1f, nearness) * machineSpeed * (build.Task?.Shake ?? 1f);
            strongest = Mathf.Max(strongest, felt);
            sum += felt * felt;
            speeds += felt * felt * machineSpeed;
        }

        goalAmount = Mathf.Min(Mathf.Max(1f, strongest), Mathf.Sqrt(sum));   // a hall full of machines isn't an earthquake
        if (sum > 0f) goalSpeed = speeds / sum;
    }

    // Metres over the ground to the side of a building
    private float GetDistance(Build build)
    {
        Vector3 eye = transform.position;
        Vector2Int min = build.Position;
        Vector2Int max = min + build.Size;
        float x = Mathf.Max(min.x - eye.x, eye.x - max.x, 0f);
        float z = Mathf.Max(min.y - eye.z, eye.z - max.y, 0f);
        return Mathf.Sqrt(x * x + z * z);
    }

    // A slow rumble with a little faster one on top
    private void UpdateMovement()
    {
        noiseTime += Time.deltaTime * Mathf.Lerp(0.4f, 1f, speed);
        turn = (GetRumble(0f) * (mostTurn * amount) + GetRumble(90f) * (kickTurn * kick)) * strength;
        move = (GetRumble(50f) * (mostMove * amount) + GetRumble(140f) * (kickMove * kick)) * strength;
    }

    // At most 1 long. Another seed gives another movement.
    private Vector3 GetRumble(float seed) =>
        Vector3.ClampMagnitude(GetNoise(seed, rumbleSpeed) + GetNoise(seed + 20f, rumbleSpeed * 2.25f) * 0.35f, 1f);

    private Vector3 GetNoise(float seed, float rate) => new(
        GetNoiseValue(seed + 0.5f, rate),
        GetNoiseValue(seed + 5.5f, rate) * 0.6f,
        GetNoiseValue(seed + 10.5f, rate));

    // -1 to 1
    private float GetNoiseValue(float seed, float rate) => Mathf.PerlinNoise(noiseTime * rate, seed) * 2f - 1f;

    private void MoveCamera(ScriptableRenderContext context, Camera drawn)
    {
        if (drawn != view || (amount <= 0f && kick <= 0f) || isMoved) return;
        isMoved = true;
        transform.GetLocalPositionAndRotation(out restPosition, out restRotation);
        transform.SetLocalPositionAndRotation(restPosition + restRotation * move, restRotation * Quaternion.Euler(turn));
    }

    private void MoveCameraBack(ScriptableRenderContext context, Camera drawn)
    {
        if (drawn != view || !isMoved) return;
        isMoved = false;
        transform.SetLocalPositionAndRotation(restPosition, restRotation);
    }
}
