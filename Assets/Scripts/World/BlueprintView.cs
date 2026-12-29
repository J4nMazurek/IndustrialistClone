using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public enum BlueprintFocus { All, Power, Pipes }

// A building that would be placed, for the guides that show where its nodes are
public readonly struct BuildGuide
{
    public readonly BuildDefinition Definition;
    public readonly int Rotation;
    public readonly Vector2Int Position;

    public BuildGuide(BuildDefinition definition, int rotation, Vector2Int position)
    {
        Definition = definition;
        Rotation = rotation;
        Position = position;
    }
}

// How a power node should light up
public enum NodeLight { Possible, Selected, Refused }

// The x-ray look of construction mode: a darker scene with the wires, pipes and nodes drawn over it.
// Only this class knows what is shown. BlueprintMesh holds it and BlueprintPass draws it.
public class BlueprintView
{
    private const float FadeTime = 0.25f;     // seconds
    private const float Faded = 0.2f;         // what the current tool isn't about
    private const float PipeHeight = 0.5f;    // metres, the middle of a pipe
    private const float WireSpacing = 3f;     // metres between two pulses, the same as in BlueprintShader
    private const float LeastFlow = 0.5f;     // kW, less than this counts as nothing

    private static readonly Color32 InputColor = new(60, 145, 255, 255);
    private static readonly Color32 OutputColor = new(255, 140, 30, 255);
    private static readonly Color32 PowerColor = new(255, 215, 50, 255);
    private static readonly Color32 PossibleColor = new(130, 255, 90, 255);
    private static readonly Color32 SelectedColor = new(255, 250, 215, 255);
    private static readonly Color32 RefusedColor = new(255, 55, 50, 255);
    private static readonly Color32[] ItemColors =
        { new(190, 125, 255, 255), new(255, 120, 215, 255), new(150, 140, 255, 255), new(225, 185, 255, 255) };
    private static readonly Color32[] FluidColors =
        { new(40, 225, 200, 255), new(120, 245, 150, 255), new(120, 225, 250, 255), new(20, 180, 130, 255) };

    private static readonly Voltage[] Voltages = { Voltage.Low, Voltage.Medium, Voltage.High };
    private static readonly int FadeId = Shader.PropertyToID("_BlueprintFade");
    private static readonly int LayerAlphaId = Shader.PropertyToID("_LayerAlpha");
    private static readonly int StatesId = Shader.PropertyToID("_BlueprintStates");
    private static readonly int ContentsId = Shader.PropertyToID("_BlueprintContents");
    private static readonly int PicturesId = Shader.PropertyToID("_Pictures");

    // The pulses that run through a wire
    private class WirePulse
    {
        public Wire Wire;
        public float Flow;    // small changes are evened out, so it doesn't flicker
        public float Phase;   // metres
    }

    // Turned off by the player when they want to see the factory as it is.
    // Guides and lit nodes stay, because those belong to the tool in their hand.
    public bool IsEnabled { get; set; } = true;

    private static readonly int XRayId = Shader.PropertyToID("_XRayView");   // 0 to 1, for every shader

    private readonly World world;
    private readonly Material material;
    private readonly BlueprintMesh factory = new(), tool = new();
    private readonly BlueprintPass factoryPass, toolPass;
    private readonly PipeFlow pipes = new();

    private float viewFade, factoryFade, pipesAlpha = 1f, powerAlpha = 1f;
    private int factoryRevision = -1, toolRevision = -1;

    private readonly List<WirePulse> pulses = new();
    private readonly Dictionary<int, WirePulse> pulsesByID = new();
    private readonly List<PipeContents> contents = new();   // the same order as the groups of PipeFlow
    private readonly Dictionary<int, (PipeContents contents, float order)> contentsByPipe = new();
    private readonly List<(PipeContents contents, float cells)> shifts = new();
    private readonly ResourcePictures pictures;
    private bool contentsSkipped;

    private Vector4[] states = new Vector4[64];   // nothing, then the wires, then the pipe networks
    private Vector4[] contentValues = new Vector4[256];
    private GraphicsBuffer stateBuffer, contentBuffer;

