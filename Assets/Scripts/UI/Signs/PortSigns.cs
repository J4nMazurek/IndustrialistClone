using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;
using static HUDTexts;

// The names next to the ports of one building, seen from above: what goes in and comes out there, and how much.
// For the building the player points at or is placing.
public class PortSigns
{
    private const float Gap = 3f;        // pixels between two signs
    private const int MostNames = 3;     // in one sign

    private class Sign
    {
        public VisualElement Root;
        public Vector3 Edge;       // in the world, where the sign starts
        public Vector3 Outward;    // away from the building
        public Rect Place;
    }

    private readonly VisualElement root;
    private readonly List<Sign> signs = new();
    private readonly List<PortUse> uses = new();
    private Build shown;
    private RecipeDefinition shownRecipe;
    private ResourceDefinition shownChoice;

    public PortSigns(VisualElement root) => this.root = root;

    // Every frame. Null hides them.
    public void Show(Build build, float height)
    {
        if (build != shown || build?.PortRecipe != shownRecipe || build?.Choice != shownChoice) Fill(build, height);
        if (signs.Count > 0) Place();
    }

    private void Fill(Build build, float height)
    {
        shown = build;
        shownRecipe = build?.PortRecipe;
        shownChoice = build?.Choice;
        root.Clear();
        signs.Clear();
        if (build == null || build.Definition.HasInnerPipes) return;

        for (int i = 0; i < build.Nodes.Length; i++)
        {
            Vector2Int pipeCell = build.GetPipeCell(i);
            Vector3 outward = XRayMarkers.ToWorld(pipeCell - build.GetNodeCell(i));
            Sign sign = new()
            {
                Root = CreateSign(build, i), Outward = outward,
                Edge = GridMath.GetCenter(pipeCell) + Vector3.up * height + outward * 0.5f
            };
            root.Add(sign.Root);
            signs.Add(sign);
        }
    }

    private VisualElement CreateSign(Build build, int node)
    {
        NodeDefinition port = build.Definition.Nodes[node];
        bool isInput = port.Direction == NodeDirection.Input;
        VisualElement sign = CreateBox(isInput ? "port-sign input" : "port-sign output");
        PortUses.Find(build, node, uses);
        if (uses.Count == 0)
        {
            string any = port.Kind == ResourceKind.Item ? "Any item" : "Any fluid";
            if (build.Definition.Task is DepotTaskDefinition) any += ", waste costs money";
            sign.Add(Text(build.Definition.Recipes.Length == 0 ? any : "Not used now", "port-name"));
            return sign;
        }

        foreach (PortUse use in uses.Take(MostNames)) sign.Add(Picture(use.Icon, "port-icon"));
        string names = string.Join(" / ", uses.Take(MostNames).Select(use => use.Name));
        if (uses.Count > MostNames) names += $" / {uses.Count - MostNames} more";
        sign.Add(Text(names, "port-name"));
        if (uses.Count == 1 && uses[0].PerSecond > 0f) sign.Add(Text(Rate(uses[0].PerSecond), "port-rate"));
        if (!isInput && uses.Exists(use => use.Resource.IsWaste)) sign.Add(Text("waste", "port-rate"));
        return sign;
    }

    // Each one beside its port. Where they would cover each other the next one moves on.
    private void Place()
    {
        Camera camera = Camera.main;
        if (camera == null || root.panel == null) return;
        for (int i = 0; i < signs.Count; i++)
        {
            Sign sign = signs[i];
            Vector2 size = sign.Root.layout.size;
            bool isReady = size.x > 0f;   // it only has a size after its first frame
            sign.Root.style.visibility = isReady ? Visibility.Visible : Visibility.Hidden;
            if (!isReady) continue;

            Vector2 edge = ToPanel(sign.Edge, camera);
            Vector2 away = ToPanel(sign.Edge + sign.Outward, camera) - edge;
            bool isBeside = Mathf.Abs(away.x) > Mathf.Abs(away.y);
            Vector2 corner = isBeside
                ? new Vector2(away.x > 0f ? edge.x + Gap : edge.x - size.x - Gap, edge.y - size.y * 0.5f)
                : new Vector2(edge.x - size.x * 0.5f, away.y > 0f ? edge.y + Gap : edge.y - size.y - Gap);
            Vector2 step = (isBeside || away.y > 0f ? Vector2.up : Vector2.down) * (size.y + Gap);
            sign.Place = new Rect(corner, size);
            for (int other = 0; other < i; other++)
            {
                if (!sign.Place.Overlaps(signs[other].Place)) continue;
                sign.Place.position += step;
                other = -1;   // it can cover an earlier one now
            }
            sign.Root.style.translate = new Translate(sign.Place.x, sign.Place.y);
        }
    }

    // The camera and this element both fill the screen
    private Vector2 ToPanel(Vector3 point, Camera camera)
    {
        Vector2 place = camera.WorldToViewportPoint(point);
        return new Vector2(place.x, 1f - place.y) * root.layout.size;
    }
}
