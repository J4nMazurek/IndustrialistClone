using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

// Tools > Fill Build Menu
// Adds every BuildDefinition to the Entries of the GameHUD in the open scene, with its icon and tab.
// Entries that already exist keep their tab, and keep their icon if they have one. Undo works.
[NoAutoStaticsCleanup]
public static class BuildMenuFiller
{
    private const string DefinitionFolder = "Assets/Prefabs/Definitions/Buildings";
    private const string IconFolder = "Assets/Textures/Build Icons";

    private static readonly HashSet<string> Power = new()
    {
        "HandCrank", "FuelGenerator", "SmallTurbine", "LargeTurbine", "GasTurbine", "GeothermalWell",
        "NuclearReactor", "CoolingTower", "Transformer", "Substation", "SolarPanel", "SolarPanel2",
        "SolarPanel3", "WindTurbine", "WindTurbine2", "WindTurbine3", "Battery", "Battery2", "Battery3",
        "PowerPole_LV_Basic", "PowerPole_LV", "PowerPole_MV_Basic", "PowerPole_MV", "PowerPole_HV"
    };

    private static readonly HashSet<string> Extractor = new()
    {
        "HandPump", "CoalDrill", "CopperDrill", "IronDrill", "AdvancedCoalDrill", "AdvancedCopperDrill",
        "AdvancedIronDrill", "WaterPump", "WaterPump2", "OilRig", "AdvancedOilRig", "StoneQuarry",
        "BucketWheelExcavator", "NaturalGasWell"
    };

    [MenuItem("Tools/Fill Build Menu")]
    public static void Fill()
    {
        GameHUD hud = Object.FindAnyObjectByType<GameHUD>(FindObjectsInactive.Include);

        if (hud == null)
        {
            Debug.LogError("Open the scene with the GameHUD first.");
            return;
        }

        SerializedObject target = new(hud);
        SerializedProperty entries = target.FindProperty("entries");
        HashSet<Object> listed = new();

        for (int i = entries.arraySize - 1; i >= 0; i--)
        {
            SerializedProperty entry = entries.GetArrayElementAtIndex(i);
            Object definition = entry.FindPropertyRelative("definition").objectReferenceValue;

            if (definition == null)
            {
                entries.DeleteArrayElementAtIndex(i);
                continue;
            }

            SerializedProperty icon = entry.FindPropertyRelative("icon");
            if (icon.objectReferenceValue == null)
                icon.objectReferenceValue = LoadIcon(definition.name);

            listed.Add(definition);
        }

        foreach (string guid in AssetDatabase.FindAssets("t:BuildDefinition", new[] { DefinitionFolder }))
        {
            BuildDefinition definition =
                AssetDatabase.LoadAssetAtPath<BuildDefinition>(AssetDatabase.GUIDToAssetPath(guid));

            if (!listed.Add(definition))
                continue;

            GameHUD.Category category = Power.Contains(definition.name) ? GameHUD.Category.Power
                : Extractor.Contains(definition.name) ? GameHUD.Category.Extractor
                : GameHUD.Category.Factory;

            entries.arraySize++;
            SerializedProperty entry = entries.GetArrayElementAtIndex(entries.arraySize - 1);
            entry.FindPropertyRelative("definition").objectReferenceValue = definition;
            entry.FindPropertyRelative("category").intValue = (int)category;
            entry.FindPropertyRelative("icon").objectReferenceValue = LoadIcon(definition.name);
        }

        target.ApplyModifiedProperties();
        Debug.Log($"Build menu has {entries.arraySize} entries. Save the scene to keep them.", hud);
    }

    private static Sprite LoadIcon(string name) =>
        AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/{name}.png");
}
