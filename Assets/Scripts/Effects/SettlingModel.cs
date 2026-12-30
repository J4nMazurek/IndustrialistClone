using UnityEngine;

// One building that is dropping. The animations move a child of this model, so they don't notice.
public class SettlingModel
{
    private const float LongestStep = 0.05f;   // seconds, or a hitch while placing would skip the drop

    private readonly Transform place;
    private readonly Vector3 rest;   // its place on the grid
    private readonly float height;
    private float time;

    public SettlingModel(Transform place, float height)
    {
        this.place = place;
        this.height = height;
        rest = place.position;
    }

    // Returns true when it is down, or was deleted meanwhile
    public bool Move(float deltaTime, float duration)
    {
        if (!place) return true;

        float part = time / duration;
        time += Mathf.Min(deltaTime, LongestStep);
        if (part >= 1f)
        {
            place.position = rest;
            return true;
        }

        place.position = rest + Vector3.up * (height * (1f - part * part));
        return false;
    }
}
