namespace gelly;

public enum TileType
{
    Block = 1,
    Trampoline = 2,
    Fan = 3,
    Goal = 5,
    Invisible = 6,
    Jelly = 7
}

public class LevelTile
{
    public int GridX { get; set; }
    public int GridY { get; set; }
    public TileType Type { get; set; }
    public int Rotation { get; set; }
    public float SquashAmount { get; set; } = 0f;
}

public class JavaLevelData
{
    public int tileSize { get; set; }
    public int[][] grid { get; set; }
    public int[][] rotations { get; set; }
}
