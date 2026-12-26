using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Xml.Serialization;
using System.Text.RegularExpressions;

public class Group
{
    public string Id, Name, Color, Keywords = "";
    public override string ToString()
    {
        return Name;
    }
}

public class Item
{
    public string Name, Original, File, Art, Group;
    public string State = "Grid", Source = "Original";
    public bool Manual, Missing, Favorite;
    [System.ComponentModel.DefaultValue(-1)]
    public int FavoriteOrder = -1;
    public string GameIcon, Manifest;
    public Item Copy() { return (Item)MemberwiseClone(); }
    public bool IsSteam { get { return Source == "Steam" && Steam.IsLaunchUri(File); } }
    public bool Package
    {
        get
        {
            return File != null && File.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase);
        }
    }

    public bool Exists
    {
        get
        {
            return Package || IsSteam ? !Missing : System.IO.File.Exists(File);
        }
    }

    public string Icon
    {
        get
        {
            if (IsSteam) return GameIcon ?? "";
            return string.IsNullOrEmpty(Art) ? File : Path.Combine(Catalog.Dir, "Art", Art);
        }
    }
}

public partial class Catalog
{
    public static readonly string[] Defaults =
    {
        "Launchers",
        "Games",
        "VR & Mods",
        "Programs",
        "Media",
        "Dev Tools",
        "Utilities",
        "PC Tools"
    };
    public static readonly string[] Palette =
    {
        "#55D3FF",
        "#79E89A",
        "#C99BFF",
        "#FFD472",
        "#FF91B7",
        "#5EF2E6",
        "#FFAF72",
        "#AFBAFF"
    };
    static string DataRoot()
    {
        string data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string previous = Path.Combine(data, "Start Menu Groups");
        return File.Exists(Path.Combine(previous, "Popup", "Apps.tsv")) ? previous : Path.Combine(data, "App Grid");
    }

    public static string Root = DataRoot();
    public static string Dir
    {
        get
        {
            return Path.Combine(Root, "Popup");
        }
    }

    public static string SettingsFile
    {
        get
        {
            return Path.Combine(Dir, "Layout.xml");
        }
    }

    static readonly XmlSerializer serializer = new XmlSerializer(typeof(Catalog));
    public List<Group> Groups = new List<Group>();
    public List<Item> Apps = new List<Item>();
    public List<string> Aliases = new List<string>();
    public bool Warm = true;
    public bool Hover = true, Dismiss = true, Auto = true, Counts = false;
    public int OpenDelay = 130, CloseDelay = 200, Scale = 100;
    public bool Initialized, PackagesInitialized;
    public int Revision;
    public Group Find(string id)
    {
        return Groups.First(g => g.Id == id);
    }

    public int Count(Group group)
    {
        return Apps.Count(a => a.Group == group.Id && a.State == "Grid" && a.Exists);
    }

    public void DefaultsForMenu()
    {
        Hover = true;
        Dismiss = true;
        Counts = false;
        OpenDelay = 130;
        CloseDelay = 200;
        Scale = 100;
    }

