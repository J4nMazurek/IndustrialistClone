using System;

// What the list of saves shows. It is in front of the factory in the file, so the list doesn't have to read all of it.
public class SaveInfo
{
    public string Path;          // empty until it is a file
    public string Name = "";     // of the factory, "" = it never got one
    public bool IsAutomatic;
    public DateTime Time;        // local
    public int Buildings;
    public long Money;
}
