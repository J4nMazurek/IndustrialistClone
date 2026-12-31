using System.Collections.Generic;
using UnityEngine;

// The sound, the dust and the little drop when something is placed or deleted. Sits on "Placement effects" in the
// Hierarchy, with the sounds and the dust as its children. WorldController tells it about every change.
// All changes of one frame make one sound together and share the dust, so a row or a paste of fifty buildings
// is still one thud.
[DefaultExecutionOrder(60)]   // after everything that can change the world
public class PlacementEffects : MonoBehaviour
{
    // A building or pipe that came or went in this frame
    private struct Change
    {
        public Vector2 Corner;   // bottom left, in metres
        public Vector2 Size;
        public bool IsNew;
    }

    [SerializeField] private ToolSounds sounds;
    [SerializeField] private PlacementDust dust;
    [SerializeField] private SettlingSettings settling = new();

    private const float SampleLength = 3f;   // metres, a building of a usual size

    private readonly List<Change> changes = new();
    private readonly List<SettlingModel> settlingModels = new();
    private readonly List<Vector2Int> placedPipes = new();   // their cells. They make no dust.
    private bool hasPlacedWire;
    private bool hasRemovedWire;
    private bool isRefused;
    private bool isReady;   // what is there from the start is silent

    // The effects of these follow at the end of the frame

    // place is the object that holds the model on the grid
    public void Placed(Build build, Transform place)
    {
        if (!isReady) return;
        changes.Add(new Change { Corner = build.Position, Size = build.Size, IsNew = true });
        if (settling.Time > 0f && settlingModels.Count < settling.MostAtOnce)
            settlingModels.Add(new SettlingModel(place, settling.GetHeight(GetLength(build.Size))));
    }

    public void PlacedPipe(Vector2Int cell) => placedPipes.Add(cell);
    public void Placed(Wire wire) => hasPlacedWire = true;
    public void Switched() => hasPlacedWire = true;   // a handle clicks like a wire

    public void Removed(Build build) => AddRemoved(build.Position, build.Size);
    public void Removed(Pipe pipe) => AddRemoved(pipe.Position, Vector2.one);
    public void Removed(Wire wire) => hasRemovedWire = true;

    // For a click that can't do anything
    public void Refuse() => isRefused = true;

    // Without placing anything, to hear how loud it is
    public void PlaySample() => sounds.PlayPlaced(SampleLength, 1f);

    private void AddRemoved(Vector2 corner, Vector2 size)
    {
        if (isReady) changes.Add(new Change { Corner = corner, Size = size });
    }

    private void LateUpdate()
    {
        if (isReady)
        {
            PlaySound();
            EmitDust();
            Settle();
        }

        changes.Clear();
        placedPipes.Clear();
        hasPlacedWire = false;
        hasRemovedWire = false;
        isRefused = false;
        isReady = true;
    }

    // Only the most important thing makes a sound: buildings before pipes, and pipes before wires
    private void PlaySound()
    {
        float biggestPlaced = GetBiggest(isNew: true);
        float biggestRemoved = GetBiggest(isNew: false);
        float nearness = GetNearness();

        if (biggestPlaced > 0f) sounds.PlayPlaced(biggestPlaced, nearness);
        else if (placedPipes.Count > 0) sounds.PlayPipes(nearness);
        else if (biggestRemoved > 0f) sounds.PlayRemoved(biggestRemoved, nearness);
        else if (hasPlacedWire) sounds.PlayWire();
        else if (hasRemovedWire) sounds.PlayWireRemoved();
        else if (isRefused) sounds.PlayRefused();
    }

    // Metres, 0 if there is none
    private float GetBiggest(bool isNew)
    {
        float biggest = 0f;
        foreach (Change change in changes)
            if (change.IsNew == isNew) biggest = Mathf.Max(biggest, GetLength(change.Size));
        return biggest;
    }

    // 1 = in view. Less when it happens outside the view, for example with undo.
    private float GetNearness()
    {
        int count = changes.Count + placedPipes.Count;
        if (count == 0 || Camera.main == null) return 1f;

        Vector2 middle = Vector2.zero;
        foreach (Change change in changes) middle += (change.Corner + change.Size * 0.5f) / count;
        foreach (Vector2Int cell in placedPipes) middle += (cell + Vector2.one * 0.5f) / count;
        return sounds.GetNearness(Camera.main.WorldToViewportPoint(new Vector3(middle.x, 0f, middle.y)));
    }

    private void EmitDust()
    {
        float wanted = 0f;
        foreach (Change change in changes) wanted += dust.GetCount(change.Size, change.IsNew);
        if (wanted <= 0f) return;

        float share = Mathf.Min(1f, dust.MostAtOnce / wanted);
        foreach (Change change in changes) dust.Emit(change.Corner, change.Size, change.IsNew, share);
    }

    private void Settle()
    {
        for (int i = settlingModels.Count - 1; i >= 0; i--)
        {
            bool isDone = settlingModels[i].Move(Time.deltaTime, settling.Time);
            if (!isDone) continue;
            settlingModels[i] = settlingModels[settlingModels.Count - 1];   // the order doesn't matter
            settlingModels.RemoveAt(settlingModels.Count - 1);
        }
    }

    // Metres along a side, as if the building were square
    private static float GetLength(Vector2 size) => Mathf.Sqrt(size.x * size.y);
}
