using UnityEngine;

// Which item the x-ray view shows at which place in a pipe network. Places are one cell apart and move along
// the arrows. The items in them match what is inside on average, and never change more than one at a time.
public class ItemPlaces
{
    // After this many cells the places repeat. XRayShader has the same number as PLACES. It has to be a power
    // of two, and IsUsed only works for 16, so this isn't something to tune.
    public const int Count = 16;

    private struct Place
    {
        public ResourceDefinition Shown;    // null = nothing
        public ResourceDefinition Wanted;   // if it is another one, the item shrinks, changes and grows again
        public float Size;
    }

    private const float ChangeUsedFrom = 0.75f;   // places it has to be off before it uses more or fewer
    private const float SwapFrom = 0.75f;         // places a resource has to be off before items are swapped
    private const float DistanceWeight = 0.15f;   // how much an item prefers to be far away from its own kind

    private readonly PipeContentsSettings settings;
    private readonly Place[] places = new Place[Count];
    private int usedCount;          // places with an item
    private float timeUntilChoice;  // seconds

    public ItemPlaces(PipeContentsSettings settings) => this.settings = settings;

    public ItemPlaces Copy()
    {
        ItemPlaces copy = new(settings) { usedCount = usedCount };
        places.CopyTo(copy.places, 0);
        return copy;
    }

    // isInstant = show the right items right away
    public void Update(ResourceMix mix, int pipeCount, float deltaTime, bool isInstant)
    {
        timeUntilChoice -= deltaTime;
        if (timeUntilChoice <= 0f || isInstant)
        {
            timeUntilChoice = settings.ChooseInterval;
            for (int i = isInstant ? Count : 1; i > 0; i--) ChooseItems(mix, pipeCount);
        }

        float step = isInstant ? 1f : deltaTime / settings.AppearTime;
        for (int i = 0; i < Count; i++) Grow(ref places[i], step, isInstant);
    }

    private static void Grow(ref Place place, float step, bool isInstant)
    {
        if (place.Shown == place.Wanted)
        {
            if (place.Shown != null) place.Size = Mathf.MoveTowards(place.Size, 1f, step);
            return;
        }
        place.Size = place.Shown == null ? 0f : Mathf.MoveTowards(place.Size, 0f, step);
        if (place.Size > 0f) return;
        place.Shown = place.Wanted;
        if (isInstant && place.Shown != null) place.Size = 1f;
    }

    // Swaps at most one item for another one, and not for small differences, so nothing flickers
    private void ChooseItems(ResourceMix mix, int pipeCount)
    {
        UpdateUsedCount(mix, pipeCount);
        bool canSwap = FindSwap(mix, out ResourceDefinition tooMany, out ResourceDefinition tooFew);

        for (int i = 0; i < Count; i++)
        {
            ResourceDefinition resource = places[i].Wanted;
            if (!IsUsed(i)) places[i].Wanted = null;
            else if (resource == null || mix.Find(resource) == null) places[i].Wanted = FindMostMissing(mix, i);
            else if (canSwap && resource == tooMany &&
                     GetDistance(i, tooFew) >= Count / (2 * (CountPlaces(tooFew) + 1)))   // not too close together
            {
                places[i].Wanted = tooFew;
                canSwap = false;
            }
        }
    }

    private void UpdateUsedCount(ResourceMix mix, int pipeCount)
    {
        if (mix.Presence <= 0f || mix.Shares.Count == 0)
        {
            usedCount = 0;
            return;
        }
        float least = Mathf.Clamp(2f / pipeCount, settings.LeastItems, 1f);   // a short line always has one in sight
        float wanted = Count * Mathf.Lerp(least, 1f, Mathf.Sqrt(mix.Fullness));
        if (wanted <= 0f) usedCount = 0;
        else if (usedCount == 0 || Mathf.Abs(wanted - usedCount) > ChangeUsedFrom)
            usedCount = Mathf.Clamp(Mathf.RoundToInt(wanted), 1, Count);
    }

    // Spreads the places in use evenly: 0, 8, 4, 12, 2, 10... These are the four bits of the place turned around.
    private bool IsUsed(int place)
    {
        int turned = ((place & 1) << 3) | ((place & 2) << 1) | ((place & 4) >> 1) | ((place & 8) >> 3);
        return turned < usedCount;
    }

    // The two resources that are the furthest from the number of places they should have.
    // False if the difference is too small to swap one for the other.
    private bool FindSwap(ResourceMix mix, out ResourceDefinition tooMany, out ResourceDefinition tooFew)
    {
        tooMany = null;
        tooFew = null;
        float mostExtra = float.MinValue;
        float mostMissing = float.MinValue;
        foreach (ResourceMix.Share share in mix.Shares)
        {
            float extra = CountPlaces(share.Resource) - GetFairCount(mix, share);
            if (extra > mostExtra) (mostExtra, tooMany) = (extra, share.Resource);
            if (-extra > mostMissing) (mostMissing, tooFew) = (-extra, share.Resource);
        }
        return tooMany != tooFew && mostExtra > SwapFrom && mostMissing > SwapFrom;
    }

    // Everything in the pipes gets at least one place
    private float GetFairCount(ResourceMix mix, ResourceMix.Share share) =>
        Mathf.Max(1f, usedCount * share.Amount / Mathf.Max(0.001f, mix.Amount));

    private int CountPlaces(ResourceDefinition resource)
    {
        int count = 0;
        foreach (Place place in places)
            if (place.Wanted == resource) count++;
        return count;
    }

    // The resource with the most room left. If that is about the same, the one that is furthest away, so they alternate.
    private ResourceDefinition FindMostMissing(ResourceMix mix, int place)
    {
        ResourceDefinition best = null;
        float bestScore = float.MinValue;
        foreach (ResourceMix.Share share in mix.Shares)
        {
            float fairCount = GetFairCount(mix, share);
            float score = (fairCount - CountPlaces(share.Resource)) / fairCount +
                DistanceWeight * GetDistance(place, share.Resource);
            if (score > bestScore) (bestScore, best) = (score, share.Resource);
        }
        return best;
    }

    // Places to the closest one with this resource, in both directions
    private int GetDistance(int place, ResourceDefinition resource)
    {
        for (int distance = 1; distance <= Count / 2; distance++)
            if (places[(place + distance) % Count].Wanted == resource ||
                places[(place - distance + Count) % Count].Wanted == resource) return distance;
        return Count / 2;
    }

    // For the shader: red, green and blue, then the number of the picture + 1 (0 = none) with the size
    // as the fractional part
    public void Write(Vector4[] values, int start, ResourcePictures pictures)
    {
        for (int i = 0; i < Count; i++)
        {
            ResourceDefinition resource = places[i].Shown;
            if (resource == null)
            {
                values[start + i] = Vector4.zero;
                continue;
            }
            float size = Mathf.SmoothStep(0f, 1f, places[i].Size);
            int picture = 1 + pictures.GetNumber(resource.Icon);
            values[start + i] = PipeContents.Pack(resource.PipeColor.linear, picture, size);
        }
    }
}
