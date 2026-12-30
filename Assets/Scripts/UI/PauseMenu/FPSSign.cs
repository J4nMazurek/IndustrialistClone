using UnityEngine;
using UnityEngine.UIElements;

// How many frames there are per second, in the corner of the screen
public class FPSSign
{
    private const float RefreshTime = 0.5f;   // seconds, or it can't be read

    private readonly Label label;
    private bool isShown;
    private int frames;
    private float time;

    public FPSSign(Label label) => this.label = label;

    // Called every frame
    public void Show(bool show)
    {
        if (show != isShown)
        {
            isShown = show;
            label.EnableInClassList("shown", show);
            label.text = "";
            frames = 0;
            time = 0f;
        }
        if (!show) return;

        frames++;
        time += Time.unscaledDeltaTime;
        if (time < RefreshTime) return;
        label.text = Mathf.RoundToInt(frames / time) + " FPS";
        frames = 0;
        time = 0f;
    }
}
