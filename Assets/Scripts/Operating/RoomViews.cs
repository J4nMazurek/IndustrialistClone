using System;
using UnityEngine;
using UnityEngine.Rendering;

// What is in sight from every spot in a building, so the rest of it isn't drawn while the player is in there, and which
// lamps reach something in sight. Each room is cut into blocks of a few metres for that. Sits on the prefab of a building
// with several rooms, next to ModelParts. Tools > Find Room Views fills it in, so run that again after the model changed.
[RequireComponent(typeof(ModelParts))]
public class RoomViews : MonoBehaviour
{
    // The blocks of one room, row by row
    [Serializable]
    public class Room
    {
        public Vector2Int Blocks;   // along x and z
        public View[] Views;       // with every door open
        public View[] ShutViews;   // with every door shut
    }

    // One bit for each of the Parts and Lamps. Nothing at all = nobody can stand there, so everything is drawn.
    [Serializable]
    public class View
    {
        public uint[] Parts = Array.Empty<uint>();
        public uint[] Lamps = Array.Empty<uint>();
    }

    [Tooltip("Everything of the model that is drawn.")]
    [SerializeField] private Renderer[] parts = Array.Empty<Renderer>();
    [Tooltip("The points of the lamps.")]
    [SerializeField] private Transform[] lamps = Array.Empty<Transform>();
    [Tooltip("In the same order as in Model Parts.")]
    [SerializeField] private Room[] rooms = Array.Empty<Room>();
    [Tooltip("What can be seen from outside. The sun can throw the shadow of these through a window, so that is always drawn.")]
    [SerializeField] private View outside = new();

    private ModelParts model;
    private View shown;   // null = everything

    public bool IsInRoom => shown != null;   // and only what is in sight from there is drawn

    private void Awake() => model = GetComponent<ModelParts>();

    public void Set(Renderer[] parts, Transform[] lamps, Room[] rooms, View outside)
    {
        this.parts = parts;
        this.lamps = lamps;
        this.rooms = rooms;
        this.outside = outside;
    }

    public void ShowFrom(Vector3 eye, bool areDoorsShut) => Show(Find(eye, areDoorsShut));

    public void ShowAll() => Show(null);

    // From outside only the lamps are left out, because somebody can look in from any height
    public bool IsLampNeeded(Transform point)
    {
        int lamp = Array.IndexOf(lamps, point);
        return lamp < 0 || Has((shown ?? outside).Lamps, lamp);
    }

    private View Find(Vector3 eye, bool areDoorsShut)
    {
        int number = model.FindRoom(eye);
        if (number < 0 || number >= rooms.Length) return null;
        Room room = rooms[number];
        Vector2Int block = model.FindBlock(number, room.Blocks, eye);
        View view = (areDoorsShut ? room.ShutViews : room.Views)[block.y * room.Blocks.x + block.x];
        return view.Parts.Length > 0 ? view : null;
    }

    private void Show(View view)
    {
        if (view == shown) return;
        shown = view;
        for (int i = 0; i < parts.Length; i++)
        {
            Renderer part = parts[i];
            if (part == null) continue;
            bool isSeen = view == null || Has(view.Parts, i);
            bool hasShadow = isSeen || Has(outside.Parts, i);
            part.forceRenderingOff = !hasShadow;
            part.shadowCastingMode = isSeen ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
        }
    }

    // A view that isn't filled in has everything
    public static bool Has(uint[] bits, int number) => number / 32 >= bits.Length || (bits[number / 32] >> (number % 32) & 1) != 0;
}
