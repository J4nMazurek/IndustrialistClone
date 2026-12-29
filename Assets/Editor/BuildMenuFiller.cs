using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Tools > Fill Build Menu
// Lists every BuildDefinition in the BuildRegistry, which is what the build menu and the recipe book show,
// and gives the ones without an icon the picture with the same name. It also reads where wires go from the
// Node_Power_01, Node_Power_02... in the prefab. Everything else is set on the definition itself.
public static class BuildMenuFiller
{
    private const string IconFolder = "Assets/Textures/Build Icons";

    [MenuItem("Tools/Fill Build Menu")]
    public static void Fill()
    {
        string[] registries = AssetDatabase.FindAssets("t:BuildRegistry");
        if (registries.Length == 0)
        {
            Debug.LogError("There is no BuildRegistry in the project.");
            return;
        }

        BuildRegistry registry =
            AssetDatabase.LoadAssetAtPath<BuildRegistry>(AssetDatabase.GUIDToAssetPath(registries[0]));
        registry.RefreshDefinitions();

        foreach (BuildDefinition definition in registry.Definitions)
        {
            FillWirePoints(definition);
            if (definition.Icon != null) continue;

            Sprite icon = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/{definition.name}.png");
            if (icon == null)
            {
                Debug.LogWarning($"{definition.name} has no icon in {IconFolder}.", definition);
                continue;
            }

            SerializedObject target = new(definition);
            target.FindProperty($"<{nameof(BuildDefinition.Icon)}>k__BackingField").objectReferenceValue = icon;
            target.ApplyModifiedProperties();
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"The build menu has {registry.Count} buildings.", registry);
    }

    // Only changes the positions. New points start at the voltage of the first one.
    private static void FillWirePoints(BuildDefinition definition)
    {
        if (definition.Prefab == null) return;

        List<Vector3> found = new();
        Transform root = definition.Prefab.transform;
        foreach (Transform part in root.GetComponentsInChildren<Transform>(true))
            if (part.name.StartsWith("Node_Power")) found.Add(part.position - root.position);

        SerializedObject target = new(definition);
        SerializedProperty points = target.FindProperty(
            $"<{nameof(BuildDefinition.Power)}>k__BackingField.{nameof(PowerDefinition.Points)}");
        int before = points.arraySize;
        points.arraySize = found.Count;
        for (int i = 0; i < found.Count; i++)
        {
            SerializedProperty point = points.GetArrayElementAtIndex(i);
            point.FindPropertyRelative(nameof(WirePoint.Position)).vector3Value = found[i];
            if (i >= before && i > 0)
                point.FindPropertyRelative(nameof(WirePoint.Voltage)).intValue =
                    points.GetArrayElementAtIndex(0).FindPropertyRelative(nameof(WirePoint.Voltage)).intValue;
        }
        target.ApplyModifiedProperties();
    }
}
