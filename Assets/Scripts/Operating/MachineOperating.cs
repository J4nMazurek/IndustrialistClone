using System.Collections.Generic;
using UnityEngine;

// The buttons, levers, lamps, gauges, doors, screens and rooms of all machines. Sits on "Operating" in the Hierarchy.
// WorldController tells it what was placed or removed. ControlHand lets the player use them.
[DefaultExecutionOrder(20)]   // after the world and the player have moved
public class MachineOperating : MonoBehaviour
{
    [SerializeField] private OperatingSettings settings = new();
    [SerializeField] private MachineScreens screens;
    [SerializeField] private RoomLights roomLights;

    private readonly Dictionary<int, OperatedModel> machines = new();   // by instance ID
    private readonly List<OperatedModel> near = new();

    // The ones the player can see from close by. Empty in the top-down view.
    public IReadOnlyList<OperatedModel> Near => near;

    public OperatingSettings Settings => settings;

    // The building the camera is in, or null
    public OperatedModel Inside { get; private set; }

    // The one the player drives, or null. Its cabin can be somewhere else than its room in the prefab.
    public OperatedModel Seated { get; set; }

    public OperatedModel Find(Build build) => machines.GetValueOrDefault(build.InstanceID);

    public void Add(Build build, GameObject model)
    {
        if (build.Task is PanelTask panel) PanelModel.Fill(panel, model);
        if (!model.TryGetComponent(out ModelParts parts)) return;
        OperatedModel machine = new(build, parts);
        machines.Add(build.InstanceID, machine);
        screens.Add(machine);
        roomLights.Add(machine);
    }

    // After the player changed a control panel. place is the object that holds its model.
    public void Refresh(Build build, GameObject place)
    {
        Remove(build.InstanceID);
        Add(build, place.transform.GetChild(0).gameObject);
    }

    public void Remove(int instanceID)
    {
        if (!machines.Remove(instanceID, out OperatedModel machine)) return;
        near.Remove(machine);
        if (Inside == machine) Inside = null;
        screens.Remove(machine);
        roomLights.Remove(machine);
        machine.Destroy();
    }

    private void Update()
    {
        near.Clear();
        Inside = null;
        Camera view = Camera.main;
        if (view == null) return;

        Vector3 eye = view.transform.position;
        foreach (OperatedModel machine in machines.Values)
        {
            if (machine == Seated || machine.Parts.IsInside(eye)) Inside = machine;
            bool isNear = !CameraController.IsTopDown && GetDistance(machine, eye) <= settings.Distance;
            if (isNear)
            {
                near.Add(machine);
                machine.Update(settings, eye, Time.deltaTime);
            }
            else if (machine.HasLampsForAll) machine.ShowLamps(settings);
            if (machine.Views != null) ShowViews(machine, eye, isNear);
        }
    }

    private void ShowViews(OperatedModel machine, Vector3 eye, bool isNear)
    {
        if (isNear && machine != Seated) machine.Views.ShowFrom(eye, machine.AreDoorsShut);
        else machine.Views.ShowAll();
    }

    // To the edge of its cells
    public static float GetDistance(OperatedModel machine, Vector3 point) => GetDistance(machine.Build, point);

    public static float GetDistance(Build build, Vector3 point)
    {
        Vector2 min = build.Position;
        Vector2 max = min + build.Size;
        Vector2 flat = new(point.x, point.z);
        return Vector2.Distance(flat, Vector2.Max(min, Vector2.Min(max, flat)));
    }

    // For landing from the top-down view, which should be next to a building and not in it
    public bool IsInRoom(Vector3 point)
    {
        foreach (OperatedModel machine in machines.Values)
            if (machine.Parts.HasRooms && GetDistance(machine, point) <= 0f) return true;
        return false;
    }

    private void OnDestroy()
    {
        foreach (OperatedModel machine in machines.Values) machine.Destroy();
        settings.Destroy();
    }
}
