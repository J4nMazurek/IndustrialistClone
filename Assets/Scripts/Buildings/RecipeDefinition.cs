using System;
using UnityEngine;

[CreateAssetMenu(
    fileName = "NewRecipeDefinition",
    menuName = "Definitions/Recipe"
)]
public class RecipeDefinition : ScriptableObject {
    public string Key;
    public ResourceAmount[] Inputs;
    public ResourceAmount[] Outputs;
    public float Duration;
}