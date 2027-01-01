using System;
using System.Collections.Generic;
using UnityEngine;

// Puts the buttons, levers, lamps and screens of a control panel on its model, and tells ModelParts about them. From then
// on they work like those of any machine.
public static class PanelModel
{
    private const float Unit = 0.05f;       // metres
    private const string Holder = "Panel parts";
    private const string Scale = "Scale";   // Screen_Scale is what is printed around a control, and Screen_Main what it shows

    public const string ScaleEnding = "_" + Scale;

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
            Gate gate = task.FindGate(null, part.Id);
            Vector2Int size = PartShape.Of(part, task.Design).Size;
            float times = type.KeepsShape ? size.x / (float)type.PanelSize.x : 1f;
            Vector2 extra = type.KeepsShape ? Vector2.zero : (Vector2)(size - type.PanelSize) * Unit;
            placed.transform.localScale *= times;
            if (placed.TryGetComponent(out ModelParts own)) AddParts(own, placed.transform, model.transform, turn, part.Id, gate, times, extra, made);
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

    // What the prefab says is from the middle of the part, and here it has to be from the middle of the panel
    private static void AddParts(ModelParts own, Transform placed, Transform model, Quaternion turn, int id, Gate gate, float times, Vector2 extra, List<ModelPart> made)
    {
        int first = made.Count;
        foreach (ModelPart part in own.Parts)
        {
            if (part.Part == null) continue;
            bool isScreen = part.Kind == PartKind.Screen;
            made.Add(new ModelPart
            {
                Name = "P" + id + (isScreen && part.Name == Scale ? ScaleEnding : ""), Kind = part.Kind, Part = part.Part,
                Round = part.Kind is PartKind.Needle or PartKind.Knob or PartKind.Selector ? PanelTypes.GetTurn(gate) : 0f,
                Tip = Move(part.Tip), End = Move(part.End), Forward = Move(part.Forward), Reach = part.Reach * times + (isScreen ? extra / 2f : Vector2.zero)
            });
        }
        PanelStretch.Apply(placed.gameObject, turn, extra);

        // The model points straight up, and its first place is to the left of that
        foreach (ModelPart part in made.GetRange(first, made.Count - first))
            if (part.Kind == PartKind.Selector)
                part.Part.rotation = Quaternion.AngleAxis(PanelTypes.GetAngle(gate, 0f), model.TransformPoint(part.Tip) - part.Part.position) * part.Part.rotation;

        Vector3 Move(Vector3 point)
        {
            Vector3 place = placed.TransformPoint(point), onPlate = Quaternion.Inverse(turn) * (place - placed.position);
            return model.InverseTransformPoint(placed.position + turn * PanelStretch.Move(onPlate, extra));
        }
    }
}
