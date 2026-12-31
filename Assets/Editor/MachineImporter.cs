using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Tools > Import Machines
// Turns what the modelling script exported (a folder per machine with its .fbx, .json and .png) into a model, a prefab
// and an icon. All machines share the materials in Assets/Prefabs/Models/Materials. A material that is already there
// stays as it is, so it can be tuned in the Inspector. Run Tools > Fill Build Menu afterwards.
public static class MachineImporter
{
    private const string ModelFolder = "Assets/Prefabs/Models/Machines";
    private const string MaterialFolder = "Assets/Prefabs/Models/Materials";
    private const string TextureFolder = MaterialFolder + "/Textures";
    private const string PrefabFolder = "Assets/Prefabs/Build Prefabs";
    private const string IconFolder = "Assets/Textures/Build Icons";
    private static readonly string[] LoopingClips = { "_Run", "_Idle", "_CycleAlarm" };
    private const string Mark = "imported by MachineImporter";

#pragma warning disable CS0649 // JsonUtility fills these in
    [Serializable] private class MaterialList { public SharedMaterial[] materials; }
    [Serializable] private class SharedMaterial
    {
        public string name, tile;
        public float size, r, g, b, a, smooth, bump, er, eg, eb;
        public bool clip;
    }
    [Serializable] private class Machine { public string name; public int width, depth; public float height; public Port[] ports; public string[] materials; }
    [Serializable] private class Port { public string node, kind, direction; public int x, y; }
#pragma warning restore CS0649

    [MenuItem("Tools/Import Machines")]
    private static void Choose()
    {
        string folder = EditorUtility.OpenFolderPanel("The folder with the exported machines", "", "");
        if (folder != "") Import(folder);
    }

    // For batch mode, with the folder in MACHINES and, if not everything in it, the names in MACHINE_NAMES
    public static void Run()
    {
        string names = Environment.GetEnvironmentVariable("MACHINE_NAMES");
        bool isDone = false;
        try
        {
            isDone = Import(Environment.GetEnvironmentVariable("MACHINES"), string.IsNullOrEmpty(names) ? null : names.Split(','));
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        EditorApplication.Exit(isDone ? 0 : 1);
    }

    // folder is the "out" folder of the modelling script, which has "tiles" with the shared textures beside it
    public static bool Import(string folder, string[] names = null)
    {
        string tiles = Path.Combine(folder, "../tiles");
        List<Machine> machines = Directory.GetDirectories(folder).Select(Path.GetFileName)
            .Where(name => names == null || names.Contains(name))
            .Where(name => File.Exists($"{folder}/{name}/{name}.json") && File.Exists($"{folder}/{name}/{name}.fbx"))
            .Select(name => JsonUtility.FromJson<Machine>(File.ReadAllText($"{folder}/{name}/{name}.json"))).ToList();
        if (machines.Count == 0)
        {
            Debug.LogError($"There are no exported machines in {folder}.");
            return false;
        }

        Dictionary<string, Material> materials = CreateMaterials(tiles);
        foreach (Machine machine in machines)
        {
            string files = $"{folder}/{machine.name}/{machine.name}";
            GameObject model = ImportModel(machine, files + ".fbx", materials);
            CreatePrefab(machine, model);
            if (File.Exists(files + ".png")) ImportIcon(machine, files + ".png");
            UpdateDefinition(machine);
            DeleteOldTextures(machine);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"Imported {machines.Count} machines: {string.Join(", ", machines.Select(machine => machine.name))}");
        return true;
    }

    // Only the bones move, but Blender also writes down where everything else stands. Without this a clip would put a
    // switch or lever back in every frame, while the code of operate mode turns it.
    private class ClipCleaner : AssetPostprocessor
    {
        private void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            if (assetImporter.userData != Mark) return;
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
            {
                Transform part = root.transform.Find(binding.path);
                if (part != null && binding.path != "" && IsStill(part)) AnimationUtility.SetEditorCurve(clip, binding, null);
            }
        }

        private static bool IsStill(Transform part) =>
            part.GetComponent<MeshFilter>() != null || part.name.StartsWith("Node_") || part.name.StartsWith("FX_") ||
            part.name.StartsWith("Light_") || part.name.EndsWith("_Tip") || part.name.EndsWith("_End");
    }

    // ---- Materials ----

