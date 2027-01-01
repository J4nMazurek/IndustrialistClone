using UnityEngine;

// Lets the player turn a generator by hand: hold the interact key while looking at it. In Definitions/Tasks.
[CreateAssetMenu(fileName = "NewHandCrank", menuName = "Definitions/Tasks/Hand Crank")]
public class HandCrankDefinition : BuildTaskDefinition
{
    [Tooltip("Shown behind the key.")]
    [SerializeField] private string text = "Hold to turn it";

    public override BuildTask Create(Build build) => new HandCrankTask(build, text);

    private class HandCrankTask : BuildTask
    {
        private readonly string text;

        public HandCrankTask(Build build, string text) : base(build) => this.text = text;

        public override string InteractText => text;
        public override bool WorksFromAbove => false;
        public override void HoldInteract(float deltaTime) => Build.Crank();
        public override void Tick(float deltaTime) { }
    }
}
