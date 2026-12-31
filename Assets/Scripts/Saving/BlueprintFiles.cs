using System;
using System.Collections.Generic;
using System.IO;

// What the player made and wants to use again, also in another factory: circuit boards and control panels. Every one is a text file
// with the same text that the clipboard gets, so players can also give each other the files.
public class BlueprintFiles
{
    public const string BoardEnding = ".board", PanelEnding = ".panel";

    private readonly string folder;

    public BlueprintFiles Examples { get; }   // that came with the game, or null

    public BlueprintFiles(string folder, BlueprintFiles examples = null) => (this.folder, Examples) = (folder, examples);

    // The names in the order of the alphabet
    public List<string> GetAll(string ending)
    {
        List<string> names = new();
        if (!Directory.Exists(folder)) return names;
        foreach (string path in Directory.GetFiles(folder))
            if (path.EndsWith(ending)) names.Add(SaveFiles.FromSafeName(Path.GetFileNameWithoutExtension(path)));
        names.Sort(StringComparer.CurrentCultureIgnoreCase);
        return names;
    }

    public bool Exists(string name, string ending) => File.Exists(GetPath(name, ending));

    public void Write(string name, string ending, string text)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(GetPath(name, ending), text);
    }

    public string Read(string name, string ending) => File.ReadAllText(GetPath(name, ending));
    public void Delete(string name, string ending) => File.Delete(GetPath(name, ending));

    private string GetPath(string name, string ending) => Path.Combine(folder, SaveFiles.ToSafeName(name) + ending);
}
