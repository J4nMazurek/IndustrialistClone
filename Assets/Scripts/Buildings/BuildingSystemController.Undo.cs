// Taking back what was built or deleted
public partial class BuildingSystemController
{
    public bool CanUndo => worldController.History.CanUndo;
    public bool CanRedo => worldController.History.CanRedo;

    // Both return what happened, for the HUD. Null if there was nothing to do.
    public string Undo()
    {
        // Something half done is the last thing the player did, so only that goes
        bool isBusy = IsBusy;
        if (!isBusy && !CanUndo) return null;
        RestartTool();
        return isBusy ? "Cancelled what you were doing" : worldController.Undo();
    }

    public string Redo()
    {
        if (!CanRedo) return null;
        RestartTool();
        return worldController.Redo();
    }

    private bool IsBusy => (pressedInWorld && leftClick.IsPressed()) || wireStart != null || pipePath.Count > 0 ||
        (IsCopying && holdsCopy && isMoving);

    // The tools remember buildings and models that may be gone afterwards. What is in hand stays.
    private void RestartTool()
    {
        if (IsBuilding) StartBuildPreview(current);
        else if (IsWiring) StartWiring();
        else if (IsPiping) StartPiping();
        else if (IsDeleting) StartDeleting();
        else if (IsCopying)
        {
            copyResult = null;
            if (holdsCopy && !isMoving) HoldCopy();
            else StartSelecting();
        }
    }
}
