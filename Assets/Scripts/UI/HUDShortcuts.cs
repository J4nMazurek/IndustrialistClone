using System.Collections.Generic;
using UnityEngine.InputSystem;

// Which key does what in the HUD. The keys of the modes come from InputSystem_Actions.inputactions,
// the others are set here. The keys on the buttons are typed in GameHUD.uxml, so change those along with them.
public class HUDShortcuts
{
    private readonly InputAction build, wire, pipe, delete, recipeBook, back;
    private readonly InputAction[] all;
    private readonly List<InputAction> enabledHere = new();   // so it only turns off what it turned on itself

    public HUDShortcuts(InputActionAsset actions)
    {
        build = actions.FindAction("Construction/BuildMode", true);
        wire = actions.FindAction("Construction/WiringMode", true);
        pipe = actions.FindAction("Construction/PipingMode", true);
        delete = actions.FindAction("Construction/DeleteMode", true);
        recipeBook = actions.FindAction("UI/RecipeBook", true);
        back = actions.FindAction("UI/Cancel", true);
        all = new[] { build, wire, pipe, delete, recipeBook, back };
    }

    public bool WasBackPressed => back.WasPressedThisFrame();
    public bool WasRecipeBookPressed => recipeBook.WasPressedThisFrame();
    public bool WasBuildPressed => build.WasPressedThisFrame();
    public bool WasWirePressed => wire.WasPressedThisFrame();
    public bool WasPipePressed => pipe.WasPressedThisFrame();
    public bool WasDeletePressed => delete.WasPressedThisFrame();

    public bool WasCopyPressed => WasPressedWithCtrl(Key.C);
    public bool WasMovePressed => WasPressedWithCtrl(Key.X);
    public bool WasPastePressed => WasPressedWithCtrl(Key.V);
    public bool WasUndoPressed => !IsShiftHeld && WasLetterPressedWithCtrl("z", Key.Z);
    public bool WasRedoPressed => WasLetterPressedWithCtrl("y", Key.Y) ||
        (IsShiftHeld && WasLetterPressedWithCtrl("z", Key.Z));

    public bool WasSavePressed => WasPressedWithoutCtrl(Key.F5);
    public bool WasLoadPressed => WasPressedWithoutCtrl(Key.F9);

    public bool WasDataPressed => WasPressedWithoutCtrl(Key.Digit6);
    public bool WasXRayPressed => WasPressedWithoutCtrl(Key.X);
    public bool WasPipeTierPressed => WasPressedWithoutCtrl(Key.T);
    public bool WasPipeKindPressed => WasPressedWithoutCtrl(Key.F);

    public void Enable()
    {
        enabledHere.Clear();
        foreach (InputAction action in all)
        {
            if (action.enabled) continue;
            action.Enable();
            enabledHere.Add(action);
        }
    }

    public void Disable()
    {
        foreach (InputAction action in enabledHere) action.Disable();
        enabledHere.Clear();
    }

    private static bool IsCtrlHeld => Keyboard.current != null && Keyboard.current.ctrlKey.isPressed;
    private static bool IsShiftHeld => Keyboard.current != null && Keyboard.current.shiftKey.isPressed;

    private static bool WasPressedWithCtrl(Key key) =>
        IsCtrlHeld && Keyboard.current[key].wasPressedThisFrame;

    private static bool WasPressedWithoutCtrl(Key key) =>
        Keyboard.current != null && !IsCtrlHeld && Keyboard.current[key].wasPressedThisFrame;

    // Z and Y trade places on some keyboards, so these two go by what is printed on the key
    private static bool WasLetterPressedWithCtrl(string letter, Key usualKey)
    {
        if (!IsCtrlHeld) return false;
        return (Keyboard.current.FindKeyOnCurrentKeyboardLayout(letter) ?? Keyboard.current[usualKey]).wasPressedThisFrame;
    }
}
