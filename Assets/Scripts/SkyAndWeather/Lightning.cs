using UnityEngine;

// Now and then a soft light in the clouds, far away. Sits on "Lightning" in the Hierarchy.
// Only the sky shows it, so it never flashes over the factory.
public class Lightning : MonoBehaviour
{
    private static readonly int FlashId = Shader.PropertyToID("_SkyFlash");

    [SerializeField] private WorldController worldController;
    [Tooltip("How hard it has to rain. 1 = the heaviest rain.")]
    [SerializeField, Range(0f, 1f)] private float leastRain = 0.7f;
    [Tooltip("Shortest and longest, in seconds.")]
    [SerializeField] private Vector2 pause = new(12f, 35f);
    [Tooltip("Lowest and highest, in degrees above the horizon.")]
    [SerializeField] private Vector2 height = new(6f, 16f);
    [SerializeField, Min(0.01f)] private float riseTime = 0.12f;
    [SerializeField, Min(0.01f)] private float fallTime = 0.35f;

    private float timeToNext;
    private float age = 100f;   // seconds since the last flash began
    private Vector3 direction = Vector3.forward;

    private void Start() => timeToNext = pause.x;

    private void OnDisable() => Shader.SetGlobalVector(FlashId, Vector4.zero);   // the scene view uses the same shader

    private void LateUpdate()
    {
        timeToNext -= Time.deltaTime;
        age += Time.deltaTime;
        if (timeToNext <= 0f)
        {
            timeToNext = Random.Range(pause.x, pause.y);
            if (worldController.World.Weather.Rain >= leastRain) Flash();
        }

        float strength = Mathf.Min(age / riseTime, Mathf.Exp((riseTime - age) / fallTime));
        if (strength < 0.005f) strength = 0f;
        Shader.SetGlobalVector(FlashId, new Vector4(direction.x, direction.y, direction.z, strength));
    }

    private void Flash()
    {
        age = 0f;
        direction = Quaternion.Euler(-Random.Range(height.x, height.y), Random.Range(0f, 360f), 0f) * Vector3.forward;
    }
}
