using System.Collections.Generic;
using UnityEngine;

public class WorldController : MonoBehaviour
{
    public World world;
    public BuildRegistry buildRegistry;

    private readonly Dictionary<int, GameObject> models = new();
    private readonly Dictionary<Transform, int> modelIDs = new();   // model root to instance ID

    private void Awake()
    {
        buildRegistry.Initialize();
        world = new World();
    }

    public bool CanPlace(BuildDefinition definition, int rotation, Vector2Int position)
    {
        if (!world.CanPlace(definition, rotation, position))
            return false;
        return true;
    }

    public bool TryPlace(BuildDefinition definition, int rotation, Vector2Int position, out Build build)
    {
        if (!world.TryPlace(definition, rotation, position, out build))
            return false;

        SpawnModel(build);
        return true;
    }

    public bool Remove(int instanceID)
    {
        if (!world.Remove(instanceID))
            return false;

        if (models.Remove(instanceID, out GameObject model))
        {
            modelIDs.Remove(model.transform);
            Destroy(model);
        }

        return true;
    }

    // Finds the build a raycast hit. Falls back to the grid cell when the ray slips past the colliders.
    public bool TryGetBuild(RaycastHit hit, out int instanceID, out GameObject model)
    {
        instanceID = 0;

        for (Transform t = hit.transform; t != null; t = t.parent)
            if (modelIDs.TryGetValue(t, out instanceID))
                break;

        if (instanceID == 0)
            instanceID = world.Buildings[Mathf.FloorToInt(hit.point.x), Mathf.FloorToInt(hit.point.z)];

        return models.TryGetValue(instanceID, out model);
    }

    // World position and rotation of a build's model. Shared by placed models and the preview ghost.
    public Pose GetBuildPose(BuildDefinition definition, int rotation, Vector2Int position)
    {
        Vector2Int size = definition.GetSize(rotation);
        Vector3 center = new Vector3(position.x + size.x * 0.5f, 0f, position.y + size.y * 0.5f);

        // Keeps the prefab's own rotation, which Blender models often have
        Quaternion rot = Quaternion.Euler(0f, rotation * 90f, 0f) * definition.Prefab.transform.rotation;
        return new Pose(center, rot);
    }

    private void SpawnModel(Build build)
    {
        Pose pose = GetBuildPose(build.Definition, build.Rotation, build.Position);
        GameObject model = Instantiate(build.Definition.Prefab, pose.position, pose.rotation);
        models.Add(build.InstanceID, model);
        modelIDs.Add(model.transform, build.InstanceID);
    }
}