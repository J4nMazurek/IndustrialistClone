using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The materials of the placement preview. All of them are copies of one material in another colour.
public class PreviewMaterials
{
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int DepthTestId = Shader.PropertyToID("_ZTest");

    public Color ValidColor { get; }
    public Color DeleteColor { get; }

    // For models and wires
    public Material Valid { get; }
    public Material Invalid { get; }
    public Material Delete { get; }

    private readonly Material original;
    private readonly List<Material> copies = new();
    // The same material a few times, by how often, for models that need more than one
    private readonly Dictionary<(Material material, int count), Material[]> lists = new();

    public PreviewMaterials(Material original, Color validColor, Color invalidColor, Color deleteColor)
    {
        this.original = original;
        ValidColor = validColor;
        DeleteColor = deleteColor;
        Valid = Create(validColor);
        Invalid = Create(invalidColor);
        Delete = Create(deleteColor);
    }

    // For something that lies on the ground, but shows through what stands on it
    public Material CreateForGround(Color color)
    {
        Material material = Create(color);
        material.SetFloat(DepthTestId, (float)CompareFunction.Always);
        material.SetShaderPassEnabled("SRPDefaultUnlit", false);   // no depth, or it would hide what is below it
        material.renderQueue = (int)RenderQueue.Transparent + 50;
        return material;
    }

    private Material Create(Color color)
    {
        Material material = new(original);
        SetColor(material, color);
        copies.Add(material);
        return material;
    }

    public static void SetColor(Material material, Color color) => material.SetColor(ColorId, color);

    // Puts the same material on every part of a mesh
    public void Apply(Renderer renderer, Material material)
    {
        int count = renderer.sharedMaterials.Length;
        if (!lists.TryGetValue((material, count), out Material[] list))
        {
            list = new Material[count];
            System.Array.Fill(list, material);
            lists.Add((material, count), list);
        }
        renderer.sharedMaterials = list;
    }

    public void Destroy()
    {
        foreach (Material material in copies) Object.Destroy(material);
    }
}
