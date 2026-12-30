using System;
using System.Collections.Generic;
using UnityEngine;

// Tints models that are placed already, to mark them for deleting or copying. Part of PlacementPreview.
public class HighlightPreview
{
    // A tinted model and the materials it has to get back
    private class TintedModel
    {
        public Renderer[] Parts;
        public Material[][] Originals;   // for every part
    }

    private readonly PreviewMaterials materials;
    private readonly Dictionary<GameObject, TintedModel> tinted = new();
    private readonly HashSet<GameObject> wanted = new();
    private readonly List<GameObject> unwanted = new();
    private Material currentTint;

    public HighlightPreview(PreviewMaterials materials) => this.materials = materials;

    public void Hide() => Show(Array.Empty<GameObject>(), true);

    // What was tinted already is left alone, so a box can grow over a big factory without touching everything again
    public void Show(IReadOnlyList<GameObject> models, bool isDelete)
    {
        wanted.Clear();
        for (int i = 0; i < models.Count; i++)
            if (models[i]) wanted.Add(models[i]);

        RestoreUnwanted();

        Material tint = isDelete ? materials.Delete : materials.Valid;
        foreach (GameObject model in wanted) Tint(model, tint);
        currentTint = tint;
    }

    private void RestoreUnwanted()
    {
        unwanted.Clear();
        foreach (GameObject model in tinted.Keys)
            if (!wanted.Contains(model)) unwanted.Add(model);   // also when it was destroyed meanwhile

        foreach (GameObject model in unwanted)
        {
            Restore(tinted[model]);
            tinted.Remove(model);
        }
    }

    private static void Restore(TintedModel model)
    {
        for (int i = 0; i < model.Parts.Length; i++)
            if (model.Parts[i]) model.Parts[i].sharedMaterials = model.Originals[i];
    }

    private void Tint(GameObject model, Material tint)
    {
        // Pipes swap the model inside them when a neighbour changes. The new one isn't tinted yet.
        bool isKnown = tinted.TryGetValue(model, out TintedModel parts) && (parts.Parts.Length == 0 || parts.Parts[0]);
        if (isKnown && currentTint == tint) return;
        if (!isKnown)
        {
            parts = Remember(model);
            tinted[model] = parts;
        }
        foreach (Renderer part in parts.Parts)
            if (part) materials.Apply(part, tint);
    }

    private static TintedModel Remember(GameObject model)
    {
        Renderer[] parts = model.GetComponentsInChildren<Renderer>();
        return new TintedModel { Parts = parts, Originals = Array.ConvertAll(parts, part => part.sharedMaterials) };
    }

    // The middle of any of them
    public bool TryGetCenter(out Vector3 center)
    {
        center = Vector3.zero;
        foreach (GameObject model in tinted.Keys)
        {
            if (!model) continue;
            // Not its position, because that is always zero for a wire
            Renderer part = model.GetComponentInChildren<Renderer>();
            center = part ? part.bounds.center : model.transform.position;
            return true;
        }
        return false;
    }
}
