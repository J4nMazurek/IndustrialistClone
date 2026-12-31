using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

// The files with saved factories. The game makes one for every name, and a few automatic ones that take turns.
public class SaveFiles
{
    private const string Mark = "IndustrialistClone factory";   // so any other file is recognized at once
    private const int Version = 1;                    // only goes up when an older game can't read it anymore
    private const string Ending = ".factory", AutomaticEnding = ".autosave";

    private readonly string folder;

    public SaveFiles(string folder) => this.folder = folder;

    // Newest first. Files that can't be read are left out.
    public List<SaveInfo> GetAll()
    {
        List<SaveInfo> all = new();
        if (!Directory.Exists(folder)) return all;
        foreach (string path in Directory.GetFiles(folder))
        {
            if (!path.EndsWith(Ending) && !path.EndsWith(AutomaticEnding)) continue;
            try
            {
                using BinaryReader reader = new(File.OpenRead(path));
                all.Add(ReadInfo(reader, path));
            }
            catch (Exception exception) when (IsFileProblem(exception)) { }
        }
        all.Sort((a, b) => b.Time.CompareTo(a.Time));
        return all;
    }

    public bool Exists(string name) => File.Exists(GetPath(name));

    public void Write(SaveInfo info, Dictionary<string, object> data)
    {
        Directory.CreateDirectory(folder);
        info.Path ??= GetPath(info.Name);

        // Next to it first, so the old one is still there when something goes wrong halfway
        string temporary = info.Path + ".new";
        using (FileStream file = File.Create(temporary))
        {
            using (BinaryWriter writer = new(file, Encoding.UTF8, true)) WriteInfo(writer, info);
            using GZipStream packed = new(file, CompressionLevel.Fastest);
            using BufferedStream buffer = new(packed, 1 << 16);
            using BinaryWriter content = new(buffer);
            SaveFormat.Write(content, data);
        }
        if (File.Exists(info.Path)) File.Replace(temporary, info.Path, null);
        else File.Move(temporary, info.Path);
    }

    public Dictionary<string, object> Read(SaveInfo info)
    {
        using FileStream file = File.OpenRead(info.Path);
        using (BinaryReader reader = new(file, Encoding.UTF8, true)) ReadInfo(reader, info.Path);
        using GZipStream packed = new(file, CompressionMode.Decompress);
        using BufferedStream buffer = new(packed, 1 << 16);
        using BinaryReader content = new(buffer);
        return (Dictionary<string, object>)SaveFormat.Read(content);
    }

    public void Delete(SaveInfo info) => File.Delete(info.Path);

    // The automatic save that is replaced next: a free place, or the oldest
    public string GetAutomaticPath(int count)
    {
        string oldest = null;
        for (int i = 1; i <= count; i++)
        {
            string path = Path.Combine(folder, i + AutomaticEnding);
            if (!File.Exists(path)) return path;
            if (oldest == null || File.GetLastWriteTimeUtc(path) < File.GetLastWriteTimeUtc(oldest)) oldest = path;
        }
        return oldest;
    }

    // Everything that can be wrong with a file, or with the disk
    public static bool IsFileProblem(Exception exception) => exception is IOException or UnauthorizedAccessException or
        InvalidDataException or ArgumentException or InvalidCastException or NotSupportedException or FormatException;

    // Not every letter can be in the name of a file, but a factory can have any name
    private string GetPath(string name) => Path.Combine(folder, ToSafeName(name) + Ending);

    public static string ToSafeName(string name)
    {
        StringBuilder safe = new();
        foreach (char letter in name)
        {
            bool isBad = letter is '%' or '.' || Array.IndexOf(Path.GetInvalidFileNameChars(), letter) >= 0;
            safe.Append(isBad ? $"%{(int)letter:X2}" : letter.ToString());
        }
        return safe.ToString();
    }

    public static string FromSafeName(string safe) => Regex.Replace(safe, "%([0-9A-F]{2})",
        found => ((char)Convert.ToInt32(found.Groups[1].Value, 16)).ToString());

    private static void WriteInfo(BinaryWriter writer, SaveInfo info)
    {
        writer.Write(Mark);
        writer.Write(Version);
        writer.Write(info.Name);
        writer.Write(info.IsAutomatic);
        writer.Write(info.Time.ToUniversalTime().Ticks);
        writer.Write(info.Buildings);
        writer.Write(info.Money);
    }

    private static SaveInfo ReadInfo(BinaryReader reader, string path)
    {
        if (reader.ReadString() != Mark) throw new InvalidDataException("This is not a saved factory");
        if (reader.ReadInt32() > Version) throw new InvalidDataException("It was saved by a newer version of the game");
        return new SaveInfo
        {
            Path = path, Name = reader.ReadString(), IsAutomatic = reader.ReadBoolean(),
            Time = new DateTime(reader.ReadInt64(), DateTimeKind.Utc).ToLocalTime(),
            Buildings = reader.ReadInt32(), Money = reader.ReadInt64()
        };
    }
}
