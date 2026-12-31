using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// What the current tool is about. The rest is faded.
public enum XRayFocus { All, Power, Pipes, Data }

// The x-ray look of construction mode: a darker scene with the wires, pipes and nodes drawn over it.
// Sits on "X-ray view" in the Hierarchy. XRayWorld is what is built, XRayToolMarks what the tool points out.
[DefaultExecutionOrder(100)]   // after the tools, so it fades with what they are about in this frame
public class XRayView : MonoBehaviour
{
    [SerializeField] private WorldController worldController;
    [Tooltip("A copy of it gets the settings below, so there is nothing to change on the material.")]
    [SerializeField] private Material material;

    [Header("Fading")]
    [Tooltip("Seconds.")]
    [SerializeField, Min(0.01f)] private float fadeTime = 0.25f;
    [Tooltip("How much is left of the pipes while you place wires, and of the wires while you place pipes.")]
    [SerializeField, Range(0f, 1f)] private float otherLayers = 0.2f;

    [Header("Background")]
    [Tooltip("What the scene is multiplied with. Darker = a darker scene, white = no change.")]
    [SerializeField] private Color sceneTint = new(0.36f, 0.43f, 0.56f);
    [SerializeField] private Color gridColor = new(0.55f, 0.75f, 1f, 0.1f);

    [Header("Lines and markers")]
    [SerializeField] private XRayLook look = new();
    [SerializeField] private WirePulseSettings wirePulses = new();
    [SerializeField] private PipeContentsSettings pipeContents = new();

    // 0 to 1, how far it is faded in. Shaders read the same number as _XRayView, so smoke and rain can make room.
    [NoAutoStaticsCleanup]
    public static float Strength { get; private set; }

    // Turned off by the player when they want to see the factory as it is.
    // Guides and lit nodes stay, because those belong to the tool in their hand.
    public bool IsEnabled { get; set; } = true;

    public XRayFocus Focus { get; set; }

    private static readonly int StrengthId = Shader.PropertyToID("_XRayView");
    private static readonly int BackgroundFadeId = Shader.PropertyToID("_BackgroundFade");
    private static readonly int LayerAlphaId = Shader.PropertyToID("_LayerAlpha");
    private static readonly int SceneTintId = Shader.PropertyToID("_SceneTint");
    private static readonly int GridColorId = Shader.PropertyToID("_GridColor");
    private static readonly int ArrowSizeId = Shader.PropertyToID("_ArrowSize");
    private static readonly int PulseSpacingId = Shader.PropertyToID("_PulseSpacing");
    private static readonly int PulseBrightnessId = Shader.PropertyToID("_PulseBrightness");
    private static readonly int PictureSizeId = Shader.PropertyToID("_PictureSize");
    private static readonly int FullColorId = Shader.PropertyToID("_FullColor");

    private Material materialCopy;
    private XRayWorld factory;
    private XRayToolMarks toolMarks;
    private XRayPass factoryPass;
    private XRayPass toolPass;

    private float toolStrength;   // like Strength, but the player can't turn it off
    private float pipesStrength;
    private float powerStrength;
    private float dataStrength;

    private void OnEnable()
    {
        materialCopy = new Material(material);
        factory = new XRayWorld(materialCopy, look, wirePulses, pipeContents);
        toolMarks = new XRayToolMarks(look, factory.PortPictures);

        // Under the ghosts and warning signs, and the tool's own markers over them
        factoryPass = new XRayPass(materialCopy, factory.Mesh, RenderPassEvent.BeforeRenderingTransparents, true);
        toolPass = new XRayPass(materialCopy, toolMarks.Mesh, RenderPassEvent.AfterRenderingTransparents + 1, false);

        SetStrength(0f);
        toolStrength = 0f;
        pipesStrength = powerStrength = dataStrength = 1f;
        ApplySettings();
        RenderPipelineManager.beginCameraRendering += Draw;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= Draw;
        SetStrength(0f);
        factory.Dispose();
        toolMarks.Dispose();
        Destroy(materialCopy);
        factory = null;
        toolMarks = null;
    }

