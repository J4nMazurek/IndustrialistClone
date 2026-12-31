using UnityEngine;

// Keeps the player in one place while they drive or hold something, and lets them walk again. The keys to walk are free
// for something else meanwhile.
public class HeldPlayer
{
    private readonly FirstPersonPlayerMovement movement;
    private readonly Rigidbody body;
    private readonly Collider shape;
    private RigidbodyInterpolation interpolation;

    public float Feet { get; private set; }   // metres from the middle of the player to the floor

    public Vector3 Place
    {
        get => body.transform.position;
        set => body.transform.position = value;
    }

    public HeldPlayer(FirstPersonPlayerMovement movement, Rigidbody body)
    {
        this.movement = movement;
        this.body = body;
        shape = body.GetComponentInChildren<Collider>();
    }

    public void Hold()
    {
        Feet = body.position.y - shape.bounds.min.y;
        movement.enabled = false;
        interpolation = body.interpolation;
        body.linearVelocity = Vector3.zero;
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;
        body.detectCollisions = false;
    }

    public void LetGo()
    {
        body.position = body.transform.position;
        body.detectCollisions = true;
        body.interpolation = interpolation;
        body.isKinematic = false;
        movement.enabled = !CameraController.IsTopDown;   // CameraController turns it on again when it lands
    }
}
