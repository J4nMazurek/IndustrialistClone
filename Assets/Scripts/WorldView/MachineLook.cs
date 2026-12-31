using UnityEngine;

// How strong the baked details of all machines are together: the dark corners, the dirt and the worn edges.
// How much one material gets of it is on the material (Dirt, Wear), and how much one machine gets is in its baked map.
// Sits on the Machine Look object, and also works in the editor outside Play mode.
[ExecuteAlways]
public class MachineLook : MonoBehaviour
{
    [Header("Corners")]
    [Tooltip("How much darker the light from the sky gets where parts are close together.")]
    [SerializeField, Range(0f, 1f)] private float occlusion = 1f;
    [Tooltip("The same, but for the colour, so it also shows in the sun.")]
    [SerializeField, Range(0f, 1f)] private float contact = 0.35f;

    [Header("Dirt")]
    [SerializeField, Range(0f, 2f)] private float dirt = 1f;
    [Tooltip("Dark: in corners, in streaks down the walls, and soot.")]
    [SerializeField] private Color grime = new(0.2f, 0.145f, 0.1f);
    [Tooltip("Light: on top of things, and as mud along the ground.")]
    [SerializeField] private Color dust = new(0.52f, 0.47f, 0.4f);

    [Header("Wear")]
    [SerializeField, Range(0f, 2f)] private float wear = 1f;
    [Tooltip("How much darker glowing steel is along its edges.")]
    [SerializeField, Range(0f, 1.3f)] private float cooling = 1f;
    [Tooltip("The size in metres of the pattern that gives dirt and wear their fine edges.")]
    [SerializeField, Min(0.1f)] private float grungeSize = 1f;

    private void OnEnable() => Apply();
    private void OnValidate() => Apply();

    private void Apply()
    {
        Shader.SetGlobalFloat("_MachineOcclusion", occlusion);
        Shader.SetGlobalFloat("_MachineContact", contact);
        Shader.SetGlobalFloat("_MachineDirt", dirt);
        Shader.SetGlobalColor("_MachineGrime", grime.linear);
        Shader.SetGlobalColor("_MachineDust", dust.linear);
        Shader.SetGlobalFloat("_MachineWear", wear);
        Shader.SetGlobalFloat("_MachineCooling", cooling);
        Shader.SetGlobalFloat("_MachineGrungeSize", grungeSize);
    }
}
