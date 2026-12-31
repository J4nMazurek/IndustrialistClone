using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Tools > Find Room Views
// Fills in RoomViews on every building that has it: it looks around from about every metre where a player can stand, and
// writes down what is in sight for each block of a room, once with all doors open and once with all of them shut.
// Everything else that moves hides nothing.
public static class RoomViewsFinder
{
    // One renderer of the model
    private class Piece
    {
        public Renderer Renderer;
        public Mesh All, Opaque;                          // each as one submesh. No Opaque = it hides nothing.
        public bool IsDoor;                               // only hides something while it's shut
        public MeshCollider Wall;                         // the same, for the light of the lamps
        public readonly List<Matrix4x4> Places = new();   // where its animations put it
    }

    private const float BlockSize = 2.5f, Step = 1f, Edge = 0.02f, FarAway = 5000f;
    private const float LeastHeadroom = 1.7f;       // or it is a gap between two floors
    private const float OutsideStep = 4f, OutsideReach = 14f;   // as far as Room Lights shine
    private const int Pixels = 768, LeastPixels = 2, RaysPerPoint = 100;
    private const float LeastLit = 0.001f;          // share of what is in sight
    private const int Transparent = 2450;           // render queue. Cut out decals and gratings also hide nothing.

    private static readonly float[] EyeHeights = { 0.7f, 1.5f, 2.4f };   // sliding, walking, jumping
    private static readonly float[] BelowLamp = { 0.3f, 0.8f, 1.3f };    // its own point can be in its housing or in the ceiling
    private static readonly float[] OutsideHeights = { 1.5f, 6f, 14f };
    private static readonly Vector3[] Sides = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.up, Vector3.down };

    [MenuItem("Tools/Find Room Views")]
    public static void FindAll()
    {
        foreach (string id in AssetDatabase.FindAssets("t:BuildDefinition"))
        {
            BuildDefinition definition = AssetDatabase.LoadAssetAtPath<BuildDefinition>(AssetDatabase.GUIDToAssetPath(id));
            if (definition.Prefab != null && definition.Prefab.GetComponentInChildren<RoomViews>(true) != null) Find(definition);
        }
    }

    public static void Find(BuildDefinition definition)
    {
        string path = AssetDatabase.GetAssetPath(definition.Prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        GameObject copy = Object.Instantiate(definition.Prefab, Vector3.one * FarAway, Quaternion.identity);
        copy.hideFlags = HideFlags.DontSave;
        try
        {
            Fill(definition, copy, root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            Object.DestroyImmediate(copy);
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // Looks around in the copy, and writes it down for the same parts of the prefab
    private static void Fill(BuildDefinition definition, GameObject copy, GameObject root)
    {
        ModelParts parts = copy.GetComponentInChildren<ModelParts>();
        Transform[] own = copy.GetComponentsInChildren<Transform>(true), saved = root.GetComponentsInChildren<Transform>(true);
        Dictionary<Transform, Transform> inPrefab = new();
        for (int i = 0; i < own.Length; i++) inPrefab[own[i]] = saved[i];

        Physics.SyncTransforms();
        Vector2Int[] blocks = Array.ConvertAll(parts.Rooms, room => new Vector2Int(Mathf.CeilToInt(room.size.x / BlockSize), Mathf.CeilToInt(room.size.z / BlockSize)));
        List<Vector3>[][] points = new List<Vector3>[blocks.Length][];
        for (int i = 0; i < blocks.Length; i++) points[i] = FindPoints(parts, i, blocks[i]);
        List<Vector3> pointsOutside = FindPointsOutside(copy);

        List<Piece> pieces = CreatePieces(definition, copy, parts);
        foreach (Collider collider in copy.GetComponentsInChildren<Collider>()) collider.enabled = false;
        AddColliders(pieces, copy.transform);
        Physics.SyncTransforms();
        Transform[] lamps = parts.Parts.Where(part => part.Kind == PartKind.Light && part.Part != null).Select(part => part.Part).ToArray();

        RoomViews.Room[] rooms = new RoomViews.Room[blocks.Length];
        for (int i = 0; i < rooms.Length; i++)
        {
            rooms[i] = new RoomViews.Room { Blocks = blocks[i], Views = Array.ConvertAll(points[i], from => FindView(from, false)), ShutViews = Array.ConvertAll(points[i], from => FindView(from, true)) };
            string counts = string.Join(", ", rooms[i].ShutViews.Where(view => view.Parts.Length > 0).Select(view => $"{Count(view.Parts, pieces.Count)}/{Count(view.Lamps, lamps.Length)}"));
            Debug.Log($"{definition.name}, room {i}: of {pieces.Count} parts and {lamps.Length} lamps, with the doors shut each block sees {counts}.");
        }
        RoomViews.View outside = FindView(pointsOutside, false);
        Debug.Log($"{definition.name}, outside: {Count(outside.Parts, pieces.Count)}/{Count(outside.Lamps, lamps.Length)}.");
        root.GetComponentInChildren<RoomViews>(true).Set(pieces.ConvertAll(piece => inPrefab[piece.Renderer.transform].GetComponent<Renderer>()).ToArray(),
            Array.ConvertAll(lamps, lamp => inPrefab[lamp]), rooms, outside);

        RoomViews.View FindView(List<Vector3> from, bool areDoorsShut)
        {
            if (from.Count == 0) return new RoomViews.View();
            foreach (Piece piece in pieces)
                if (piece.Wall != null && piece.IsDoor) piece.Wall.enabled = areDoorsShut;
            return new RoomViews.View { Parts = ToBits(Look(pieces, from, areDoorsShut)), Lamps = ToBits(FindLit(lamps, from)) };
        }
    }

    private static uint[] ToBits(bool[] all)
    {
        uint[] bits = new uint[(all.Length + 31) / 32];
        for (int i = 0; i < all.Length; i++)
            if (all[i]) bits[i / 32] |= 1u << (i % 32);
        return bits;
    }

    private static int Count(uint[] bits, int all) => Enumerable.Range(0, all).Count(number => RoomViews.Has(bits, number));

    // Everywhere a player can have their eyes, for each block of a room
    private static List<Vector3>[] FindPoints(ModelParts parts, int room, Vector2Int blocks)
    {
        List<Vector3>[] points = new List<Vector3>[blocks.x * blocks.y];
        for (int i = 0; i < points.Length; i++) points[i] = new List<Vector3>();
        Bounds box = parts.Rooms[room];
        Quaternion turn = Quaternion.Euler(0f, parts.RoomTurn, 0f);
        Vector2 size = new(box.size.x / blocks.x, box.size.z / blocks.y);
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 corner = new(box.min.x + i % blocks.x * size.x, box.min.z + i / blocks.x * size.y);
            foreach (float x in GetSteps(corner.x + Edge, corner.x + size.x - Edge))
                foreach (float z in GetSteps(corner.y + Edge, corner.y + size.y - Edge))
                    AddPoints(points[i], parts, room, parts.transform.TransformPoint(turn * new Vector3(x, box.max.y - Edge, z)), box.size.y);
        }
        return points;
    }

    private static void AddPoints(List<Vector3> points, ModelParts parts, int room, Vector3 top, float height)
    {
        foreach (RaycastHit floor in Physics.RaycastAll(top, Vector3.down, height + 1f))
        {
            if (floor.normal.y < 0.5f || Physics.Raycast(floor.point + Vector3.up * 0.05f, Vector3.up, LeastHeadroom)) continue;
            foreach (float up in EyeHeights)
            {
                Vector3 eye = floor.point + Vector3.up * up;
                if (parts.FindRoom(eye) == room && !Physics.CheckSphere(eye, 0.1f)) points.Add(eye);
            }
        }
    }

    // Both ends, and about every metre between them
    private static IEnumerable<float> GetSteps(float from, float to)
    {
        int count = Mathf.Max(1, Mathf.CeilToInt((to - from) / Step));
        for (int i = 0; i <= count; i++) yield return Mathf.Lerp(from, to, (float)i / count);
    }

    private static List<Vector3> FindPointsOutside(GameObject copy)
    {
        Bounds box = new(copy.transform.position, Vector3.zero);
        foreach (Renderer part in copy.GetComponentsInChildren<Renderer>()) box.Encapsulate(part.bounds);
        List<Vector3> points = new();
        for (float x = box.min.x - OutsideReach; x <= box.max.x + OutsideReach; x += OutsideStep)
            for (float z = box.min.z - OutsideReach; z <= box.max.z + OutsideReach; z += OutsideStep)
                foreach (float height in OutsideHeights)
                {
                    Vector3 eye = new(x, copy.transform.position.y + height, z);
                    if (!box.Contains(eye)) points.Add(eye);
                }
        return points;
    }

    private static List<Piece> CreatePieces(BuildDefinition definition, GameObject copy, ModelParts parts)
    {
        HashSet<Transform> moving = new();
        foreach (ModelPart part in parts.Parts)
            if (part.Part != null) moving.UnionWith(part.Part.GetComponentsInChildren<Transform>(true));

        List<Transform> doors = parts.Parts.Where(part => part.Kind == PartKind.Door && part.Part != null).Select(part => part.Part).ToList();

        List<Piece> pieces = new();
        foreach (MeshRenderer renderer in copy.GetComponentsInChildren<MeshRenderer>())
        {
            if (!renderer.enabled || renderer.shadowCastingMode != ShadowCastingMode.On) continue;
            if (!renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) continue;
            Piece piece = new() { Renderer = renderer, All = Join(filter.sharedMesh, renderer.sharedMaterials, _ => true) };
            piece.Places.Add(renderer.localToWorldMatrix);
            pieces.Add(piece);
        }
        AddPlacesOfParts(pieces, parts);
        AddPlacesOfClips(pieces, definition, copy);

        foreach (Piece piece in pieces)
        {
            piece.IsDoor = doors.Exists(door => piece.Renderer.transform.IsChildOf(door));
            if (!piece.IsDoor && (piece.Places.Count > 1 || moving.Contains(piece.Renderer.transform))) continue;
            piece.Opaque = Join(piece.Renderer.GetComponent<MeshFilter>().sharedMesh, piece.Renderer.sharedMaterials, material => material.renderQueue < Transparent);
        }
        return pieces;
    }

    // The other end of what a control or a gauge moves
    private static void AddPlacesOfParts(List<Piece> pieces, ModelParts parts)
    {
        foreach (ModelPart part in parts.Parts)
        {
            if (part.Kind is not (PartKind.Move or PartKind.Door) || part.Part == null) continue;
            Matrix4x4 way = Matrix4x4.Translate(parts.transform.TransformVector(part.End - parts.transform.InverseTransformPoint(part.Part.position)));
            foreach (Piece piece in pieces)
                if (piece.Renderer.transform.IsChildOf(part.Part)) piece.Places.Add(way * piece.Renderer.localToWorldMatrix);
        }
    }

    private static void AddPlacesOfClips(List<Piece> pieces, BuildDefinition definition, GameObject copy)
    {
        const int moments = 12;
        Transform model = copy.GetComponentInChildren<Animator>() is { } animator ? animator.transform : copy.transform;
        Vector3 place = model.position;
        foreach (FieldInfo field in typeof(BuildClips).GetFields())
        {
            if (field.FieldType != typeof(AnimationClip) || field.GetValue(definition.Clips) is not AnimationClip clip || clip == null) continue;
            for (int i = 0; i < moments; i++)
            {
                clip.SampleAnimation(model.gameObject, clip.length * i / moments);
                model.position = place;   // the clips also have the root
                foreach (Piece piece in pieces)
                    if (!piece.Places.Exists(old => IsSame(old, piece.Renderer.localToWorldMatrix))) piece.Places.Add(piece.Renderer.localToWorldMatrix);
            }
        }
    }

    private static bool IsSame(Matrix4x4 a, Matrix4x4 b)
    {
        const float allowed = 0.01f;
        for (int i = 0; i < 16; i++)
            if (Mathf.Abs(a[i] - b[i]) > allowed) return false;
        return true;
    }

    // With the back too for materials that show it
    private static Mesh Join(Mesh mesh, Material[] materials, Predicate<Material> isIn)
    {
        List<int> corners = new();
        for (int i = 0; i < Mathf.Min(mesh.subMeshCount, materials.Length); i++)
        {
            if (materials[i] == null || !isIn(materials[i])) continue;
            int[] triangles = mesh.GetTriangles(i);
            corners.AddRange(triangles);
            if (materials[i].HasFloat("_Cull") && materials[i].GetFloat("_Cull") == (float)CullMode.Off) corners.AddRange(triangles.Reverse());
        }
        if (corners.Count == 0) return null;
        Mesh joined = new() { indexFormat = IndexFormat.UInt32, vertices = mesh.vertices, hideFlags = HideFlags.DontSave };
        joined.SetIndices(corners, MeshTopology.Triangles, 0);
        return joined;
    }

    // Which pieces are in sight from any of these points
    private static bool[] Look(List<Piece> pieces, List<Vector3> points, bool areDoorsShut)
    {
        const int pointsPerTurn = 40;
        RenderTexture target = new(Pixels, Pixels, 32, RenderTextureFormat.R8);
        Material material = new(Shader.Find("Hidden/Part Number"));
        using ComputeBuffer counts = new(pieces.Count, sizeof(uint));
        counts.SetData(new uint[pieces.Count]);
        using CommandBuffer commands = new();
        Matrix4x4 lens = Matrix4x4.Perspective(90f, 1f, 0.05f, 200f);
        Plane[] edges = new Plane[6];
        Bounds[][] boxes = pieces.Select(piece => piece.Places.Select(place => GeometryUtility.CalculateBounds(GetCorners(piece.All.bounds), place)).ToArray()).ToArray();

        for (int i = 0; i < points.Count; i++)
        {
            foreach (Vector3 side in Sides)
            {
                Quaternion turn = Quaternion.LookRotation(side, side.y == 0f ? Vector3.up : Vector3.forward);
                Matrix4x4 view = Matrix4x4.TRS(points[i], turn, new Vector3(1f, 1f, -1f)).inverse;
                GeometryUtility.CalculateFrustumPlanes(lens * view, edges);
                commands.SetRenderTarget(target);
                commands.ClearRenderTarget(true, false, Color.clear);
                commands.SetViewProjectionMatrices(view, lens);
                commands.SetRandomWriteTarget(1, counts);
                for (int number = 0; number < pieces.Count; number++)
                    if (pieces[number].Opaque != null && (areDoorsShut || !pieces[number].IsDoor) && GeometryUtility.TestPlanesAABB(edges, boxes[number][0]))
                        commands.DrawMesh(pieces[number].Opaque, pieces[number].Places[0], material, 0, 0);
                for (int number = 0; number < pieces.Count; number++)
                {
                    commands.SetGlobalInt("_Part", number);
                    for (int place = 0; place < boxes[number].Length; place++)
                        if (GeometryUtility.TestPlanesAABB(edges, boxes[number][place])) commands.DrawMesh(pieces[number].All, pieces[number].Places[place], material, 0, 1);
                }
                commands.ClearRandomWriteTargets();
            }
            if (i % pointsPerTurn != pointsPerTurn - 1 && i != points.Count - 1) continue;
            Graphics.ExecuteCommandBuffer(commands);
            commands.Clear();
        }
        uint[] pixels = new uint[pieces.Count];
        counts.GetData(pixels);
        target.Release();
        Object.DestroyImmediate(material);
        return Array.ConvertAll(pixels, count => count >= LeastPixels);
    }

    private static Vector3[] GetCorners(Bounds box)
    {
        Vector3[] corners = new Vector3[8];
        for (int i = 0; i < 8; i++)
            corners[i] = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1));
        return corners;
    }

    // Light goes through glass, so not the colliders to walk against
    private static void AddColliders(List<Piece> pieces, Transform parent)
    {
        foreach (Piece piece in pieces)
        {
            if (piece.Opaque == null) continue;
            GameObject wall = new("Wall") { hideFlags = HideFlags.DontSave };
            wall.transform.SetPositionAndRotation(piece.Renderer.transform.position, piece.Renderer.transform.rotation);
            wall.transform.localScale = piece.Renderer.transform.lossyScale;
            wall.transform.SetParent(parent, true);
            piece.Wall = wall.AddComponent<MeshCollider>();
            piece.Wall.sharedMesh = piece.Opaque;
        }
    }

    // Which lamps shine on something in sight
    private static bool[] FindLit(Transform[] lamps, List<Vector3> points)
    {
        bool old = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        int[] lit = new int[lamps.Length];
        int all = 0;
        System.Random random = new(1);
        foreach (Vector3 eye in points)
            for (int ray = 0; ray < RaysPerPoint; ray++)
            {
                Vector3 way = new((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f);
                if (!Physics.Raycast(eye, way.normalized, out RaycastHit hit, 100f)) continue;
                all++;
                Vector3 place = hit.point - way.normalized * 0.02f;
                for (int i = 0; i < lamps.Length; i++)
                    if (Array.Exists(BelowLamp, down => !Physics.Linecast(place, lamps[i].position + Vector3.down * down))) lit[i]++;
            }
        Physics.queriesHitBackfaces = old;
        return Array.ConvertAll(lit, count => count >= all * LeastLit);
    }
}
