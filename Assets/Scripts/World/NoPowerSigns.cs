using System.Collections.Generic;
using UnityEngine;

// The warning signs above machines that stand still without power. They always face the camera.
public class NoPowerSigns
{
    private const float RefreshTime = 0.2f;
    private const float Size = 1.3f;     // metres
    private const float Height = 0.9f;   // of its middle above the machine

    private readonly Dictionary<int, Transform> signs = new();   // by instance ID
    private readonly Sprite sprite;
    private float nextRefresh;

    public NoPowerSigns(Sprite sprite) => this.sprite = sprite;

    public void Update(World world, IReadOnlyDictionary<int, GameObject> models)
    {
        if (sprite == null) return;
        if (Time.time >= nextRefresh)
        {
            nextRefresh = Time.time + RefreshTime;
            foreach (Build build in world.BuildInstances.Values) Set(build, IsNeeded(build), models);
        }

        if (signs.Count == 0 || Camera.main == null) return;
        Quaternion facing = Camera.main.transform.rotation;
        foreach (Transform sign in signs.Values) sign.rotation = facing;
    }

    public void Remove(int instanceID)
    {
        if (signs.Remove(instanceID, out Transform sign)) Object.Destroy(sign.gameObject);
    }

    // A machine that isn't joined to any power source needs one, even while it waits for something else.
    // Being wired to other machines isn't enough, because a whole chain can be without a source.
    private static bool IsNeeded(Build build) => build.NeedsPower &&
        (!build.HasSource || build.GetStatus(out _) == BuildStatus.NoPower);

    private void Set(Build build, bool needed, IReadOnlyDictionary<int, GameObject> models)
    {
        if (needed == signs.ContainsKey(build.InstanceID)) return;
        if (!needed)
        {
            Remove(build.InstanceID);
            return;
        }
        if (!models.TryGetValue(build.InstanceID, out GameObject model)) return;

        float top = 0f;
        foreach (Renderer part in model.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, part.bounds.max.y);

        SpriteRenderer sign = new GameObject("No power").AddComponent<SpriteRenderer>();
        sign.sprite = sprite;
        sign.transform.position = model.transform.position + Vector3.up * (top + Height);
        sign.transform.localScale = Vector3.one * (Size / sprite.bounds.size.y);
        signs.Add(build.InstanceID, sign.transform);
    }
}
