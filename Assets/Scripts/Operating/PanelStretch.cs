using System.Collections.Generic;
using UnityEngine;

// Gives a screen on a control panel another shape without stretching it: everything on its left side moves to the left and
// everything on its right side to the right, and the same up and down. So the edge stays as wide and screws stay round.
public static class PanelStretch
{
    private const float Middle = 0.0005f;   // metres, what is closer to the middle stays there

    private static readonly Dictionary<(Mesh mesh, Vector3 key, Vector2 extra), Mesh> made = new();   // shared by all of that size

    // part lies on its plate, turn has its x to the right and its z down. extra is how many metres wider and higher.
    public static void Apply(GameObject part, Quaternion turn, Vector2 extra)
    {
        if (extra == Vector2.zero) return;
        Matrix4x4 toPlate = Matrix4x4.TRS(part.transform.position, turn, Vector3.one).inverse;
        Transform[] all = part.GetComponentsInChildren<Transform>(true);
        Matrix4x4[] before = System.Array.ConvertAll(all, one => toPlate * one.localToWorldMatrix);
        for (int i = 0; i < all.Length; i++)   // parents come first
        {
            Vector3 place = before[i].GetColumn(3), moved = Move(place, extra);
            all[i].position = toPlate.inverse.MultiplyPoint3x4(moved);
            if (!all[i].TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) continue;
            Matrix4x4 after = before[i];
            after.SetColumn(3, new Vector4(moved.x, moved.y, moved.z, 1f));
            filter.sharedMesh = GetMesh(filter.sharedMesh, before[i], after, extra);
        }
    }

    public static Vector3 Move(Vector3 place, Vector2 extra) => new(place.x + Side(place.x) * extra.x / 2f, place.y, place.z + Side(place.z) * extra.y / 2f);

    private static float Side(float value) => Mathf.Abs(value) < Middle ? 0f : Mathf.Sign(value);

    private static Mesh GetMesh(Mesh mesh, Matrix4x4 before, Matrix4x4 after, Vector2 extra)
    {
        Vector3 place = before.GetColumn(3);
        Vector3 key = new(Mathf.Round(place.x * 2000f), Mathf.Round(place.y * 2000f), Mathf.Round(place.z * 2000f));   // the same mesh can be in two places
        if (made.TryGetValue((mesh, key, extra), out Mesh known) && known != null) return known;

        Mesh stretched = Object.Instantiate(mesh);
        stretched.name = mesh.name + " stretched";
        Vector3[] points = mesh.vertices;
        Matrix4x4 back = after.inverse;
        for (int i = 0; i < points.Length; i++) points[i] = back.MultiplyPoint3x4(Move(before.MultiplyPoint3x4(points[i]), extra));
        stretched.vertices = points;
        stretched.RecalculateBounds();
        made[(mesh, key, extra)] = stretched;
        return stretched;
    }
}
