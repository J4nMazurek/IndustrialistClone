using UnityEngine;

public class PlacementPreview : MonoBehaviour
{
    [SerializeField] Material previewMaterial;
    [SerializeField, ColorUsage(true, true)] Color validColor   = new Color(0.2f, 0.7f, 2.5f, 1f);
    [SerializeField, ColorUsage(true, true)] Color invalidColor = new Color(2.5f, 0.2f, 0.2f, 1f);

    static readonly int ColorId = Shader.PropertyToID("_Color");

    GameObject ghost;
    Material runtimeMat;
    bool? lastValid;

    void Awake() => runtimeMat = new Material(previewMaterial);

    public void Show(BuildDefinition build)
    {
        Hide();
        ghost = Instantiate(build.Prefab);
        foreach (var c in ghost.GetComponentsInChildren<Collider>()) c.enabled = false;   // don't block raycasts
        foreach (var r in ghost.GetComponentsInChildren<Renderer>())
        {
            var mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = runtimeMat;
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        lastValid = null;
    }

    public void UpdatePreview(Pose pose, bool canPlace)
    {
        if (!ghost) return;
        ghost.transform.SetPositionAndRotation(pose.position, pose.rotation);
        if (lastValid != canPlace)
        {
            runtimeMat.SetColor(ColorId, canPlace ? validColor : invalidColor);
            lastValid = canPlace;
        }
    }

    public void Hide()
    {
        if (ghost) Destroy(ghost);
        ghost = null;
    }
}