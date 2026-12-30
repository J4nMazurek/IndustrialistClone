using System;
using System.Collections.Generic;
using UnityEngine;

// Turns the glowing parts of one model on and off, like the lamp and the fire of a furnace.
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
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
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
