using UnityEngine;

// The rain around the camera and the wet ground. Sits on "Rain" in the Hierarchy, with the children Drops and Wet ground.
// The shaders move the drops, so it costs the same however hard it rains.
[DefaultExecutionOrder(51)]   // after the camera and Daylight, because the rain has the colour of the light
public class Rain : MonoBehaviour
{
    private const float LeastShown = 0.001f;

    private static readonly int AmountId = Shader.PropertyToID("_RainAmount");
    private static readonly int WetId = Shader.PropertyToID("_RainWet");
    private static readonly int CentreId = Shader.PropertyToID("_RainCentre");
    private static readonly int SizeId = Shader.PropertyToID("_RainSize");
    private static readonly int DropId = Shader.PropertyToID("_RainDrop");
    private static readonly int ColorId = Shader.PropertyToID("_RainColor");
    private static readonly int FallSpeedId = Shader.PropertyToID("_RainFallSpeed");

    [SerializeField] private WorldController worldController;
    [SerializeField] private Daylight daylight;
    [SerializeField] private RainShelter shelter;
    [SerializeField] private MeshRenderer drops;
    [SerializeField] private MeshRenderer wetGround;

    [Tooltip("In the heaviest rain. Takes effect when the game starts.")]
    [SerializeField, Range(100, 16000)] private int dropCount = 5000;
    [Tooltip("Metres per second. Not all drops are equally fast.")]
    [SerializeField, Range(1f, 40f)] private float fallSpeed = 13f;

    [Header("Wet ground")]
    [Tooltip("Seconds of rain until the ground is wet. Light rain takes longer.")]
    [SerializeField, Min(0.1f)] private float wetTime = 25f;
    [Tooltip("Seconds.")]
    [SerializeField, Min(0.1f)] private float dryTime = 60f;

    [Header("Between first person and top-down")]
    [Tooltip("Metres the camera is up. Below this the rain is all around you.")]
    [SerializeField, Min(0f)] private float aroundYouBelow = 10f;
    [Tooltip("Above this you look down on the rain.")]
    [SerializeField, Min(0.1f)] private float belowYouAbove = 40f;

    [Header("Drops, in first person")]
    [Tooltip("Metres to all sides that it rains around the camera, in total.")]
    [SerializeField, Min(1f)] private float areaWidth = 26f;
    [Tooltip("Metres that it rains above and below, in total.")]
    [SerializeField, Min(1f)] private float areaHeight = 16f;
    [Tooltip("Metres.")]
    [SerializeField, Min(0f)] private float length = 0.5f;
    [Tooltip("Metres.")]
    [SerializeField, Min(0f)] private float width = 0.008f;
    [SerializeField, Range(0f, 1f)] private float opacity = 0.34f;

    [Header("Drops, from above")]
    [Tooltip("Compared to the height of the view.")]
    [SerializeField, Range(0f, 0.2f)] private float lengthFromAbove = 0.035f;
    [Tooltip("Compared to the height of the view.")]
    [SerializeField, Range(0f, 0.01f)] private float widthFromAbove = 0.0012f;
    [SerializeField, Range(0f, 1f)] private float opacityFromAbove = 0.13f;

    [Header("Wind")]
    [Tooltip("How far a drop blows aside for every metre it falls: without wind and in a storm.")]
    [SerializeField] private Vector2 slant = new(0.04f, 0.4f);
    [Tooltip("Extra from above, or the drops would only be dots.")]
    [SerializeField, Min(0f)] private float extraSlantFromAbove = 0.15f;

    private float wetness;   // of the ground, 0 to 1

    private void Awake()
    {
        drops.GetComponent<MeshFilter>().sharedMesh = RainMeshes.CreateDrops(dropCount);
        wetGround.GetComponent<MeshFilter>().sharedMesh = RainMeshes.CreateGround();
        drops.enabled = false;
        wetGround.enabled = false;
    }

    private void OnDestroy()
    {
        Destroy(drops.GetComponent<MeshFilter>().sharedMesh);
        Destroy(wetGround.GetComponent<MeshFilter>().sharedMesh);
    }

    private void LateUpdate()
    {
        Weather weather = worldController.World.Weather;
        UpdateWetness(weather.Rain);

        float shown = 1f - XRayView.Strength;   // it isn't there in the x-ray view
        float amount = weather.Rain * shown;
        drops.enabled = amount > LeastShown;
        wetGround.enabled = wetness * shown > LeastShown;
        bool isAnythingShown = drops.enabled || wetGround.enabled;
        if (!isAnythingShown || Camera.main == null) return;

        shelter.Refresh(Camera.main.transform.position);
        Shader.SetGlobalFloat(AmountId, amount);
        Shader.SetGlobalFloat(WetId, wetness * shown);
        Shader.SetGlobalFloat(FallSpeedId, fallSpeed);
        Shader.SetGlobalColor(ColorId, daylight.SideLight);
        PlaceDrops(Camera.main, weather.Wind);
    }

    private void UpdateWetness(float rain)
    {
        bool isRaining = rain > 0.02f;
        wetness = isRaining
            ? Mathf.MoveTowards(wetness, 1f, Time.deltaTime / wetTime * (0.3f + rain))
            : Mathf.MoveTowards(wetness, 0f, Time.deltaTime / dryTime);
    }

    // In first person it rains in a box around the camera. From above it covers what is in view, right over the factory.
    private void PlaceDrops(Camera view, float wind)
    {
        Vector3 position = view.transform.position;
        float fromAbove = Mathf.InverseLerp(aroundYouBelow, belowYouAbove, position.y);
        float viewHeight = 2f * Mathf.Max(0f, position.y) * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);   // metres
        float across = Mathf.Lerp(areaWidth, viewHeight * view.aspect * 1.15f, fromAbove);
        position.y = Mathf.Lerp(position.y, areaHeight * 0.5f, fromAbove);

        float dropLength = Mathf.Lerp(length, viewHeight * lengthFromAbove, fromAbove);
        float dropWidth = Mathf.Lerp(width, viewHeight * widthFromAbove, fromAbove);
        float dropSlant = Mathf.Lerp(slant.x, slant.y, wind) + extraSlantFromAbove * fromAbove;
        float dropOpacity = Mathf.Lerp(opacity, opacityFromAbove, fromAbove);

        Shader.SetGlobalVector(CentreId, position);
        Shader.SetGlobalVector(SizeId, new Vector4(across, areaHeight, across, fromAbove));
        Shader.SetGlobalVector(DropId, new Vector4(dropLength, dropWidth * 0.5f, dropSlant, dropOpacity));
    }
}
