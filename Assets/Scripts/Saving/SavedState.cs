using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;

// Reads everything that a part of the world holds, like a building with its reactor, and puts it back into a new one.
// It goes through the fields by itself, so a new machine is saved without any code for it. The rules:
//
// - A field that can change is saved under its name. Rename it, and old saves lose only that value.
// - What a readonly field points at was made by the constructor. That object is a "part": it stays the same one, and its
//   fields are filled in. So lambdas and other objects that use it keep working.
// - A field that can change and points at a part, like the load a crane holds, is saved as the place of that part.
// - Left out: [NotSaved], functions, settings ([Serializable] classes), and World, Wire, Pipe and ControlBoard,
//   which WorldSave does itself.
public class SavedState
{
    private const string PartKey = "@";   // no field has this name
    private const BindingFlags OwnFields =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    // Something that isn't in the game anymore. What it was part of keeps what it had.
    private class MissingException : Exception { }

    private readonly struct Field
    {
        public readonly string Name;
        public readonly FieldInfo Info;
        public Type Type => Info.FieldType;
        public bool IsFixed => Info.IsInitOnly;

        public Field(string name, FieldInfo info)
        {
            Name = name;
            Info = info;
        }
    }

    private static readonly Type[] neverSaved =
        { typeof(World), typeof(Wire), typeof(Pipe), typeof(PipeNetwork), typeof(ControlBoard), typeof(System.Random) };

    private readonly SaveKeys keys;
    private readonly World world;
    private readonly Dictionary<Type, List<Field>> fieldsOf = new();

    public SavedState(SaveKeys keys, World world)
    {
        this.keys = keys;
        this.world = world;
    }

    // ---- Saving ----

    // By part, the root itself is ""
    public Dictionary<string, object> Read(object root)
    {
        Dictionary<string, object> state = new();
        Dictionary<object, string> places = new(ReferenceComparer.Instance);
        List<(string place, object part)> parts = FindParts(root);
        foreach ((string place, object part) in parts) places.Add(part, place);
        foreach ((string place, object part) in parts)
        {
            Dictionary<string, object> fields = ReadFields(part, places, true);
            if (fields.Count > 0) state.Add(place, fields);
        }
        return state;
    }

    private Dictionary<string, object> ReadFields(object owner, Dictionary<object, string> places, bool isPart)
    {
        Dictionary<string, object> values = new();
        foreach (Field field in GetFields(owner.GetType()))
        {
            if (isPart && field.IsFixed && !HasOwnContents(field.Type)) continue;
            values.Add(field.Name, ReadValue(field.Info.GetValue(owner), field.Type, places));
        }
        return values;
    }

    private object ReadValue(object value, Type type, Dictionary<object, string> places)
    {
        switch (value)
        {
            case null: return null;
            case string or bool or float or double: return value;
            case Enum: return value.ToString();
            case Build build: return build.InstanceID;
            case ScriptableObject definition: return SaveKeys.GetKey(definition);
            case IDictionary dictionary:
                Type[] types = type.GetGenericArguments();
                List<object> pairs = new();
                foreach (DictionaryEntry pair in dictionary)
                {
                    pairs.Add(ReadValue(pair.Key, types[0], places));
                    pairs.Add(ReadValue(pair.Value, types[1], places));
                }
                return pairs;
            case IList list:
                List<object> items = new(list.Count);
                foreach (object item in list) items.Add(ReadValue(item, GetItemType(type), places));
                return items;
        }
        if (type.IsPrimitive || Nullable.GetUnderlyingType(type) is { IsPrimitive: true }) return Convert.ToInt64(value);
        if (places.TryGetValue(value, out string place)) return new Dictionary<string, object> { { PartKey, place } };
        if (value.GetType() != (Nullable.GetUnderlyingType(type) ?? type))
            throw new NotSupportedException($"A {value.GetType()} in a field for a {type} can't be saved");
        return ReadFields(value, places, false);
    }

    // ---- Loading ----

