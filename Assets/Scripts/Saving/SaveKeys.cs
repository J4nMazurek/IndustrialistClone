using System;
using System.Collections.Generic;
using UnityEngine;

// The names that definitions have in a save. A definition that isn't in the game anymore can't be found.
public class SaveKeys
{
    private readonly Dictionary<Type, Dictionary<string, ScriptableObject>> definitions = new();

    public SaveKeys(BuildRegistry registry)
    {
        foreach (PipeDefinition pipe in registry.Pipes) Add(pipe.Key, pipe);
        foreach (BuildDefinition build in registry.Definitions)
        {
            Add(build.Key, build);
            foreach (RecipeDefinition recipe in build.Recipes)
            {
                Add(recipe.Key, recipe);
                foreach (ResourceAmount input in recipe.Inputs) Add(input.Resource.Key, input.Resource);
                foreach (ResourceAmount output in recipe.Outputs) Add(output.Resource.Key, output.Resource);
            }
        }
    }

    private void Add(string key, ScriptableObject definition)
    {
        Type type = definition.GetType();
        if (!definitions.TryGetValue(type, out Dictionary<string, ScriptableObject> found))
            definitions.Add(type, found = new Dictionary<string, ScriptableObject>(StringComparer.Ordinal));
        found[key] = definition;
    }

    public bool Knows(Type type) => definitions.ContainsKey(type);

    public bool TryFind(Type type, string key, out ScriptableObject definition)
    {
        definition = null;
        return key != null && definitions.TryGetValue(type, out Dictionary<string, ScriptableObject> found) &&
            found.TryGetValue(key, out definition);
    }

    public bool TryFind<T>(string key, out T definition) where T : ScriptableObject
    {
        bool isFound = TryFind(typeof(T), key, out ScriptableObject found);
        definition = found as T;
        return isFound;
    }

    public static string GetKey(ScriptableObject definition) => definition switch
    {
        BuildDefinition build => build.Key,
        PipeDefinition pipe => pipe.Key,
        RecipeDefinition recipe => recipe.Key,
        ResourceDefinition resource => resource.Key,
        _ => throw new NotSupportedException($"{definition.name} has no key for a save")
    };
}
