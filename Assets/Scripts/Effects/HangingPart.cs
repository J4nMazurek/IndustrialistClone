using System;
using UnityEngine;

// Something light that hangs from its upper edge, like a card on a hook, and swings when it is pushed
public class HangingPart
{
    private const float Rate = 7f, Damping = 1.8f;   // of something about half a metre long

    private readonly Transform part;                 // null = the model has none
    private readonly Vector3 hook, rest, axis;       // in the space of its parent
    private readonly Quaternion straight;
    private float angle, speed;                      // degrees

    public HangingPart(Transform model, string name)
    {
        Transform found = Array.Find(model.GetComponentsInChildren<Transform>(true), one => one.name == name);
        if (found == null || !found.TryGetComponent(out MeshFilter mesh)) return;
        part = found;
        Bounds box = mesh.sharedMesh.bounds;
        Vector3 up = part.InverseTransformDirection(Vector3.up);
        Vector3 edge = box.center + up * Vector3.Dot(box.extents, new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z)));
        // Away from the wall behind it, so around an axis along that wall
        Vector3 thin = box.size.x < box.size.y && box.size.x < box.size.z ? Vector3.right : box.size.y < box.size.z ? Vector3.up : Vector3.forward;
        hook = part.parent.InverseTransformPoint(part.TransformPoint(edge));
        axis = part.parent.InverseTransformDirection(part.TransformDirection(Vector3.Cross(up, thin))).normalized;
        (rest, straight) = (part.localPosition, part.localRotation);
    }

    public void Push(float degrees) => speed += degrees * Rate;

    public void Swing(float deltaTime)
    {
        if (part == null || (angle == 0f && speed == 0f)) return;
        speed += (-Rate * Rate * angle - Damping * speed) * deltaTime;
        angle += speed * deltaTime;
        if (Mathf.Abs(angle) < 0.02f && Mathf.Abs(speed) < 0.1f) angle = speed = 0f;
        Quaternion turn = Quaternion.AngleAxis(angle, axis);
        part.localRotation = turn * straight;
        part.localPosition = hook + turn * (rest - hook);
    }
}
