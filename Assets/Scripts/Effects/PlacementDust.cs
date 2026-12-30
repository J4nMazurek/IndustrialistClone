using UnityEngine;

// Dust along the bottom of buildings that are placed or deleted. Sits on "Dust", below "Placement effects",
// together with the particle system that draws it. How thick it is, is the opacity of its material (DustMat).
public class PlacementDust : MonoBehaviour
{
    [SerializeField] private ParticleSystem particles;

    [Header("How much")]
    [Tooltip("Clouds per metre along the bottom of a new building. 0 turns the dust off.")]
    [SerializeField, Min(0f)] private float perMetre = 1.4f;
    [Tooltip("Spread over everything that changed.")]
    [SerializeField, Range(0, 500)] private int mostAtOnce = 220;
    [SerializeField, Range(0f, 1f)] private float amountWhenRemoved = 0.5f;
    [Tooltip("Size, speed and lifetime, compared to a new building.")]
    [SerializeField, Range(0f, 1f)] private float strengthWhenRemoved = 0.75f;

    [Header("Colour")]
    [Tooltip("Of the dust by day.")]
    [SerializeField] private Color color = new(0.45f, 0.425f, 0.385f);
    [SerializeField, Range(0f, 1f)] private float brightnessInXRay = 0.7f;

    [Header("Every cloud, least and most")]
    [Tooltip("Metres across.")]
    [SerializeField] private Vector2 size = new(1.2f, 2.2f);
    [Tooltip("Seconds it lasts.")]
    [SerializeField] private Vector2 lifetime = new(0.6f, 1f);
    [Tooltip("Metres per second away from the building.")]
    [SerializeField] private Vector2 pushSpeed = new(1.5f, 5f);
    [Tooltip("Metres per second up.")]
    [SerializeField] private Vector2 riseSpeed = new(0.1f, 0.5f);
    [Tooltip("Metres above the ground where it starts.")]
    [SerializeField] private Vector2 startHeight = new(0.25f, 0.5f);

    [Header("How the size of the building changes it: the smallest and the biggest")]
    [Tooltip("Metres along a side. From here on the clouds don't get bigger.")]
    [SerializeField, Min(0.1f)] private float bigBuilding = 12f;
    [SerializeField] private Vector2 sizeChange = new(0.8f, 1.8f);
    [SerializeField] private Vector2 lifetimeChange = new(0.8f, 1.4f);
    [SerializeField] private Vector2 pushChange = new(0.6f, 1.4f);

    public int MostAtOnce => mostAtOnce;

    // How many clouds something of this size should give
    public float GetCount(Vector2 buildingSize, bool isNew) =>
        GetAround(buildingSize) * perMetre * (isNew ? 1f : amountWhenRemoved);

    // Around the sides of a building. share is how much of its dust it gets, when a lot changes at once.
    public void Emit(Vector2 corner, Vector2 buildingSize, bool isNew, float share)
    {
        float wanted = GetCount(buildingSize, isNew) * share;
        int count = Mathf.FloorToInt(wanted + Random.value);   // the part of the fractional part is a chance of one more
        float strength = isNew ? 1f : strengthWhenRemoved;
        float bigness = Mathf.Clamp01(Mathf.Sqrt(buildingSize.x * buildingSize.y) / bigBuilding);

        for (int i = 0; i < count; i++)
        {
            float along = (i + Random.value) / count * GetAround(buildingSize);
            Vector2 point = GetEdgePoint(buildingSize, along, out Vector2 outward);
            EmitCloud(corner + point, outward, bigness, strength);
        }
    }

    private void EmitCloud(Vector2 point, Vector2 outward, float bigness, float strength)
    {
        Vector2 direction = outward + Random.insideUnitCircle * 0.5f;
        Vector2 push = direction * (GetRandom(pushSpeed) * GetChange(pushChange, bigness) * strength);
        Color shown = color * Mathf.Lerp(1f, brightnessInXRay, XRayView.Strength);
        shown.a = 1f;

        particles.Emit(new ParticleSystem.EmitParams
        {
            position = new Vector3(point.x, GetRandom(startHeight), point.y),
            velocity = new Vector3(push.x, GetRandom(riseSpeed), push.y),
            startSize = GetRandom(size) * GetChange(sizeChange, bigness) * strength,
            startLifetime = GetRandom(lifetime) * GetChange(lifetimeChange, bigness) * strength,
            rotation = Random.Range(0f, 360f),
            startColor = shown
        }, 1);
    }

    private static float GetRandom(Vector2 range) => Random.Range(range.x, range.y);

    private static float GetChange(Vector2 change, float bigness) => Mathf.Lerp(change.x, change.y, bigness);

    private static float GetAround(Vector2 size) => 2f * (size.x + size.y);

    // Walks around the building, starting at its bottom left corner
    private static Vector2 GetEdgePoint(Vector2 size, float along, out Vector2 outward)
    {
        outward = Vector2.down;
        if (along < size.x) return new Vector2(along, 0f);
        along -= size.x;

        outward = Vector2.right;
        if (along < size.y) return new Vector2(size.x, along);
        along -= size.y;

        outward = Vector2.up;
        if (along < size.x) return new Vector2(along, size.y);
        along -= size.x;

        outward = Vector2.left;
        return new Vector2(0f, Mathf.Min(along, size.y));
    }
}
