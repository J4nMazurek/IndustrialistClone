using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// The manual the player holds. Sits on "Operating" in the Hierarchy. ControlHand picks one up and puts it away,
// and ManualView shows it. It stays open while the player walks and works the controls.
[DefaultExecutionOrder(26)]   // after ControlHand
public class ManualReader : MonoBehaviour
{
    [SerializeField] private ControlHand hand;
    [SerializeField] private ConstructionTools tools;

    [Tooltip("Metres from the building at which the player puts it back.")]
    [SerializeField, Min(0f)] private float carryDistance = 6f;

    [Header("Keys, besides the wheel. The numbers jump to the tabs.")]
    [SerializeField] private Key previousKey = Key.Q;
    [SerializeField] private Key nextKey = Key.R;

    [Header("Sounds")]
    [SerializeField] private AudioSource voice;
    [SerializeField] private ToolSound turn;
    [SerializeField] private ToolSound pickUp;

    // Where each manual of each building was left open
    private readonly Dictionary<(Build, ManualDefinition), int> lastPages = new();
    private ControlPart part;   // the one that is gone from its place now

    public ManualDefinition Manual { get; private set; }   // null = none
    public IReadOnlyList<ManualPage> Pages { get; private set; }
    public int PageNumber { get; private set; }            // 0 = the front page
    public int Changes { get; private set; }               // goes up when there is something else to show
    public bool IsOpen => Manual != null;
    public string Keys => $"Wheel, {previousKey} or {nextKey}: turn the page";

    private void OnDisable() => Close();

    public void Open(ControlPart taken)
    {
        Close();
        part = taken;
        part.Take(true);
        Manual = taken.Manual;
        Pages = ManualText.Read(Manual.Text != null ? Manual.Text.text : "", name => GetValue(taken.Build, name));
        PageNumber = lastPages.TryGetValue((part.Build, Manual), out int last) ? Mathf.Min(last, Pages.Count - 1) : 0;
        Changes++;
        Play(pickUp);
    }

    public void Close()
    {
        if (!IsOpen) return;
        part.Take(false);
        part = null;
        Manual = null;
        Changes++;
        if (isActiveAndEnabled) Play(pickUp);
    }

    // A value of this machine, so the manual always says what is true
    private static string GetValue(Build build, string name)
    {
        ControlBoard board = build.Task?.Board;
        if (board != null && board.TryGetText(name, out string text)) return text;
        if (name == "Name") return build.Definition.Title;
        if (name == "Power") return HUDTexts.Power(build.Definition.Power.Kilowatts);
        Debug.LogError($"A manual of {build.Definition.name} asks for {{{name}}}, which its ControlBoard doesn't have.");
        return "?";
    }

    private void Update()
    {
        if (!IsOpen) return;
        Camera view = Camera.main;
        // The model is gone when the building is
        if (CameraController.IsTopDown || view == null || part.Info.Part == null
            || MachineOperating.GetDistance(part.Build, view.transform.position) > carryDistance)
        {
            Close();
            return;
        }
        if (tools.IsPaused || Keyboard.current == null) return;

        // Over a lever or slider the wheel moves that
        float wheel = Mouse.current != null && hand.Target is not { IsDragged: true } ? Mouse.current.scroll.ReadValue().y : 0f;
        if (wheel < 0f || Keyboard.current[nextKey].wasPressedThisFrame) TurnTo(PageNumber + 1);
        else if (wheel > 0f || Keyboard.current[previousKey].wasPressedThisFrame) TurnTo(PageNumber - 1);
        else JumpToTab();
    }

    private void JumpToTab()
    {
        int tab = 0;
        for (int i = 0; i < Pages.Count && tab < 9; i++)
        {
            if (Pages[i].Tab == null) continue;
            if (Keyboard.current[Key.Digit1 + tab].wasPressedThisFrame) TurnTo(i);
            tab++;
        }
    }

    private void TurnTo(int page)
    {
        page = Mathf.Clamp(page, 0, Pages.Count - 1);
        if (page == PageNumber) return;
        PageNumber = page;
        lastPages[(part.Build, Manual)] = page;
        Changes++;
        Play(turn);
    }

    private void Play(ToolSound sound)
    {
        if (voice != null && sound.Clip != null) voice.PlayOneShot(sound.Clip, sound.Volume);
    }
}
