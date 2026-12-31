using System;
using UnityEngine;

// What a named part of a model is for. The names on the model start with these words: Lever_Feed, Lamp_Pump_01.
// The numbers are saved in the prefabs, so add new ones at the end.
public enum PartKind
{
    Button, Switch, Lever, Slider, Knob, Lamp, Needle, Spin, Move, Glow, Door, Screen, Light, Manual,
    Wheel,   // a hand wheel that is turned round several times and has some weight
    Chain,   // hangs, and does something as long as it's pulled
    Key,     // turns to its other place with a click, and back
    Cover,   // over something you shouldn't touch by accident. A click opens or shuts it.
    Selector,   // every click turns it one place on
    Plunger,  // pushed down with both hands, and only does something at the very end
    Stick,   // a joystick that leans to all sides and springs back, see StickMotion
    Gate,    // a leaf that turns open
    Seat     // to sit in and drive the machine. Not found by its name, see BuildDefinition.Seat.
}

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
    [Tooltip("The same, for a joystick that is pushed away from you.")]
    public Vector3 Forward;
    [Tooltip("Metres from its origin to its edge. For a screen half its width and half its height.")]
    public Vector2 Reach;

    public string FullName => $"{Kind}_{Name}";
    public bool IsControl => Kind is <= PartKind.Knob or (>= PartKind.Wheel and <= PartKind.Plunger);   // something on the ControlBoard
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

    private bool[] hasLamps;   // for each room

    // A control room can be in a hall, and its lamps don't count for the hall. A cabin with glass all around (Light_Cabin)
    // stays as bright as outside, or the whole factory would go dark for whoever sits in it.
    private void Awake()
    {
        hasLamps = new bool[Rooms.Length];
        foreach (ModelPart part in Parts)
        {
            if (part.Kind != PartKind.Light || part.Part == null || part.Name.StartsWith("Cabin")) continue;
            int room = FindRoom(part.Part.position);
            if (room >= 0) hasLamps[room] = true;
        }
    }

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

    // In a room with lamps of its own (Light_)
    public bool IsUnderLamps(Vector3 point)
    {
        int room = FindRoom(point);
        return room >= 0 && hasLamps[room];
    }

    // The smallest room around it, or -1
    private int FindRoom(Vector3 point)
    {
        point = transform.InverseTransformPoint(point);
        int found = -1;
        for (int i = 0; i < Rooms.Length; i++)
            if (Rooms[i].Contains(point) && (found < 0 || GetVolume(Rooms[i]) < GetVolume(Rooms[found]))) found = i;
        return found;
    }

    private static float GetVolume(Bounds room) => room.size.x * room.size.y * room.size.z;
}
