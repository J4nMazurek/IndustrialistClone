using System;
using System.Collections.Generic;
using System.IO;

// Turns plain data into bytes and back: numbers, texts, lists and dictionaries with names, in any mix.
// It writes down what everything is, so a newer version of the game can read an old file and skip what it doesn't know.
public static class SaveFormat
{
    private enum Tag : byte { Null, False, True, Whole, Float, Double, Text, List, Dictionary }

    public static void Write(BinaryWriter writer, object value)
    {
        Dictionary<string, int> texts = new(StringComparer.Ordinal);   // every text is written once, then only its number
        WriteValue(value);

        void WriteValue(object value)
        {
            switch (value)
            {
                case null: writer.Write((byte)Tag.Null); break;
                case bool isTrue: writer.Write((byte)(isTrue ? Tag.True : Tag.False)); break;
                case float number:
                    writer.Write((byte)Tag.Float);
                    writer.Write(number);
                    break;
                case double number:
                    writer.Write((byte)Tag.Double);
                    writer.Write(number);
                    break;
                case string text:
                    writer.Write((byte)Tag.Text);
                    WriteText(text);
                    break;
                case Dictionary<string, object> dictionary:
                    writer.Write((byte)Tag.Dictionary);
                    writer.Write(dictionary.Count);
                    foreach ((string name, object item) in dictionary)
                    {
                        WriteText(name);
                        WriteValue(item);
                    }
                    break;
                case List<object> list:
                    writer.Write((byte)Tag.List);
                    writer.Write(list.Count);
                    foreach (object item in list) WriteValue(item);
                    break;
                default:
                    writer.Write((byte)Tag.Whole);
                    writer.Write(Convert.ToInt64(value));
                    break;
            }
        }

        void WriteText(string text)
        {
            if (texts.TryGetValue(text, out int number))
            {
                writer.Write(number);
                return;
            }
            writer.Write(texts.Count);
            writer.Write(text);
            texts.Add(text, texts.Count);
        }
    }

    private const int Deepest = 200;   // lists in lists, or a file that was made on purpose could stop the game

    public static object Read(BinaryReader reader)
    {
        List<string> texts = new();
        return ReadValue(0);

        object ReadValue(int depth)
        {
            if (depth > Deepest) throw new InvalidDataException("Too many lists in lists");
            Tag tag = (Tag)reader.ReadByte();
            switch (tag)
            {
                case Tag.Null: return null;
                case Tag.False: return false;
                case Tag.True: return true;
                case Tag.Whole: return reader.ReadInt64();
                case Tag.Float: return reader.ReadSingle();
                case Tag.Double: return reader.ReadDouble();
                case Tag.Text: return ReadText();
                case Tag.List:
                    int length = reader.ReadInt32();
                    List<object> list = new();
                    for (int i = 0; i < length; i++) list.Add(ReadValue(depth + 1));
                    return list;
                case Tag.Dictionary:
                    int count = reader.ReadInt32();
                    Dictionary<string, object> dictionary = new();
                    for (int i = 0; i < count; i++)
                    {
                        string name = ReadText();
                        dictionary[name] = ReadValue(depth + 1);
                    }
                    return dictionary;
                default: throw new InvalidDataException($"Unknown kind of data: {tag}");
            }
        }

        string ReadText()
        {
            int number = reader.ReadInt32();
            if (number == texts.Count) texts.Add(reader.ReadString());
            return texts[number];
        }
    }
}
