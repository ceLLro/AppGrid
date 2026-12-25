using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

// Read installation metadata only. Opening a game is a separate, explicit user action.
static class Steam
{
    const string Prefix = "steam://rungameid/";
    static readonly Regex Field = new Regex(@"^\s*""([^""]+)""\s+""([^""]*)""", RegexOptions.CultureInvariant);
    static readonly Regex Id = new Regex(@"^[1-9][0-9]{0,9}$", RegexOptions.CultureInvariant);

    public static bool IsLaunchUri(string value)
    {
        return value != null && value.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) && Id.IsMatch(value.Substring(Prefix.Length));
    }

    static string InstallRoot()
    {
        var roots = new List<string>();
        try
        {
            roots.Add(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string);
            roots.Add(Registry.GetValue(@"HKEY_LOCAL_MACHINE\Software\WOW6432Node\Valve\Steam", "InstallPath", null) as string);
        }
        catch (System.Security.SecurityException) { }
        catch (UnauthorizedAccessException) { }
        roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
        return roots.FirstOrDefault(root => LocalPath(root) && Directory.Exists(Path.Combine(root, "steamapps")));
    }

    static bool LocalPath(string path)
    {
        return !string.IsNullOrEmpty(path) && Regex.IsMatch(path, @"^[A-Za-z]:[\\/]");
    }

    static string Icon(string root, string id)
    {
        string cache = Path.Combine(root, "appcache", "librarycache", id);
        try
        {
            if (Directory.Exists(cache))
                return Directory.EnumerateFiles(cache, "*.jpg")
                    .FirstOrDefault(f => Regex.IsMatch(Path.GetFileNameWithoutExtension(f), "^[0-9a-fA-F]{40}$")
                        && new FileInfo(f).Length < 262144);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return null;
    }

    static Item Parse(string path, string root)
    {
        try
        {
            if (new FileInfo(path).Length > 2097152) return null;
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in File.ReadLines(path, Encoding.UTF8).Take(256))
            {
                var m = Field.Match(line);
                if (m.Success && !fields.ContainsKey(m.Groups[1].Value))
                    fields[m.Groups[1].Value] = m.Groups[2].Value;
            }
            string id, title, folder, state;
            int flags;
            if (!fields.TryGetValue("appid", out id) || !Id.IsMatch(id) || id == "228980" ||
                !string.Equals(Path.GetFileName(path), "appmanifest_" + id + ".acf", StringComparison.OrdinalIgnoreCase) ||
                !fields.TryGetValue("name", out title) || string.IsNullOrWhiteSpace(title) ||
                !fields.TryGetValue("StateFlags", out state) || !int.TryParse(state, out flags) || (flags & 4) == 0 ||
                !fields.TryGetValue("installdir", out folder) || string.IsNullOrWhiteSpace(folder) ||
                folder == "." || folder == ".." || folder.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                !Directory.Exists(Path.Combine(Path.GetDirectoryName(path), "common", folder)))
                return null;
            return new Item {
                Name = title, Original = title, File = Prefix + id, Source = "Steam",
                GameIcon = Icon(root, id), Manifest = path
            };
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    // Existing Steam desktop shortcuts can be renamed, translated or manually moved.
    // Prefer them over newly discovered copies of the same Steam ID.
    public static string ShortcutUri(string path)
    {
        if (IsLaunchUri(path)) return path;
        if (string.IsNullOrEmpty(path) || !path.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > 65536) return null;
            foreach (var line in File.ReadLines(path).Take(64))
            {
                var m = Regex.Match(line, @"^\s*URL=steam://(?:rungameid|run)/([1-9][0-9]{0,9})(?:/|\s|$)", RegexOptions.IgnoreCase);
                if (m.Success) return Prefix + m.Groups[1].Value;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return null;
    }

    public static List<Item> Read(string root = null)
    {
        var result = new List<Item>();
        root = root ?? InstallRoot();
        if (string.IsNullOrEmpty(root)) return result;
        var dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.GetFullPath(root) };
        string index = Path.Combine(root, "steamapps", "libraryfolders.vdf");
        try
        {
            if (File.Exists(index))
                foreach (string line in File.ReadLines(index).Take(50000))
                {
                    var m = Field.Match(line);
                    if (!m.Success || !m.Groups[1].Value.Equals("path", StringComparison.OrdinalIgnoreCase)) continue;
                    string path = m.Groups[2].Value.Replace(@"\\", @"\");
                    if (LocalPath(path)) dirs.Add(Path.GetFullPath(path));
                }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (ArgumentException) { }
        foreach (var dir in dirs)
        {
            try
            {
                string apps = Path.Combine(dir, "steamapps");
                if (!Directory.Exists(apps)) continue;
                foreach (string f in Directory.EnumerateFiles(apps, "appmanifest_*.acf").OrderBy(p => p))
                {
                    var item = Parse(f, root);
                    if (item != null && !result.Any(i => i.File == item.File)) result.Add(item);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return result;
    }
}