    public Group AddCategory(string name)
    {
        var group = new Group
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name.Trim(),
            Color = Palette[Groups.Count % Palette.Length]
        };
        Groups.Add(group);
        return group;
    }

    public void DeleteCategory(Group group)
    {
        if (Defaults.Contains(group.Id))
            return;
        foreach (var app in Apps.Where(a => a.Group == group.Id))
        {
            app.Group = "Programs";
            app.Manual = true;
        }

        Groups.Remove(group);
    }

    public static Catalog Seed()
    {
        var c = new Catalog();
        for (int i = 0; i < Defaults.Length; i++)
            c.Groups.Add(new Group { Id = Defaults[i], Name = Defaults[i], Color = Palette[i] });
        string path = Path.Combine(Dir, "Apps.tsv");
        if (File.Exists(path))
            foreach (string line in File.ReadAllLines(path))
            {
                var row = line.Split('\t');
                if (row.Length != 3 || !Defaults.Contains(row[0]) || Path.GetFileName(row[1]) != row[1] || Path.GetFileName(row[2]) != row[2])
                    continue;
                string file = Path.Combine(Root, row[0], row[1]);
                // Older versions stored the link inside its original group even after a layout edit.
                if (!File.Exists(file))
                    file = Defaults.Select(g => Path.Combine(Root, g, row[1])).FirstOrDefault(File.Exists);
                if (file == null || !Discovery.Allowed(file) || c.Apps.Any(a => a.File.Equals(file, StringComparison.OrdinalIgnoreCase)))
                    continue;
                string name = Path.GetFileNameWithoutExtension(file);
                c.Apps.Add(new Item { Group = row[0], Name = name, Original = name, File = file, Art = row[2] });
            }

        c.ImportFolders();
        return c;
    }

    public int ImportFolders()
    {
        int before = Apps.Count;
        var known = new HashSet<string>(Apps.Select(a => a.File), StringComparer.OrdinalIgnoreCase);
        foreach (string name in Defaults)
        {
            string folder = Path.Combine(Root, name);
            if (!Directory.Exists(folder))
                continue;
            foreach (string path in Discovery.Files(folder, false))
            {
                if (!known.Add(path))
                    continue;
                string label = Path.GetFileNameWithoutExtension(path);
                Apps.Add(new Item { Group = name, Name = label, Original = label, File = path, Source = "Folder", Manual = true });
            }
        }

        return Apps.Count - before;
    }

    public Catalog Copy()
    {
        // The editor and scanner work on separate snapshots. Strings are immutable.
        var model = (Catalog)MemberwiseClone();
        model.Groups = Groups.Select(g => new Group { Id = g.Id, Name = g.Name, Color = g.Color, Keywords = g.Keywords }).ToList();
        model.Apps = Apps.Select(a => a.Copy()).ToList();
        model.Aliases = new List<string>(Aliases);
        return model;
    }

    static Catalog Load(string file)
    {
        using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
        {
            var c = (Catalog)serializer.Deserialize(stream);
            if (!Defaults.All(d => c.Groups.Any(g => g.Id == d)) || c.Groups.Any(g => string.IsNullOrWhiteSpace(g.Name) || !Regex.IsMatch(g.Color ?? "", "^#[0-9a-fA-F]{6}$")))
                throw new InvalidDataException("Invalid category list.");
            c.OpenDelay = Math.Max(0, Math.Min(1200, c.OpenDelay));
            c.CloseDelay = Math.Max(0, Math.Min(2000, c.CloseDelay));
            c.Scale = Math.Max(75, Math.Min(140, c.Scale));
            c.NormalizeFavoriteOrder();
            return c;
        }
    }

    public static Catalog Read()
    {
        if (!File.Exists(SettingsFile))
            return Seed();
        try
        {
            return Load(SettingsFile);
        }
        catch (Exception)
        {
            if (File.Exists(SettingsFile + ".bak"))
                return Load(SettingsFile + ".bak");
            throw;
        }
    }

    // Commits are short. A background discovery pass can add apps while the options editor is open.
    public bool Save(bool scanOnly = false)
    {
        Directory.CreateDirectory(Dir);
        using (var gate = new Mutex(false, @"Local\AppGrid.Library.Write"))
        {
            try
            {
                if (!gate.WaitOne(4000))
                    throw new IOException("App Grid is busy. Please save again.");
            }
            catch (AbandonedMutexException)
            {
            }

            try
            {
                if (File.Exists(SettingsFile))
                {
                    var disk = Read();
                    if (Revision != disk.Revision)
                    {
                        if (scanOnly)
                            return false;
                        var existing = new HashSet<string>(Apps.Select(a => a.File), StringComparer.OrdinalIgnoreCase);
                        foreach (var added in disk.Apps.Where(a => existing.Add(a.File)))
                        {
                            if (!Groups.Any(g => g.Id == added.Group))
                                added.Group = "Programs";
                            Apps.Add(added);
                        }

                        Revision = disk.Revision;
                    }
                }

                string tmp = SettingsFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
                Revision++;
                try
                {
                    using (var stream = File.Create(tmp))
                        serializer.Serialize(stream, this);
                    if (File.Exists(SettingsFile))
                        File.Replace(tmp, SettingsFile, SettingsFile + ".bak");
                    else
                        File.Move(tmp, SettingsFile);
                }
                finally
                {
                    if (File.Exists(tmp))
                        File.Delete(tmp);
                }

                return true;
            }
            finally
            {
                gate.ReleaseMutex();
            }
        }
    }

    public void SortGroup(string group)
    {
        var positions = Enumerable.Range(0, Apps.Count)
            .Where(i => Apps[i].State == "Grid" && Apps[i].Group == group).ToArray();
        var sorted = positions.Select(i => Apps[i])
            .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        for (int i = 0; i < positions.Length; i++) Apps[positions[i]] = sorted[i];
    }

    public void MoveItem(Item app, int step)
    {
        var peers = Apps.Where(a => a.Group == app.Group && a.State == "Grid").ToList();
        int i = peers.IndexOf(app);
        if (i < 0 || i + step < 0 || i + step >= peers.Count)
            return;
        int other = Apps.IndexOf(peers[i + step]);
        Apps.Remove(app);
        Apps.Insert(other, app);
    }

    public Item AddFile(string path, string group)
    {
        if (!File.Exists(path) || !Discovery.Allowed(path))
            throw new InvalidDataException("Choose an app or a Windows shortcut.");
        var app = Apps.FirstOrDefault(a => string.Equals(a.File, path, StringComparison.OrdinalIgnoreCase));
        string name = Path.GetFileNameWithoutExtension(path);
        if (app == null)
        {
            app = new Item
            {
                Name = name,
                Original = name,
                File = path,
                Source = "Added"
            };
            Apps.Add(app);
        }

        app.State = "Grid";
        app.Group = group;
        app.Manual = true;
        return app;
    }
}
