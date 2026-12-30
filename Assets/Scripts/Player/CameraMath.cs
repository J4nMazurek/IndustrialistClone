using UnityEngine;

// Shared by the cameras of both views and the flight between them.
public static class CameraMath
{
    // Half the height of the picture at one metre away. Field of view in degrees.
    public static float GetHalfTangent(float fieldOfView) => Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);

    // The part of the way to go this frame, for smoothing that behaves the same at every frame rate.
    // A higher response is snappier.
    public static float Ease(float response, float deltaTime) => 1f - Mathf.Exp(-response * deltaTime);
}
