using System.Collections.Generic;
using UnityEngine;

// What the x-ray view shows inside one pipe network: which resources, how much and how fast it goes.
// Pipes really share their contents and machines hand things over in bursts, so everything here is evened out.
// The arrows of PipeFlow decide where it goes. The shader does the moving, this only counts how far.
public class PipeContents
{
    // Items are shown at places one cell apart, and these repeat after this many cells.
    // The same number as in BlueprintShader. It has to be a power of two.
    public const int Places = 16;

    private const float ShortestCount = 1f;   // seconds to count what passes before it's a speed
    private const float LongestWait = 20f;    // seconds between two bursts that still count as one flow
    private const float LeastItems = 0.25f;   // part of the places in use when there is almost nothing inside
    private const float SwapTime = 0.35f;     // seconds an item takes to appear or go away
    private const float SettleSpeed = 0.5f;   // cells per second when it comes to a stop

    private class Share
    {
        public ResourceDefinition Resource;
        public float Amount, Temperature;
    }

    private struct Place
    {
        public ResourceDefinition Shown, Wanted;   // it shrinks, changes and grows again. Null = nothing
        public float Size;                         // 0 to 1
    }

    public float Phase { get; private set; }      // cells it has moved along the arrows, up to Places
    public float Strength { get; private set; }   // 0 = stands still, 1 = moves
    public int Slots => kind == ResourceKind.Item ? Places : 1;   // how many values Write needs
    public bool IsTaken { get; set; }             // by a network, while the networks are matched up again

    private readonly ResourceKind kind;
    private readonly List<Share> shares = new();
    private readonly Place[] places;
    private PipeNetwork network;

    private long lastPutIn, lastTakenOut;
    private float putIn, takenOut;    // since the count started
    private float countTime, quietTime = 100f, period, rate, speed;
    private float amount, capacity, presence, chooseTime;
    private int used;                 // places with an item
    private bool wasSkipped, canMove;
    private Color fluidColor;
    private FluidLook fluidLook;

    public PipeContents(ResourceKind kind)
    {
        this.kind = kind;
        if (kind == ResourceKind.Item) places = new Place[Places];
    }

    // For the second half when a network is cut in two
    public PipeContents(PipeContents other) : this(other.kind)
    {
        foreach (Share share in other.shares)
            shares.Add(new Share { Resource = share.Resource, Amount = share.Amount, Temperature = share.Temperature });
        if (places != null) other.places.CopyTo(places, 0);
        (Phase, Strength, network, lastPutIn, lastTakenOut) =
            (other.Phase, other.Strength, other.network, other.lastPutIn, other.lastTakenOut);
        (countTime, quietTime, period, rate, speed, putIn, takenOut) =
            (other.countTime, other.quietTime, other.period, other.rate, other.speed, other.putIn, other.takenOut);
        (amount, capacity, presence, used, fluidColor, fluidLook) =
            (other.amount, other.capacity, other.presence, other.used, other.fluidColor, other.fluidLook);
    }

    // The numbers along the arrows start somewhere else after a change. This keeps everything where it was.
    public void Shift(float cells) => Phase = Mathf.Repeat(Phase + cells, Places);

    // Nobody looks at the moment. What passes doesn't count, and afterwards it shows right away what is inside.
    public void Skip()
    {
        network = null;
        wasSkipped = true;
    }

    // Every frame. current is null until the next step of the world if all its pipes are new.
    public void Update(PipeNetwork current, float deltaTime)
    {
        if (current == null || deltaTime <= 0f) return;
        Measure(current, deltaTime);
        Move(deltaTime);
        Blend(current, deltaTime);
        if (kind == ResourceKind.Fluid) UpdateFluid(deltaTime);
        else UpdateItems(current, deltaTime);
        wasSkipped = false;
    }

    // Until a bit after the next burst should have come
    private bool IsMoving => canMove && quietTime < Mathf.Clamp(period * 1.25f + 0.5f, 1.5f, LongestWait);

    // A count runs from one burst to the next one, so machines with a slow job don't make it stop and go
    private void Measure(PipeNetwork current, float deltaTime)
    {
        if (network != current)   // the counters are new too
        {
            network = current;
            lastPutIn = current.PutIn;
            lastTakenOut = current.TakenOut;
        }
        canMove = current.HasSources || (current.HasTargets && current.Contents.Count > 0);
        float added = current.PutIn - lastPutIn, removed = current.TakenOut - lastTakenOut;
        lastPutIn = current.PutIn;
        lastTakenOut = current.TakenOut;

        countTime += deltaTime;
        if (added <= 0f && removed <= 0f)
        {
            quietTime += deltaTime;
            return;
        }

        bool isStart = period <= 0f || countTime > LongestWait;
        if (isStart || (countTime >= ShortestCount && (quietTime > 0.3f || countTime >= 2f * ShortestCount)))
        {
            // The first burst can only be a guess. The second one tells how long a job of the machine takes.
            rate = isStart ? Mathf.Max(added, removed) / ShortestCount : Mathf.Max(putIn, takenOut) / countTime;
            period = isStart ? ShortestCount : countTime;
            countTime = putIn = takenOut = 0f;
        }
        putIn += added;
        takenOut += removed;
        quietTime = 0f;
    }