    private readonly List<BuildGuide> guides = new();
    private readonly List<(Build build, NodeLight light)> lights = new();
    private bool toolChanged;

    public BlueprintView(WorldController worldController)
    {
        world = worldController.world;
        if (worldController.buildRegistry.BlueprintMaterial == null) return;
        material = new Material(worldController.buildRegistry.BlueprintMaterial);
        pictures = new ResourcePictures(material);
        material.SetTexture(PicturesId, pictures.Texture);

        // Under the ghosts and warning signs, and the tool's own markers over them
        factoryPass = new BlueprintPass(material, factory, RenderPassEvent.BeforeRenderingTransparents) { Darkens = true };
        toolPass = new BlueprintPass(material, tool, RenderPassEvent.AfterRenderingTransparents + 1);
        RenderPipelineManager.beginCameraRendering += Draw;
    }

    // Every frame
    public void Update(bool isTopDown, BlueprintFocus focus)
    {
        float step = Time.unscaledDeltaTime / FadeTime;
        viewFade = Mathf.MoveTowards(viewFade, isTopDown ? 1f : 0f, step);
        factoryFade = Mathf.MoveTowards(factoryFade, isTopDown && IsEnabled ? 1f : 0f, step);
        Shader.SetGlobalFloat(XRayId, factoryFade);   // smoke gets out of the way
        if (factoryFade <= 0f)
        {
            if (!contentsSkipped)
                foreach (PipeContents inside in contents) inside.Skip();
            contentsSkipped = true;
            return;
        }
        contentsSkipped = false;

        pipesAlpha = Mathf.MoveTowards(pipesAlpha, focus == BlueprintFocus.Power ? Faded : 1f, step);
        powerAlpha = Mathf.MoveTowards(powerAlpha, focus == BlueprintFocus.Pipes ? Faded : 1f, step);
        MovePulses(Time.deltaTime);
        for (int i = 0; i < contents.Count; i++) contents[i].Update(pipes.Groups[i].First.Network, Time.deltaTime);
    }

    // The nodes of buildings that are about to be placed. Null or empty hides them.
    public void ShowGuides(IReadOnlyList<BuildGuide> shown)
    {
        int count = shown?.Count ?? 0;
        bool same = count == guides.Count;
        for (int i = 0; same && i < count; i++)
            same = shown[i].Definition == guides[i].Definition && shown[i].Rotation == guides[i].Rotation &&
                shown[i].Position == guides[i].Position;
        if (same) return;

        guides.Clear();
        for (int i = 0; i < count; i++) guides.Add(shown[i]);
        toolChanged = true;
    }

    // Lights up the power nodes of these buildings. Null or empty clears it.
    public void LightUp(IReadOnlyList<(Build build, NodeLight light)> nodes)
    {
        int count = nodes?.Count ?? 0;
        bool same = count == lights.Count;
        for (int i = 0; same && i < count; i++) same = nodes[i] == lights[i];
        if (same) return;

        lights.Clear();
        for (int i = 0; i < count; i++) lights.Add(nodes[i]);
        toolChanged = true;
    }

    public void Dispose()
    {
        RenderPipelineManager.beginCameraRendering -= Draw;
        Shader.SetGlobalFloat(XRayId, 0f);
        factory.Dispose();
        tool.Dispose();
        stateBuffer?.Release();
        contentBuffer?.Release();
        pictures?.Dispose();
        Object.Destroy(material);
    }

    // The meshes are filled here and not in Update, so what the tools changed this frame is in them already
    private void Draw(ScriptableRenderContext context, Camera camera)
    {
        if (viewFade <= 0f || camera.cameraType != CameraType.Game || camera != Camera.main) return;

        bool showsFactory = factoryFade > 0f;
        if (showsFactory && factoryRevision != world.Revision) FillFactory();
        if (toolChanged || (guides.Count + lights.Count > 0 && toolRevision != world.Revision)) FillTool();
        if (!showsFactory && tool.IsEmpty) return;

        UploadStates();
        material.SetFloat(FadeId, Mathf.SmoothStep(0f, 1f, factoryFade));
        material.SetVector(LayerAlphaId, new Vector4(pipesAlpha * factoryFade, powerAlpha * factoryFade, viewFade));

        ScriptableRenderer renderer = camera.GetUniversalAdditionalCameraData().scriptableRenderer;
        if (showsFactory) renderer.EnqueuePass(factoryPass);
        if (!tool.IsEmpty) renderer.EnqueuePass(toolPass);
    }

