using Engine2D.Core;

[GameScript("bell.exit")]
public sealed class Bell : IGameScript
{
    [SceneProperty(DisplayName = "Player", ReferenceKind = ScenePropertyReferenceKind.Entity)]
    public string PlayerId { get; set; } = "player";

    [SceneProperty(DisplayName = "Next scene", ReferenceKind = ScenePropertyReferenceKind.Scene)]
    public string NextScene { get; set; } = "won";

    public void OnUpdate(GameContext context, float deltaTime)
    {
        if (context.GetTriggerOverlaps().Contains(PlayerId) && context.Find(PlayerId)?.Rigidbody != null)
            context.RequestScene(NextScene);
    }
}
