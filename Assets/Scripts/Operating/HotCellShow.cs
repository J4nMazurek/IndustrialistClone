using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

// Puts the arms, grips, jaws, tray and pieces of every hot cell where its HotCellTask says, and makes its sounds.
// Sits on "Hot cells", below "Operating". The world moves in steps, so the cell is drawn a step later and smoothly.
[DefaultExecutionOrder(46)]   // after the clips have moved the model, before the player who holds an arm
public class HotCellShow : MonoBehaviour
{
    [SerializeField] private WorldController worldController;
    [SerializeField] private WorldModels models;
    [SerializeField] private MachineOperating operating;
    [SerializeField] private MachineShake shake;

    [Header("On the model")]
    [Tooltip("To the right and away from you in the gallery, in the space of the building.")]
    [SerializeField] private Vector3 right = Vector3.left;
    [SerializeField] private Vector3 ahead = Vector3.back;
    [Tooltip("Metres of the upper tube of an arm. It gets longer when the lower one doesn't reach it anymore.")]
    [SerializeField, Min(0.1f)] private float tube = 0.8f;
    [Tooltip("Seconds the grip outside takes to follow the hand.")]
    [SerializeField, Min(0.001f)] private float gripLag = 0.05f;

    [Header("The lamp on the gripper")]
    [Tooltip("Shines down on the table, so you see where the gripper is.")]
    [SerializeField] private Light lamp;
    [SerializeField, Min(0f)] private float lampStrength = 12f;

    [Header("The pieces")]
    [Tooltip("Of the band around a piece, for every slot. Brighter than the material, or you don't see it next to the glow.")]
    [SerializeField] private Color[] bands = { new(1f, 0.12f, 0.06f), new(0.1f, 0.85f, 0.15f), new(0.1f, 0.35f, 1f) };
    [Tooltip("The materials of the band start with this.")]
    [SerializeField] private string bandMaterial = "Cable";

    [Header("Sound")]
    [SerializeField] private AudioSource voice;
    [Tooltip("The ticking of the dose meter.")]
    [SerializeField] private AudioSource ticker;
    [SerializeField] private ToolSound grip;
    [SerializeField] private ToolSound sorted;
    [SerializeField] private ToolSound wrong;
    [SerializeField] private ToolSound dropped;
    [SerializeField] private ToolSound hatch;
    [SerializeField] private ToolSound tick;
    [Tooltip("Ticks per second for every µSv/h.")]
    [SerializeField, Min(0f)] private float ticks = 1.1f;

    private readonly Dictionary<int, CellModel> cells = new();   // by instance ID
    private readonly List<int> gone = new();
    private float nextSearch;

    private void LateUpdate()
    {
        if (Time.time >= nextSearch)
        {
            nextSearch = Time.time + 0.5f;
            FindCells();
        }
        lamp.enabled = false;
        foreach (CellModel cell in cells.Values)
        {
            // Nobody can look in from far away
            if (CameraController.IsTopDown || operating.Find(cell.Task.Owner) is not { } machine || !Contains(operating.Near, machine)) continue;
            cell.Show();
            if (operating.Inside == machine) Listen(cell);
        }
    }

    private static bool Contains(IReadOnlyList<OperatedModel> list, OperatedModel machine)
    {
        foreach (OperatedModel one in list)
            if (one == machine) return true;
        return false;
    }

    private void FindCells()
    {
        gone.Clear();
        foreach (int id in cells.Keys)
            if (!worldController.World.Builds.ContainsKey(id)) gone.Add(id);
        foreach (int id in gone) cells.Remove(id);
        foreach (Build build in worldController.World.Builds.Values)
            if (build.Task is HotCellTask task && !cells.ContainsKey(build.InstanceID) && models.TryGetModel(build.InstanceID, out GameObject model))
                cells.Add(build.InstanceID, new CellModel(this, task, model.GetComponentInChildren<ModelParts>().transform));
    }

    // Where the camera on the wrist is, of the arm that does something
    public bool TryGetCamera(HotCellTask task, out Vector3 place, out Quaternion turn)
    {
        foreach (CellModel cell in cells.Values)
            if (cell.Task == task)
            {
                cell.GetCamera(out place, out turn);
                return true;
            }
        (place, turn) = (default, Quaternion.identity);
        return false;
    }

    private void Listen(CellModel shown)
    {
        HotCell cell = shown.Task.Cell;
        if (shown.Grips != cell.Grips) Play(grip, 0f);
        if (shown.Right != cell.Right) Play(sorted, 0f);
        if (shown.Wrong != cell.Wrong) Play(wrong, 0f);
        if (shown.Drops != cell.Drops) Play(dropped, 0.35f);
        if (shown.Hatches != cell.Hatches) Play(hatch, 0.1f);
        shown.Count();
        if (Random.value < cell.GalleryDose * ticks * Time.deltaTime && tick.Clip != null) ticker.PlayOneShot(tick.Clip, tick.Volume * Random.Range(0.6f, 1f));
    }

