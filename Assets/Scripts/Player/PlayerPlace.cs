using UnityEngine;

// Where the player is and what the camera shows, for a save
public class PlayerPlace
{
    public Vector3 Position;    // the feet, also while the view is from above
    public float Yaw, Pitch;
    public bool IsTopDown;
    public Vector3 ViewCenter;  // on the ground, from above
    public float ViewHeight;
}
