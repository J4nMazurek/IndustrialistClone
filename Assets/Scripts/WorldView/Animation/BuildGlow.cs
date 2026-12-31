using System;
using System.Collections.Generic;
using UnityEngine;

// Turns the glowing parts of one model on and off, like the lamp and the fire of a furnace. What its ControlBoard works,
// like the lamps and screens of a control room, is left to OperatedModel.
public class BuildGlow
{
    private class Part
    {
        public Renderer Renderer;
        public Material[] Lit;
        public Material[] Dark;
    }

    private readonly List<Part> parts = new();
    private bool isLit = true;

    public BuildGlow(GameObject model, DarkMaterials darkMaterials)
    {
        HashSet<Renderer> operated = new();
        foreach (ModelParts list in model.GetComponentsInChildren<ModelParts>(true))
            foreach (ModelPart part in list.Parts)
                if (part.Part != null && part.Kind is PartKind.Lamp or PartKind.Glow or PartKind.Screen)
                    operated.UnionWith(part.Part.GetComponentsInChildren<Renderer>(true));

        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            if (operated.Contains(renderer)) continue;
            Material[] lit = renderer.sharedMaterials;
            Material[] dark = Array.ConvertAll(lit, darkMaterials.Get);
            parts.Add(new Part { Renderer = renderer, Lit = lit, Dark = dark });
        }
    }

    public void Set(bool shouldBeLit)
    {
        if (shouldBeLit == isLit) return;
        isLit = shouldBeLit;
        foreach (Part part in parts) part.Renderer.sharedMaterials = isLit ? part.Lit : part.Dark;
    }
}
