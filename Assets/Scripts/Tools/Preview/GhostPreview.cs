using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The see-through copies of prefabs that show what would be placed. Part of PlacementPreview.
public class GhostPreview
{
    private class GhostModel
    {
        public GameObject Prefab;
        public GameObject Instance;
        public Renderer[] Renderers;
        public Material Material;
        public bool IsShown;
        public int? OpenPorts;
    }

    private readonly PreviewMaterials materials;
    private readonly List<GhostModel> shown = new();
    private readonly Dictionary<GameObject, Stack<GhostModel>> spares = new();   // not needed now, by prefab

    public GhostPreview(PreviewMaterials materials) => this.materials = materials;

    // Reuses the ghosts of the call before, because this can change every frame
    public void Show(IReadOnlyList<Ghost> ghosts)
    {
        PutAllAside();
        for (int i = 0; i < ghosts.Count; i++) shown.Add(Place(ghosts[i]));

        foreach (Stack<GhostModel> models in spares.Values)
            foreach (GhostModel model in models) SetShown(model, false);
    }

    private void PutAllAside()
    {
        // Backwards, so every ghost gets the same model again and nothing has to move
        for (int i = shown.Count - 1; i >= 0; i--)
        {
            GameObject prefab = shown[i].Prefab;
            if (!spares.TryGetValue(prefab, out Stack<GhostModel> models))
            {
                models = new Stack<GhostModel>();
                spares.Add(prefab, models);
            }
            models.Push(shown[i]);
        }
        shown.Clear();
    }

    private GhostModel Place(Ghost ghost)
    {
        bool hasSpare = spares.TryGetValue(ghost.Model, out Stack<GhostModel> models) && models.Count > 0;
        GhostModel model = hasSpare ? models.Pop() : Create(ghost.Model);
        Transform place = model.Instance.transform;
        place.SetPositionAndRotation(ghost.Pose.position, ghost.Pose.rotation);
        place.localScale = ghost.Scale;
        SetMaterial(model, ghost.IsValid ? materials.Valid : materials.Invalid);
        if (ghost.OpenPorts is int openPorts && model.OpenPorts != openPorts)
            FixtureCaps.Show(model.Instance.transform, openPorts);
        model.OpenPorts = ghost.OpenPorts;
        SetShown(model, true);
        return model;
    }

    private static GhostModel Create(GameObject prefab)
    {
        GameObject instance = Object.Instantiate(prefab);
        // Ghosts must not get in the way of what the cursor points at
        foreach (Collider collider in instance.GetComponentsInChildren<Collider>()) collider.enabled = false;
        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
        foreach (Renderer renderer in renderers) renderer.shadowCastingMode = ShadowCastingMode.Off;
        return new GhostModel { Prefab = prefab, Instance = instance, Renderers = renderers, IsShown = true };
    }

    private void SetMaterial(GhostModel model, Material material)
    {
        if (model.Material == material) return;
        model.Material = material;
        foreach (Renderer renderer in model.Renderers) materials.Apply(renderer, material);
    }

    private static void SetShown(GhostModel model, bool isShown)
    {
        if (model.IsShown == isShown) return;
        model.IsShown = isShown;
        model.Instance.SetActive(isShown);
    }

    // Removes them all, spares too
    public void Clear()
    {
        foreach (GhostModel model in shown) Object.Destroy(model.Instance);
        foreach (Stack<GhostModel> models in spares.Values)
            foreach (GhostModel model in models) Object.Destroy(model.Instance);
        shown.Clear();
        spares.Clear();
    }

    // Close to the ghost under the cursor, which is the last one
    public bool TryGetCenter(out Vector3 center)
    {
        center = Vector3.zero;
        if (shown.Count == 0) return false;
        GameObject last = shown[shown.Count - 1].Instance;
        if (!last) return false;
        center = last.transform.position + Vector3.up * 0.5f;
        return true;
    }
}
