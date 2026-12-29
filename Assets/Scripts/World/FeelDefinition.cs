using System;
using UnityEngine;

// What placing, deleting and standing next to heavy machines sounds, looks and feels like.
// Changes in Play mode work right away.
[CreateAssetMenu(fileName = "Feel", menuName = "Definitions/Feel")]
public class FeelDefinition : ScriptableObject
{
    // A machine that makes the ground tremble
    [Serializable]
    public struct HeavyMachine
    {
        public BuildDefinition Definition;
        [Range(0f, 1f)] public float Strength;
    }

    [field: Header("Sounds")]
    [field: Tooltip("Of all sounds here. 0 is silent.")]
    [field: SerializeField, Range(0f, 1f)] public float Volume { get; private set; } = 0.8f;
    [field: SerializeField] public ToolSound ThudLight { get; private set; }   // up to about 4 x 4
    [field: SerializeField] public ToolSound ThudHeavy { get; private set; }
    [field: SerializeField] public ToolSound Clank { get; private set; }       // pipes
    [field: SerializeField] public ToolSound Click { get; private set; }       // wires
    [field: SerializeField] public ToolSound Remove { get; private set; }
    [field: SerializeField] public ToolSound Refuse { get; private set; }      // a click that can't do anything

    [field: Header("Settling")]
    [field: SerializeField, Min(0f)] public float SettleTime { get; private set; } = 0.15f;   // seconds
    [field: Tooltip("Metres a small and a very big building drop.")]
    [field: SerializeField] public Vector2 SettleHeight { get; private set; } = new(0.04f, 0.1f);

    [field: Header("Dust")]
    [field: Tooltip("Clouds per metre along the bottom of a new building. 0 turns the dust off.")]
    [field: SerializeField, Min(0f)] public float DustPerMetre { get; private set; } = 1.4f;
    [field: Tooltip("The most clouds at once, spread over everything that changed.")]
    [field: SerializeField, Range(0, 500)] public int MostDust { get; private set; } = 220;
    [field: SerializeField, Range(0f, 1f)] public float DustOpacity { get; private set; } = 0.55f;
    [field: SerializeField] public Color DustColor { get; private set; } = new(0.45f, 0.425f, 0.385f);
    [field: Tooltip("How bright the dust is over the dark x-ray view.")]
    [field: SerializeField, Range(0f, 1f)] public float DustInXRay { get; private set; } = 0.7f;

    [field: Header("Trembling next to heavy machines")]
    [field: Tooltip("Metres from the side of the machine. How strong it is overall is on the CameraController.")]
    [field: SerializeField, Min(0.1f)] public float ShakeReach { get; private set; } = 6f;
    [field: SerializeField] public HeavyMachine[] HeavyMachines { get; private set; } = Array.Empty<HeavyMachine>();
}

[Serializable]
public struct ToolSound
{
    public AudioClip Clip;
    [Range(0f, 1f)] public float Volume;
}
