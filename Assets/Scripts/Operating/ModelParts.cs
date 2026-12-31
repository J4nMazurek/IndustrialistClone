using System;
using UnityEngine;

// What a named part of a model is for. The names on the model start with these words: Lever_Feed, Lamp_Pump_01.
public enum PartKind { Button, Switch, Lever, Slider, Knob, Lamp, Needle, Spin, Move, Glow, Door, Screen, Light, Manual }

// One of those parts, and how it moves
[Serializable]
public class ModelPart
{
    public string Name;              // without its kind, like Pump_01
    public PartKind Kind;
    public Transform Part;
    [Tooltip("From the middle of the building: the end of a handle, or a point on the axis it turns around.")]
    public Vector3 Tip;
    [Tooltip("From the middle of the building: where it is, or where its handle points, at 100 %.")]
    public Vector3 End;
    [Tooltip("Metres from its origin to its edge. For a screen half its width and half its height.")]
    public Vector2 Reach;

    public string FullName => $"{Kind}_{Name}";
    public bool IsControl => Kind <= PartKind.Knob;   // something on the ControlBoard
    public bool IsBar => Kind == PartKind.Glow && End != Tip;   // it has an _End, so it gets longer instead of brighter
}

// The parts of a model that do something in operate mode, and the rooms inside it. Sits on the prefab of the building.
// Tools > Fill Build Menu makes the list from the names on the model, so there is nothing to fill in here.
public class ModelParts : MonoBehaviour
{
    [field: SerializeField] public ModelPart[] Parts { get; private set; } = Array.Empty<ModelPart>();

    [field: Tooltip("Boxes where the player is inside: dry, dark and with the lamps on. From the middle of the building.")]
    [field: SerializeField] public Bounds[] Rooms { get; private set; } = Array.Empty<Bounds>();

    public bool HasRooms => Rooms.Length > 0;

    public void Set(ModelPart[] parts, Bounds[] rooms)
    {
        Parts = parts;
        Rooms = rooms;
    }

    public bool IsInside(Vector3 point)
    {
        point = transform.InverseTransformPoint(point);
        foreach (Bounds room in Rooms)
            if (room.Contains(point)) return true;
        return false;
    }
}