    // So a change in the Inspector shows right away while playing
    private void OnValidate()
    {
        if (factory == null) return;
        ApplySettings();
        factory.Refresh();
        toolMarks.Refresh();
    }

    private void Update()
    {
        bool isTopDown = CameraController.IsTopDown;
        toolStrength = Fade(toolStrength, isTopDown ? 1f : 0f);
        SetStrength(Fade(Strength, isTopDown && IsEnabled ? 1f : 0f));
        if (Strength <= 0f)
        {
            factory.Skip();
            return;
        }

        pipesStrength = Fade(pipesStrength, Focus is XRayFocus.Power or XRayFocus.Data ? otherLayers : 1f);
        powerStrength = Fade(powerStrength, Focus is XRayFocus.Pipes or XRayFocus.Data ? otherLayers : 1f);
        dataStrength = Fade(dataStrength, Focus is XRayFocus.Pipes or XRayFocus.Power ? otherLayers : 1f);
        factory.Move(Time.deltaTime);
    }

    // The nodes of buildings that are about to be placed. Null or empty hides them.
    public void ShowGuides(IReadOnlyList<BuildGuide> shown) => toolMarks?.ShowGuides(shown);

    // The building that is about to be placed, if it is only one. Null = none.
    public Build Guided => toolMarks?.Guided;
    public float PortHeight => look.PipeHeight;

    // These power nodes. Null or empty clears it.
    public void LightUp(IReadOnlyList<LitNode> nodes) => toolMarks?.LightUp(nodes);

    // The color of a node and of its wires. Also for the HUD.
    public Color32 GetPowerColor(NodeColor color) => look.GetPowerColor(color);

    // The data cable in the hand of the player. Null clears it.
    public void ShowCable(DataRoute? route) => toolMarks?.ShowCable(route);

    // The way power will go through these wires. Null or empty clears it.
    public void ShowDirections(IReadOnlyList<WireArrows> wires) => toolMarks?.ShowDirections(wires);

    // The meshes are filled here and not in Update, so what the tools changed this frame is in them already
    private void Draw(ScriptableRenderContext context, Camera camera)
    {
        if (toolStrength <= 0f || camera.cameraType != CameraType.Game || camera != Camera.main) return;

        bool showsFactory = Strength > 0f;
        if (showsFactory) factory.RebuildIfChanged(worldController.World);
        toolMarks.RebuildIfChanged(worldController.World);
        if (!showsFactory && toolMarks.Mesh.IsEmpty) return;

        factory.UploadValues();
        materialCopy.SetFloat(BackgroundFadeId, Mathf.SmoothStep(0f, 1f, Strength));
        materialCopy.SetVector(LayerAlphaId,   // in the order of XRayLayer
            new Vector4(pipesStrength * Strength, powerStrength * Strength, toolStrength, dataStrength * Strength));

        ScriptableRenderer renderer = camera.GetUniversalAdditionalCameraData().scriptableRenderer;
        if (showsFactory) renderer.EnqueuePass(factoryPass);
        if (!toolMarks.Mesh.IsEmpty) renderer.EnqueuePass(toolPass);
    }

    private void ApplySettings()
    {
        materialCopy.SetColor(SceneTintId, sceneTint);
        materialCopy.SetColor(GridColorId, gridColor);
        materialCopy.SetFloat(ArrowSizeId, look.ArrowSize);
        materialCopy.SetFloat(PulseSpacingId, wirePulses.Spacing);
        materialCopy.SetFloat(PulseBrightnessId, wirePulses.Brightness);
        materialCopy.SetFloat(PictureSizeId, ResourcePictures.Size);
        materialCopy.SetColor(FullColorId, look.FullColor);
    }

    private static void SetStrength(float strength)
    {
        Strength = strength;
        Shader.SetGlobalFloat(StrengthId, strength);
    }

    // Also while the game is paused
    private float Fade(float current, float target) =>
        Mathf.MoveTowards(current, target, Time.unscaledDeltaTime / fadeTime);
}