    // root has to be new, or it keeps something of its own. Returns how many of its parts couldn't be filled in.
    public int Write(object root, Dictionary<string, object> state)
    {
        Dictionary<string, object> parts = new();
        foreach ((string place, object part) in FindParts(root)) parts.Add(place, part);

        int missing = 0;
        foreach ((string place, object saved) in state)
        {
            if (!parts.TryGetValue(place, out object part)) continue;   // an older version had it
            try
            {
                WriteFields(part, (Dictionary<string, object>)saved, parts);
            }
            catch (MissingException)
            {
                missing++;
            }
        }
        return missing;
    }

    private void WriteFields(object owner, Dictionary<string, object> saved, Dictionary<string, object> parts)
    {
        // First all of them, so nothing changes when one can't be found
        List<(FieldInfo info, object value)> found = new();
        foreach (Field field in GetFields(owner.GetType()))
        {
            if (!saved.TryGetValue(field.Name, out object value)) continue;   // it is new, so it keeps what it has
            found.Add((field.Info, WriteValue(value, field.Type, field.IsFixed ? field.Info.GetValue(owner) : null, parts)));
        }
        foreach ((FieldInfo info, object value) in found) info.SetValue(owner, value);
    }

    // existing is a collection that has to stay the same one
    private object WriteValue(object saved, Type type, object existing, Dictionary<string, object> parts)
    {
        type = Nullable.GetUnderlyingType(type) is Type underlying && saved != null ? underlying : type;
        if (saved == null) return type.IsValueType && Nullable.GetUnderlyingType(type) == null ? throw new MissingException() : null;
        if (type == typeof(string)) return saved;
        if (type.IsEnum) return Enum.TryParse(type, (string)saved, out object number) ? number : throw new MissingException();
        if (type.IsPrimitive) return Convert.ChangeType(saved, type, CultureInfo.InvariantCulture);
        if (type == typeof(Build))
            return world.Builds.TryGetValue(Convert.ToInt32(saved), out Build build) ? build : null;
        if (typeof(ScriptableObject).IsAssignableFrom(type))
            return keys.TryFind(type, (string)saved, out ScriptableObject definition) ? definition : throw new MissingException();

        if (saved is List<object> items)
        {
            if (typeof(IDictionary).IsAssignableFrom(type)) return WriteDictionary(items, type, existing, parts);
            return type.IsArray ? WriteArray(items, type, existing, parts) : WriteList(items, type, existing, parts);
        }

        Dictionary<string, object> fields = (Dictionary<string, object>)saved;
        if (fields.TryGetValue(PartKey, out object place))
            return parts.TryGetValue((string)place, out object part) ? part : throw new MissingException();
        object created = Create(type);
        WriteFields(created, fields, parts);
        return created;
    }

    private object WriteDictionary(List<object> items, Type type, object existing, Dictionary<string, object> parts)
    {
        Type[] types = type.GetGenericArguments();
        IDictionary dictionary = (IDictionary)(existing ?? Activator.CreateInstance(type));
        dictionary.Clear();
        for (int i = 0; i + 1 < items.Count; i += 2)
            dictionary[WriteValue(items[i], types[0], null, parts)] = WriteValue(items[i + 1], types[1], null, parts);
        return dictionary;
    }

    private object WriteArray(List<object> items, Type type, object existing, Dictionary<string, object> parts)
    {
        Array array = (Array)(existing ?? Array.CreateInstance(type.GetElementType(), items.Count));
        for (int i = 0; i < Mathf.Min(items.Count, array.Length); i++)
            array.SetValue(WriteValue(items[i], type.GetElementType(), null, parts), i);
        return array;
    }

    private object WriteList(List<object> items, Type type, object existing, Dictionary<string, object> parts)
    {
        List<object> values = items.ConvertAll(item => WriteValue(item, GetItemType(type), null, parts));
        IList list = (IList)(existing ?? Activator.CreateInstance(type));
        list.Clear();
        foreach (object value in values) list.Add(value);
        return list;
    }

    private static object Create(Type type)
    {
        bool hasConstructor = type.IsValueType || type.GetConstructor(Type.EmptyTypes) != null;
        return hasConstructor ? Activator.CreateInstance(type) : RuntimeHelpers.GetUninitializedObject(type);
    }

