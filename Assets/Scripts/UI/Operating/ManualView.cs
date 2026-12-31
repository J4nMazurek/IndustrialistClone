using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;

// The open manual at the right side of the screen: a sheet of paper with its tabs on top. ManualReader knows what is
// open. How it looks is in GameHUD.uss under "Manuals", its colours come from the manual.
public class ManualView
{
    private readonly VisualElement root, tabs, sheet;
    private readonly string interactKey;
    private int shown = -1;

    public ManualView(VisualElement root, string interactKey)
    {
        this.root = root;
        this.interactKey = interactKey;
        root.Clear();
        root.Add(tabs = CreateBox("manual-tabs"));
        root.Add(sheet = CreateBox("manual-sheet"));
    }

    // Called every frame, but a page is only made when it's turned
    public void Show(ManualReader reader, bool isHidden)
    {
        root.EnableInClassList("shown", reader.IsOpen && !isHidden);
        if (shown == reader.Changes) return;
        shown = reader.Changes;
        tabs.Clear();
        sheet.Clear();
        if (!reader.IsOpen) return;

        ManualDefinition manual = reader.Manual;
        if (manual.Font != null) root.style.unityFontDefinition = FontDefinition.FromFont(manual.Font);
        else root.style.unityFontDefinition = StyleKeyword.Null;
        root.style.color = manual.Ink;
        sheet.style.backgroundColor = manual.Paper;
        AddTabs(reader);
        for (int i = 0; i < 4; i++) sheet.Add(CreateBox("manual-hole manual-hole-" + i));

        VisualElement page = CreateBox("manual-page");
        sheet.Add(page);
        if (reader.PageNumber == 0) AddFront(page, reader);
        else AddPage(page, reader);
        sheet.Add(CreateBox("manual-foot", Text($"{reader.Keys}.  {interactKey}: put it away"),
            Text($"{reader.PageNumber + 1} / {reader.Pages.Count}", "manual-number")));
    }

    private void AddTabs(ManualReader reader)
    {
        int number = 0, open = -1;
        for (int i = 0; i <= reader.PageNumber; i++)
            if (reader.Pages[i].Tab != null) open++;
        foreach (ManualPage page in reader.Pages)
        {
            if (page.Tab == null) continue;
            VisualElement tab = CreateBox(number == open ? "manual-tab open" : "manual-tab", Text($"{number + 1}  {page.Tab}"));
            tab.style.backgroundColor = number == open ? reader.Manual.Paper : reader.Manual.Cover;
            tab.style.color = number == open ? reader.Manual.Ink : Color.white;
            tabs.Add(tab);
            number++;
        }
    }

    private static void AddFront(VisualElement page, ManualReader reader)
    {
        ManualDefinition manual = reader.Manual;
        page.AddToClassList("front");
        VisualElement plate = CreateBox("manual-plate", Text(manual.Title, "manual-title"));
        plate.style.backgroundColor = manual.Cover;
        page.Add(CreateBox("manual-stain"));
        page.Add(plate);
        page.Add(Text($"Document {manual.Number}", "manual-text"));
        page.Add(Text($"Revision {manual.Revision}", "manual-text"));
        AddBlocks(page, reader.Pages[0], manual);
    }

    private static void AddPage(VisualElement page, ManualReader reader)
    {
        ManualDefinition manual = reader.Manual;
        page.Add(CreateBox("manual-head", Text(manual.Number), Text($"Rev. {manual.Revision}")));
        Label title = Text(reader.Pages[reader.PageNumber].Title, "manual-heading");
        title.style.color = manual.Cover;
        title.style.borderBottomColor = manual.Cover;
        page.Add(title);
        AddBlocks(page, reader.Pages[reader.PageNumber], manual);
    }

    private static void AddBlocks(VisualElement page, ManualPage content, ManualDefinition manual)
    {
        foreach (ManualBlock block in content.Blocks)
            page.Add(block.Kind switch
            {
                ManualBlockKind.Heading => Text(block.Text, "manual-subheading"),
                ManualBlockKind.Step => CreateBox("manual-step", Text(block.Number, "manual-step-number"), Name(block.Text, "manual-text")),
                ManualBlockKind.Table => CreateTable(block.Rows, manual),
                ManualBlockKind.Drawing => CreateDrawing(block.Text, manual),
                ManualBlockKind.Note => Name(block.Text, "manual-note"),
                ManualBlockKind.Warning => CreateBox("manual-warning", Name(block.Text, "manual-text")),
                _ => Name(block.Text, "manual-text")
            });
    }

    private static VisualElement CreateTable(List<string[]> rows, ManualDefinition manual)
    {
        VisualElement table = CreateBox("manual-table");
        float[] shares = GetShares(rows);
        for (int i = 0; i < rows.Count; i++)
        {
            VisualElement row = CreateBox(i == 0 ? "manual-row head" : "manual-row");
            if (i == 0) row.style.borderBottomColor = manual.Cover;
            for (int column = 0; column < rows[i].Length && column < shares.Length; column++)
            {
                Label cell = Name(rows[i][column], "manual-cell");
                cell.style.width = Length.Percent(shares[column] * 100f);
                row.Add(cell);
            }
            table.Add(row);
        }
        return table;
    }

    // Every column gets as much room as its longest text needs, but a long one doesn't push the others away
    private static float[] GetShares(List<string[]> rows)
    {
        const float least = 5f, most = 34f;   // signs
        float[] shares = new float[rows[0].Length];
        float total = 0f;
        for (int column = 0; column < shares.Length; column++)
        {
            float longest = least;
            foreach (string[] row in rows)
                if (column < row.Length) longest = Mathf.Max(longest, row[column].Length + 1.5f);
            shares[column] = Mathf.Min(longest, most);
            total += shares[column];
        }
        for (int column = 0; column < shares.Length; column++) shares[column] /= total;
        return shares;
    }

    private static VisualElement CreateDrawing(string name, ManualDefinition manual)
    {
        Texture2D drawing = manual.FindDrawing(name);
        if (drawing == null)
        {
            Debug.LogError($"{manual.name} has no drawing named {name}.", manual);
            return Text($"[{name}]", "manual-text");
        }
        Image image = new() { image = drawing, scaleMode = ScaleMode.ScaleToFit, tintColor = manual.Ink, pickingMode = PickingMode.Ignore };
        image.AddToClassList("manual-drawing");
        image.style.aspectRatio = (float)drawing.width / drawing.height;
        return image;
    }
}