    // Everything that is built. What comes first ends up underneath.
    private void FillFactory()
    {
        factoryRevision = world.Revision;
        factory.Clear();
        CollectPulses();
        pipes.Rebuild(world);
        CollectContents();

        foreach (PipeFlow.Cell cell in pipes.Cells)
            factory.Add(BlueprintMesh.Shape.Pipe, GetCenter(cell.Pipe.Position), Vector2.up, 0.5f, GetNumber(cell),
                GetColor(cell), BlueprintMesh.Layer.Pipes, 1 + pulses.Count + cell.Group);

        foreach (PipeFlow.Cell cell in pipes.Cells)
            foreach (PipeSides side in PipeSidesExtensions.Each)
            {
                if (!cell.Out.Has(side)) continue;
                Vector2 forward = side.Offset();
                factory.Add(BlueprintMesh.Shape.Arrow, GetCenter(cell.Pipe.Position) + ToWorld(forward * 0.5f), forward,
                    0.24f, cell.Order, GetColor(cell), BlueprintMesh.Layer.Pipes);
            }

        for (int i = 0; i < pulses.Count; i++) AddWire(pulses[i].Wire, 1 + i);

        foreach (Build build in world.BuildInstances.Values)
            AddPorts(factory, build.Definition, build.Rotation, build.Position, false);
        foreach (Build build in world.BuildInstances.Values)
            AddPower(factory, build.Definition, build.Rotation, build.Position,
                BlueprintMesh.Shape.Power, 0.42f, 0f, PowerColor, BlueprintMesh.Layer.Power);
        factory.Upload();
    }

    // What the current tool points out
    private void FillTool()
    {
        toolChanged = false;
        toolRevision = world.Revision;
        tool.Clear();

        foreach (BuildGuide guide in guides)
        {
            AddPorts(tool, guide.Definition, guide.Rotation, guide.Position, true);
            AddPower(tool, guide.Definition, guide.Rotation, guide.Position,
                BlueprintMesh.Shape.Power, 0.55f, 0f, PowerColor, BlueprintMesh.Layer.Guides);
        }

        foreach ((Build build, NodeLight light) in lights)
        {
            if (build == null || (build.InstanceID != 0 && !world.BuildInstances.ContainsKey(build.InstanceID))) continue;
            Color32 color = light switch
            {
                NodeLight.Selected => SelectedColor,
                NodeLight.Refused => RefusedColor,
                _ => PossibleColor
            };
            AddPower(tool, build.Definition, build.Rotation, build.Position, BlueprintMesh.Shape.Lit, 0.6f,
                light == NodeLight.Selected ? 1f : light == NodeLight.Refused ? -1f : 0f, color, BlueprintMesh.Layer.Guides);
        }
        tool.Upload();
    }

    // The inputs and outputs, on the edge of the building. The point shows which way things go.
    private void AddPorts(BlueprintMesh mesh, BuildDefinition definition, int rotation, Vector2Int position, bool isGuide)
    {
        foreach (NodeDefinition node in definition.Nodes)
        {
            Vector2Int inside = node.GetCell(definition.Size);
            Vector2Int cell = ToWorldCell(node.PipeCell, definition.Size, rotation, position);
            Vector2 outward = cell - ToWorldCell(inside, definition.Size, rotation, position);
            bool isInput = node.Direction == NodeDirection.Input;
            Color32 color = isInput ? InputColor : OutputColor;

            bool isJoined = world.TryGetPipe(cell, out Pipe pipe) && pipe.Kind == node.Kind;
            if (isGuide)
                mesh.Add(BlueprintMesh.Shape.Tile, GetCenter(cell), Vector2.up, 0.5f, isJoined ? 1f : 0f,
                    isJoined || world.IsFree(cell) ? color : RefusedColor, BlueprintMesh.Layer.Guides);

            mesh.Add(node.Kind == ResourceKind.Item ? BlueprintMesh.Shape.ItemPort : BlueprintMesh.Shape.FluidPort,
                GetCenter(cell) - ToWorld(outward * 0.5f), isInput ? -outward : outward, isGuide ? 0.62f : 0.45f,
                isGuide ? 0.9f : isJoined ? 0.15f : 0.5f, color,
                isGuide ? BlueprintMesh.Layer.Guides : BlueprintMesh.Layer.Pipes);
        }
    }

