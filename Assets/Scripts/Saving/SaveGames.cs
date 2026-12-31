using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

// Saves and loads the factory, and saves it by itself now and then. Sits on "Saves" in the Hierarchy.
// Loading starts the scene again and fills the new world before anything has looked at it, so nothing of the old
// factory can be left behind.
[DefaultExecutionOrder(10)]   // after every other Start
public class SaveGames : MonoBehaviour
{
    [SerializeField] private WorldController worldController;
    [SerializeField] private CameraController cameraController;
    [SerializeField] private GameHUD hud;

    [Header("Automatic saves")]
    [Tooltip("Minutes between two of them, 0 = never. It also saves when you quit, and before it loads another factory.")]
    [SerializeField, Min(0f)] private float minutes = 5f;
    [Tooltip("How many it keeps. The oldest one is replaced.")]
    [SerializeField, Range(1, 20)] private int kept = 3;

    private const float WorthSaving = 60f;   // seconds without building that still count as a change
    private const string Player = "Player", Pins = "Pins";   // next to what WorldSave has

    // For the scene that is about to start
    private static Dictionary<string, object> waitingData;
    private static string waitingName = "";

    public string FactoryName { get; private set; } = "";   // "" = it was never saved
    public SaveFiles Files { get; private set; }
    public BlueprintFiles Blueprints { get; set; }   // circuit boards the player keeps for every factory

    private World World => worldController.World;
    private bool isAutomatic;
    private int savedRevision;
    private float savedAt;        // in Time.time
    private float nextSave;       // in Time.time
    private Task writing = Task.CompletedTask;

    private void Awake()
    {
        Files = new SaveFiles(Path.Combine(Application.persistentDataPath, "Saves"));
        Blueprints = new BlueprintFiles(Path.Combine(Application.persistentDataPath, "Blueprints"),
            new BlueprintFiles(Path.Combine(Application.streamingAssetsPath, "Blueprints")));
        isAutomatic = !Application.isBatchMode;   // tests shouldn't leave anything behind
    }

    private void Start()
    {
        FactoryName = waitingName;
        Dictionary<string, object> data = waitingData;
        waitingName = "";
        waitingData = null;
        if (data != null) Fill(data);
        MarkSaved();
    }

    private void Update()
    {
        if (!isAutomatic || minutes <= 0f || Time.time < nextSave) return;
        nextSave = Time.time + minutes * 60f;
        SaveAutomatically(false);
    }

    // Also when Play mode stops in the editor
    private void OnApplicationQuit() => SaveAutomatically(true);

    // Null = it worked, otherwise what went wrong
    public string Save(string factoryName)
    {
        WaitForWriting();
        try
        {
            Files.Write(CreateInfo(factoryName), ReadAll());
        }
        catch (Exception exception) when (SaveFiles.IsFileProblem(exception))
        {
            Debug.LogException(exception, this);
            return exception.Message;
        }
        FactoryName = factoryName;
        MarkSaved();
        return null;
    }

    // Null = it worked, and the scene starts again right after this frame
    public string Load(SaveInfo info)
    {
        WaitForWriting();
        Dictionary<string, object> data;
        try
        {
            data = Files.Read(info);
        }
        catch (Exception exception) when (SaveFiles.IsFileProblem(exception))
        {
            Debug.LogException(exception, this);
            return exception.Message;
        }
        StartAgain(data, info.Name);
        return null;
    }

    public void StartNew() => StartAgain(null, "");

    // The first name of this kind that isn't used yet
    public string SuggestName()
    {
        if (FactoryName.Length > 0) return FactoryName;
        int number = 1;
        while (Files.Exists("Factory " + number)) number++;
        return "Factory " + number;
    }

    private void StartAgain(Dictionary<string, object> data, string factoryName)
    {
        SaveAutomatically(true);
        MarkSaved();   // so it isn't saved again if the game quits before the scene starts
        waitingData = data;
        waitingName = factoryName;
        SceneManager.LoadScene(gameObject.scene.buildIndex);
    }

    // isLeaving = the file has to be there before this returns
    private void SaveAutomatically(bool isLeaving)
    {
        WaitForWriting();
        if (!isAutomatic || !IsWorthSaving()) return;
        try
        {
            SaveInfo info = CreateInfo(FactoryName);
            info.IsAutomatic = true;
            info.Path = Files.GetAutomaticPath(kept);
            Dictionary<string, object> data = ReadAll();
            writing = Task.Run(() => Files.Write(info, data));   // the slow part, and it doesn't need the world anymore
        }
        catch (Exception exception) when (SaveFiles.IsFileProblem(exception))
        {
            Debug.LogException(exception, this);   // the game goes on, and tries it again later
        }
        if (isLeaving) WaitForWriting();
        MarkSaved();
    }

    private void WaitForWriting()
    {
        try
        {
            writing.Wait();
        }
        catch (AggregateException exception)
        {
            Debug.LogException(exception, this);
        }
        writing = Task.CompletedTask;
    }

    private bool IsWorthSaving()
    {
        if (World == null || World.Builds.Count + World.Pipes.Count == 0) return false;
        return World.Revision != savedRevision || Time.time - savedAt > WorthSaving;
    }

    private void MarkSaved()
    {
        savedRevision = World.Revision;
        savedAt = Time.time;
        nextSave = Time.time + minutes * 60f;
    }

    private SaveInfo CreateInfo(string factoryName) => new()
    {
        Name = factoryName, Time = DateTime.Now, Buildings = World.Builds.Count, Money = World.Wallet.Money
    };

    private Dictionary<string, object> ReadAll()
    {
        Dictionary<string, object> data = WorldSave.Read(World, worldController.Registry);
        SavedState state = new(new SaveKeys(worldController.Registry), World);
        data.Add(Player, state.Read(cameraController.GetPlace()));
        data.Add(Pins, hud.GetPins().ConvertAll(key => (object)key));
        return data;
    }

    private void Fill(Dictionary<string, object> data)
    {
        int lost = WorldSave.Write(data, World, worldController.Registry);
        worldController.ShowAll();

        PlayerPlace place = new();
        new SavedState(new SaveKeys(worldController.Registry), World).Write(place, (Dictionary<string, object>)data[Player]);
        cameraController.GoTo(place);
        hud.SetPins(((List<object>)data[Pins]).ConvertAll(key => (string)key));
        if (lost > 0) Debug.LogWarning($"{lost} buildings and pipes in this save don't exist anymore, so they are left out", this);
        hud.ShowNotice("Loaded", lost == 0 ? GetTitle() : $"{lost} buildings and pipes don't exist anymore, so they are gone");
    }

    private string GetTitle() => FactoryName.Length > 0 ? FactoryName : "Your factory";
}
