using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Shows one moment of an animation clip on a model. It works without an Animator Controller,
// so a new machine only needs its clips.
public class ClipPlayer
{
    private const int FramesToSettle = 3;   // before a model that stands still can be left alone

    private readonly Animator animator;
    private readonly PlayableGraph graph;
    private readonly AnimationPlayableOutput output;

    private AnimationClip shownClip;
    private double shownTime = -1;
    private AnimationClipPlayable playable;
    private int stillFrames;

    public ClipPlayer(GameObject model)
    {
        if (!model.TryGetComponent(out animator)) animator = model.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullCompletely;
        graph = PlayableGraph.Create(model.name);
        output = AnimationPlayableOutput.Create(graph, "Model", animator);
    }

    public void Destroy()
    {
        if (graph.IsValid()) graph.Destroy();
    }

    // Call it every frame, also when nothing changes
    public void Show(AnimationClip clip, double time)
    {
        if (clip == shownClip && time == shownTime)
        {
            StandStill();
            return;
        }

        if (clip != shownClip) SwitchTo(clip);
        shownTime = time;
        playable.SetTime(time);
        stillFrames = 0;
        animator.cullingMode = AnimatorCullingMode.CullCompletely;
        if (!graph.IsPlaying()) graph.Play();
    }

    // Costs nothing after a few frames. Before that it gets a moment to reach its pose, also when it isn't in view.
    private void StandStill()
    {
        if (stillFrames >= FramesToSettle) return;

        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        stillFrames++;
        if (stillFrames >= FramesToSettle) graph.Stop();
    }

    private void SwitchTo(AnimationClip clip)
    {
        shownClip = clip;
        if (playable.IsValid()) playable.Destroy();
        playable = AnimationClipPlayable.Create(graph, clip);
        playable.SetApplyFootIK(false);
        playable.SetSpeed(0);   // Show sets the time instead
        output.SetSourcePlayable(playable);
    }
}