    // One marker for every voltage, in the middle of its wire points
    private static void AddPower(BlueprintMesh mesh, BuildDefinition definition, int rotation, Vector2Int position,
        BlueprintMesh.Shape shape, float halfSize, float number, Color32 color, BlueprintMesh.Layer layer)
    {
        if (definition.Power.Points.Length == 0) return;
        Vector2Int size = definition.GetSize(rotation);
        Vector3 middle = new(position.x + size.x * 0.5f, 0f, position.y + size.y * 0.5f);
        Quaternion turn = Quaternion.Euler(0f, rotation * 90f, 0f);

        foreach (Voltage voltage in Voltages)
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (WirePoint point in definition.Power.Points)
            {
                if (point.Voltage != voltage) continue;
                sum += point.Position;
                count++;
            }
            if (count > 0)
                mesh.Add(shape, middle + turn * (sum / count), Vector2.up, halfSize, number, color, layer);
        }
    }

    // One line for the whole wire, also where the model has several side by side
    private void AddWire(Wire wire, int state)
    {
        Vector3 from = wire.A.GetWireCenter(wire.VoltageA), to = wire.B.GetWireCenter(wire.VoltageB);
        Vector2 along = new(to.x - from.x, to.z - from.z);
        float length = along.magnitude;
        if (length < 0.05f) return;

        int pieces = Mathf.Clamp(Mathf.CeilToInt(length / 3f), 2, 16);
        float halfWidth = wire.Voltage switch { Voltage.Low => 0.07f, Voltage.Medium => 0.09f, _ => 0.12f };
        Vector3 last = from;
        for (int i = 1; i <= pieces; i++)
        {
            Vector3 next = Wire.GetPoint(from, to, i / (float)pieces);
            factory.AddWire(last, next, length * (i - 1) / pieces, length * i / pieces, along / length,
                halfWidth, PowerColor, BlueprintMesh.Layer.Power, state);
            last = next;
        }
    }

    // Keeps the pulses of wires that are still there, so they don't jump when something else changes
    private void CollectPulses()
    {
        pulses.Clear();
        foreach (Wire wire in world.Wires.Values)
        {
            if (!pulsesByID.TryGetValue(wire.InstanceID, out WirePulse pulse))
                pulse = new WirePulse { Wire = wire, Flow = wire.Flow };
            pulses.Add(pulse);
        }
        pulsesByID.Clear();
        foreach (WirePulse pulse in pulses) pulsesByID.Add(pulse.Wire.InstanceID, pulse);
    }

    // The same for what is inside the pipes. A network goes on with what its oldest pipe that was there before showed.
    private void CollectContents()
    {
        contents.Clear();
        foreach (PipeFlow.Group group in pipes.Groups) contents.Add(null);
        foreach ((PipeContents old, _) in contentsByPipe.Values) old.IsTaken = false;

        foreach (PipeFlow.Cell cell in pipes.Cells)
        {
            if (contents[cell.Group] != null ||
                !contentsByPipe.TryGetValue(cell.Pipe.InstanceID, out (PipeContents contents, float order) before)) continue;
            PipeContents inside = before.contents.IsTaken ? new PipeContents(before.contents) : before.contents;
            inside.IsTaken = true;
            contents[cell.Group] = inside;
            shifts.Add((inside, cell.Order - before.order));
        }
        // Only now, because the copies are made from what hasn't moved yet
        foreach ((PipeContents inside, float cells) in shifts) inside.Shift(cells);
        shifts.Clear();

        contentsByPipe.Clear();
        foreach (PipeFlow.Cell cell in pipes.Cells)
        {
            contents[cell.Group] ??= new PipeContents(cell.Pipe.Kind);
            contentsByPipe.Add(cell.Pipe.InstanceID, (contents[cell.Group], cell.Order));
        }
    }

    // What the shader has to know about a pipe, as bits: the open sides, the sides things come in and go out,
    // its place along the arrows and whether it's for fluids
    private static int GetNumber(PipeFlow.Cell cell) =>
        (int)(cell.Pipe.Connections | cell.Ports) | (int)cell.MovesIn << 4 | (int)cell.MovesOut << 8 |
        ((int)cell.Order & (PipeContents.Places - 1)) << 12 | (cell.Pipe.Kind == ResourceKind.Fluid ? 1 << 16 : 0);

    private void MovePulses(float deltaTime)
    {
        float blend = 1f - Mathf.Exp(-6f * deltaTime);
        foreach (WirePulse pulse in pulses)
        {
            // Starting, stopping and turning around show right away
            float flow = pulse.Wire.Flow;
            bool isSame = Mathf.Min(Mathf.Abs(flow), Mathf.Abs(pulse.Flow)) >= LeastFlow && flow > 0f == pulse.Flow > 0f;
            pulse.Flow = isSame ? Mathf.Lerp(pulse.Flow, flow, blend) : flow;
            float speed = Mathf.Lerp(1.5f, 9f, GetStrength(pulse.Flow)) * Mathf.Sign(pulse.Flow);
            pulse.Phase = Mathf.Repeat(pulse.Phase + speed * deltaTime, WireSpacing);
        }
    }

    // 0 to 1. From a hand crank to a power plant is a factor of thousands, so it counts the digits.
    private static float GetStrength(float flow)
    {
        flow = Mathf.Abs(flow);
        return flow < LeastFlow ? 0f : Mathf.Lerp(0.3f, 1f, Mathf.Log10(1f + flow) / 3.5f);
    }

    private void UploadStates()
    {
        int count = 1 + pulses.Count + contents.Count, slots = 0;
        foreach (PipeContents inside in contents) slots += inside.Slots;
        if (count > states.Length) states = new Vector4[Mathf.NextPowerOfTwo(count)];
        if (slots > contentValues.Length) contentValues = new Vector4[Mathf.NextPowerOfTwo(slots)];

        int next = 1;
        foreach (WirePulse pulse in pulses)
            states[next++] = new Vector4(pulse.Phase, GetStrength(pulse.Flow) * (pulse.Flow < 0f ? -1f : 1f));
        slots = 0;
        foreach (PipeContents inside in contents)
        {
            states[next++] = new Vector4(inside.Phase, inside.Strength, slots);
            inside.Write(contentValues, slots, pictures);
            slots += inside.Slots;
        }
        Upload(ref stateBuffer, StatesId, states, count);
        Upload(ref contentBuffer, ContentsId, contentValues, slots);
        pictures.Update();
    }

    private void Upload(ref GraphicsBuffer buffer, int id, Vector4[] values, int count)
    {
        if (buffer == null || buffer.count < values.Length)
        {
            buffer?.Release();
            buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, values.Length, 16);
            material.SetBuffer(id, buffer);
        }
        buffer.SetData(values, 0, 0, count);
    }

    private Color32 GetColor(PipeFlow.Cell cell) =>
        (cell.Pipe.Kind == ResourceKind.Item ? ItemColors : FluidColors)[pipes.Groups[cell.Group].Tint];

    private static Vector3 GetCenter(Vector2Int cell) => new(cell.x + 0.5f, PipeHeight, cell.y + 0.5f);
    private static Vector3 ToWorld(Vector2 direction) => new(direction.x, 0f, direction.y);

    // The same as Build does, for buildings that aren't placed yet
    private static Vector2Int ToWorldCell(Vector2Int cell, Vector2Int size, int rotation, Vector2Int position)
    {
        for (int i = 0; i < rotation; i++)
        {
            cell = new Vector2Int(cell.y, size.x - 1 - cell.x);
            size = new Vector2Int(size.y, size.x);
        }
        return position + cell;
    }
}
