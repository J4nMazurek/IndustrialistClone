using UnityEditor;
using UnityEngine;

// Tools > Fill Build Menu
// Lists every BuildDefinition in the BuildRegistry, which is what the build menu and the recipe book show,
// and gives the ones without an icon the picture with the same name. Category, section and order are set
// on the definition itself.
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
}
