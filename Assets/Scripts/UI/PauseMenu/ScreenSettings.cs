using System.Collections.Generic;
using UnityEngine;

// The size of the picture, and whether it fills the screen or is a window. Unity remembers both between games.
// Only works in a build: in the editor the Game view decides.
public class ScreenSettings
{
    private static readonly Vector2Int SmallestSize = new(1024, 720);   // the HUD doesn't fit in less

    public Vector2Int Size { get; private set; }
    public bool IsFullscreen { get; private set; }
    public bool CanChange => !Application.isEditor;

    private readonly List<Vector2Int> sizes = new();   // to choose from, smallest first

    // It can change without the menu too, with Alt+Enter
    public void Read()
    {
        IsFullscreen = Screen.fullScreen;
        Size = new Vector2Int(Screen.width, Screen.height);
        FindSizes();
        if (sizes.Contains(Size)) return;
        sizes.Add(Size);
        SortSizes();
    }

    public void SetFullscreen(bool isFullscreen)
    {
        if (isFullscreen == IsFullscreen) return;
        IsFullscreen = isFullscreen;
        FindSizes();
        Size = isFullscreen || sizes.Count == 0 ? GetDesktopSize() : sizes[^1];
        Apply();
    }

    public bool CanStep(int direction)
    {
        int index = sizes.IndexOf(Size) + direction;
        return index >= 0 && index < sizes.Count;
    }

    public void Step(int direction)
    {
        if (!CanStep(direction)) return;
        Size = sizes[sizes.IndexOf(Size) + direction];
        Apply();
    }

    private void FindSizes()
    {
        sizes.Clear();
        Vector2Int desktop = GetDesktopSize();
        foreach (Resolution resolution in Screen.resolutions)   // has every size once per refresh rate
        {
            Vector2Int size = new(resolution.width, resolution.height);
            bool isTooSmall = size.x < SmallestSize.x || size.y < SmallestSize.y;
            bool fits = IsFullscreen || (size.x < desktop.x && size.y < desktop.y);   // a window has a border too
            if (!isTooSmall && fits && !sizes.Contains(size)) sizes.Add(size);
        }
        SortSizes();
    }

    private void SortSizes() => sizes.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));

    private void Apply() => Screen.SetResolution(Size.x, Size.y,
        IsFullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);

    private static Vector2Int GetDesktopSize()
    {
        DisplayInfo display = Screen.mainWindowDisplayInfo;
        return new Vector2Int(display.width, display.height);
    }
}
