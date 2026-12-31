using UnityEngine;
using UnityEngine.InputSystem;

// Opens and closes valves: with a click from above while no tool is active, and with the interact key in first person.
// Sits on "Construction tools".
public class FixtureSwitch : MonoBehaviour
{
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private WorldController worldController;
    [SerializeField] private ConstructionTools tools;
    [SerializeField] private ToolPointer pointer;
    [Tooltip("How far you can reach in first person, in metres.")]
    [SerializeField, Min(0f)] private float distance = 4f;

    private InputAction interact;

    private void Start() => interact = playerInput.actions.FindAction("Player/Interact");

    private void Update()
    {
        if (tools.IsPaused || !WasPressed()) return;
        pointer.TryGetPointedAt(distance, out Build build, out _);
        if (build != null) worldController.SwitchFixture(build);
    }

    private bool WasPressed()
    {
        if (!CameraController.IsTopDown) return interact != null && interact.WasPressedThisFrame();
        return tools.ActiveTool == null && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
    }
}
