using System.Collections.Generic;
using UnityEngine;

// The screens on the machines. Sits on "Screens", below "Operating".
// Every screen is a small picture that is drawn dot by dot (PixelCanvas), only while the player can read it and
// only a few times a second. What is on it is a ScreenPage.
public class MachineScreens : MonoBehaviour
{
    private class Screen
    {
        public OperatedModel Machine;
        public ModelPart Part;
        public Renderer Renderer;
        public ScreenPage Page;
        public PixelCanvas Canvas;     // null while nobody is close
        public Texture2D Picture;
        public Material Material;
        public float DrawnAt;          // in Time.time
    }

    private static readonly int PictureId = Shader.PropertyToID("_Picture");

    [Tooltip("The font, one sign after the other.")]
    [SerializeField] private TextAsset fontFile;
    [SerializeField] private Material screenMaterial;
    [SerializeField] private ScreenLook look = new();
    [Tooltip("Metres from which a screen is on.")]
    [SerializeField, Min(1f)] private float distance = 22f;
    [Tooltip("Logic can also be read from further away and from above: when a screen is at least this part of the height of the view.")]
    [SerializeField, Range(0.005f, 1f)] private float leastPartOfView = 0.025f;
    [Tooltip("Seconds between two pictures.")]
    [SerializeField, Min(0.02f)] private float refreshTime = 0.25f;
    [Tooltip("The most screens that get a new picture in one frame. The others have to wait for the next one.")]
    [SerializeField, Min(1)] private int mostPerFrame = 3;

    private readonly List<Screen> screens = new();
    private readonly Plane[] viewEdges = new Plane[6];
    private PixelFont font;

    private PixelFont Font => font ??= new PixelFont(fontFile.text);

    public void Add(OperatedModel machine)
    {
        foreach (ModelPart part in machine.Parts.Parts)
        {
            if (part.Kind != PartKind.Screen || part.Part == null || !part.Part.TryGetComponent(out Renderer renderer)) continue;
            ScreenPage page = ScreenPages.Create(machine.Build, part.Name);
            if (page == null)
            {
                Debug.LogWarning($"There is nothing to show on {part.FullName} of {machine.Build.Definition.name}.", this);
                continue;
            }
            renderer.sharedMaterial = screenMaterial;   // dark
            screens.Add(new Screen { Machine = machine, Part = part, Renderer = renderer, Page = page });
        }
    }

    public void Remove(OperatedModel machine)
    {
        for (int i = screens.Count - 1; i >= 0; i--)
        {
            if (screens[i].Machine != machine) continue;
            SwitchOff(screens[i]);
            screens.RemoveAt(i);
        }
    }

    private void LateUpdate()
    {
        Camera view = Camera.main;
        if (view == null) return;
        GeometryUtility.CalculateFrustumPlanes(view, viewEdges);

        // The ones that wait the longest go first
        for (int i = 0; i < mostPerFrame; i++)
        {
            Screen oldest = null;
            foreach (Screen screen in screens)
                if (Time.time - screen.DrawnAt >= (screen.Page.RefreshTime > 0f ? screen.Page.RefreshTime : refreshTime) && (oldest == null || screen.DrawnAt < oldest.DrawnAt) &&
                    CanRead(screen, view)) oldest = screen;
            if (oldest == null) return;
            Draw(oldest);
        }
    }

    // Also puts away the pictures of screens that are too far
    private bool CanRead(Screen screen, Camera view)
    {
        float away = Vector3.Distance(screen.Part.Part.position, view.transform.position);
        bool isNear = !CameraController.IsTopDown && away < distance;
        if (!isNear && screen.Machine.Build.Task is (GateTask or DesignTask))
            isNear = screen.Part.Reach.y * 2f > leastPartOfView * 2f * away * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
        if (!isNear && screen.Canvas != null) SwitchOff(screen);
        if (!isNear) return false;
        return screen.Canvas == null || GeometryUtility.TestPlanesAABB(viewEdges, screen.Renderer.bounds);
    }

    private void Draw(Screen screen)
    {
        bool isNew = screen.Canvas == null;
        if (isNew) SwitchOn(screen);
        screen.DrawnAt = Time.time;
        if (!isNew && !screen.Page.HasChanged) return;
        screen.Page.Draw(screen.Canvas, look, Time.time);
        screen.Picture.SetPixels32(screen.Canvas.Dots);
        screen.Picture.Apply(true);
    }

    private void SwitchOn(Screen screen)
    {
        float dot = screen.Page.GetDotSize(screen.Part.Reach * 2f);
        int width = Mathf.RoundToInt(screen.Part.Reach.x * 2f / dot);
        int height = Mathf.RoundToInt(screen.Part.Reach.y * 2f / dot);
        screen.Canvas = new PixelCanvas(width, height, Font);
        screen.Picture = new Texture2D(width, height, TextureFormat.RGBA32, true)
        {
            name = screen.Part.FullName, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 8
        };
        screen.Material = new Material(screenMaterial);
        screen.Material.SetTexture(PictureId, screen.Picture);
        screen.Renderer.sharedMaterial = screen.Material;
    }

    private void SwitchOff(Screen screen)
    {
        if (screen.Canvas == null) return;
        if (screen.Renderer != null) screen.Renderer.sharedMaterial = screenMaterial;
        Destroy(screen.Material);
        Destroy(screen.Picture);
        screen.Canvas = null;
        screen.DrawnAt = 0f;   // at once when somebody comes back, also a page that is hardly ever drawn
    }

    private void OnDestroy()
    {
        foreach (Screen screen in screens) SwitchOff(screen);
    }
}
