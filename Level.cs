using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace gelly;

public class Level
{
    public List<LevelTile> Tiles { get; private set; } = new List<LevelTile>();
    public Vector2 SpawnPosition { get; private set; } = new Vector2(100, 100);
    public bool IsCompleted { get; set; } = false;
    public int TileSize { get; private set; } = 40;

    private float _trampolineBounce = -950f;
    private float _jellyBounce = -490f;
    private float _fanAcceleration = 2200f;
    private float _maxFanSpeed = -400f;
    private int _fanWindHeight = 200;

    public bool LoadFromJson(string fileName, Player player)
    {
        string devPath = Path.Combine(Directory.GetCurrentDirectory(), "assets", fileName);
        string binPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", fileName);
        string levelPath = File.Exists(devPath) ? devPath : binPath;

        if (!File.Exists(levelPath)) return false;

        string json = File.ReadAllText(levelPath);
        var data = JsonSerializer.Deserialize<JavaLevelData>(json);
        if (data?.grid == null) return false;

        TileSize = data.tileSize > 0 ? data.tileSize : 40;
        Tiles.Clear();
        IsCompleted = false;

        for (int r = 0; r < data.grid.Length; r++)
        {
            for (int c = 0; c < data.grid[r].Length; c++)
            {
                int id = data.grid[r][c];
                int rot = (data.rotations != null && r < data.rotations.Length && c < data.rotations[r].Length) 
                          ? data.rotations[r][c] : 0;

                if (id == 4)
                {
                    SpawnPosition = new Vector2(c * TileSize, r * TileSize);
                    player.Position = SpawnPosition;
                    player.Velocity = Vector2.Zero;
                }
                else if (id > 0)
                {
                    Tiles.Add(new LevelTile { GridX = c, GridY = r, Type = (TileType)id, Rotation = rot });
                }
            }
        }
        return true;
    }

    public void BuildFallback(int screenWidth, int screenHeight)
    {
        Tiles.Clear();
        int cols = screenWidth / TileSize;
        int floorRow = (screenHeight / TileSize) - 2;
        for (int x = 0; x < cols; x++)
        {
            Tiles.Add(new LevelTile { GridX = x, GridY = floorRow, Type = TileType.Block });
        }
    }

    public void UpdateAnimations(float deltaTime)
    {
        foreach (var tile in Tiles)
        {
            if (tile.Type == TileType.Jelly)
            {
                tile.SquashAmount = MathHelper.Lerp(tile.SquashAmount, 0f, 10f * deltaTime);
            }
        }
    }

    public void ResolveCollisions(Player player, float deltaTime)
    {
        // Horizontal
        player.Position.X += player.Velocity.X * deltaTime;
        foreach (var tile in Tiles)
        {
            if (tile.Type != TileType.Block && tile.Type != TileType.Invisible) continue;
            Rectangle blockRect = new Rectangle(tile.GridX * TileSize, tile.GridY * TileSize, TileSize, TileSize);

            if (player.Hitbox.Intersects(blockRect))
            {
                player.Position.X = player.Velocity.X > 0 ? blockRect.Left - player.Width : blockRect.Right;
                player.Velocity.X = 0f;
            }
        }

        // Vertical & Triggers
        player.Position.Y += player.Velocity.Y * deltaTime;
        player.IsGrounded = false;

        foreach (var tile in Tiles)
        {
            int wx = tile.GridX * TileSize;
            int wy = tile.GridY * TileSize;

            if (tile.Type == TileType.Block || tile.Type == TileType.Invisible)
            {
                Rectangle blockRect = new Rectangle(wx, wy, TileSize, TileSize);
                if (player.Hitbox.Intersects(blockRect))
                {
                    if (player.Velocity.Y > 0) { player.Position.Y = blockRect.Top - player.Height; player.IsGrounded = true; }
                    else if (player.Velocity.Y < 0) { player.Position.Y = blockRect.Bottom; }
                    player.Velocity.Y = 0f;
                }
            }
            else if (tile.Type == TileType.Trampoline && player.Hitbox.Intersects(new Rectangle(wx, wy, TileSize, TileSize)))
            {
                ApplyDirectionalBounce(player, tile.Rotation, _trampolineBounce, 12f);
            }
            else if (tile.Type == TileType.Jelly && player.Hitbox.Intersects(new Rectangle(wx + 2, wy + 6, TileSize - 4, TileSize - 6)))
            {
                if (tile.Rotation == 0 && player.Velocity.Y >= 0) player.Position.Y = (wy + 6) - player.Height;
                ApplyDirectionalBounce(player, tile.Rotation, _jellyBounce, 10f);
                tile.SquashAmount = 14f;
            }
            else if (tile.Type == TileType.Fan && player.Hitbox.Intersects(GetFanWind(wx, wy, tile.Rotation)))
            {
                ApplyFanPush(player, tile.Rotation, deltaTime);
            }
            else if (tile.Type == TileType.Goal && player.Hitbox.Intersects(new Rectangle(wx + 6, wy + 6, TileSize - 12, TileSize - 12)))
            {
                IsCompleted = true;
            }
        }
    }

