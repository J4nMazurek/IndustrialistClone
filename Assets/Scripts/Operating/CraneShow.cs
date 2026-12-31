using System;
using System.Collections.Generic;
using UnityEngine;

// Puts the bridge, trolley, rope and hook of a crane you can ride in where its CraneTask says, with what hangs on it.
// Sits on "Cranes", below "Operating". The world moves in steps, so everything here is drawn a step later and smoothly.
[DefaultExecutionOrder(46)]   // after the clips have moved the model, before the player in the seat
public class CraneShow : MonoBehaviour
{
    [SerializeField] private WorldController worldController;
    [SerializeField] private WorldModels models;
    [SerializeField] private MachineShake shake;
    [SerializeField] private MachineOperating operating;
    [SerializeField] private AudioSource voice;

    [Header("On the model")]
    [Tooltip("The way the cabin looks, and to its right, in the space of the building.")]
    [SerializeField] private Vector3 ahead = Vector3.right;
    [SerializeField] private Vector3 side = Vector3.back;
    [SerializeField] private string bridgeName = "CabBridge";
    [SerializeField] private string trolleyName = "CabTrolley";
    [SerializeField] private string ropeName = "CabRope";
    [SerializeField] private string hookName = "CabHook";
    [SerializeField] private string magnetName = "CabMagnet";

    [Header("Sound")]
    [Tooltip("The magnet takes or lets go of something.")]
    [SerializeField] private AudioClip clamp;
    [SerializeField, Range(0f, 1f)] private float clampVolume = 0.7f;
    [Tooltip("The load is put down or hits something.")]
    [SerializeField] private AudioClip bump;
    [SerializeField, Range(0f, 1f)] private float bumpVolume = 0.7f;
    [Tooltip("The order of the driver is done.")]
    [SerializeField] private AudioClip placed;
    [SerializeField, Range(0f, 1f)] private float placedVolume = 0.5f;
    [Tooltip("Metres from which you don't hear it anymore.")]
    [SerializeField, Min(1f)] private float distance = 45f;

    private readonly Dictionary<int, CraneModel> cranes = new();   // by instance ID
    private readonly List<int> gone = new();
    private float nextSearch;

    private void LateUpdate()
    {
        if (Time.time >= nextSearch)
        {
            nextSearch = Time.time + 0.5f;
            FindCranes();
        }
        foreach (CraneModel crane in cranes.Values)
        {
            crane.Show();
            Listen(crane);
        }
    }

    private void FindCranes()
    {
        gone.Clear();
        foreach (int id in cranes.Keys)
            if (!worldController.World.Builds.ContainsKey(id)) gone.Add(id);
        foreach (int id in gone) cranes.Remove(id);
        foreach (Build build in worldController.World.Builds.Values)
            if (build.Task is CraneTask task && !cranes.ContainsKey(build.InstanceID) && models.TryGetModel(build.InstanceID, out GameObject model))
                cranes.Add(build.InstanceID, new CraneModel(this, task, model.GetComponentInChildren<ModelParts>().transform));
    }

    private void Listen(CraneModel shown)
    {
        Crane crane = shown.Task.Crane;
        if (shown.Clamps != crane.Clamps) Play(clamp, clampVolume, shown, 0.25f);
        if (shown.Bumps != crane.Bumps) Play(bump, bumpVolume, shown, 0.6f);
        if (shown.Placed != crane.Yard.Placed) Play(placed, placedVolume, shown, 0f);
        (shown.Clamps, shown.Bumps, shown.Placed) = (crane.Clamps, crane.Bumps, crane.Yard.Placed);
    }

    private void Play(AudioClip clip, float volume, CraneModel shown, float force)
    {
        Camera view = Camera.main;
        if (clip == null || view == null) return;
        float nearness = 1f - Mathf.Clamp01(Vector3.Distance(view.transform.position, shown.HookPosition) / distance);
        voice.PlayOneShot(clip, volume * nearness);
        if (operating.Seated != null && operating.Seated.Build.Task == shown.Task) shake.Kick(force);
    }

    private class CraneModel
    {
        private readonly CraneShow look;
        private readonly Transform model, bridge, trolley, rope, hook;
        private readonly Vector3 bridgeRest, trolleyRest, ropeRest, hookRest;   // in the space of the building
        private readonly Quaternion ropeTurn, hookTurn;                        // the same
        private readonly Vector3 ropeScale;
        private readonly int ropeAxis;        // which of its own axes is its length
        private readonly float ropeLength;    // at rest
        private readonly float ropeToMagnet;  // from the end of the rope to the lower side of the magnet
        private readonly Transform[] loads;
        private readonly Vector3[] loadRest;
        private readonly Quaternion[] loadTurn;
        private int step = -1;
        private float stepAt;

        public CraneTask Task { get; }
        public int Clamps { get; set; }
        public int Bumps { get; set; }
        public int Placed { get; set; }
        public Vector3 HookPosition => hook.position;

