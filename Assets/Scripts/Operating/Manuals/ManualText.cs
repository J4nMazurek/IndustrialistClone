using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

public enum ManualBlockKind { Text, Heading, Step, Table, Drawing, Note, Warning }

// One thing on a page
public class ManualBlock
{
    public ManualBlockKind Kind;
    public string Text;            // of a step without its number, of a drawing its name
    public string Number;          // of a step
    public List<string[]> Rows;    // of a table, the first one is its head
}

public class ManualPage
{
    public string Title, Tab;      // Tab is null without one
    public List<ManualBlock> Blocks = new();
}

// Reads the text file of a manual. How to write one, every line by itself:
//   # Starting | Start     a new page, with a tab named Start (the tab can be left out)
//   ## Before you begin    a smaller heading
//   1. Switch on the pumps a step
//   | No. | Name |         a row of a table, the first one is its head
//   ![Panel]               a drawing of the manual
//   > Don't trust pump 3   a note that somebody wrote by hand
//   ! Never do this        a warning in a red frame
// Any other line is a piece of normal text. **bold** works everywhere.
// What is before the first # is on the front page. {Name} is a value of the machine, see ControlBoard.AddText.
public static class ManualText
{
    private static readonly Regex step = new(@"^(\d+)\.\s+(.*)$");
    private static readonly Regex bold = new(@"\*\*(.+?)\*\*");
    private static readonly Regex value = new(@"\{([^{}]+)\}");

    public static List<ManualPage> Read(string text, Func<string, string> getValue)
    {
        List<ManualPage> pages = new() { new ManualPage() };
        ManualBlock table = null;   // the next row belongs to it
        foreach (string raw in text.Split('\n'))
        {
            string line = Fill(raw.Trim(), getValue);
            ManualPage page = pages[^1];
            if (!line.StartsWith("|")) table = null;
            if (line.Length == 0) continue;
            if (line.StartsWith("# "))
            {
                string[] names = line.Substring(2).Split('|');
                pages.Add(new ManualPage { Title = names[0].Trim(), Tab = names.Length > 1 ? names[1].Trim() : null });
            }
            else if (line.StartsWith("|"))
            {
                if (table == null) page.Blocks.Add(table = new ManualBlock { Kind = ManualBlockKind.Table, Rows = new() });
                table.Rows.Add(Array.ConvertAll(line.Trim('|').Split('|'), cell => cell.Trim()));
            }
            else page.Blocks.Add(CreateBlock(line));
        }
        return pages;
    }

    private static ManualBlock CreateBlock(string line)
    {
        if (line.StartsWith("## ")) return new ManualBlock { Kind = ManualBlockKind.Heading, Text = line.Substring(3) };
        if (line.StartsWith("![")) return new ManualBlock { Kind = ManualBlockKind.Drawing, Text = line.Substring(2).TrimEnd(']') };
        if (line.StartsWith("> ")) return new ManualBlock { Kind = ManualBlockKind.Note, Text = line.Substring(2) };
        if (line.StartsWith("! ")) return new ManualBlock { Kind = ManualBlockKind.Warning, Text = line.Substring(2) };
        Match match = step.Match(line);
        return match.Success
            ? new ManualBlock { Kind = ManualBlockKind.Step, Number = match.Groups[1].Value, Text = match.Groups[2].Value }
            : new ManualBlock { Kind = ManualBlockKind.Text, Text = line };
    }

    private static string Fill(string line, Func<string, string> getValue)
    {
        line = value.Replace(line, match => getValue(match.Groups[1].Value));
        return bold.Replace(line, "<b>$1</b>");
    }
}