    private void ApplyDirectionalBounce(Player player, int rot, float force, float stretch)
    {
        if (rot == 0 && player.Velocity.Y >= 0) { player.Velocity.Y = force; player.Stretch = stretch; player.IsGrounded = false; }
        else if (rot == 1) { player.Velocity.X = Math.Abs(force); player.IsGrounded = false; }
        else if (rot == 2) { player.Velocity.Y = Math.Abs(force); player.IsGrounded = false; }
        else if (rot == 3) { player.Velocity.X = force; player.IsGrounded = false; }
    }

    private void ApplyFanPush(Player player, int rot, float dt)
    {
        if (rot == 0) player.Velocity.Y = Math.Max(_maxFanSpeed, player.Velocity.Y - _fanAcceleration * dt);
        else if (rot == 1) player.Velocity.X = Math.Min(Math.Abs(_maxFanSpeed), player.Velocity.X + _fanAcceleration * dt);
        else if (rot == 2) player.Velocity.Y = Math.Min(Math.Abs(_maxFanSpeed), player.Velocity.Y + _fanAcceleration * dt);
        else if (rot == 3) player.Velocity.X = Math.Max(_maxFanSpeed, player.Velocity.X - _fanAcceleration * dt);
        player.IsGrounded = false;
    }

private Rectangle GetFanWind(int wx, int wy, int rot)
{
    if (rot == 0) return new Rectangle(wx, wy - _fanWindHeight, TileSize, _fanWindHeight + TileSize);
    if (rot == 1) return new Rectangle(wx, wy, _fanWindHeight + TileSize, TileSize);
    if (rot == 2) return new Rectangle(wx, wy, TileSize, _fanWindHeight + TileSize);
    return new Rectangle(wx - _fanWindHeight, wy, _fanWindHeight + TileSize, TileSize);
}


    public void Draw(SpriteBatch sb, Texture2D pixel, bool showHitboxes)
    {
        foreach (var tile in Tiles)
        {
            int wx = tile.GridX * TileSize;
            int wy = tile.GridY * TileSize;

            if (tile.Type == TileType.Block)
            {
                sb.Draw(pixel, new Rectangle(wx, wy, TileSize, TileSize), Color.SlateGray);
            }
            else if (tile.Type == TileType.Trampoline)
            {
                sb.Draw(pixel, new Rectangle(wx, wy + TileSize - 15, TileSize, 15), Color.Crimson);
            }
            else if (tile.Type == TileType.Fan)
            {
                sb.Draw(pixel, GetFanWind(wx, wy, tile.Rotation), Color.Cyan * 0.18f);

                if (tile.Rotation == 0)
                {
                    sb.Draw(pixel, new Rectangle(wx, wy + TileSize - 15, TileSize, 15), Color.LightGray);
                }
                else if (tile.Rotation == 1)
                {
                    sb.Draw(pixel, new Rectangle(wx, wy, 15, TileSize), Color.LightGray);
                }
                else if (tile.Rotation == 2)
                {
                    sb.Draw(pixel, new Rectangle(wx, wy, TileSize, 15), Color.LightGray);
                }
                else
                {
                    sb.Draw(pixel, new Rectangle(wx + TileSize - 15, wy, 15, TileSize), Color.LightGray);
                }
            }
            else if (tile.Type == TileType.Goal)
            {
                sb.Draw(pixel, new Rectangle(wx + 6, wy + 6, TileSize - 12, TileSize - 12), Color.Orange);
            }
            else if (tile.Type == TileType.Jelly)
            {
                int sy = (int)tile.SquashAmount;
                int sx = (int)(tile.SquashAmount * 0.6f);
                int jw = (TileSize - 4) - sx;
                int jh = (TileSize - 6) + sy;
                int jx = wx + 2 + (sx / 2);
                int jy = (wy + TileSize) - jh;

                sb.Draw(pixel, new Rectangle(jx, jy, jw, jh), Color.HotPink * 0.85f);
            }

            if (showHitboxes)
            {
                sb.Draw(pixel, new Rectangle(wx, wy, TileSize, TileSize), Color.Red * 0.35f);
            }
        }
    }
}