        public CraneModel(CraneShow look, CraneTask task, Transform model)
        {
            this.look = look;
            this.model = model;
            Task = task;
            (Clamps, Bumps, Placed) = (task.Crane.Clamps, task.Crane.Bumps, task.Crane.Yard.Placed);
            // The prefab, because this one may have moved already
            Transform[] parts = model.GetComponentsInChildren<Transform>(true);
            Transform prefab = task.Prefab.GetComponentInChildren<ModelParts>(true).transform;
            Transform[] rest = prefab.GetComponentsInChildren<Transform>(true);
            Transform Find(string name) => Array.Find(parts, part => part.name == name);
            Transform FindRest(string name) => Array.Find(rest, part => part.name == name);
            Vector3 GetPlace(string name) => prefab.InverseTransformPoint(FindRest(name).position);
            Quaternion GetTurn(string name) => Quaternion.Inverse(prefab.rotation) * FindRest(name).rotation;

            (bridge, trolley, rope, hook) = (Find(look.bridgeName), Find(look.trolleyName), Find(look.ropeName), Find(look.hookName));
            (bridgeRest, trolleyRest, ropeRest, hookRest) = (GetPlace(look.bridgeName), GetPlace(look.trolleyName), GetPlace(look.ropeName), GetPlace(look.hookName));
            (ropeTurn, hookTurn) = (GetTurn(look.ropeName), GetTurn(look.hookName));
            ropeScale = FindRest(look.ropeName).localScale;
            Bounds ropeBounds = GetBounds(FindRest(look.ropeName), prefab);
            ropeLength = ropeRest.y - ropeBounds.min.y;
            ropeToMagnet = ropeBounds.min.y - GetBounds(FindRest(look.magnetName), prefab).min.y;
            Vector3 down = FindRest(look.ropeName).InverseTransformDirection(prefab.TransformDirection(Vector3.down));
            ropeAxis = Mathf.Abs(down.x) > 0.7f ? 0 : Mathf.Abs(down.y) > 0.7f ? 1 : 2;

            CraneYard.Load[] all = task.Crane.Yard.Loads;
            loads = Array.ConvertAll(all, load => Find(load.Info.Name));
            loadRest = Array.ConvertAll(all, load => GetPlace(load.Info.Name));
            loadTurn = Array.ConvertAll(all, load => GetTurn(load.Info.Name));
        }

        private static Bounds GetBounds(Transform part, Transform root)
        {
            Bounds bounds = part.GetComponentInChildren<Renderer>(true).bounds;
            return new Bounds(root.InverseTransformPoint(bounds.center), bounds.size);
        }

        public void Show()
        {
            Crane crane = Task.Crane;
            if (step != crane.Steps) (step, stepAt) = (crane.Steps, Time.time);
            Crane.Pose pose = Crane.Pose.Lerp(crane.Before, crane.Now, Mathf.Clamp01((Time.time - stepAt) / crane.StepTime));

            Vector3 along = look.ahead * pose.Trolley.y, across = look.side * pose.Trolley.x;
            Place(bridge, bridgeRest + along);
            Place(trolley, trolleyRest + along + across);

            // The rope points at the hook, however far that swings
            Vector3 top = ropeRest + along + across;
            float rest = Task.Settings.HookParked;
            Vector3 end = new Vector3(top.x, ropeRest.y - ropeLength + pose.Hook - rest, top.z) + look.ahead * pose.Swing.y + look.side * pose.Swing.x;
            Vector3 line = end - top;
            Quaternion lean = Quaternion.FromToRotation(Vector3.down, line);
            Place(rope, top);
            rope.rotation = model.rotation * lean * ropeTurn;
            Vector3 scale = ropeScale;
            scale[ropeAxis] *= line.magnitude / ropeLength;
            rope.localScale = scale;

            Vector3 hookFromEnd = hookRest - (ropeRest + Vector3.down * ropeLength);
            Place(hook, end + lean * hookFromEnd);
            hook.rotation = model.rotation * lean * hookTurn;
            ShowLoads(crane, pose, end + lean * (Vector3.down * ropeToMagnet), lean);
        }

        private void ShowLoads(Crane crane, Crane.Pose pose, Vector3 magnet, Quaternion lean)
        {
            CraneYard.Load[] all = crane.Yard.Loads;
            for (int i = 0; i < loads.Length; i++)
            {
                Vector2 moved = all[i].Place - all[i].Info.Place;
                if (all[i] != crane.Load)
                {
                    Place(loads[i], loadRest[i] + look.ahead * moved.y + look.side * moved.x + Vector3.up * all[i].Foot);
                    loads[i].rotation = model.rotation * loadTurn[i];
                    continue;
                }
                // It hangs straight again when it stands on something
                Quaternion turn = crane.IsResting ? Quaternion.identity : lean;
                Vector2 grip = all[i].Place - crane.Now.HookPlace;
                Place(loads[i], magnet + turn * (look.ahead * grip.y + look.side * grip.x + Vector3.down * all[i].Info.Height));
                loads[i].rotation = model.rotation * turn * loadTurn[i];
            }
        }

        private void Place(Transform part, Vector3 place) => part.position = model.TransformPoint(place);
    }
}