    // ---- What is in an object ----

    // The root and everything that its constructor made, with the way to it, like "Task.Crane.Yard.Loads.2".
    // The shortest way counts, so it's always the same.
    private List<(string place, object part)> FindParts(object root)
    {
        List<(string place, object part)> parts = new();
        HashSet<object> known = new(ReferenceComparer.Instance);
        Add("", root);
        for (int i = 0; i < parts.Count; i++)
        {
            (string place, object part) = parts[i];
            string start = place.Length > 0 ? place + "." : "";
            foreach (Field field in GetFields(part.GetType()))
            {
                if (!field.IsFixed || field.Info.GetValue(part) is not object value) continue;
                if (IsPart(value.GetType())) Add(start + field.Name, value);
                else if (value is IList list && HoldsParts(field.Type))
                    for (int j = 0; j < list.Count; j++) Add($"{start}{field.Name}.{j}", list[j]);
            }
        }
        return parts;

        void Add(string place, object part)
        {
            if (part != null && known.Add(part)) parts.Add((place, part));
        }
    }

    private static bool IsPart(Type type) => type.IsClass && type.Assembly == typeof(World).Assembly &&
        !type.IsArray && !typeof(ScriptableObject).IsAssignableFrom(type) && type != typeof(Build);

    // Arrays never change their length. A list does, so only what has functions, which can't be saved, has to be a part there.
    private bool HoldsParts(Type collection)
    {
        if (typeof(IDictionary).IsAssignableFrom(collection)) return false;
        Type item = GetItemType(collection);
        return IsPart(item) && (collection.IsArray || HasFunctions(item));
    }

    private static bool HasFunctions(Type type) =>
        Array.Exists(type.GetFields(OwnFields), field => typeof(Delegate).IsAssignableFrom(field.FieldType));

    // A list or array of plain things: the field never changes, but what is in it does
    private bool HasOwnContents(Type type) => IsCollection(type) && !HoldsParts(type);

    private static bool IsCollection(Type type) =>
        type.IsArray || typeof(IList).IsAssignableFrom(type) || typeof(IDictionary).IsAssignableFrom(type);

    private static Type GetItemType(Type collection) =>
        collection.IsArray ? collection.GetElementType() : collection.GetGenericArguments()[0];

    private List<Field> GetFields(Type type)
    {
        if (fieldsOf.TryGetValue(type, out List<Field> fields)) return fields;

        fieldsOf.Add(type, fields = new List<Field>());
        HashSet<string> names = new();
        for (Type level = type; level != null && level != typeof(object) && level != typeof(ValueType); level = level.BaseType)
            foreach (FieldInfo info in level.GetFields(OwnFields))
            {
                if (info.IsDefined(typeof(NotSavedAttribute)) || IsLeftOut(info.FieldType)) continue;
                string name = info.Name[0] == '<' ? info.Name[1..info.Name.IndexOf('>')] : info.Name;   // of a property
                if (!names.Add(name)) names.Add(name = level.Name + "." + name);   // a base class can have the same name
                fields.Add(new Field(name, info));
            }
        return fields;
    }

    private bool IsLeftOut(Type type)
    {
        if (type.IsArray) return IsLeftOut(type.GetElementType());
        if (type.IsGenericType && Array.Exists(type.GetGenericArguments(), IsLeftOut)) return true;
        if (typeof(Delegate).IsAssignableFrom(type) || Array.IndexOf(neverSaved, type) >= 0) return true;
        if (typeof(UnityEngine.Object).IsAssignableFrom(type)) return !keys.Knows(type);
        return type.Assembly == typeof(World).Assembly && type.IsClass && type.IsSerializable;
    }

    private class ReferenceComparer : IEqualityComparer<object>
    {
        public static readonly ReferenceComparer Instance = new();
        bool IEqualityComparer<object>.Equals(object a, object b) => ReferenceEquals(a, b);
        int IEqualityComparer<object>.GetHashCode(object value) => RuntimeHelpers.GetHashCode(value);
    }
}
