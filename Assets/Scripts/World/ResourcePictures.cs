using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The icons of resources in one texture, so the x-ray view can draw all of them at once.
// An icon is added the first time it is needed.
public class ResourcePictures
{
    private const int Most = 128, Size = 64;

    public RenderTexture Texture { get; }

    private readonly Material material;
    private readonly int copyPass;
    private readonly Dictionary<Sprite, int> numbers = new();
    private readonly List<Sprite> sprites = new();
    private int drawn;

    public ResourcePictures(Material material)
    {
        this.material = material;
        copyPass = material.FindPass("BlueprintPicture");
        Texture = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
        {
            name = "Resource pictures", hideFlags = HideFlags.HideAndDontSave,
            dimension = TextureDimension.Tex2DArray, volumeDepth = Most,
            useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp
        };
    }

    // -1 if there is none
    public int Get(Sprite icon)
    {
        if (icon == null) return -1;
        if (numbers.TryGetValue(icon, out int number)) return number;
        if (sprites.Count == Most) return -1;
        numbers.Add(icon, sprites.Count);
        sprites.Add(icon);
        return sprites.Count - 1;
    }

    // Draws the new ones. All of them again if the graphics card has lost the texture.
    public void Update()
    {
        if (!Texture.IsCreated())
        {
            Texture.Create();
            drawn = 0;
        }
        if (drawn == sprites.Count) return;

        RenderTexture before = RenderTexture.active;
        for (; drawn < sprites.Count; drawn++)
            Graphics.Blit(sprites[drawn].texture, Texture, material, copyPass, drawn);
        Texture.GenerateMips();
        RenderTexture.active = before;
    }

    public void Dispose()
    {
        Texture.Release();
        Object.Destroy(Texture);
    }
}
