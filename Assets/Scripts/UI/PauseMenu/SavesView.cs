using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;
using static HUDTexts;

// The page of the pause menu to save the factory or load another one. Its elements are in GameHUD.uxml,
// except the rows of the list.
public class SavesView
{
    private const long ShowTime = 50;   // milliseconds, so "Loading" is on the screen before everything stands still

    public event Action Saved;   // and the player can go on

    public bool IsOpen { get; private set; }

    private readonly VisualElement root;
    private readonly SaveGames saves;
    private readonly Label title, note;
    private readonly VisualElement nameRow;
    private readonly TextField nameField;
    private readonly Button saveButton;
    private readonly ScrollView list;

    private List<SaveInfo> all = new();
    private SaveInfo askedToDelete;   // clicked once
    private bool isLoading;           // the page is for loading, not for saving
    private bool isBusy;

    public SavesView(VisualElement root, Label title, SaveGames saves)
    {
        this.root = root;
        this.title = title;
        this.saves = saves;
        nameRow = root.Q("save-name-row");
        nameField = root.Q<TextField>("save-name");
        saveButton = root.Q<Button>("save-button");
        list = root.Q<ScrollView>("save-list");
        note = root.Q<Label>("save-note");

        nameField.RegisterValueChangedCallback(_ => RefreshButton());
        nameField.RegisterCallback<KeyDownEvent>(evt =>
        {
            if (evt.keyCode is KeyCode.Return or KeyCode.KeypadEnter) Save();
        }, TrickleDown.TrickleDown);
        saveButton.clicked += Save;
    }

    public void OpenToSave()
    {
        Open("Save", false);
        nameField.SetValueWithoutNotify(saves.SuggestName());
        RefreshButton();
        nameField.schedule.Execute(() =>
        {
            nameField.Focus();
            nameField.SelectAll();
        });
    }

    public void OpenToLoad() => Open("Load", true);

    private void Open(string name, bool isForLoading)
    {
        IsOpen = true;
        isLoading = isForLoading;
        askedToDelete = null;
        title.text = name;
        nameRow.style.display = isForLoading ? DisplayStyle.None : DisplayStyle.Flex;
        all = saves.Files.GetAll();
        if (!isForLoading) all.RemoveAll(info => info.IsAutomatic);   // nobody can save over those
        ShowNote(null);
        RefreshList();
    }

    public void Close()
    {
        IsOpen = false;
        nameField.Blur();
    }

    private void Save()
    {
        string name = nameField.value.Trim();
        if (name.Length == 0 || !IsOpen || isLoading) return;
        string problem = saves.Save(name);
        if (problem == null) Saved?.Invoke();
        else ShowNote("It isn't saved. " + problem);
    }

    private void Load(SaveInfo info)
    {
        if (isBusy) return;
        isBusy = true;
        title.text = "Loading...";
        root.schedule.Execute(() =>
        {
            string problem = saves.Load(info);
            isBusy = problem == null;
            if (problem == null) return;
            title.text = "Load";
            ShowNote("It can't be loaded. " + problem);
        }).StartingIn(ShowTime);
    }

    // Asks first, because this is the only thing here that can't be taken back
    private void Delete(SaveInfo info)
    {
        if (askedToDelete != info) askedToDelete = info;
        else
        {
            askedToDelete = null;
            try
            {
                saves.Files.Delete(info);
                all.Remove(info);
            }
            catch (Exception exception) when (SaveFiles.IsFileProblem(exception))
            {
                ShowNote("It can't be deleted. " + exception.Message);
            }
        }
        RefreshList();
        RefreshButton();
    }

    private void RefreshButton()
    {
        string name = nameField.value.Trim();
        saveButton.SetEnabled(name.Length > 0);
        saveButton.text = name.Length > 0 && saves.Files.Exists(name) ? "Save over it" : "Save";
    }

    private void RefreshList()
    {
        list.Clear();
        foreach (SaveInfo info in all) list.Add(CreateRow(info));
        if (all.Count == 0 && isLoading) list.Add(Text("There is nothing saved yet.", "empty"));
    }

    private VisualElement CreateRow(SaveInfo info)
    {
        Button row = CreateButton("save-row", () => Pick(info),
            CreateBox("save-texts",
                Text(GetTitle(info), "save-title"),
                Text($"{GetTime(info.Time)}, {Count(info.Buildings)} buildings, {Money(info.Money)}", "save-details")));
        bool isAsked = askedToDelete == info;
        Button delete = CreateButton(isAsked ? "save-delete asked" : "save-delete", () => Delete(info), Text(isAsked ? "Delete it?" : "×"));
        return CreateBox("save-holder", row, delete);
    }

    private void Pick(SaveInfo info)
    {
        if (isLoading) Load(info);
        else nameField.value = info.Name;
    }

    private void ShowNote(string text)
    {
        note.text = text ?? "";
        note.style.display = text != null ? DisplayStyle.Flex : DisplayStyle.None;
    }

    private static string GetTitle(SaveInfo info)
    {
        if (!info.IsAutomatic) return info.Name;
        return info.Name.Length > 0 ? $"Autosave of {info.Name}" : "Autosave";
    }

    private static string GetTime(DateTime time)
    {
        string clock = time.ToString("HH:mm", CultureInfo.InvariantCulture);
        if (time.Date == DateTime.Today) return "Today " + clock;
        if (time.Date == DateTime.Today.AddDays(-1)) return "Yesterday " + clock;
        return time.ToString("d MMMM yyyy ", CultureInfo.InvariantCulture) + clock;
    }
}
