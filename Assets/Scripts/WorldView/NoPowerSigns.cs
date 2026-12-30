using System.Collections.Generic;
using UnityEngine;

// The warning signs above machines without power. Sits on "No power signs" in the Hierarchy.
// The sign itself is the child "Sign": change its picture, size and colour there.
[DefaultExecutionOrder(50)]   // after the camera has moved
public class NoPowerSigns : MonoBehaviour
{
    [SerializeField] private WorldController worldController;
    [SerializeField] private SpriteRenderer signTemplate;
    [Tooltip("Metres above the machine.")]
    [SerializeField, Min(0f)] private float height = 0.9f;
    [SerializeField, Min(0f)] private float refreshTime = 0.2f;

    private readonly Dictionary<int, Transform> signs = new();   // by instance ID
    private float nextRefresh;

    private void Awake() => signTemplate.gameObject.SetActive(false);

    private void LateUpdate()
    {
        if (Time.time >= nextRefresh)
        {
            nextRefresh = Time.time + refreshTime;
            Refresh();
        }
        FaceCamera();
    }

    public void Remove(int instanceID)
    {
        if (signs.Remove(instanceID, out Transform sign)) Destroy(sign.gameObject);
    }

    private void Refresh()
    {
        foreach (Build build in worldController.World.Builds.Values)
        {
            bool hasSign = signs.ContainsKey(build.InstanceID);
            bool needsSign = NeedsSign(build);
            if (needsSign && !hasSign) Add(build);
            else if (hasSign && !needsSign) Remove(build.InstanceID);
        }
    }

    // A machine that isn't joined to any power source gets one too, even while it waits for something else.
    // Being wired to other machines isn't enough, because a whole chain can be without a source.
    private static bool NeedsSign(Build build) => build.NeedsPower &&
        (!build.HasSource || build.GetStatus(out _) == BuildStatus.NoPower);

    private void Add(Build build)
    {
        if (!worldController.Models.TryGetModel(build.InstanceID, out GameObject model)) return;

        SpriteRenderer sign = Instantiate(signTemplate, transform);
        sign.transform.position = model.transform.position + Vector3.up * (GetTop(model) + height);
        sign.gameObject.SetActive(true);
        signs.Add(build.InstanceID, sign.transform);
    }

    private static float GetTop(GameObject model)
    {
        float top = 0f;
        foreach (Renderer part in model.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, part.bounds.max.y);
        return top;
    }

    private void FaceCamera()
    {
        if (signs.Count == 0 || Camera.main == null) return;
        Quaternion facing = Camera.main.transform.rotation;
        foreach (Transform sign in signs.Values) sign.rotation = facing;
    }
}
