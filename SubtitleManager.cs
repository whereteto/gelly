using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using FontStashSharp;

namespace gelly;

public class SubtitleEntry
{
    public string speaker { get; set; } = "";
    public string text { get; set; } = "";
    public float duration { get; set; } = 3.0f;
    public string color { get; set; } = "White";
}

public class SubtitleManager
{
    private Dictionary<string, SubtitleEntry> _entries = new Dictionary<string, SubtitleEntry>();
    private SubtitleEntry _currentSubtitle = null;
    private float _timer = 0f;

    public void Load(string fileName)
    {
        string devPath = Path.Combine(Directory.GetCurrentDirectory(), "assets", fileName);
        string binPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", fileName);
        string path = File.Exists(devPath) ? devPath : binPath;

        if (File.Exists(path))
        {
            string json = File.ReadAllText(path);
            _entries = JsonSerializer.Deserialize<Dictionary<string, SubtitleEntry>>(json) ?? new Dictionary<string, SubtitleEntry>();
        }
    }

    public void Play(string id)
    {
        if (_entries.TryGetValue(id, out SubtitleEntry entry))
        {
            _currentSubtitle = entry;
            _timer = entry.duration;
        }
    }

    public void Update(float deltaTime)
    {
        if (_timer > 0f)
        {
            _timer -= deltaTime;
            if (_timer <= 0f)
            {
                _currentSubtitle = null;
            }
        }
    }

    public void Draw(SpriteBatch sb, Texture2D pixel, SpriteFontBase font, int screenWidth, int screenHeight)
    {
        if (_currentSubtitle == null || font == null)
        {
            return;
        }

        string displayText = string.IsNullOrEmpty(_currentSubtitle.speaker)
            ? _currentSubtitle.text
            : $"{_currentSubtitle.speaker}: {_currentSubtitle.text}";

        Vector2 textSize = font.MeasureString(displayText);
        int paddingX = 16;
        int paddingY = 8;

        int boxWidth = (int)textSize.X + (paddingX * 2);
        int boxHeight = (int)textSize.Y + (paddingY * 2);
        int boxX = (screenWidth - boxWidth) / 2;
        int boxY = screenHeight - boxHeight - 25;

        // Draw dark semi-transparent background box for readability
        sb.Draw(pixel, new Rectangle(boxX, boxY, boxWidth, boxHeight), Color.Black * 0.75f);

        Color textColor = GetColorByName(_currentSubtitle.color);
        sb.DrawString(font, displayText, new Vector2(boxX + paddingX, boxY + paddingY), textColor);
    }

    private Color GetColorByName(string colorName)
    {
        return colorName switch
        {
            "LimeGreen" => Color.LimeGreen,
            "HotPink" => Color.HotPink,
            "Cyan" => Color.Cyan,
            "Gold" => Color.Gold,
            _ => Color.White
        };
    }
}
