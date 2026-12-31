using UnityEngine;

[CreateAssetMenu(fileName = "Floodlight", menuName = "Definitions/Tasks/Floodlight")]
public class FloodlightTaskDefinition : BuildTaskDefinition
{
    [field: Tooltip("It goes on when the sun gives less than this part of its light, so also in a storm.")]
    [field: SerializeField, Range(0f, 1f)] public float OnBelow { get; private set; } = 0.3f;

    public override BuildTask Create(Build build) => new FloodlightTask(build, this);
}