    private void Move(float deltaTime)
    {
        // From a hand pump to a tier 2 pipe is a factor of thousands, so it counts the digits. Never hectic.
        float wanted = IsMoving ? Mathf.Lerp(0.4f, 2f, Mathf.Log10(1f + rate) / 3f) : 0f;
        speed = Mathf.Lerp(speed, wanted, 1f - Mathf.Exp(-3f * deltaTime));
        Strength = Mathf.Clamp01(speed / 0.4f);

        if (wanted > 0f || speed > SettleSpeed) Phase += speed * deltaTime;
        else
        {
            // Stops with the items in the middle of the cells, where the arrows don't cover them
            float end = Mathf.Ceil(Phase - 0.001f);
            Phase = Mathf.MoveTowards(Phase, end, SettleSpeed * deltaTime);
            speed = Phase < end ? SettleSpeed : 0f;
        }
        Phase = Mathf.Repeat(Phase, Places);
    }

    // What is in there on average. Pipes that are empty between two bursts don't look empty.
    private void Blend(PipeNetwork current, float deltaTime)
    {
        capacity = current.Capacity;
        bool isEmpty = current.Contents.Count == 0;
        presence = Mathf.MoveTowards(presence, isEmpty && !IsMoving ? 0f : 1f, deltaTime / SwapTime);
        if (isEmpty)
        {
            if (presence <= 0f)
            {
                shares.Clear();
                amount = 0f;
            }
            return;
        }

        float blend = wasSkipped ? 1f : 1f - Mathf.Exp(-0.8f * deltaTime);
        foreach (NodeState content in current.Contents)
        {
            if (content.Resource == null || content.Amount <= 0) continue;
            Share share = Find(content.Resource);
            if (share == null) shares.Add(share = new Share { Resource = content.Resource, Temperature = content.Temperature });
            share.Temperature = Mathf.Lerp(share.Temperature, content.Temperature, blend);
        }

        amount = 0f;
        for (int i = shares.Count - 1; i >= 0; i--)
        {
            int now = GetAmount(current, shares[i].Resource);
            shares[i].Amount = Mathf.Lerp(shares[i].Amount, now, blend);
            // Fluids don't mix, so an old one makes way right away
            if (now <= 0 && (shares[i].Amount < 0.5f || kind == ResourceKind.Fluid)) shares.RemoveAt(i);
            else amount += shares[i].Amount;
        }
    }

    private Share Find(ResourceDefinition resource)
    {
        foreach (Share share in shares)
            if (share.Resource == resource) return share;
        return null;
    }

    private static int GetAmount(PipeNetwork network, ResourceDefinition resource)
    {
        foreach (NodeState content in network.Contents)
            if (content.Resource == resource) return content.Amount;
        return 0;
    }

    private void UpdateFluid(float deltaTime)
    {
        if (shares.Count == 0) return;
        ResourceDefinition fluid = shares[0].Resource;
        fluidLook = fluid.PipeLook;
        Color color = fluid.PipeColor;
        if (!string.IsNullOrEmpty(fluid.HotName))
            color = Color.Lerp(color, fluid.HotPipeColor,
                Mathf.InverseLerp(Heat.HotFrom - 5f, Heat.HotFrom + 5f, shares[0].Temperature));
        fluidColor = presence < 0.1f || wasSkipped ? color.linear : Color.Lerp(fluidColor, color.linear, 1f - Mathf.Exp(-5f * deltaTime));
    }

    private void UpdateItems(PipeNetwork current, float deltaTime)
    {
        chooseTime -= deltaTime;
        if (chooseTime <= 0f || wasSkipped)
        {
            chooseTime = 0.2f;
            for (int i = wasSkipped ? Places : 1; i > 0; i--) Choose(current.Pipes.Count);
        }

        float step = wasSkipped ? 1f : deltaTime / SwapTime;
        for (int i = 0; i < Places; i++)
        {
            ref Place place = ref places[i];
            if (place.Shown == place.Wanted)
            {
                if (place.Shown != null) place.Size = Mathf.MoveTowards(place.Size, 1f, step);
                continue;
            }
            place.Size = place.Shown == null ? 0f : Mathf.MoveTowards(place.Size, 0f, step);
            if (place.Size > 0f) continue;
            place.Shown = place.Wanted;
            if (wasSkipped && place.Shown != null) place.Size = 1f;
        }
    }

