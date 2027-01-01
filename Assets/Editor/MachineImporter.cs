using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Tools > Import Machines
// Turns what the modelling script exported (a folder per machine with its .fbx, .json and .png) into a model, a prefab
// and an icon. All machines share the materials in Assets/Prefabs/Models/Materials. Importing again brings them up to
// date, except for the values that were changed in the Inspector: what the importer gave a material is written down in
// its .meta file, and only what is still the same is replaced. Run Tools > Fill Build Menu afterwards.
// A machine that went through "make.py bake" also has a picture with its corners, dirt and worn edges. Then it gets a
// variant of every material it uses, which only adds that picture and follows the shared material in everything else.
public static class MachineImporter
{
    private const string ModelFolder = "Assets/Prefabs/Models/Machines";
    private const string MaterialFolder = "Assets/Prefabs/Models/Materials";
    private const string TextureFolder = MaterialFolder + "/Textures";
    private const string PrefabFolder = "Assets/Prefabs/Build Prefabs";
    private const string IconFolder = "Assets/Textures/Build Icons";
    private static readonly string[] LoopingClips = { "_Run", "_Idle", "_CycleAlarm" };
    private const string FlameShader = "Machines/Flame";
    private const string BakedShader = "Machines/Machine Lit";
    private const string Mark = "imported by MachineImporter";

#pragma warning disable CS0649 // JsonUtility fills these in
    [Serializable] private class MaterialList { public SharedMaterial[] materials; }
    [Serializable] private class SharedMaterial
    {
        public string name, tile, from;   // from: the model file it comes from, empty for the ones that everybody shares
        public float size, r, g, b, a, smooth, bump, er, eg, eb;
        public bool clip;
        public float[] fire;   // three colours: edge, body, core
        public int order;      // of flames in the same place, a higher one is drawn on top
    }
    [Serializable] private class Machine { public string name; public int width, depth; public float height, unit; public Port[] ports; public string[] materials, clean; public bool baked; public SharedMaterial[] own; }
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

        SharedMaterial[] shared = ReadMaterials($"{tiles}/materials.json");
        foreach (Machine machine in machines) machine.own = FindOwnMaterials(machine, $"{folder}/{machine.name}/materials_extra.json");
        List<string> missing = machines.SelectMany(machine => FindMissing(machine, shared, tiles)).ToList();
        if (missing.Count > 0)
        {
            Debug.LogError("Nothing was imported, because materials are missing. Run \"make.py materials\" first, which adds " +
                "them to the .json of every machine.\n" + string.Join("\n", missing));
            return false;
        }

        ImportTextures(tiles);
        Dictionary<string, Material> materials = shared.ToDictionary(one => one.name, one => CreateOrUpdate(one, $"{MaterialFolder}/{one.name}.mat"));
        foreach (Machine machine in machines)
        {
            string files = $"{folder}/{machine.name}/{machine.name}";
            Dictionary<string, Material> used = new(materials);
            foreach (SharedMaterial own in machine.own) used[own.name] = CreateOrUpdate(own, GetOwnPath(own));
            if (machine.baked) used = CreateVariants(machine, files + "_Baked.png", used);
            GameObject model = ImportModel(machine, files + ".fbx", used);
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
            // All in one go: every separate change makes Unity build the whole clip again, which takes minutes
            EditorCurveBinding[] still = AnimationUtility.GetCurveBindings(clip).Where(binding =>
                binding.path != "" && root.transform.Find(binding.path) is var part && part != null && IsStill(part)).ToArray();
            AnimationUtility.SetEditorCurves(clip, still, new AnimationCurve[still.Length]);
        }

