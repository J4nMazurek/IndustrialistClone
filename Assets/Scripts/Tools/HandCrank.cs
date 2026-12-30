using UnityEngine;
using UnityEngine.InputSystem;

// Holding the interact key in first person turns the hand crank straight ahead. Sits on "Construction tools".
public class HandCrank : MonoBehaviour
{
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private ConstructionTools tools;
    [SerializeField] private ToolPointer pointer;
    [Tooltip("Metres")]
    [SerializeField, Min(0f)] private float distance = 4f;

    private InputAction interact;

    private void Start() => interact = playerInput.actions.FindAction("Player/Interact");

    private void Update()
    {
        if (CameraController.IsTopDown || tools.IsPaused || interact == null || !interact.IsPressed()) return;
        pointer.TryGetPointedAt(distance, out Build build, out _);
        if (build?.Definition.Power is { Role: PowerRole.Generator, Source: PowerSource.Hand }) build.Crank();
    }
}
