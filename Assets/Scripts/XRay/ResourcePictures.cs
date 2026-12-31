using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The icons of resources in one texture, so the x-ray view can draw all of them at once.
// An icon is added the first time it is needed.
public class ResourcePictures
{
    public const int Size = 64;   // pixels

    private const int MostPictures = 256;

    public RenderTexture Texture { get; }

    private readonly Material material;
    private readonly int copyPass;
    private readonly Dictionary<Sprite, int> numbers = new();
    private readonly List<Sprite> icons = new();
    private int drawnCount;

    public ResourcePictures(Material material)
    {
        this.material = material;
        copyPass = material.FindPass("XRayPicture");
        Texture = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
        {
            name = "Resource pictures",
            hideFlags = HideFlags.HideAndDontSave,
            dimension = TextureDimension.Tex2DArray,
            volumeDepth = MostPictures,
            useMipMap = true,
            autoGenerateMips = false,
            filterMode = FilterMode.Trilinear,
            wrapMode = TextureWrapMode.Clamp
        };
    }

    // The place of an icon in the texture. -1 if there is none.
    public int GetNumber(Sprite icon)
    {
        if (icon == null) return -1;
        if (numbers.TryGetValue(icon, out int number)) return number;
        if (icons.Count == MostPictures) return -1;

        number = icons.Count;
        numbers.Add(icon, number);
        icons.Add(icon);
        return number;
    }

    // Draws the icons that are new. All of them again if the graphics card has lost the texture.
    public void DrawNew()
    {
        if (!Texture.IsCreated())
        {
            Texture.Create();
            drawnCount = 0;
        }
        if (drawnCount == icons.Count) return;

        RenderTexture before = RenderTexture.active;
        while (drawnCount < icons.Count)
        {
            Graphics.Blit(icons[drawnCount].texture, Texture, material, copyPass, drawnCount);
            drawnCount++;
        }
        Texture.GenerateMips();
        RenderTexture.active = before;
    }

    public void Dispose()
    {
        Texture.Release();
        Object.Destroy(Texture);
    }
}