    private void Play(ToolSound sound, float force)
    {
        if (sound.Clip != null) voice.PlayOneShot(sound.Clip, sound.Volume);
        if (force > 0f) shake.Kick(force);
    }

    // A part of the model with its place and turn in the prefab, in the space of the building
    private class Part
    {
        private readonly Transform model, part;

        public Vector3 Rest { get; }
        public Quaternion Turn { get; }
        public Vector3 Scale { get; }
        public Transform Transform => part;

        public Part(Transform model, Transform prefab, string name)
        {
            this.model = model;
            part = Array.Find(model.GetComponentsInChildren<Transform>(true), one => one.name == name);
            Transform rest = Array.Find(prefab.GetComponentsInChildren<Transform>(true), one => one.name == name);
            Rest = prefab.InverseTransformPoint(rest.position);
            Turn = Quaternion.Inverse(prefab.rotation) * rest.rotation;
            Scale = rest.localScale;
        }

        public void Put(Vector3 place, Quaternion turn)
        {
            part.SetPositionAndRotation(model.TransformPoint(place), model.rotation * turn * Turn);
        }
    }

    // The two tubes and the hand of one arm, on one side of the wall
    private class ArmParts
    {
        private readonly Part boom, slide, hand;
        private readonly float reach;    // from the shoulder to the hand at rest
        private readonly int longSide;   // of the upper tube
        private readonly float tube;

        public Vector3 Rest => hand.Rest;
        public Transform Hand => hand.Transform;

        public ArmParts(Transform model, Transform prefab, string arm, string hand, float tube)
        {
            this.tube = tube;
            boom = new Part(model, prefab, arm + "_Boom");
            slide = new Part(model, prefab, arm + "_Slide");
            this.hand = new Part(model, prefab, hand);
            reach = Vector3.Distance(boom.Rest, this.hand.Rest);
            Vector3 along = Quaternion.Inverse(boom.Turn) * (this.hand.Rest - boom.Rest);
            longSide = Mathf.Abs(along.x) > Mathf.Abs(along.y) && Mathf.Abs(along.x) > Mathf.Abs(along.z) ? 0 : Mathf.Abs(along.y) > Mathf.Abs(along.z) ? 1 : 2;
        }

        public void Put(Vector3 moved, Quaternion turned)
        {
            const float slideShorter = 0.24f, overlap = 0.04f;   // the lower tube ends this far from the shoulder at rest
            Vector3 place = hand.Rest + moved, way = place - boom.Rest;
            Quaternion lean = Quaternion.FromToRotation(hand.Rest - boom.Rest, way);
            boom.Put(boom.Rest, lean);
            Vector3 scale = boom.Scale;
            scale[longSide] *= Mathf.Max(1f, (way.magnitude - reach + slideShorter + overlap) / tube);
            boom.Transform.localScale = scale;
            slide.Put(place, lean);
            hand.Put(place, turned);
        }
    }

    private class CellModel
    {
        private readonly HotCellShow look;
        private readonly Transform model;
        private readonly ArmParts[] masters = new ArmParts[2], slaves = new ArmParts[2];
        private readonly Part[] jaws = new Part[4], triggers = new Part[2], cameras = new Part[2];
        private readonly Vector3[] jawEnds = new Vector3[4];
        private readonly Quaternion[] pulls = new Quaternion[2];
        private readonly Vector3[] grips = new Vector3[2];   // how far the grips are moved now
        private readonly Part tray;
        private readonly Part[] pieces;
        private int step = -1;
        private float stepAt;
        private int active = 1;   // the arm of the camera and the lamp

        public HotCellTask Task { get; }
        public int Grips { get; private set; }
        public int Right { get; private set; }
        public int Wrong { get; private set; }
        public int Drops { get; private set; }
        public int Hatches { get; private set; }

        public CellModel(HotCellShow look, HotCellTask task, Transform model)
        {
            this.look = look;
            this.model = model;
            Task = task;
            Count();
            // The places come from the prefab, because this one may have moved already
            Transform prefab = task.Prefab.GetComponentInChildren<ModelParts>(true).transform;
            Vector3 GetPoint(string name) => prefab.InverseTransformPoint(Array.Find(prefab.GetComponentsInChildren<Transform>(true), one => one.name == name).position);
            for (int i = 0; i < 2; i++)
            {
                string side = i == 0 ? "L" : "R", hand = $"Hand_{side}", slave = $"Slave_{side}";
                masters[i] = new ArmParts(model, prefab, $"Arm_{side}", hand, look.tube);
                slaves[i] = new ArmParts(model, prefab, slave, slave + "_Hand", look.tube);
                triggers[i] = new Part(model, prefab, hand + "_Trigger");
                cameras[i] = new Part(model, prefab, $"Camera_{side}");
                pulls[i] = Quaternion.FromToRotation(GetPoint(hand + "_Trigger_Tip") - triggers[i].Rest, GetPoint(hand + "_Trigger_End") - triggers[i].Rest);
                for (int j = 0; j < 2; j++)
                {
                    string jaw = $"{slave}_Jaw_0{j + 1}";
                    jaws[i * 2 + j] = new Part(model, prefab, jaw);
                    jawEnds[i * 2 + j] = GetPoint(jaw + "_End") - jaws[i * 2 + j].Rest;
                }
            }
            tray = new Part(model, prefab, "Move_Tray");
            pieces = Array.ConvertAll(task.Cell.Pieces, piece => new Part(model, prefab, piece.Info.Name));
            for (int i = 0; i < pieces.Length; i++) Paint(pieces[i].Transform, look.bands[task.Cell.Pieces[i].Info.Slot]);
        }

