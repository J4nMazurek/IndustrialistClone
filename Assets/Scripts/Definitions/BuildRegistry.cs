using System;
using System.Collections.Generic;
using UnityEngine;

// The list of everything that can be built. The build menu and the recipe book show what is in it.
// Tools > Fill Build Menu keeps the buildings up to date.
[CreateAssetMenu(fileName = "BuildRegistry", menuName = "Registries/Build Registry")]
public class BuildRegistry : ScriptableObject
{
    [Tooltip("Tools > Fill Build Menu fills this in.")]
    [SerializeField] private BuildDefinition[] definitions;

    [SerializeField] private PipeDefinition[] pipes;

    public IReadOnlyList<BuildDefinition> Definitions => definitions;
    public IReadOnlyList<PipeDefinition> Pipes => pipes;
    public int Count => definitions.Length;

    // Catches setup mistakes when the game starts. The keys have to be unique, so that saved games can use them later.
    public void Initialize()
    {
        HashSet<string> keys = new(StringComparer.Ordinal);
        for (int i = 0; i < definitions.Length; i++)
        {
            BuildDefinition definition = definitions[i];
            if (definition == null)
                throw new InvalidOperationException($"Missing build definition at index {i}");
            if (string.IsNullOrWhiteSpace(definition.Key))
                throw new InvalidOperationException($"Missing key on {definition.name}");
            if (!keys.Add(definition.Key))
                throw new InvalidOperationException($"Duplicate build key: {definition.Key}");
            MachineNodes.CheckRecipes(definition);
            if (definition.IsJunction) Junction.Check(definition);
            if (definition.IsFixture) Fixture.Check(definition);
        }
        foreach (BuildDefinition definition in definitions)
            if (definition.Fixture.Versions.Length > 0) LinkVersions(definition);
    }

    private static void LinkVersions(BuildDefinition first)
    {
        List<BuildDefinition> family = new(first.Fixture.Versions) { first };
        BuildDefinition[] all = family.ToArray();
        foreach (BuildDefinition version in all) version.Fixture.Family = all;
    }

    // Null if there is no such pipe
    public PipeDefinition GetPipe(ResourceKind kind, int tier)
    {
        foreach (PipeDefinition pipe in pipes)
            if (pipe != null && pipe.Kind == kind && pipe.Tier == tier)
                return pipe;

        return null;
    }

#if UNITY_EDITOR
    private const string BuildingFolder = "Assets/Prefabs/Definitions/Buildings";

    [ContextMenu("Refresh Definitions")]
    public void RefreshDefinitions()
    {
        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:BuildDefinition", new[] { BuildingFolder });
        Array.Sort(guids, StringComparer.Ordinal);

        BuildDefinition[] found = Array.ConvertAll(guids, guid =>
            UnityEditor.AssetDatabase.LoadAssetAtPath<BuildDefinition>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid)));
        if (definitions != null && System.Linq.Enumerable.SequenceEqual(found, definitions)) return;   // or the file is written again for nothing

        UnityEditor.Undo.RecordObject(this, "Refresh Definitions");
        definitions = found;
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}
