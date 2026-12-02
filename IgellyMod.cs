namespace gelly;

public interface IGellyMod
{
    void OnLoad(Player player, Level level);
    void OnUpdate(Player player, Level level, float deltaTime);
}