        private void Paint(Transform piece, Color color)
        {
            MaterialPropertyBlock paint = new();
            paint.SetColor("_BaseColor", color);
            foreach (Renderer renderer in piece.GetComponentsInChildren<Renderer>(true))
                for (int i = 0; i < renderer.sharedMaterials.Length; i++)
                    if (renderer.sharedMaterials[i].name.StartsWith(look.bandMaterial)) renderer.SetPropertyBlock(paint, i);
        }

        public void Count()
        {
            HotCell cell = Task.Cell;
            (Grips, Right, Wrong, Drops, Hatches) = (cell.Grips, cell.Right, cell.Wrong, cell.Drops, cell.Hatches);
        }

        private Vector3 ToModel(Vector3 way) => look.right * way.x + Vector3.up * way.y + look.ahead * way.z;

        public void Show()
        {
            HotCell cell = Task.Cell;
            if (step != cell.Steps) (step, stepAt) = (cell.Steps, Time.time);
            float part = Mathf.Clamp01((Time.time - stepAt) / cell.StepTime);
            for (int i = 0; i < 2; i++) ShowArm(cell, i, part);
            for (int i = 0; i < pieces.Length; i++)
            {
                CellPiece piece = cell.Pieces[i];
                pieces[i].Transform.gameObject.SetActive(piece.IsHere);
                Vector3 place = Vector3.Lerp(cell.Before.Pieces[i], cell.Now.Pieces[i], part);
                pieces[i].Put(pieces[i].Rest + ToModel(place - piece.Info.Place), Quaternion.AngleAxis(Mathf.Lerp(cell.Before.Tilts[i], cell.Now.Tilts[i], part), look.right));
            }
            tray.Put(tray.Rest + ToModel(Vector3.right * (HotCell.TrayWay * Mathf.Lerp(cell.Before.Tray, cell.Now.Tray, part))), Quaternion.identity);
        }

        private void ShowArm(HotCell cell, int i, float part)
        {
            CellArm arm = cell.Arms[i];
            Vector3 moved = ToModel(Vector3.Lerp(cell.Before.Hands[i], cell.Now.Hands[i], part) - arm.Rest);
            Quaternion turned = Quaternion.AngleAxis(Mathf.Lerp(cell.Before.Turns[i], cell.Now.Turns[i], part), Vector3.up);
            float shut = Mathf.Lerp(cell.Before.Jaws[i], cell.Now.Jaws[i], part);
            slaves[i].Put(moved, turned);
            Vector3 rest = slaves[i].Rest;
            for (int j = i * 2; j < i * 2 + 2; j++) jaws[j].Put(rest + moved + turned * (jaws[j].Rest - rest + jawEnds[j] * shut), turned);
            cameras[i].Put(rest + moved + turned * (cameras[i].Rest - rest), turned);

            // The grip is right in the hand of the player, so it doesn't wait for the arm
            Vector3 wanted = ToModel(arm.Wanted) / cell.Settings.Ratio;
            grips[i] = Vector3.Lerp(grips[i], wanted, 1f - Mathf.Exp(-Time.deltaTime / look.gripLag));
            masters[i].Put(grips[i], turned);
            triggers[i].Put(masters[i].Rest + grips[i] + turned * (triggers[i].Rest - masters[i].Rest), turned * Quaternion.Slerp(Quaternion.identity, pulls[i], arm.IsGripping ? 1f : 0f));

            if (arm.IsHeld || (arm.Piece != null && !cell.Arms[1 - i].IsHeld)) active = i;
            if (!arm.IsHeld) return;
            look.lamp.enabled = true;
            look.lamp.intensity = look.lampStrength;
            look.lamp.transform.SetPositionAndRotation(model.TransformPoint(rest + moved + Vector3.up * 0.25f), Quaternion.LookRotation(Vector3.down, model.TransformDirection(look.ahead)));
        }

        // It looks down along the jaws
        public void GetCamera(out Vector3 place, out Quaternion turn)
        {
            place = cameras[active].Transform.position;
            Transform hand = slaves[active].Hand;
            Vector3 away = Vector3.ProjectOnPlane(hand.position - place, Vector3.up).normalized;
            turn = Quaternion.LookRotation(Vector3.down * 0.94f + away * 0.35f, away);
        }
    }
}
