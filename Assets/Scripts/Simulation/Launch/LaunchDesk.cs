using System;

public enum DeskAnswer { NotAsked, Thinks, Go, NoGo }

// One of the six desks that have to say GO. It answers a moment after its switch goes on, and to ask again the switch has
// to go off and on.
public class LaunchDesk
{
    private readonly Func<string> findProblem;   // null = it's a GO
    private float untilAnswer;

    public string Name { get; }
    public DeskAnswer Answer { get; private set; }
    public string Problem { get; private set; }   // why it's NO GO
    public bool IsAsked => Answer != DeskAnswer.NotAsked;

    public LaunchDesk(string name, Func<string> findProblem)
    {
        Name = name;
        this.findProblem = findProblem;
    }

    public void Ask(float answersIn)
    {
        Answer = DeskAnswer.Thinks;
        Problem = null;
        untilAnswer = answersIn;
    }

    public void SayGo()
    {
        Answer = DeskAnswer.Go;
        Problem = null;
    }

    public void Reset()
    {
        Answer = DeskAnswer.NotAsked;
        Problem = null;
    }

    public void Tick(float deltaTime)
    {
        if (Answer != DeskAnswer.Thinks) return;
        untilAnswer -= deltaTime;
        if (untilAnswer > 0f) return;
        Problem = findProblem();
        Answer = Problem == null ? DeskAnswer.Go : DeskAnswer.NoGo;
    }
}
