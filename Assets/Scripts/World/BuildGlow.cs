using System.Collections.Generic;
using UnityEngine;

// Turns the glowing parts of one model on and off, like the lamp and the fire of a furnace
public class BuildGlow
{
    private readonly List<(Renderer renderer, Material[] lit, Material[] dark)> parts = new();
    private bool isLit = true;

    public BuildGlow(GameObject model, DarkMaterials darkMaterials)
    {
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            Material[] lit = renderer.sharedMaterials;
            Material[] dark = System.Array.ConvertAll(lit, darkMaterials.Get);
            parts.Add((renderer, lit, dark));
        }
    }

    public void Set(bool lit)
    {
        if (lit == isLit) return;
        isLit = lit;
        foreach (var part in parts) part.renderer.sharedMaterials = lit ? part.lit : part.dark;
    }
}

// One copy without glow of every material. All machines share them, so a machine that is off costs nothing extra to draw.
public class DarkMaterials
{
    private const string Glow = "_EMISSION";
    private readonly Dictionary<Material, Material> copies = new();

    public Material Get(Material material)
    {
        if (!material || !material.IsKeywordEnabled(Glow)) return material;
        if (copies.TryGetValue(material, out Material copy)) return copy;

        copy = new Material(material) { name = material.name + " (off)" };
        copy.DisableKeyword(Glow);
        copies.Add(material, copy);
        return copy;
    }

    public void Destroy()
    {
        foreach (Material copy in copies.Values) Object.Destroy(copy);
        copies.Clear();
    }
}
