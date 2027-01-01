using UnityEngine.InputSystem;

// The keyboard while the player types a number on a Number Input. The player can look around but not walk, and ControlHand
// asks it every frame what happened. Nothing else may use a key meanwhile, see ControlHand.IsTyping.
public class NumberTyping
{
    public enum Result { None, Changed, Refused, Finished }

    // What would happen by accident with the keys for numbers
    private static readonly string[] Quiet = { "Move", "Jump", "Crouch", "Sprint", "SwitchCamera" };

    private readonly InputActionMap player;
    private readonly string useKey;
    private Keyboard keyboard;
    private bool hasChanged, hasRefused;

    public NumberTyping(InputActionMap player, string useKey) => (this.player, this.useKey) = (player, useKey);

    public NumberEntry Entry { get; private set; }   // null = nobody is typing
    public bool IsOpen => Entry != null;

    public string Shown => Entry.Text.Length > 0 ? Entry.Text : "...";
    public string Hint => $"{Entry.Range}.  Enter or {useKey}: done.  Esc: cancel";

    public void Start(NumberEntry entry)
    {
        keyboard = Keyboard.current;
        if (keyboard == null) return;
        Entry = entry;
        Entry.Start();
        hasChanged = hasRefused = false;
        keyboard.onTextInput += Add;
        foreach (string name in Quiet) player.FindAction(name, true).Disable();
    }

    private void Add(char sign)
    {
        if (char.IsLetter(sign) || char.IsControl(sign)) return;
        if (Entry.TryAdd(sign)) hasChanged = true;
        else hasRefused = true;
    }

    // hasUsed = the player pressed the key or button that started it
    public Result Update(bool hasUsed)
    {
        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            Cancel();
            return Result.Changed;
        }
        if (keyboard.backspaceKey.wasPressedThisFrame || keyboard.deleteKey.wasPressedThisFrame)
        {
            if (keyboard.deleteKey.wasPressedThisFrame || keyboard.ctrlKey.isPressed) Entry.Clear();
            else Entry.Erase();
            hasChanged = true;
        }
        if (hasUsed || keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
        {
            if (!Entry.TryFinish()) return Result.Refused;
            Stop();
            return Result.Finished;
        }
        Result result = hasRefused ? Result.Refused : hasChanged ? Result.Changed : Result.None;
        hasChanged = hasRefused = false;
        return result;
    }

    public void Cancel()
    {
        if (!IsOpen) return;
        Entry.Cancel();
        Stop();
    }

    private void Stop()
    {
        Entry = null;
        keyboard.onTextInput -= Add;
        // With a panel open the whole map is off, and turning it on again brings these along
        if (!player.FindAction("Interact", true).enabled) return;
        foreach (string name in Quiet) player.FindAction(name, true).Enable();
    }
}