        private static bool IsStill(Transform part) =>
            part.GetComponent<MeshFilter>() != null || part.name.StartsWith("Node_") || part.name.StartsWith("FX_") ||
            part.name.StartsWith("Light_") || part.name.EndsWith("_Tip") || part.name.EndsWith("_End");
    }

    // ---- Materials ----

    private static SharedMaterial[] ReadMaterials(string file) => JsonUtility.FromJson<MaterialList>(File.ReadAllText(file)).materials;

    // A model file can add materials of its own. They are in the .json of the machine, or in a file beside it.
    private static SharedMaterial[] FindOwnMaterials(Machine machine, string extraFile)
    {
        List<SharedMaterial> own = new(machine.own ?? Array.Empty<SharedMaterial>());
        if (File.Exists(extraFile)) own.AddRange(ReadMaterials(extraFile).Where(extra => own.All(other => other.name != extra.name)));
        foreach (SharedMaterial material in own)
            if (string.IsNullOrEmpty(material.from)) material.from = machine.name;
        return own.ToArray();
    }

    private static IEnumerable<string> FindMissing(Machine machine, SharedMaterial[] shared, string tiles)
    {
        foreach (string name in machine.materials)
        {
            SharedMaterial material = machine.own.Concat(shared).FirstOrDefault(other => other.name == name);
            if (material == null) yield return $"{machine.name}: the material {name}";
            else if (material.tile != "" && !File.Exists($"{tiles}/{material.tile}_Color.png"))
                yield return $"{machine.name}: the texture {material.tile}_Color.png of the material {name}";
        }
    }

    // Two model files can use one name for different things. Then the second gets the name of its file behind it.
    private static string GetOwnPath(SharedMaterial own)
    {
        string path = $"{MaterialFolder}/{own.name}.mat";
        if (!File.Exists(path)) return path;
        SharedMaterial before = ReadRecord(path);
        if (before == null || before.from == own.from) return path;
        before.from = own.from;
        return JsonUtility.ToJson(before) == JsonUtility.ToJson(own) ? path : $"{MaterialFolder}/{own.name}_{own.from}.mat";
    }

    // What the importer gave this material the last time, or null if that was before it wrote it down
    private static SharedMaterial ReadRecord(string path)
    {
        string record = AssetImporter.GetAtPath(path).userData;
        return record == "" ? null : JsonUtility.FromJson<SharedMaterial>(record);
    }

    private static Material CreateOrUpdate(SharedMaterial shared, string path)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) AssetDatabase.CreateAsset(material = CreateMaterial(shared), path);
        else
        {
            SharedMaterial before = ReadRecord(path);
            if (before != null)
            {
                // Another model file with the same values uses it too: it stays with the first
                string from = shared.from;
                shared.from = before.from;
                bool isSame = JsonUtility.ToJson(before) == JsonUtility.ToJson(shared);
                shared.from = from;
                if (isSame) return material;
            }
            Material fresh = CreateMaterial(shared), old = before == null ? null : CreateMaterial(before);
            // Somebody gave it another shader, like the lead glass of the hot cell: then all of it is set by hand
            if (old != null && material.shader != old.shader)
            {
                UnityEngine.Object.DestroyImmediate(fresh);
                UnityEngine.Object.DestroyImmediate(old);
                return material;
            }
            if (old == null || fresh.shader != old.shader)
            {
                fresh.name = material.name;
                EditorUtility.CopySerialized(fresh, material);
            }
            else ReplaceUntouched(material, old, fresh);
            EditorUtility.SetDirty(material);
            UnityEngine.Object.DestroyImmediate(fresh);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
        }
        AssetImporter importer = AssetImporter.GetAtPath(path);
        importer.userData = JsonUtility.ToJson(shared);
        EditorUtility.SetDirty(importer);
        AssetDatabase.WriteImportSettingsIfDirty(path);
        return material;
    }

    // Gives a material its new values, but not where somebody changed it in the Inspector
    private static void ReplaceUntouched(Material material, Material old, Material fresh)
    {
        const float SmallestChange = 0.0005f;
        bool IsSame(Vector4 a, Vector4 b) => (a - b).sqrMagnitude < SmallestChange * SmallestChange;

        Shader shader = fresh.shader;
        for (int i = 0; i < shader.GetPropertyCount(); i++)
        {
            string name = shader.GetPropertyName(i);
            if (!material.HasProperty(name) || !old.HasProperty(name)) continue;
            switch (shader.GetPropertyType(i))
            {
                case ShaderPropertyType.Color:
                case ShaderPropertyType.Vector:
                    if (IsSame(material.GetVector(name), old.GetVector(name))) material.SetVector(name, fresh.GetVector(name));
                    break;
                case ShaderPropertyType.Float:
                case ShaderPropertyType.Range:
                    if (Mathf.Abs(material.GetFloat(name) - old.GetFloat(name)) < SmallestChange) material.SetFloat(name, fresh.GetFloat(name));
                    break;
                case ShaderPropertyType.Texture:
                    if (material.GetTexture(name) == old.GetTexture(name)) material.SetTexture(name, fresh.GetTexture(name));
                    if (IsSame(material.GetTextureScale(name), old.GetTextureScale(name))) material.SetTextureScale(name, fresh.GetTextureScale(name));
                    break;
            }
        }
        foreach (string keyword in old.shaderKeywords.Union(fresh.shaderKeywords))
        {
            if (material.IsKeywordEnabled(keyword) != old.IsKeywordEnabled(keyword)) continue;
            if (fresh.IsKeywordEnabled(keyword)) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }
        if (material.globalIlluminationFlags == old.globalIlluminationFlags) material.globalIlluminationFlags = fresh.globalIlluminationFlags;
        if (material.renderQueue != old.renderQueue || fresh.renderQueue == old.renderQueue) return;
        material.renderQueue = fresh.renderQueue;   // it became transparent, or it isn't anymore
        material.SetOverrideTag("RenderType", fresh.GetTag("RenderType", false));
        foreach (string pass in new[] { "DepthOnly", "ShadowCaster" }) material.SetShaderPassEnabled(pass, fresh.GetShaderPassEnabled(pass));
    }

    private static void ImportTextures(string tiles)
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
        // Lettering and the needles of trees would get thinner and vanish in the distance
        importer.mipMapsPreserveCoverage = path.Contains("Decals_") || path.Contains("Spruce_");
        importer.alphaTestReferenceValue = 0.5f;
        importer.textureCompression = isNormal ? TextureImporterCompression.Compressed : TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
    }

    private static Material CreateMaterial(SharedMaterial shared)
    {
        Texture2D Find(string part) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{shared.tile}_{part}.png");

        if (shared.fire is { Length: 9 }) return CreateFire(shared.fire, shared.order);

        Material material = new(Shader.Find("Universal Render Pipeline/Lit"));
        Color color = new Color(shared.r, shared.g, shared.b).gamma;   // the numbers are linear
        color.a = shared.a;
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", shared.smooth);
        material.SetFloat("_Metallic", 0f);
        material.SetShaderPassEnabled("MOTIONVECTORS", false);   // nothing uses them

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
            material.SetFloat("_AlphaToMask", 1f);   // smooth edges with MSAA
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)RenderQueue.AlphaTest;
        }
        else if (shared.a < 1f) MakeTransparent(material);
        if (CanBeBaked(shared)) PrepareForBaking(material, shared);
        return material;
    }

    private static Material CreateFire(float[] colors, int order)
    {
        Material material = new(Shader.Find(FlameShader));
        string[] names = { "_EdgeColor", "_BodyColor", "_CoreColor" };
        for (int i = 0; i < names.Length; i++) material.SetColor(names[i], new Color(colors[i * 3], colors[i * 3 + 1], colors[i * 3 + 2]));
        material.SetTexture("_NoiseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/Flame_Mask.png"));
        material.EnableKeyword("_EMISSION");   // BuildGlow puts the fire out with it
        if (order != 0) material.renderQueue = material.shader.renderQueue + order;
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
        material.SetFloat("_SpecularHighlights", 0f);   // or every lamp in a room is a white ball in its window
        material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetShaderPassEnabled("DepthOnly", false);
        material.SetShaderPassEnabled("ShadowCaster", false);
    }

    // ---- What is baked for one machine ----

    // Glass, water, screens and lamps stay clean
    private static bool CanBeBaked(SharedMaterial shared) =>
        shared.tile is not ("" or "Water") && shared.a >= 1f;

    // The shader has everything of URP's Lit, so the look of the material doesn't change until it gets a baked map
    private static void PrepareForBaking(Material material, SharedMaterial shared)
    {
        int queue = material.renderQueue;
        MaterialGlobalIlluminationFlags glow = material.globalIlluminationFlags;
        material.shader = Shader.Find(BakedShader);
        material.renderQueue = queue;
        material.globalIlluminationFlags = glow;
        material.SetTexture("_GrungeMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/Grunge_Mask.png"));

        (float dirt, float wear, float brightness, float metallic, float smoothness) = shared.tile switch
        {
            "Steel" or "Galvanised" or "Tread" or "Grate" or "Mesh" => (0.8f, 0.7f, 0.8f, 1f, 0.62f),
            "Concrete" or "Brick" or "Rock" => (0.9f, 0.45f, 0.72f, 0f, 0.15f),
            "Wood" => (0.9f, 0.5f, 0.66f, 0f, 0.2f),
            "Plain" => (0.8f, 0.35f, 0.42f, 0f, 0.25f),
            "Lagging" => (0.9f, 0.2f, 0.7f, 0f, 0.2f),
            "Decals" => (0.2f, 0f, 0.7f, 0f, 0.2f),
            "Melt" or "HotSteel" => (0f, 0f, 0.7f, 0f, 0.2f),   // only colder at its edges
            _ => (1f, 1f, 0.6f, 0.8f, 0.5f)   // painted steel
        };
        if (shared.name.StartsWith("Cable") || shared.name is "Rubber" or "Leather") wear = 0f;   // no paint on it. A worn cable looks dashed.
        material.SetFloat("_Dirt", dirt);
        material.SetFloat("_Wear", wear);
        material.SetColor("_WearColor", shared.tile == "Wood" ? new Color(0.72f, 0.58f, 0.42f) : new Color(brightness, brightness, brightness));
        material.SetFloat("_WearMetallic", metallic);
        material.SetFloat("_WearSmoothness", smoothness);
    }

    // All variants of a machine are in one file. They are kept when it is imported again, so nothing loses its reference.
    private static Dictionary<string, Material> CreateVariants(Machine machine, string picture, Dictionary<string, Material> materials)
    {
        string start = $"{ModelFolder}/{machine.name}/{machine.name}", texturePath = start + "_Baked.png", path = start + "_Materials.asset";
        Directory.CreateDirectory(Path.GetDirectoryName(texturePath));
        File.Copy(picture, texturePath, true);
        AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
        importer.sRGBTexture = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.streamingMipmaps = true;
        importer.anisoLevel = 4;
        importer.maxTextureSize = 4096;   // the biggest buildings need more than the 2048 of Unity
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.maxTextureSize = 4096;   // Unity makes it 2048 otherwise, and the reactor has a larger one
        importer.SaveAndReimport();
        Texture2D baked = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);

        Dictionary<string, Material> own = new(materials);
        List<Material> old = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().ToList();
        foreach (string name in machine.materials)
        {
            if (!materials.TryGetValue(name, out Material shared) || shared.shader.name != BakedShader || (machine.clean != null && machine.clean.Contains(name))) continue;
            Material variant = old.Find(other => other.name == name);
            if (variant == null)
            {
                variant = new Material(shared) { name = name, parent = shared };
                if (File.Exists(path)) AssetDatabase.AddObjectToAsset(variant, path);
                else AssetDatabase.CreateAsset(variant, path);
                variant.name = name;   // the first one is called after the file
            }
            old.Remove(variant);
            if (variant.parent != shared) variant.parent = shared;
            variant.SetTexture("_BakedMap", baked);
            EditorUtility.SetDirty(variant);
            own[name] = variant;
        }
        foreach (Material unused in old) AssetDatabase.RemoveObjectFromAsset(unused);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(path);
        return own;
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
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), materials[name]);
        }
        importer.isReadable = machine.name.StartsWith("Part");   // the screens of a control panel can get any size, see PanelStretch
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

        bool hasBox = root.TryGetComponent(out BoxCollider box);
        bool isPanelPart = machine.unit > 0f;   // its size isn't in cells, and nobody should bump into a button
        if (isPanelPart && hasBox) UnityEngine.Object.DestroyImmediate(box);
        if (!isPanelPart)
        {
            if (!hasBox) box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, machine.height / 2f, 0f);
            box.size = new Vector3(machine.width, machine.height, machine.depth);
        }

        // Also part of Fill Build Menu, but without it the COL_ boxes of a new machine would be drawn as walls
        if (ModelPartsFinder.HasParts(root.transform)) ModelPartsFinder.Fill(root);
        SmallParts.Fill(root);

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
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{machine.name}.prefab");
        target.FindProperty($"<{nameof(BuildDefinition.Prefab)}>k__BackingField").objectReferenceValue = prefab;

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
            if (prefab.GetComponentsInChildren<Transform>(true).Any(part => part.name == effect.Point)) continue;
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
