using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(
    fileName = "BuildRegistry",
    menuName = "Registries/Build Registry"
)]
public class BuildRegistry : ScriptableObject
{
    [SerializeField]
    private BuildDefinition[] definitions;

    [SerializeField]
    private PipeDefinition[] pipes;

    [field: Header("Power")]
    [field: SerializeField]
    public Material WireMaterial { get; private set; }

    [field: SerializeField]
    public Sprite NoPowerSign { get; private set; }   // floats above machines without power

    [field: Header("Construction mode")]
    [field: SerializeField]
    public Material BlueprintMaterial { get; private set; }   // the x-ray look

    [field: Header("Look")]
    [field: SerializeField]
    public DaylightDefinition Daylight { get; private set; }   // sun, sky and fog

    [field: SerializeField]
    public FeelDefinition Feel { get; private set; }   // sounds, dust and trembling

    [field: SerializeField]
    public Material SmokeMaterial { get; private set; }   // also steam and dust

    [field: SerializeField]
    public Material SparkMaterial { get; private set; }

    private BuildDefinition[] byID;

    private Dictionary<string, BuildDefinition> byKey;

    public int Count => definitions.Length;

    public IReadOnlyList<BuildDefinition> Definitions => definitions;

    public void Initialize()
    {
        byID = new BuildDefinition[definitions.Length + 1];

        byKey = new Dictionary<string, BuildDefinition>(
            definitions.Length,
            StringComparer.Ordinal
        );

        for (int i = 0; i < definitions.Length; i++)
        {
            BuildDefinition definition = definitions[i];

            if (definition == null)
                throw new InvalidOperationException(
                    $"Missing build definition at index {i}"
                );

            if (string.IsNullOrWhiteSpace(definition.Key))
                throw new InvalidOperationException(
                    $"Missing key on {definition.name}"
                );

            if (!byKey.TryAdd(definition.Key, definition))
                throw new InvalidOperationException(
                    $"Duplicate build key: {definition.Key}"
                );

            int id = i + 1;

            definition.ID = id;
            byID[id] = definition;
        }
    }

    public BuildDefinition Get(int id)
    {
        return byID[id];
    }

    public BuildDefinition Get(string key)
    {
        return byKey[key];
    }

    // Null if there is no such pipe
    public PipeDefinition GetPipe(ResourceKind kind, int tier)
    {
        foreach (PipeDefinition pipe in pipes)
            if (pipe != null && pipe.Kind == kind && pipe.Tier == tier)
                return pipe;

        return null;
    }

    public bool TryGet(string key, out BuildDefinition definition)
    {
        return byKey.TryGetValue(key, out definition);
    }

    #if UNITY_EDITOR

    [ContextMenu("Refresh Definitions")]
    public void RefreshDefinitions()
    {
        string[] guids = UnityEditor.AssetDatabase.FindAssets(
            "t:BuildDefinition",
            new[] { "Assets/Prefabs/Definitions/Buildings" }
        );

        Array.Sort(guids, StringComparer.Ordinal);

        UnityEditor.Undo.RecordObject(this, "Refresh Definitions");

        definitions = new BuildDefinition[guids.Length];

        for (int i = 0; i < guids.Length; i++)
        {
            string path =
                UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);

            definitions[i] =
                UnityEditor.AssetDatabase
                    .LoadAssetAtPath<BuildDefinition>(path);
        }

        UnityEditor.EditorUtility.SetDirty(this);
    }

    #endif
}