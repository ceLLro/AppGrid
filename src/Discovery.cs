using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;

static class Discovery
{
    static readonly StringComparer Ignore = StringComparer.OrdinalIgnoreCase;
    static readonly string[] Skip =
    {
        "uninstall",
        "unins000",
        "remove ",
        "readme",
        "read me",
        "manual.pdf",
        "release notes",
        "repair ",
        "documentation",
        "website",
        "online help",
        "license agreement",
        "app grid",
        "format reference",
        "localization reference",
        "check for ",
        " updater",
        "update checker",
        "error reporter",
        " help",
        "preferences and cache"
    };
    static readonly string[][] Rules =
    {
        new[]
        {
            "VR & Mods",
            "steamvr",
            " vr",
            "vrchat",
            "virtual desktop",
            "oculus",
            "horizon link",
            "mixed reality",
            "mod manager",
            "vortex",
            "curseforge",
            "modrinth",
            "openxr",
            "sidequest",
            "nexus mod",
            "vive console",
            "uevr",
            "vray"
        },
        new[]
        {
            "Launchers",
            "steam",
            "battle.net",
            "epic games",
            "ubisoft connect",
            "gog galaxy",
            "rockstar games",
            "riot client",
            "ea app",
            "launcher",
            "playnite",
            "xbox app",
            "microsoft store",
            "heroic",
            "amazon games"
        },
        new[]
        {
            "Games",
            "minecraft",
            "roblox",
            "warcraft",
            "fortnite",
            "overwatch",
            "counter-strike",
            "baldur",
            "pubg",
            "valorant",
            "rocket league",
            "call of duty",
            "grand theft",
            "simulator",
            "cyberpunk",
            "\\games\\",
            "\\steamapps\\",
            "\\xboxgames\\"
        },
        new[]
        {
            "Dev Tools",
            "dev home",
            "odbc data sources",
            "visual studio",
            "vs code",
            "vscode",
            "jetbrains",
            "studio code",
            "android studio",
            "python",
            "powershell",
            "terminal",
            "command prompt",
            "git ",
            "github",
            "docker",
            "node.js",
            "notepad++",
            "sublime text",
            "jdk",
            "intellij",
            "pycharm",
            "postman",
            "unity hub",
            "cursor",
            "sql server",
            "vim",
            "rustup",
            "eclipse",
            "hyper-v",
            "wsl"
        },
        new[]
        {
            "Media",
            "adobe",
            "clipchamp",
            "premiere",
            "after effects",
            "resolve",
            "camera",
            "photo",
            "video",
            "music",
            "paint",
            "audio",
            "recorder",
            "media",
            "vlc",
            "obs studio",
            "spotify",
            "audacity",
            "itunes",
            "foobar",
            "blender",
            "gimp",
            "illustrator",
            "inkscape",
            "krita",
            "sound",
            "medal",
            "snipping",
            "capcut",
            "mpv",
            "image editor",
            "shotcut"
        },
        new[]
        {
            "PC Tools",
            "administrative tools",
            "desktop overlay host",
            "dfrgui",
            "iscsi initiator",
            "print management",
            "recoverydrive",
            "vmcreate",
            "app recovery",
            "batteryhub",
            "task manager",
            "nvidia",
            "radeon",
            "geforce",
            "disk management",
            "hwinfo",
            "hwmonitor",
            "control panel",
            "system ",
            "afterburner",
            "rivatuner",
            "cpu-z",
            "gpu-z",
            "security",
            "antivirus",
            "driver",
            "diagnostic",
            "fancontrol",
            "performance monitor",
            "device manager",
            "settings",
            "windows tools",
            "registry editor",
            "event viewer",
            "services",
            "resource monitor",
            "directx",
            "bios",
            "computer management",
            "power options"
        },
        new[]
        {
            "Utilities",
            "livecaptions",
            "live captions",
            "on-screen keyboard",
            "voiceaccess",
            "voice access",
            "magnify",
            "narrator",
            "click to do",
            "7-zip",
            "winrar",
            "peazip",
            "file explorer",
            "files",
            "calculator",
            "powertoys",
            "everything",
            "vpn",
            "remote desktop",
            "anydesk",
            "teamviewer",
            "backup",
            "sync",
            "onedrive",
            "dropbox",
            "archive",
            "disk cleanup",
            "quick assist",
            "clipboard",
            "autohotkey",
            "torrent",
            "wiztree",
            "windirstat",
            "rufus",
            "sharex",
            "utility",
            "utilities",
            "password",
            "bitwarden",
            "1password",
            "keepass",
            "clock",
            "unzip",
            "screen capture"
        }
    };
    public static bool Allowed(string path)
    {
        string ext = Path.GetExtension(path);
        return Ignore.Equals(ext, ".lnk") || Ignore.Equals(ext, ".url") || Ignore.Equals(ext, ".exe");
    }