    // How many places have an item and which one. Changes at most one item at a time, and not for small
    // differences, so nothing flickers.
    private void Choose(int pipes)
    {
        float wanted = 0f;
        if (presence > 0f && shares.Count > 0)
        {
            float least = Mathf.Clamp(2f / pipes, LeastItems, 1f);   // a short line always has one in sight
            wanted = Places * Mathf.Lerp(least, 1f, Mathf.Sqrt(amount / Mathf.Max(1f, capacity)));
        }
        if (wanted <= 0f) used = 0;
        else if (used == 0 || Mathf.Abs(wanted - used) > 0.75f) used = Mathf.Clamp(Mathf.RoundToInt(wanted), 1, Places);

        ResourceDefinition few = null, many = null;   // the ones furthest from their share
        float mostMissing = float.MinValue, mostExtra = float.MinValue;
        foreach (Share share in shares)
        {
            float extra = Count(share.Resource) - GetPlaces(share);
            if (extra > mostExtra) (mostExtra, many) = (extra, share.Resource);
            if (-extra > mostMissing) (mostMissing, few) = (-extra, share.Resource);
        }

        bool swapped = false;
        for (int i = 0; i < Places; i++)
        {
            ResourceDefinition resource = places[i].Wanted;
            if (!IsUsed(i)) places[i].Wanted = null;
            else if (resource == null || Find(resource) == null) places[i].Wanted = GetMissing(i);
            else if (!swapped && few != many && mostMissing > 0.75f && mostExtra > 0.75f && resource == many &&
                     GetDistance(i, few) >= Places / Mathf.Max(1, 2 * (Count(few) + 1)))
            {
                places[i].Wanted = few;
                swapped = true;
            }
        }
    }

    // Spreads the places in use evenly: 0, 8, 4, 12, 2, 10...
    private bool IsUsed(int place)
    {
        int turned = ((place & 1) << 3) | ((place & 2) << 1) | ((place & 4) >> 1) | ((place & 8) >> 3);
        return turned < used;
    }

    // Everything in the pipes gets at least one place
    private float GetPlaces(Share share) => Mathf.Max(1f, used * share.Amount / Mathf.Max(0.001f, amount));

    private int Count(ResourceDefinition resource)
    {
        int count = 0;
        foreach (Place place in places)
            if (place.Wanted == resource) count++;
        return count;
    }

    // The resource with the most room left. If that is about the same, the one that is furthest away, so they alternate.
    private ResourceDefinition GetMissing(int place)
    {
        ResourceDefinition best = null;
        float bestScore = float.MinValue;
        foreach (Share share in shares)
        {
            float score = (GetPlaces(share) - Count(share.Resource)) / GetPlaces(share) +
                0.15f * GetDistance(place, share.Resource);
            if (score > bestScore) (bestScore, best) = (score, share.Resource);
        }
        return best;
    }

    // Places to the closest one with this resource
    private int GetDistance(int place, ResourceDefinition resource)
    {
        for (int distance = 1; distance <= Places / 2; distance++)
            if (places[(place + distance) % Places].Wanted == resource ||
                places[(place - distance + Places) % Places].Wanted == resource) return distance;
        return Places / 2;
    }

    // For the shader. Red, green and blue, then the picture + 1 (0 = none) with the size behind the comma.
    // Fluids have their look instead of a picture, and their size is how full the pipe is.
    public void Write(Vector4[] values, int start, ResourcePictures pictures)
    {
        if (kind == ResourceKind.Fluid)
        {
            float full = Mathf.Clamp01(amount / Mathf.Max(1f, capacity));
            float size = shares.Count == 0 ? 0f : Mathf.SmoothStep(0f, 1f, presence) * Mathf.Lerp(0.35f, 1f, full);
            values[start] = new Vector4(fluidColor.r, fluidColor.g, fluidColor.b, (int)fluidLook + size * 0.999f);
            return;
        }
        for (int i = 0; i < Places; i++)
        {
            ResourceDefinition resource = places[i].Shown;
            if (resource == null)
            {
                values[start + i] = Vector4.zero;
                continue;
            }
            Color color = resource.PipeColor.linear;
            values[start + i] = new Vector4(color.r, color.g, color.b,
                1 + pictures.Get(resource.Icon) + Mathf.SmoothStep(0f, 1f, places[i].Size) * 0.999f);
        }
    }
}
