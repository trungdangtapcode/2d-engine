using Engine2D.Core;

[GameScript("bell.coin")]
public sealed class Coin : IGameScript
{
    private float time;

    public void OnUpdate(GameContext context, float deltaTime)
    {
        time += deltaTime;
        int frame = (int)(time * 8) % 4;
        if (context.Entity.Sprite is { } sprite)
            sprite.AssetPath = $"Assets/Coin{(frame == 3 ? 1 : frame)}.png";
    }
}
