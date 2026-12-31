using System;
using System.Collections.Generic;
using UnityEngine;

// The lamps in buildings you can walk into. Sits on "Room lights", below "Operating".
// Every Light_ point in the model gets a real light while the player is close by. What it looks like depends on
// the first word of its name, like Light_Desk_01. How strong it is comes from the building.
public class RoomLights : MonoBehaviour
{
    [Serializable]
    public class Kind
    {
        [Tooltip("The first word after Light_ in the name. With the name of a building in front it is only for that one, " +
            "like CoalPowerPlant_Room.")]
        public string Name;
        public Color Color = Color.white;
        [Min(0f)] public float Intensity = 5f;
        [Tooltip("Metres")]
        [Min(0.1f)] public float Range = 8f;
        [Tooltip("Degrees of the cone that shines down. 0 = in all directions.")]
        [Range(0f, 179f)] public float Cone = 120f;
        [Tooltip("Metres above its point. For light that comes in through a window, which would be a bright spot on the glass.")]
        public float Raise;
        [Tooltip("Walls stop it. Without this it also shines on the ground outside. It costs more, so not for every small lamp.")]
        public bool HasShadows;
        [Tooltip("Pulses, like an alarm.")]
        public bool IsPulsing;
    }

    private class Lamp
    {
        public OperatedModel Machine;
        public Kind Kind;
        public Transform Point;
        public Func<float> GetStrength;
        public Func<float> GetAir;      // only for the light of a fire, see FlameLook
        public Light Light;
        public float Strength;
    }

    [SerializeField] private Light lightTemplate;
    [SerializeField] private MachineOperating operating;
    [Tooltip("The light goes on when the player is this close to the building, in metres.")]
    [SerializeField, Min(1f)] private float distance = 14f;
    [Tooltip("Seconds to go on or off.")]
    [SerializeField, Min(0.01f)] private float fadeTime = 0.35f;
    [Tooltip("What is left without electricity.")]
    [SerializeField, Range(0f, 1f)] private float emergencyLight = 0.12f;
    [SerializeField, Min(0.1f)] private float pulsesPerSecond = 1.1f;
    [SerializeField] private Kind[] kinds = { new() };

    private readonly List<Lamp> lamps = new();

    private void Awake() => lightTemplate.gameObject.SetActive(false);

    public void Add(OperatedModel machine)
    {
        foreach (ModelPart part in machine.Parts.Parts)
        {
            if (part.Kind != PartKind.Light || part.Part == null) continue;
            string name = part.Name.Split('_')[0];
            Kind kind = Array.Find(kinds, kind => kind.Name == $"{machine.Build.Definition.name}_{name}") ?? Array.Find(kinds, kind => kind.Name == name);
            if (kind == null) Debug.LogWarning($"Room lights has no kind {name} for {machine.Build.Definition.name}.", this);
            else lamps.Add(new Lamp { Machine = machine, Kind = kind, Point = part.Part, GetStrength = FindStrength(machine.Build, name), GetAir = FlamePart.FindAir(machine.Build.Board, name) });
        }
    }

    // The building can have a reading for it, like Light_Pool. Otherwise it's on as long as there is electricity.
    private Func<float> FindStrength(Build build, string name)
    {
        if (build.Board.TryGetReading("Light_" + name, out Func<float> get)) return get;
        return () => build.IsOn && (!build.NeedsPower || build.HasPower) ? 1f : emergencyLight;
    }

    public void Remove(OperatedModel machine)
    {
        for (int i = lamps.Count - 1; i >= 0; i--)
        {
            if (lamps[i].Machine != machine) continue;
            if (lamps[i].Light != null) Destroy(lamps[i].Light.gameObject);
            lamps.RemoveAt(i);
        }
    }

    private void Update()
    {
        Camera view = Camera.main;
        if (view == null) return;
        float pulse = 0.5f - 0.5f * Mathf.Cos(Time.time * pulsesPerSecond * 2f * Mathf.PI);
        foreach (Lamp lamp in lamps)
        {
            bool isNear = !CameraController.IsTopDown &&
                MachineOperating.GetDistance(lamp.Machine, view.transform.position) < distance;
            bool isNeeded = isNear && (lamp.Machine.Views == null || lamp.Machine.Views.IsLampNeeded(lamp.Point));
            Show(lamp, isNeeded ? lamp.GetStrength() : 0f, pulse);
        }
    }

    private void Show(Lamp lamp, float strength, float pulse)
    {
        lamp.Strength = Mathf.MoveTowards(lamp.Strength, strength, Time.deltaTime / fadeTime);
        bool isOn = lamp.Strength > 0.001f;
        if (!isOn && lamp.Light == null) return;
        if (lamp.Light == null) lamp.Light = Create(lamp);

        lamp.Light.enabled = isOn;
        lamp.Light.transform.position = GetPlace(lamp);   // some hang in something that drives
        if (lamp.GetAir != null) lamp.Light.color = operating.Settings.Flames.GetLight(lamp.GetAir());
        lamp.Light.intensity = lamp.Kind.Intensity * lamp.Strength * (lamp.Kind.IsPulsing ? pulse : 1f);
    }

    private static Vector3 GetPlace(Lamp lamp) => lamp.Point.position + Vector3.up * lamp.Kind.Raise;

    private Light Create(Lamp lamp)
    {
        Light light = Instantiate(lightTemplate, GetPlace(lamp), Quaternion.LookRotation(Vector3.down), transform);
        light.name = lamp.Point.name;
        light.type = lamp.Kind.Cone > 0f ? LightType.Spot : LightType.Point;
        light.color = lamp.Kind.Color;
        light.range = lamp.Kind.Range;
        light.shadows = lamp.Kind.HasShadows ? LightShadows.Soft : LightShadows.None;
        if (lamp.Kind.Cone > 0f)
        {
            light.spotAngle = lamp.Kind.Cone;
            light.innerSpotAngle = lamp.Kind.Cone * 0.4f;
        }
        light.gameObject.SetActive(true);
        return light;
    }
}
