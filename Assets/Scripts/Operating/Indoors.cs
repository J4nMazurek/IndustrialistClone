using UnityEngine;

// How much the player is inside a building, for the light of the sky. Sits on "Operating" in the Hierarchy.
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

    public float SkyLight => Mathf.Lerp(1f, skyLight, Amount);
    public float Reflections => Mathf.Lerp(1f, reflections, Amount);

    private void Update() =>
        Amount = Mathf.MoveTowards(Amount, operating.Inside != null ? 1f : 0f, Time.deltaTime / changeTime);
}
