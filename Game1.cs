using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using FontStashSharp;

namespace gelly;

public class Game1 : Game
{
    private ModLoader _mods = new ModLoader();
    private GraphicsDeviceManager _graphics;
    private SpriteBatch _spriteBatch;
    private LanMultiplayer _lan = new LanMultiplayer();
    private Dictionary<string, FontSystem> _fonts = new();
    private Dictionary<string, string> _texts = new();
    private Texture2D _logoTexture, _pixelTexture;
    private float _logoAlpha = 1.0f;
    private bool _isLoaded = false, _showHitboxes = false;
    private KeyboardState _previousKeyboard;
    private Player _player = new Player();
    private Level _level = new Level();

    public Game1()
    {
        _graphics = new GraphicsDeviceManager(this);
        _graphics.PreferredBackBufferWidth = 800;
        _graphics.PreferredBackBufferHeight = 480;
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _pixelTexture = new Texture2D(GraphicsDevice, 1, 1);
        _pixelTexture.SetData(new[] { Color.White });
        
        string jsonPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "texts.json");
        if (File.Exists(jsonPath)) _texts = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(jsonPath)) ?? new();
        _lan.SetTexts(_texts);

        string logoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LL.PNG");
        if (File.Exists(logoPath)) _logoTexture = Texture2D.FromFile(GraphicsDevice, logoPath);

        string fontsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fonts");
        if (Directory.Exists(fontsDir))
        {
            foreach (string file in Directory.GetFiles(fontsDir, "*.mfm"))
            {
                var fs = new FontSystem();
                fs.AddFont(File.ReadAllBytes(file));
                _fonts[Path.GetFileNameWithoutExtension(file)] = fs;
            }
        }

        if (!_level.LoadFromJson("level1.json", _player))
            _level.BuildFallback(800, 480);

        _isLoaded = true;
        _mods.LoadAll(GraphicsDevice);
        _mods.NotifyLoad(_player, _level);
    }

    protected override void Update(GameTime gameTime)
    {
        float dt = Math.Max(0.001f, (float)gameTime.ElapsedGameTime.TotalSeconds);
        KeyboardState kb = Keyboard.GetState();
        MouseState mouse = Mouse.GetState();

        if (kb.IsKeyDown(Keys.Escape)) Exit();
        if (kb.IsKeyDown(Keys.H) && !_previousKeyboard.IsKeyDown(Keys.H)) _showHitboxes = !_showHitboxes;
        
        if (kb.IsKeyDown(Keys.R) && !_previousKeyboard.IsKeyDown(Keys.R) && !_level.LoadFromJson("level1.json", _player))
        {
            _player.Position = _level.SpawnPosition;
            _player.Velocity = Vector2.Zero;
            _level.IsCompleted = false;
        }

        if (_isLoaded && _logoAlpha > 0f) _logoAlpha = Math.Max(0f, _logoAlpha - 1.5f * dt);
        _player.Stretch = MathHelper.Lerp(_player.Stretch, 0f, 12f * dt);
        _level.UpdateAnimations(dt);
        _player.UpdateMouseGrab(mouse, new Vector2(mouse.X, mouse.Y), dt);
        
        if (!_player.IsBeingDragged())
        {
            _player.ApplyMovementInput(kb, dt);
            _level.ResolveCollisions(_player, dt);
        }

        if (_player.Position.Y > 580) { _player.Position = _level.SpawnPosition; _player.Velocity = Vector2.Zero; }
        _player.Position.X = MathHelper.Clamp(_player.Position.X, 0, 800 - _player.Width);
        if (_player.Position.Y < 0) { _player.Position.Y = 0; if (_player.Velocity.Y < 0) _player.Velocity.Y = 0; }

        _previousKeyboard = kb;
        _mods.NotifyUpdate(_player, _level, dt);

        if (kb.IsKeyDown(Keys.F1) && !_previousKeyboard.IsKeyDown(Keys.F1)) _lan.StartHost();
        if (kb.IsKeyDown(Keys.F2) && !_previousKeyboard.IsKeyDown(Keys.F2)) _lan.JoinLanGame();
        
        _lan.Update(_player, dt);
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(30, 30, 40));
        _spriteBatch.Begin(blendState: BlendState.NonPremultiplied);

        _level.Draw(_spriteBatch, _pixelTexture, _showHitboxes);
        _player.Draw(_spriteBatch, _pixelTexture);
        _lan.DrawFriend(_spriteBatch, _pixelTexture, _player.Width, _player.Height);

        if (_fonts.TryGetValue("MinecraftRegular-Bmg3", out FontSystem mcFont))
        {
            string hud = _texts.TryGetValue("hud_controls", out string val) ? val : "A/D: Mover | Espacio: Saltar | Clic: Agarrar";
            _spriteBatch.DrawString(mcFont.GetFont(22), hud, new Vector2(15, 15), Color.White);
            _lan.DrawNotifications(_spriteBatch, _pixelTexture, mcFont.GetFont(20));
            _lan.DrawPingOverlay(_spriteBatch, _pixelTexture, mcFont.GetFont(15), 800);
            
            if (_level.IsCompleted) 
                _spriteBatch.DrawString(mcFont.GetFont(36), "Nivel Completado! (Presiona R)", new Vector2(180, 200), Color.Gold);
        }

        if (_logoTexture != null && _logoAlpha > 0f)
            _spriteBatch.Draw(_logoTexture, new Rectangle(300, 140, 200, 200), Color.White * _logoAlpha);

        _spriteBatch.End();
        base.Draw(gameTime);
    }
}