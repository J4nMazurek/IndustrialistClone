using System;
using System.Collections.Generic;
using UnityEngine;

// Puts the buttons, levers, lamps and screens of a control panel on its model, and tells ModelParts about them. From then
// on they work like those of any machine.
public static class PanelModel
{
    private const float Unit = 0.05f;       // metres
    private const string Holder = "Panel parts";

    // Again after every change
    public static void Fill(PanelTask task, GameObject model)
    {
        if (!model.TryGetComponent(out ModelParts parts)) parts = model.AddComponent<ModelParts>();
        Transform old = model.transform.Find(Holder);
        if (old != null)
        {
            old.name = "";   // Destroy waits until the end of the frame
            old.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(old.gameObject);
        }
        Transform holder = new GameObject(Holder).transform;
        holder.SetParent(model.transform, false);

        List<ModelPart> made = new();
        foreach (CircuitPart part in task.Design.Parts)
        {
            if (!GateTypes.TryFind(part.Type, out GateType type) || task.Definition.Parts == null) continue;
            GameObject prefab = task.Definition.Parts.Find(type.Key);
            if (prefab == null || !TryFindPlace(task, model.transform, part, out Vector3 place, out Quaternion turn)) continue;
            GameObject placed = UnityEngine.Object.Instantiate(prefab, place, turn * prefab.transform.rotation, holder);
            if (type.Key == PanelTypes.Label) Widen(placed, part.Settings[0] / type.PanelSize.x, turn);
            if (placed.TryGetComponent(out ModelParts own)) AddParts(own, model.transform, part.Id, made);
        }
        parts.Set(made.ToArray(), parts.Rooms, parts.RoomTurn, parts.Walls);
    }

    // The middle of the part on its plate. A plate has its y up and its z out of it, towards the player, so its x points to
    // the left of the player.
    private static bool TryFindPlace(PanelTask task, Transform model, CircuitPart part, out Vector3 place, out Quaternion turn)
    {
        Vector2Int size = PartShape.Of(part, task.Design).Size;
        Vector2Int corner = part.Position;
        place = default;
        turn = default;
        int number = 0;
        Vector2Int[] plates = task.Definition.Plates;
        while (number < plates.Length - 1 && corner.y >= plates[number].y) corner.y -= plates[number++].y;
        Transform plate = Array.Find(model.GetComponentsInChildren<Transform>(), one => one.name == $"Plate_{number + 1:00}");
        if (plate == null) return false;
        Vector2 middle = ((Vector2)corner + (Vector2)size / 2f - (Vector2)plates[number] / 2f) * Unit;
        place = plate.position + plate.rotation * new Vector3(-middle.x, middle.y, 0f);
        // The parts lie on their back. The front of a model is along its z, and that is the side towards the player.
        turn = Quaternion.LookRotation(plate.rotation * Vector3.down, plate.rotation * Vector3.forward);
        return true;
    }

    private static void Widen(GameObject label, float times, Quaternion turn)
    {
        Vector3 along = label.transform.InverseTransformDirection(turn * Vector3.right);
        Vector3 scale = label.transform.localScale;
        label.transform.localScale = Vector3.Scale(scale, Vector3.one + new Vector3(Mathf.Abs(along.x), Mathf.Abs(along.y), Mathf.Abs(along.z)) * (times - 1f));
    }

    // What the prefab says is from the middle of the part, and here it has to be from the middle of the panel
    private static void AddParts(ModelParts own, Transform model, int id, List<ModelPart> made)
    {
        foreach (ModelPart part in own.Parts)
        {
            if (part.Part == null) continue;
            Vector3 scale = own.transform.localScale;
            made.Add(new ModelPart
            {
                Name = "P" + id, Round = part.Kind == PartKind.Needle ? PanelTypes.DialTurn : 0f, Kind = part.Kind, Part = part.Part, Tip = Move(part.Tip), End = Move(part.End), Forward = Move(part.Forward),
                Reach = part.Kind == PartKind.Screen ? new Vector2(part.Reach.x * Mathf.Max(scale.x, scale.y, scale.z), part.Reach.y) : part.Reach
            });
        }

        Vector3 Move(Vector3 point) => model.InverseTransformPoint(own.transform.TransformPoint(point));
    }
}
