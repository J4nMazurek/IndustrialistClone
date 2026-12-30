using UnityEngine.UIElements;

// Fades the build menu or the recipe book in and out. It is hidden once it has faded, so it can't be in the way.
public class HUDPanel
{
    // Milliseconds. A bit longer than the transition of .panel in GameHUD.uss (180), so change them together.
    private const long FadeTime = 200;

    private readonly VisualElement element;
    private IVisualElementScheduledItem hideTask;
    private bool isOpen;

    public HUDPanel(VisualElement element) => this.element = element;

    public void SetOpen(bool open)
    {
        if (isOpen == open) return;
        isOpen = open;
        hideTask?.Pause();
        element.EnableInClassList("open", open);
        if (open) element.style.visibility = Visibility.Visible;
        else hideTask = element.schedule.Execute(Hide).StartingIn(FadeTime);
    }

    private void Hide() => element.style.visibility = Visibility.Hidden;
}