    public static string Key(string name)
    {
        return Regex.Replace(name.ToLowerInvariant(), @"[^\p{L}\p{N}]+", "");
    }

    public static IEnumerable<string> Files(string dir, bool recursive)
    {
        string[] paths, children;
        try
        {
            paths = Directory.GetFiles(dir);
            children = recursive ? Directory.GetDirectories(dir) : new string[0];
        }
        catch
        {
            return Enumerable.Empty<string>();
        }

        var list = paths.Where(Allowed).ToList();
        foreach (string child in children)
        {
            string name = Path.GetFileName(child);
            if (Ignore.Equals(name, "App Groups") || Ignore.Equals(name, "Startup") || Ignore.Equals(name, "App Grid"))
                continue;
            try
            {
                if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0)
                    continue;
            }
            catch
            {
                continue;
            }

            list.AddRange(Files(child, true));
        }

        return list;
    }

    static bool IsGameLink(string path)
    {
        if (!path.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
            return false;
        try
        {
            return new FileInfo(path).Length <= 65536 && File.ReadLines(path).Take(64).Any(l => Regex.IsMatch(l, @"^\s*URL=(steam|com\.epicgames\.launcher|goggalaxy|uplay|battlenet|origin2?|eaapp|xbox):", RegexOptions.IgnoreCase));
        }
        catch
        {
            return false;
        }
    }

    public static string Suggest(Catalog c, string name, string path)
    {
        string title = name.ToLowerInvariant();
        foreach (var g in c.Groups)
        {
            if (string.IsNullOrWhiteSpace(g.Keywords))
                continue;
            if (g.Keywords.Split(',').Select(t => t.Trim().ToLowerInvariant()).Any(k => k.Length > 0 && title.Contains(k)))
                return g.Id;
        }

        if (title == "xbox" || title == "ea")
            return "Launchers";
        if (title.StartsWith("vr ") || title.Contains("steamvr") || title.Contains(" vr") || title.Contains("virtual reality"))
            return "VR & Mods";
        if (Steam.IsLaunchUri(path) || IsGameLink(path))
            return "Games";
        foreach (var r in Rules)
            if (r.Skip(1).Any(t => title.Contains(t)))
                return r[0];
        string normalized = path.ToLowerInvariant();
        if (normalized.Contains(@"\games\") || normalized.Contains(@"\steamapps\") || normalized.Contains(@"\xboxgames\"))
            return "Games";
        return "Programs";
    }

    static IEnumerable<Item> Sources()
    {
        foreach (var folder in new[]
        {
            Environment.SpecialFolder.Programs,
            Environment.SpecialFolder.CommonPrograms,
            Environment.SpecialFolder.DesktopDirectory,
            Environment.SpecialFolder.CommonDesktopDirectory
        }

        )
        {
            var dir = Environment.GetFolderPath(folder);
            if (string.IsNullOrEmpty(dir))
                continue;
            bool recurse = folder == Environment.SpecialFolder.Programs || folder == Environment.SpecialFolder.CommonPrograms;
            foreach (string path in Files(dir, recurse))
            {
                var title = Path.GetFileNameWithoutExtension(path);
                if (Skip.Any(s => title.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0))
                    continue;
                if (path.EndsWith(".url", StringComparison.OrdinalIgnoreCase) && !IsGameLink(path))
                    continue;
                // Loose desktop executables need a deliberate opt-in from Available apps.
                bool loose = path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
                if (loose && (recurse || Regex.IsMatch(title, @"(?i)setup|install|bootstrap|update|[-_ ]v?\d+\.\d+")))
                    continue;
                yield return new Item
                {
                    Name = title,
                    Original = title,
                    File = path,
                    State = loose ? "Available" : "Grid",
                    Source = loose ? "Portable" : recurse ? "Start" : "Desktop"
                };
            }
        }
    }

    // Enumerate the Windows shell's app collection on a worker STA. No PowerShell or registry crawl.
    static List<Item> Packages()
    {
        var result = new List<Item>();
        dynamic shell = null, folder = null, items = null;
        try
        {
            shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            folder = shell.NameSpace("shell:AppsFolder");
            items = folder.Items();
            int n = items.Count;
            for (int i = 0; i < n; i++)
            {
                dynamic item = null;
                try
                {
                    item = items.Item(i);
                    string id = item.Path;
                    if (string.IsNullOrWhiteSpace(id) || !Regex.IsMatch(id, @"^[a-zA-Z0-9._-]+![a-zA-Z0-9._-]+$"))
                        continue;
                    string title = item.Name;
                    if (!string.IsNullOrWhiteSpace(title))
                        result.Add(new Item { Name = title, Original = title, File = @"shell:AppsFolder\" + id, Source = "Store" });
                }
                catch (COMException)
                {
                }
                finally
                {
                    if (item != null)
                        Marshal.ReleaseComObject(item);
                }
            }
        }
        catch
        {
            return null;
        }
        finally
        {
            if (items != null)
                Marshal.ReleaseComObject(items);
            if (folder != null)
                Marshal.ReleaseComObject(folder);
            if (shell != null)
                Marshal.ReleaseComObject(shell);
        }

        return result;
    }

    static bool IsCopiedShortcut(Item entry, Catalog model)
    {
        try
        {
            var file = new FileInfo(entry.File);
            if (!file.Exists || file.Length == 0 || file.Length > 65536)
                return false;
            var bytes = File.ReadAllBytes(entry.File);
            return model.Apps.Where(a => a.Source == "Original" && !a.Package && a.Exists).Any(a => new FileInfo(a.File).Length == file.Length && File.ReadAllBytes(a.File).SequenceEqual(bytes));
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static int Scan(Catalog c, bool includePackages = true)
    {
        int count = c.ImportFolders();
        var items = Sources().ToList();
        var packages = includePackages ? Packages() : null;
        if (packages != null)
            items.AddRange(packages);
        var games = Steam.Read();
        var gamesByUri = games.ToDictionary(g => g.File, Ignore);
        foreach (var a in c.Apps.Where(a => a.IsSteam))
        {
            Item found;
            if (gamesByUri.TryGetValue(a.File, out found))
            {
                if (a.Missing || a.Manifest != found.Manifest || a.GameIcon != found.GameIcon)
                {
                    a.Missing = false;
                    a.Manifest = found.Manifest;
                    a.GameIcon = found.GameIcon;
                    count++;
                }
            }
            else if (!a.Missing && !string.IsNullOrEmpty(a.Manifest) &&
                     Directory.Exists(Path.GetDirectoryName(a.Manifest)) && !File.Exists(a.Manifest))
            {
                a.Missing = true;
                count++;
            }
        }
        items.AddRange(games);
        // Improve suggestions without disrupting an existing grid or a manual override.
        foreach (var a in c.Apps.Where(a => !a.Manual && a.State == "Available"))
        {
            var suggested = Suggest(c, a.Original, a.File);
            if (a.Group != suggested) { a.Group = suggested; count++; }
        }
        return count + Merge(c, items, packages != null && packages.Count > 0);
    }

    public static int Merge(Catalog c, IEnumerable<Item> entries, bool packagesOk)
    {
        bool personal = c.Apps.Any(a => a.Source == "Original");
        var byPath = new HashSet<string>(c.Apps.Select(a => a.File), Ignore);
        var byName = new Dictionary<string, Item>(Ignore);
        var aliases = new HashSet<string>(c.Aliases, Ignore);
        var steam = new HashSet<string>(c.Apps.Where(a => a.Exists || a.IsSteam)
            .Select(a => Steam.ShortcutUri(a.File)).Where(s => s != null), Ignore);
        foreach (var item in c.Apps)
            byName[Key(item.Original)] = item;
        int changes = 0;
        var found = entries.ToList();
        if (packagesOk)
        {
            var installed = new HashSet<string>(found.Where(i => i.Package).Select(i => i.File), Ignore);
            foreach (var item in c.Apps.Where(i => i.Package))
            {
                bool missing = !installed.Contains(item.File);
                if (item.Missing != missing)
                {
                    item.Missing = missing;
                    changes++;
                }
            }
        }

        foreach (var a in found)
        {
            if (!byPath.Add(a.File))
                continue;
            var uri = Steam.ShortcutUri(a.File);
            if (uri != null && !steam.Add(uri)) continue;
            string k = Key(a.Original);
            Item previous;
            if (k.Length == 0 || aliases.Contains(k))
                continue;
            if (byName.TryGetValue(k, out previous))
            {
                if (!previous.Exists && (previous.Source == "Desktop" || previous.Source == "Start"))
                {
                    previous.File = a.File;
                    previous.Source = a.Source;
                    changes++;
                }

                continue;
            }

            // The first import can contain renamed copies of existing shortcuts.
            if (!c.Initialized && personal && !a.Package && IsCopiedShortcut(a, c))
            {
                c.Aliases.Add(k);
                aliases.Add(k);
                continue;
            }

            a.Group = Suggest(c, a.Name, a.File);
            bool initial = a.Package ? !c.PackagesInitialized : !c.Initialized;
            if (initial && personal && !a.IsSteam)
                a.State = "Available";
            byName[k] = a;
            c.Apps.Add(a);
            changes++;
        }

        if (!c.Initialized)
        {
            c.Initialized = true;
            changes++;
        }

        if (packagesOk && !c.PackagesInitialized)
        {
            c.PackagesInitialized = true;
            changes++;
        }

        return changes;
    }
}
