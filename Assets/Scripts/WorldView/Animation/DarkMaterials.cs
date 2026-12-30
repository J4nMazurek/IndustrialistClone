using System.Collections.Generic;
using UnityEngine;

// One copy without glow of every material. All machines share them, so a machine that is off costs nothing extra to draw.
public class DarkMaterials
{
    private const string GlowKeyword = "_EMISSION";

    private readonly Dictionary<Material, Material> copies = new();   // by the original

    // Returns the material itself if it doesn't glow
    public Material Get(Material material)
    {
        if (!material || !material.IsKeywordEnabled(GlowKeyword)) return material;
        if (copies.TryGetValue(material, out Material copy)) return copy;

        copy = new Material(material) { name = material.name + " (off)" };
        copy.DisableKeyword(GlowKeyword);
        copies.Add(material, copy);
        return copy;
    }

    public void Destroy()
    {
        foreach (Material copy in copies.Values) Object.Destroy(copy);
        copies.Clear();
    }
}
