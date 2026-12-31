using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Tools > Fill Build Menu
// Lists every BuildDefinition in the BuildRegistry, which is what the build menu and the recipe book show,
// and gives the ones without an icon the picture with the same name. It also reads where wires go from the
// Node_Power_01, Node_Power_02... in the prefab, which animations the model has, and its buttons, screens and rooms
// (ModelPartsFinder). Everything else is set on
// the definition itself.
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
            FillClips(definition);
            ModelPartsFinder.Fill(definition);
            SmallParts.Fill(definition);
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

    // CoalDrill_Cycle goes in Cycle, and so on
    private static void FillClips(BuildDefinition definition)
    {
        if (definition.Prefab == null) return;

        GameObject model = PrefabUtility.GetCorrespondingObjectFromOriginalSource(definition.Prefab);
        SerializedObject target = new(definition);
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(model)))
        {
            // Unity also keeps hidden __preview__ copies in there, which stop after a second
            if (asset is not AnimationClip || asset.name.StartsWith("__")) continue;
            string part = asset.name.Substring(asset.name.LastIndexOf('_') + 1);
            SerializedProperty clip = target.FindProperty($"<{nameof(BuildDefinition.Clips)}>k__BackingField.{part}");
            if (clip != null) clip.objectReferenceValue = asset;
            else if (part.StartsWith(nameof(BuildClips.Cycle))) FillRecipeClip(definition, target, asset, part);
        }
        target.ApplyModifiedProperties();
    }

    // HeavyWorks_CycleTruck belongs to the recipe HeavyWorks_Truck
    private static void FillRecipeClip(BuildDefinition definition, SerializedObject target, Object clip, string part)
    {
        string ending = "_" + part.Substring(nameof(BuildClips.Cycle).Length);
        RecipeDefinition recipe = System.Array.Find(definition.Recipes, other => other != null && other.name.EndsWith(ending));
        if (recipe == null)
        {
            Debug.LogWarning($"{definition.name} has no recipe that ends in {ending} for the clip {clip.name}.", definition);
            return;
        }

        SerializedProperty list = target.FindProperty(
            $"<{nameof(BuildDefinition.Clips)}>k__BackingField.{nameof(BuildClips.CycleOfRecipe)}");
        int index = 0;
        while (index < list.arraySize && GetRecipe(index).objectReferenceValue != recipe) index++;
        if (index == list.arraySize) list.arraySize++;
        GetRecipe(index).objectReferenceValue = recipe;
        list.GetArrayElementAtIndex(index).FindPropertyRelative(nameof(RecipeClip.Clip)).objectReferenceValue = clip;

        SerializedProperty GetRecipe(int i) => list.GetArrayElementAtIndex(i).FindPropertyRelative(nameof(RecipeClip.Recipe));
    }

    // Only changes the positions. New points start at the voltage of the first one, and on a pole each gets a node of
    // its own. Other buildings have one node, however many points they have.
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
            if (i < before) continue;
            bool isPole = definition.Power.Role == PowerRole.Pole;
            point.FindPropertyRelative(nameof(WirePoint.Node)).intValue = isPole ? i : 0;
            if (i > 0)
                point.FindPropertyRelative(nameof(WirePoint.Voltage)).intValue =
                    points.GetArrayElementAtIndex(0).FindPropertyRelative(nameof(WirePoint.Voltage)).intValue;
        }
        target.ApplyModifiedProperties();
    }
}
