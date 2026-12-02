using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using Microsoft.Xna.Framework.Graphics;

namespace gelly;

public class ModManifest
{
    public string name { get; set; } = "Mod";
    public Dictionary<string, string> sprites { get; set; } = new();
    public List<string> levels { get; set; } = new();
    public string scriptDll { get; set; } = "";
}

public class ModLoader
{
    public Dictionary<string, Texture2D> Textures { get; private set; } = new();
    public Dictionary<string, string> LevelsJson { get; private set; } = new();
    public List<IGellyMod> ActiveScripts { get; private set; } = new();

    public void LoadAll(GraphicsDevice gd)
    {
        string modsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mods");
        if (!Directory.Exists(modsDir))
        {
            Directory.CreateDirectory(modsDir);
            return;
        }

        foreach (string folder in Directory.GetDirectories(modsDir))
        {
            LoadFromFolder(folder, gd);
        }

        foreach (string gllyFile in Directory.GetFiles(modsDir, "*.Glly"))
        {
            LoadFromGllyPackage(gllyFile, gd);
        }
    }

    private void LoadFromFolder(string folder, GraphicsDevice gd)
    {
        string manifestPath = Path.Combine(folder, "mod.json");
        if (!File.Exists(manifestPath)) return;

        var info = JsonSerializer.Deserialize<ModManifest>(File.ReadAllText(manifestPath));
        if (info == null) return;

        foreach (var s in info.sprites)
        {
            string imgPath = Path.Combine(folder, s.Value);
            if (File.Exists(imgPath)) Textures[s.Key] = Texture2D.FromFile(gd, imgPath);
        }

        foreach (string lvl in info.levels)
        {
            string lvlPath = Path.Combine(folder, lvl);
            if (File.Exists(lvlPath)) LevelsJson[Path.GetFileName(lvlPath)] = File.ReadAllText(lvlPath);
        }

        if (!string.IsNullOrEmpty(info.scriptDll))
        {
            string dllPath = Path.Combine(folder, info.scriptDll);
            if (File.Exists(dllPath)) RegisterAssembly(Assembly.LoadFrom(dllPath));
        }
    }

    private void LoadFromGllyPackage(string gllyPath, GraphicsDevice gd)
    {
        using ZipArchive zip = ZipFile.OpenRead(gllyPath);
        var entry = zip.GetEntry("mod.json");
        if (entry == null) return;

        using var reader = new StreamReader(entry.Open());
        var info = JsonSerializer.Deserialize<ModManifest>(reader.ReadToEnd());
        if (info == null) return;

        foreach (var s in info.sprites)
        {
            var imgEntry = zip.GetEntry(s.Value);
            if (imgEntry != null)
            {
                using Stream stream = imgEntry.Open();
                Textures[s.Key] = Texture2D.FromStream(gd, stream);
            }
        }

        foreach (string lvl in info.levels)
        {
            var lvlEntry = zip.GetEntry(lvl);
            if (lvlEntry != null)
            {
                using var lvlReader = new StreamReader(lvlEntry.Open());
                LevelsJson[Path.GetFileName(lvl)] = lvlReader.ReadToEnd();
            }
        }

        if (!string.IsNullOrEmpty(info.scriptDll))
        {
            var dllEntry = zip.GetEntry(info.scriptDll);
            if (dllEntry != null)
            {
                using var ms = new MemoryStream();
                dllEntry.Open().CopyTo(ms);
                RegisterAssembly(Assembly.Load(ms.ToArray()));
            }
        }
    }

    private void RegisterAssembly(Assembly asm)
    {
        foreach (Type t in asm.GetTypes())
        {
            if (typeof(IGellyMod).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract)
            {
                if (Activator.CreateInstance(t) is IGellyMod modInstance)
                {
                    ActiveScripts.Add(modInstance);
                }
            }
        }
    }

    public void NotifyLoad(Player player, Level level)
    {
        foreach (var script in ActiveScripts) script.OnLoad(player, level);
    }

    public void NotifyUpdate(Player player, Level level, float dt)
    {
        foreach (var script in ActiveScripts) script.OnUpdate(player, level, dt);
    }
}
