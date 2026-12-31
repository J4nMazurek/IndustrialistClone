using UnityEngine;
using UnityEngine.Rendering;

// The camera on the wrist of an arm in a hot cell, for the screen above the window. Sits on the camera below "Hot cells".
// It only takes a small picture when the screen asks for one, and hands over the last one that is ready.
public class WristCamera : MonoBehaviour
{
    [SerializeField] private HotCellShow cells;
    [SerializeField] private Camera eye;

    private RenderTexture picture;
    private Color32[] dots;
    private HotCellTask task;    // whose picture it is
    private bool isWaiting, hasPicture;

    public static WristCamera Current { get; private set; }

    private void Awake()
    {
        Current = this;
        eye.enabled = false;   // only renders when it's asked to
    }

    // Null if there is none yet. From the bottom left, like the dots of a PixelCanvas.
    public Color32[] Look(HotCellTask wanted, int width, int height)
    {
        if (picture == null || picture.width != width || picture.height != height)
        {
            if (picture != null) picture.Release();
            picture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Wrist camera" };
            hasPicture = false;
        }
        if (task != wanted) hasPicture = false;
        if (!isWaiting && cells.TryGetCamera(wanted, out Vector3 place, out Quaternion turn))
        {
            task = wanted;
            eye.transform.SetPositionAndRotation(place, turn);
            eye.targetTexture = picture;
            eye.Render();
            isWaiting = true;
            AsyncGPUReadback.Request(picture, 0, TextureFormat.RGBA32, Receive);
        }
        return hasPicture ? dots : null;
    }

    private void Receive(AsyncGPUReadbackRequest request)
    {
        isWaiting = false;
        if (request.hasError || this == null) return;
        dots = request.GetData<Color32>().ToArray();
        hasPicture = picture != null && dots.Length == picture.width * picture.height;
    }

    private void OnDestroy()
    {
        if (picture != null) picture.Release();
        if (Current == this) Current = null;
    }
}
