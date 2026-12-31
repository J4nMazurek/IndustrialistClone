using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// How much the player is inside a building, for the light of the sky and for how the picture is drawn.
// Sits on "Operating" in the Hierarchy.
// Only in rooms with lamps of their own (Light_). Halls of glass have none, so there it stays as bright as outside.
[DefaultExecutionOrder(30)]   // after MachineOperating
public class Indoors : MonoBehaviour
{
    [SerializeField] private MachineOperating operating;
    [Tooltip("What is left of the light of the sky in a room.")]
    [SerializeField, Range(0f, 1f)] private float skyLight = 0.3f;
    [Tooltip("The same for what shiny things reflect of it.")]
    [SerializeField, Range(0f, 1f)] private float reflections = 0.15f;
    [Tooltip("Seconds your eyes need to get used to it.")]
    [SerializeField, Min(0.01f)] private float changeTime = 0.7f;

    public float Amount { get; private set; }   // 0 = outside, 1 = inside

    private DepthFirstPass depthFirst;

    public float SkyLight => Mathf.Lerp(1f, skyLight, Amount);
    public float Reflections => Mathf.Lerp(1f, reflections, Amount);

    private void Awake() => depthFirst = new DepthFirstPass();
    private void OnEnable() => RenderPipelineManager.beginCameraRendering += AddPass;
    private void OnDisable() => RenderPipelineManager.beginCameraRendering -= AddPass;

    private void AddPass(ScriptableRenderContext context, Camera view)
    {
        if (view != Camera.main || operating.Inside?.Views is not { IsInRoom: true }) return;
        view.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(depthFirst);
    }

    private void Update()
    {
        Camera view = Camera.main;
        bool isDark = view != null && operating.Inside != null && operating.Inside.Parts.IsUnderLamps(view.transform.position);
        Amount = Mathf.MoveTowards(Amount, isDark ? 1f : 0f, Time.deltaTime / changeTime);
    }
}
