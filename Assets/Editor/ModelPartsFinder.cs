using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Part of Tools > Fill Build Menu. Finds the parts of a building that do something in operate mode by their names,
// like Lever_Feed or Screen_Main, and lists them on the prefab (ModelParts). Boxes named COL_ become colliders and
// boxes named INSIDE_ become rooms, so the player can walk into the building.
public static class ModelPartsFinder
{
    private const string ColliderName = "COL_", RoomName = "INSIDE_", SlopeName = "Slope", BaseName = "COL_Base", EdgeName = "Edge";

    public static void Fill(BuildDefinition definition)
    {
        if (definition.Prefab == null || !HasParts(definition.Prefab.transform)) return;

        string path = AssetDatabase.GetAssetPath(definition.Prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Fill(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    public static bool HasParts(Transform root)
    {
        foreach (Transform part in root.GetComponentsInChildren<Transform>(true))
            if (part.name.StartsWith(ColliderName) || part.name.StartsWith(RoomName) || TryGetKind(part.name, out _)) return true;
        return false;
    }

    private static bool TryGetKind(string name, out PartKind kind)
    {
        kind = default;
        int end = name.IndexOf('_');
        return end > 0 && !name.EndsWith("_Tip") && !name.EndsWith("_End") && !name.EndsWith("_Forward") && Enum.TryParse(name.Substring(0, end), out kind);
    }

    public static void Fill(GameObject root)
    {
        // From the last time, see TryAddSlope and AddBase
        foreach (Transform old in root.GetComponentsInChildren<Transform>(true))
            if (old.name is SlopeName or EdgeName) UnityEngine.Object.DestroyImmediate(old.gameObject);

        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        List<ModelPart> parts = new();
        List<Bounds> rooms = new();
        float roomTurn = 0f;
        bool hasOwnColliders = false;

        foreach (Transform part in all)
        {
            if (part.name.StartsWith(ColliderName))
            {
                AddCollider(part);
                RemoveRenderer(part);
                hasOwnColliders = true;
            }
            else if (part.name.StartsWith(RoomName))
            {
                if (rooms.Count == 0) roomTurn = FindTurn(part, root.transform);
                rooms.Add(GetRoom(part, root.transform, roomTurn));
                RemoveRenderer(part);
            }
            else if (TryGetKind(part.name, out PartKind kind))
            {
                parts.Add(CreatePart(part, kind, root.transform, all));
                if (kind == PartKind.Door) AddCollider(part);
            }
        }

        ClearStairs(root.transform);
        foreach (ModelPart door in parts)
            if (door.Kind == PartKind.Door) DoorwayCutter.Cut(root.transform, door.Part, ColliderName);

        // The one box around the whole building would keep the player out
        if (hasOwnColliders && root.TryGetComponent(out BoxCollider box)) UnityEngine.Object.DestroyImmediate(box);

        if (!root.TryGetComponent(out ModelParts list)) list = root.AddComponent<ModelParts>();
        list.Set(parts.ToArray(), rooms.ToArray(), roomTurn, FindSlantedWalls(all, root.transform, rooms, roomTurn));
    }

    private static ModelPart CreatePart(Transform part, PartKind kind, Transform root, Transform[] all)
    {
        Vector3 Find(string ending)
        {
            Transform point = Array.Find(all, other => other.name == part.name + ending);
            if (point == null && NeedsPoint(kind, ending)) Debug.LogWarning($"{root.name} has no {part.name}{ending}.", root);
            return root.InverseTransformPoint(point != null ? point.position : part.position);
        }

        return new ModelPart
        {
            Name = part.name.Substring(part.name.IndexOf('_') + 1),
            Kind = kind,
            Part = part,
            Tip = Find("_Tip"),
            End = Find("_End"),
            Forward = kind == PartKind.Stick ? Find("_Forward") : Vector3.zero,
            Reach = kind == PartKind.Screen ? GetScreenReach(part) : GetReach(part)
        };
    }

    private static bool NeedsPoint(PartKind kind, string ending) => kind switch
    {
        PartKind.Lever or PartKind.Switch or PartKind.Cover or PartKind.Stick => true,
        PartKind.Button or PartKind.Slider or PartKind.Move or PartKind.Door or PartKind.Plunger => ending == "_End",
        PartKind.Knob or PartKind.Needle or PartKind.Spin or PartKind.Key or PartKind.Selector => ending == "_Tip",
        _ => false
    };

    private static Vector2 GetReach(Transform part)
    {
        float size = 0.05f;
        foreach (MeshFilter mesh in part.GetComponentsInChildren<MeshFilter>())
        {
            Vector3 extents = Vector3.Scale(mesh.sharedMesh.bounds.extents, mesh.transform.lossyScale);
            size = Mathf.Max(size, Mathf.Min(Mathf.Abs(extents.x), 1f), Mathf.Min(Mathf.Abs(extents.y), 1f), Mathf.Min(Mathf.Abs(extents.z), 1f));
        }
        return new Vector2(size, size);
    }

    // Half its width and height. Its UV says which side is which.
    private static Vector2 GetScreenReach(Transform part)
    {
        Mesh mesh = part.GetComponentInChildren<MeshFilter>().sharedMesh;
        Vector3[] corners = mesh.vertices;
        Vector2[] uv = mesh.uv;
        int Find(Func<Vector2, float> howFar)
        {
            int best = 0;
            for (int i = 1; i < uv.Length; i++)
                if (howFar(uv[i]) > howFar(uv[best])) best = i;
            return best;
        }
        // A tube is curved and a round one has no corners, so take three points far apart and work out how many metres
        // the whole picture is from there
        int corner = Find(point => -point.x - point.y), right = Find(point => point.x - point.y), top = Find(point => point.y - point.x);
        Vector3 wayRight = part.TransformPoint(corners[right]) - part.TransformPoint(corners[corner]), wayTop = part.TransformPoint(corners[top]) - part.TransformPoint(corners[corner]);
        Vector2 uvRight = uv[right] - uv[corner], uvTop = uv[top] - uv[corner];
        float area = uvRight.x * uvTop.y - uvRight.y * uvTop.x;
        Vector3 width = (wayRight * uvTop.y - wayTop * uvRight.y) / area, height = (wayTop * uvRight.x - wayRight * uvTop.x) / area;
        return new Vector2(width.magnitude, height.magnitude) * 0.5f;
    }

    private static void AddCollider(Transform part)
    {
        Mesh mesh = part.GetComponent<MeshFilter>().sharedMesh;
        Bounds bounds = mesh.bounds;
        foreach (Collider old in part.GetComponents<Collider>()) UnityEngine.Object.DestroyImmediate(old);   // a wall with a doorway has several
        if (TryAddSlope(part, mesh)) return;
        if (part.name == BaseName && IsStraightBox(mesh) && TryAddBase(part, mesh)) return;
        if (!IsStraightBox(mesh))
        {
            MeshCollider turned = part.gameObject.AddComponent<MeshCollider>();
            turned.sharedMesh = mesh;
            turned.convex = true;
            return;
        }
        BoxCollider box = part.gameObject.AddComponent<BoxCollider>();
        box.center = bounds.center;
        box.size = bounds.size;
    }

    // The model can have boxes that are turned, and then its bounds are larger than the box
    private static bool IsStraightBox(Mesh mesh)
    {
        const float allowed = 0.002f;
        Bounds bounds = mesh.bounds;
        foreach (Vector3 vertex in mesh.vertices)
            for (int axis = 0; axis < 3; axis++)
                if (Mathf.Abs(Mathf.Abs(vertex[axis] - bounds.center[axis]) - bounds.extents[axis]) > allowed) return false;
        return true;
    }

    // Degrees, from the way one of its walls faces
    private static float FindTurn(Transform room, Transform root)
    {
        foreach (Vector3 normal in room.GetComponent<MeshFilter>().sharedMesh.normals)
        {
            Vector3 way = root.InverseTransformDirection(room.TransformDirection(normal));
            if (Mathf.Abs(way.y) > 0.1f) continue;
            float turn = Mathf.Repeat(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg + 45f, 90f) - 45f;
            return Mathf.Abs(turn) < 0.05f ? 0f : turn;
        }
        return 0f;
    }

    // A room is a box, but its corners can be cut off. The colliders of the walls say where.
    private static RoomWall[] FindSlantedWalls(Transform[] all, Transform root, List<Bounds> rooms, float turn)
    {
        const float leastHeight = 1.5f, nearRoom = 0.5f;
        Quaternion back = Quaternion.Euler(0f, -turn, 0f);
        List<RoomWall> walls = new();
        foreach (Transform part in all)
        {
            if (!part.name.StartsWith(ColliderName)) continue;
            Mesh mesh = part.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] corners = Array.ConvertAll(mesh.vertices, vertex => back * root.InverseTransformPoint(part.TransformPoint(vertex)));
            Bounds box = new(corners[0], Vector3.zero);
            foreach (Vector3 corner in corners) box.Encapsulate(corner);
            if (box.size.y < leastHeight) continue;

            for (int room = 0; room < rooms.Count; room++)
            {
                Bounds near = rooms[room];
                near.Expand(nearRoom * 2f);
                if (!near.Contains(box.center)) continue;
                foreach (Vector3 normal in mesh.normals)
                {
                    Vector3 way = back * root.InverseTransformDirection(part.TransformDirection(normal));
                    if (TryGetWall(corners, way, rooms[room], out float distance) && !walls.Exists(IsSame))
                        walls.Add(new RoomWall { Room = room, Out = way, Distance = distance });

                    bool IsSame(RoomWall wall) => wall.Room == room && Vector3.Dot(wall.Out, way) > 0.999f && wall.Distance <= distance + 0.01f;
                }
            }
        }
        return walls.ToArray();
    }

    // Only the long side of a wall at the edge that isn't straight in the room, not something that stands in it
    private static bool TryGetWall(Vector3[] corners, Vector3 way, Bounds room, out float distance)
    {
        const float mostThickness = 1.2f, straight = 0.02f, atEdge = 0.7f;
        distance = float.MaxValue;
        if (Mathf.Abs(way.y) > straight || Mathf.Abs(way.x) < straight || Mathf.Abs(way.z) < straight) return false;
        float outside = float.MinValue;
        foreach (Vector3 corner in corners)
        {
            float far = Vector3.Dot(corner - room.center, way);
            distance = Mathf.Min(distance, far);
            outside = Mathf.Max(outside, far);
        }
        return outside - distance <= mostThickness && distance > Mathf.Min(room.extents.x, room.extents.z) * atEdge;
    }

    private static Bounds GetRoom(Transform part, Transform root, float turn)
    {
        Quaternion back = Quaternion.Euler(0f, -turn, 0f);
        Vector3[] vertices = part.GetComponent<MeshFilter>().sharedMesh.vertices;
        Bounds bounds = new(Place(vertices[0]), Vector3.zero);
        foreach (Vector3 vertex in vertices) bounds.Encapsulate(Place(vertex));
        return bounds;

        Vector3 Place(Vector3 vertex) => back * root.InverseTransformPoint(part.TransformPoint(vertex));
    }

    // The slab below a building has an edge that is just too steep for the round foot of the player to walk up to. So the
    // outer part of the box slopes down to the ground.
    private static bool TryAddBase(Transform part, Mesh mesh)
    {
        const float width = 0.4f, thickness = 0.2f, highest = 0.3f;
        Bounds slab = new(part.TransformPoint(mesh.vertices[0]), Vector3.zero);
        foreach (Vector3 corner in mesh.vertices) slab.Encapsulate(part.TransformPoint(corner));
        float height = slab.size.y;
        if (height > highest || Mathf.Min(slab.size.x, slab.size.z) < width * 3f) return false;

        BoxCollider middle = part.gameObject.AddComponent<BoxCollider>();
        middle.center = part.InverseTransformPoint(slab.center);
        Vector3 size = part.InverseTransformVector(slab.size - new Vector3(width * 2f, 0f, width * 2f));
        middle.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));

        foreach (Vector3 side in new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left })
        {
            Vector3 up = (Vector3.up * width + side * height).normalized, down = side * width + Vector3.down * height;
            float reach = Mathf.Abs(Vector3.Dot(slab.extents, side)), length = Mathf.Abs(Vector3.Dot(slab.size, Vector3.Cross(Vector3.up, side)));
            Vector3 surface = slab.center + side * (reach - width * 0.5f);
            Transform edge = new GameObject(EdgeName).transform;
            edge.SetParent(part, false);
            edge.SetPositionAndRotation(surface - up * (thickness * 0.5f), Quaternion.LookRotation(down, up));
            edge.gameObject.AddComponent<BoxCollider>().size = new Vector3(length - width * 2f, thickness, down.magnitude) / edge.lossyScale.x;
        }
        return true;
    }

    // Stairs have a box that leans, but its lean is in the mesh and not in its transform. So it gets a child that is
    // turned, or the stairs would be a solid block. Stairs go on into the ground, so there is no edge to trip over.
    private static bool TryAddSlope(Transform part, Mesh mesh)
    {
        const float straight = 0.999f, intoGround = 0.45f, nearGround = 0.6f, narrow = 0.5f;
        Vector3 along = Vector3.zero, up = Vector3.zero;
        foreach (Vector3 normal in mesh.normals)
        {
            Vector3 way = part.TransformDirection(normal);
            if (way.y > up.y) up = way;
        }
        Vector3 own = part.InverseTransformDirection(up);
        float most = Mathf.Max(Mathf.Abs(own.x), Mathf.Abs(own.y), Mathf.Abs(own.z));
        if (most > straight || up.y < 0.5f) return false;   // it's flat, or its transform leans along
        foreach (Vector3 normal in mesh.normals)
        {
            Vector3 way = part.TransformDirection(normal);
            if (Mathf.Abs(Vector3.Dot(way, up)) < 0.01f && way.y < along.y) along = way;   // down along the slope
        }
        if (along == Vector3.zero) return false;

        Quaternion turn = Quaternion.LookRotation(along, up);
        Vector3 origin = part.position;
        Bounds box = new(Quaternion.Inverse(turn) * (part.TransformPoint(mesh.vertices[0]) - origin), Vector3.zero);
        foreach (Vector3 corner in mesh.vertices) box.Encapsulate(Quaternion.Inverse(turn) * (part.TransformPoint(corner) - origin));
        float foot = (origin + turn * new Vector3(0f, box.max.y, box.max.z)).y;
        if (box.size.x > narrow)
        {
            if (foot < nearGround) box.max += Vector3.forward * intoGround;
        }
        else
        {
            // A railing leans forward with all of its height, right in the way of who comes to the foot of the stairs
            float ahead = box.size.y * new Vector2(up.x, up.z).magnitude / up.y;
            box.max -= Vector3.forward * Mathf.Min(ahead, box.size.z * 0.5f);
        }

        Transform slope = new GameObject(SlopeName).transform;
        slope.SetParent(part, false);
        slope.SetPositionAndRotation(origin + turn * box.center, turn);
        slope.gameObject.AddComponent<BoxCollider>().size = box.size / slope.lossyScale.x;
        return true;
    }

    // The floors are cut in boxes along a coarse grid, and that leaves splinters at the edge of the opening for the stairs:
    // enough to stop somebody of a metre wide. Whatever is that small above a flight goes.
    private static void ClearStairs(Transform root)
    {
        const float splinter = 0.55f, headroom = 2.2f, narrow = 0.5f;
        BoxCollider[] boxes = root.GetComponentsInChildren<BoxCollider>(true);
        foreach (BoxCollider flight in boxes)
        {
            if (flight == null || flight.name != SlopeName || flight.size.x < narrow) continue;
            foreach (BoxCollider box in boxes)
            {
                if (box == null || box.name == SlopeName || !box.name.StartsWith(ColliderName)) continue;
                Vector3 size = box.transform.TransformVector(box.size), middle = flight.transform.InverseTransformPoint(box.transform.TransformPoint(box.center));
                if (Mathf.Abs(size.x) > splinter || Mathf.Abs(size.z) > splinter) continue;
                bool isAbove = middle.y > 0f && middle.y < headroom && Mathf.Abs(middle.x) < flight.size.x * 0.5f && Mathf.Abs(middle.z) < flight.size.z * 0.5f;
                if (isAbove) UnityEngine.Object.DestroyImmediate(box);
            }
        }
    }

    private static void RemoveRenderer(Transform part)
    {
        if (part.TryGetComponent(out MeshRenderer renderer)) UnityEngine.Object.DestroyImmediate(renderer);
    }
}
