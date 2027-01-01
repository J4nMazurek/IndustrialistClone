using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// Fades the build menu or the recipe book in and out. It is hidden once it has faded, so it can't be in the way.
// A click in the world that opens a panel also reaches the panel, because that comes up under the mouse. So nothing in
// it can be pressed until that button is up again, and also not while it fades out.
public class HUDPanel
{
    // Milliseconds. A bit longer than the transition of .panel in GameHUD.uss (180), so change them together.
    private const long FadeTime = 200;
    private const int QuietChecks = 2;   // the button can come up before the panel hears that it went down

    private readonly VisualElement element;
    private IVisualElementScheduledItem hideTask, releaseTask;
    private bool isOpen;
    private int checksLeft;   // 0 = it can be pressed

    public HUDPanel(VisualElement element)
    {
        this.element = element;
        element.RegisterCallback<PointerDownEvent>(Block, TrickleDown.TrickleDown);
        element.RegisterCallback<MouseDownEvent>(Block, TrickleDown.TrickleDown);
    }

    public void SetOpen(bool open)
    {
        if (isOpen == open) return;
        isOpen = open;
        hideTask?.Pause();
        element.EnableInClassList("open", open);
        if (open)
        {
            element.style.visibility = Visibility.Visible;
            WaitForRelease();
        }
        else hideTask = element.schedule.Execute(Hide).StartingIn(FadeTime);
    }

    private void Hide() => element.style.visibility = Visibility.Hidden;

    private void WaitForRelease()
    {
        releaseTask?.Pause();
        checksLeft = 0;
        if (!IsMouseBusy) return;
        checksLeft = QuietChecks;
        releaseTask = element.schedule.Execute(() => checksLeft = IsMouseBusy ? QuietChecks : checksLeft - 1).Until(() => checksLeft <= 0);
    }

    private static bool IsMouseBusy => Mouse.current != null &&
        (Mouse.current.leftButton.isPressed || Mouse.current.leftButton.wasPressedThisFrame);

    private void Block(EventBase press)
    {
        if (isOpen && checksLeft <= 0) return;
        press.StopImmediatePropagation();
    }
}