    private static Dictionary<string, Material> CreateMaterials(string tiles)
    {
        Directory.CreateDirectory(TextureFolder);
        List<string> added = new();
        foreach (string file in Directory.GetFiles(tiles, "*.png"))
        {
            string path = $"{TextureFolder}/{Path.GetFileName(file)}";
            if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(File.ReadAllBytes(file))) continue;
            File.Copy(file, path, true);
            added.Add(path);
        }
        AssetDatabase.Refresh();
        foreach (string path in added) SetTexture(path);

        Dictionary<string, Material> materials = new();
        foreach (SharedMaterial shared in JsonUtility.FromJson<MaterialList>(File.ReadAllText($"{tiles}/materials.json")).materials)
        {
            string path = $"{MaterialFolder}/{shared.name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) AssetDatabase.CreateAsset(material = CreateMaterial(shared), path);
            materials.Add(shared.name, material);
        }
        return materials;
    }

    private static void SetTexture(string path)
    {
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        bool isNormal = path.EndsWith("_Normal.png"), isMask = path.EndsWith("_Mask.png");
        importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.sRGBTexture = !isNormal && !isMask;
        importer.wrapMode = path.Contains("Decals_") || path.Contains("Screen_") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        importer.mipmapEnabled = true;
        importer.streamingMipmaps = true;
        importer.anisoLevel = 8;
        // The lettering would get thinner and vanish in the distance
        importer.mipMapsPreserveCoverage = path.Contains("Decals_");
        importer.alphaTestReferenceValue = 0.5f;
        importer.textureCompression = isNormal ? TextureImporterCompression.Compressed : TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
    }

    private static Material CreateMaterial(SharedMaterial shared)
    {
        Texture2D Find(string part) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{shared.tile}_{part}.png");

        Material material = new(Shader.Find("Universal Render Pipeline/Lit"));
        Color color = new Color(shared.r, shared.g, shared.b).gamma;   // the numbers are linear
        color.a = shared.a;
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", shared.smooth);
        material.SetFloat("_Metallic", 0f);

        if (shared.tile != "")
        {
            material.SetTexture("_BaseMap", Find("Color"));
            // The coordinates of the models are in metres
            material.SetTextureScale("_BaseMap", Vector2.one / shared.size);
            Texture2D normal = Find("Normal"), mask = Find("Mask");
            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", shared.bump);
                material.EnableKeyword("_NORMALMAP");
            }
            if (mask != null)
            {
                material.SetTexture("_MetallicGlossMap", mask);
                material.SetTexture("_OcclusionMap", mask);
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
                material.EnableKeyword("_OCCLUSIONMAP");
            }
        }
        if (shared.er + shared.eg + shared.eb > 0f) SetGlow(material, shared, Find("Emission"));
        if (shared.clip)
        {
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.5f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)RenderQueue.AlphaTest;
        }
        else if (shared.a < 1f) MakeTransparent(material);
        return material;
    }

    private static void SetGlow(Material material, SharedMaterial shared, Texture2D picture)
    {
        if (picture == null && shared.name == "Screen")
            picture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/Screen_Emission.png");
        material.SetTexture("_EmissionMap", picture);
        material.SetColor("_EmissionColor", new Color(shared.er, shared.eg, shared.eb));
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
    }

    private static void MakeTransparent(Material material)
    {
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.SetFloat("_SrcBlend", (float)BlendMode.One);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_BlendModePreserveSpecular", 1f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetShaderPassEnabled("DepthOnly", false);
        material.SetShaderPassEnabled("ShadowCaster", false);
    }

    // ---- Model, prefab and icon ----

    private static GameObject ImportModel(Machine machine, string file, Dictionary<string, Material> materials)
    {
        string path = $"{ModelFolder}/{machine.name}/{machine.name}.fbx";
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.Copy(file, path, true);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(path);
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        importer.importCameras = importer.importLights = importer.importBlendShapes = false;
        importer.importNormals = ModelImporterNormals.Import;
        importer.importTangents = ModelImporterTangents.CalculateMikk;
        importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
        importer.animationPositionError = importer.animationRotationError = importer.animationScaleError = 0.05f;

        importer.clipAnimations = null;   // or the clips of an older export stay
        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        importer.animationType = clips.Length > 0 ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
        importer.importAnimation = clips.Length > 0;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            clip.name = clip.name.Substring(clip.name.LastIndexOf('|') + 1);
            clip.loopTime = LoopingClips.Any(clip.name.EndsWith);
        }
        importer.clipAnimations = clips;

        foreach (AssetImporter.SourceAssetIdentifier old in importer.GetExternalObjectMap().Keys) importer.RemoveRemap(old);
        foreach (string name in machine.materials)
        {
            if (materials.TryGetValue(name, out Material material))
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);
            else Debug.LogError($"{machine.name} uses the material {name}, which isn't in materials.json.");
        }
        importer.userData = Mark;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    private static void CreatePrefab(Machine machine, GameObject model)
    {
        string path = $"{PrefabFolder}/{machine.name}.prefab";
        GameObject root = File.Exists(path)
            ? PrefabUtility.LoadPrefabContents(path)
            : (GameObject)PrefabUtility.InstantiatePrefab(model);

        // Fill Build Menu takes this box away again if the model has COL_ boxes of its own
        if (!root.TryGetComponent(out BoxCollider box)) box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, machine.height / 2f, 0f);
        box.size = new Vector3(machine.width, machine.height, machine.depth);

        bool isNew = !File.Exists(path);
        PrefabUtility.SaveAsPrefabAsset(root, path);
        if (isNew) UnityEngine.Object.DestroyImmediate(root);
        else PrefabUtility.UnloadPrefabContents(root);
    }

    private static void ImportIcon(Machine machine, string file)
    {
        string path = $"{IconFolder}/{machine.name}.png";
        bool isNew = !File.Exists(path);
        File.Copy(file, path, true);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        if (!isNew) return;   // keeps the settings and the reference of the definition

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = 512;
        importer.SaveAndReimport();
    }

    // The size and the places of the ports come from the model. The rest is up to whoever makes the definition.
    private static void UpdateDefinition(Machine machine)
    {
        BuildDefinition definition = AssetDatabase.FindAssets($"{machine.name} t:{nameof(BuildDefinition)}")
            .Select(id => AssetDatabase.LoadAssetAtPath<BuildDefinition>(AssetDatabase.GUIDToAssetPath(id)))
            .FirstOrDefault(found => found.name == machine.name);
        if (definition == null) return;

        SerializedObject target = new(definition);
        target.FindProperty($"<{nameof(BuildDefinition.Size)}>k__BackingField").vector2IntValue = new Vector2Int(machine.width, machine.depth);
        target.FindProperty($"<{nameof(BuildDefinition.Prefab)}>k__BackingField").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{machine.name}.prefab");

        List<Port> left = machine.ports.ToList();
        SerializedProperty nodes = target.FindProperty(nameof(BuildDefinition.Nodes));
        for (int i = 0; i < definition.Nodes.Length; i++)
        {
            NodeDefinition node = definition.Nodes[i];
            Port port = left.Find(other => other.kind == node.Kind.ToString() && other.direction == node.Direction.ToString());
            if (port == null)
            {
                Debug.LogError($"{machine.name} has no port in the model for its {node.Kind} {node.Direction} (node {i}).", definition);
                continue;
            }
            left.Remove(port);
            nodes.GetArrayElementAtIndex(i).FindPropertyRelative(nameof(NodeDefinition.PipeCell)).vector2IntValue = new Vector2Int(port.x, port.y);
        }
        foreach (BuildEffect effect in definition.Effects)
        {
            if (definition.Prefab.GetComponentsInChildren<Transform>(true).Any(part => part.name == effect.Point)) continue;
            Debug.LogError($"{machine.name} has no {effect.Point} in the model for one of its effects.", definition);
        }
        foreach (Port port in left) Debug.LogError($"{machine.name} has {port.node} in the model, but no such node in the definition.", definition);
        target.ApplyModifiedProperties();
    }

    // What the older models needed: textures and materials for one machine only
    private static void DeleteOldTextures(Machine machine)
    {
        string start = $"{ModelFolder}/{machine.name}/{machine.name}";
        foreach (string end in new[] { ".mat", "_Transparent.mat", "_BaseColor.png", "_MetallicSmoothness.png", "_Normal.png", "_Emission.png" })
            if (File.Exists(start + end)) AssetDatabase.DeleteAsset(start + end);
    }
}
