using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using NexusLauncher.Core;

namespace NexusLauncher.Modules;

public class ModInfo
{
    public string FileName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string? ModId { get; set; }
    public string? Version { get; set; }
    public string? Description { get; set; }
    public List<string> Authors { get; set; } = new();
    public string? LoaderType { get; set; }
    public bool IsEnabled { get; set; } = true;
    public long FileSize { get; set; }

    [JsonIgnore]
    public string FilePath { get; set; } = "";
}

public class ModManager
{
    public static List<ModInfo> ScanMods(string modsFolder)
    {
        var mods = new List<ModInfo>();

        if (!Directory.Exists(modsFolder)) return mods;

        foreach (var file in Directory.GetFiles(modsFolder, "*.jar"))
        {
            try
            {
                var info = ParseModInfo(file);
                if (info != null)
                    mods.Add(info);
            }
            catch { }
        }

        return mods.OrderBy(m => m.DisplayName).ToList();
    }

    private static ModInfo? ParseModInfo(string jarPath)
    {
        var info = new ModInfo
        {
            FileName = Path.GetFileName(jarPath),
            FilePath = jarPath,
            FileSize = new FileInfo(jarPath).Length
        };

        try
        {
            using var archive = System.IO.Compression.ZipFile.OpenRead(jarPath);

            var fabricMod = archive.GetEntry("fabric.mod.json");
            if (fabricMod != null)
            {
                using var stream = fabricMod.Open();
                using var reader = new StreamReader(stream);
                var json = reader.ReadToEnd();
                var fabric = JsonConvert.DeserializeObject<FabricModJson>(json);

                info.DisplayName = fabric?.Name ?? info.FileName;
                info.ModId = fabric?.Id;
                info.Version = fabric?.Version;
                info.Description = fabric?.Description;
                info.Authors = fabric?.Authors ?? new();
                info.LoaderType = "Fabric";
                return info;
            }

            var forgeMod = archive.GetEntry("META-INF/mods.toml");
            if (forgeMod != null)
            {
                using var stream = forgeMod.Open();
                using var reader = new StreamReader(stream);
                var toml = reader.ReadToEnd();

                var nameMatch = Regex.Match(toml, @"displayName\s*=\s*""([^""]+)""");
                var versionMatch = Regex.Match(toml, @"version\s*=\s*""([^""]+)""");
                var descMatch = Regex.Match(toml, @"description\s*=\s*""([^""]+)""");
                var authorMatch = Regex.Match(toml, @"authors\s*=\s*""([^""]+)""");

                info.DisplayName = nameMatch.Groups[1].Value;
                info.Version = versionMatch.Groups[1].Value;
                info.Description = descMatch.Groups[1].Value;
                if (authorMatch.Success)
                    info.Authors.Add(authorMatch.Groups[1].Value);
                info.LoaderType = "Forge";
                return info;
            }

            var quiltMod = archive.GetEntry("quilt.mod.json");
            if (quiltMod != null)
            {
                using var stream = quiltMod.Open();
                using var reader = new StreamReader(stream);
                var json = reader.ReadToEnd();
                var quilt = JsonConvert.DeserializeObject<QuiltModJson>(json);

                info.DisplayName = quilt?.Loader?.Name ?? info.FileName;
                info.ModId = quilt?.QuiltLoader?.Id;
                info.Version = quilt?.QuiltLoader?.Version;
                info.LoaderType = "Quilt";
                return info;
            }
        }
        catch { }

        info.DisplayName = Path.GetFileNameWithoutExtension(jarPath);
        return info;
    }

    public static void ToggleMod(string modPath, bool enable)
    {
        if (!File.Exists(modPath)) return;

        var disabledFolder = Path.Combine(Path.GetDirectoryName(modPath)!, "disabled");
        if (enable)
        {
            var fileName = Path.GetFileName(modPath);
            if (modPath.Contains("disabled"))
            {
                var targetPath = Path.Combine(Path.GetDirectoryName(modPath)!, "..", fileName);
                File.Move(modPath, targetPath, true);
            }
        }
        else
        {
            if (!Directory.Exists(disabledFolder))
                Directory.CreateDirectory(disabledFolder);
            var fileName = Path.GetFileName(modPath);
            var targetPath = Path.Combine(disabledFolder, fileName);
            File.Move(modPath, targetPath, true);
        }
    }

    public static void DeleteMod(string modPath)
    {
        if (File.Exists(modPath))
            File.Delete(modPath);
    }

    private class FabricModJson
    {
        [JsonProperty("id")]
        public string? Id { get; set; }

        [JsonProperty("name")]
        public string? Name { get; set; }

        [JsonProperty("version")]
        public string? Version { get; set; }

        [JsonProperty("description")]
        public string? Description { get; set; }

        [JsonProperty("authors")]
        public List<string>? Authors { get; set; }
    }

    private class QuiltModJson
    {
        [JsonProperty("loader")]
        public QuiltLoaderInfo? Loader { get; set; }

        [JsonProperty("quilt_loader")]
        public QuiltLoaderEntry? QuiltLoader { get; set; }
    }

    private class QuiltLoaderInfo
    {
        [JsonProperty("name")]
        public string? Name { get; set; }
    }

    private class QuiltLoaderEntry
    {
        [JsonProperty("id")]
        public string? Id { get; set; }

        [JsonProperty("version")]
        public string? Version { get; set; }
    }
}
