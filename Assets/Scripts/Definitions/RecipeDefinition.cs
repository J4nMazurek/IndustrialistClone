using UnityEngine;

// What a machine turns into what, and how long that takes.
[CreateAssetMenu(fileName = "NewRecipeDefinition", menuName = "Definitions/Recipe")]
public class RecipeDefinition : ScriptableObject
{
    public string Key;
    [Tooltip("In the order of the machine's input nodes. Empty = it takes from the ground, like a drill or a pump.")]
    public ResourceAmount[] Inputs;
    public ResourceAmount[] Outputs;
    [Tooltip("Seconds for one job with enough power.")]
    public float Duration;
}
