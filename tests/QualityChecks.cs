using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

static class QualityChecks
{
    static string Manifest(string id, string name, int state)
    {
        return "\"AppState\"\n{\n\"appid\" \"" + id + "\"\n\"name\" \"" + name +
            "\"\n\"StateFlags\" \"" + state + "\"\n\"installdir\" \"Example\"\n}";
    }

    public static void Run(Catalog model, string dir)
    {
        var isolated = model.Copy();
        isolated.Groups[0].Name = "Other";
        isolated.Apps[0].Name = "Changed";
        isolated.Aliases.Add("isolated");
        Checks.Require(model.Groups[0].Name != "Other" && model.Apps[0].Name != "Changed" &&
            !model.Aliases.Contains("isolated"), "scan and edit snapshots must be isolated");

        var steam = Path.Combine(dir, "client");
        var library = Path.Combine(dir, "second drive");
        var manifests = Path.Combine(library, "steamapps");
        Directory.CreateDirectory(Path.Combine(steam, "steamapps"));
        Directory.CreateDirectory(Path.Combine(manifests, "common", "Example"));
        File.WriteAllText(Path.Combine(steam, "steamapps", "libraryfolders.vdf"),
            "\"libraryfolders\"\n{\n\"1\"\n{\n\"path\" \"" + library.Replace("\\", "\\\\") + "\"\n}\n}");
        File.WriteAllText(Path.Combine(manifests, "appmanifest_100.acf"), Manifest("100", "Sample Game", 4));
        File.WriteAllText(Path.Combine(manifests, "appmanifest_101.acf"), Manifest("101", "Partial", 2));
        File.WriteAllText(Path.Combine(manifests, "appmanifest_102.acf"), Manifest("103", "Wrong ID", 4));
        File.WriteAllText(Path.Combine(manifests, "appmanifest_228980.acf"), Manifest("228980", "Runtime", 4));
        File.WriteAllText(Path.Combine(manifests, "appmanifest_104.acf"), "truncated");
        var discovered = Steam.Read(steam);
        Checks.Require(discovered.Count == 1 && discovered[0].File == "steam://rungameid/100" &&
            !Steam.IsLaunchUri("steam://rungameid/100/extra"), "only installed games with valid IDs");

        var clone = model.Copy();
        string renamed = Path.Combine(dir, "Custom title.url");
        File.WriteAllText(renamed, "[InternetShortcut]\nURL=steam://rungameid/100\n");
        var link = clone.AddFile(renamed, "Utilities");
        link.State = "Hidden";
        int before = clone.Apps.Count;
        Discovery.Merge(clone, discovered, false);
        Checks.Require(clone.Apps.Count == before && link.State == "Hidden" && link.Group == "Utilities",
            "Steam ID must respect existing names, hidden entries and custom locations");
        Discovery.Merge(model, discovered, false);
        Checks.Require(model.Apps.Last().Group == "Games" && model.Apps.Last().Exists &&
            Discovery.Merge(model, discovered, false) == 0, "Steam scans must be idempotent");
        var game = model.Apps.Last();
        game.Favorite = true;
        model.Save();
        Checks.Require(Catalog.Read().Apps.Last().Favorite, "favorites must survive restart");

        var groups = model.Apps.Select(a => a.Group).ToArray();
        model.SortGroup("Games");
        Checks.Require(groups.SequenceEqual(model.Apps.Select(a => a.Group)), "sorting changed another category");
        var matching = AppSearch.Match(model, model.Apps, "vsc");
        Checks.Require(matching.Count == 1 && matching[0].Name == "Visual Studio Code", "initials");
        Checks.Require(AppSearch.Match(model, model.Apps, "sample games").Single() == game, "category and name query");

        new Menu(model,-1).CheckSearch();
        Console.WriteLine("Passed secondary Steam library, invalid manifests, duplicate IDs, favorites, search and sorting.");
    }
}

partial class Menu
{
    public void CheckSearch()
    {
        pad.Width = Width;
        pad.Height = Height;
        Checks.Require(panel.Height > 454, "favorites strip not shown");
        OpenCategory(0);
        search.Text = "sample";
        Checks.Require(Searching && shown == -1 && found.Count == 1 && resultRows.Count == 1, "search replaces category");
        Checks.Draw(this, "Search");
        search.Text = "not-a-match";
        Checks.Require(resultRows.Count == 0, "empty query result");
        GoBack();
        Checks.Require(!Searching && !closed
            && browser.Children[0].Visibility == Visibility.Visible, "back to categories");
        search.Text = "games";
        SelectMatch(1, false);
        Checks.Require(highlight == 1 && found.Count > 1, "keyboard navigation");
        FavoriteChanged = item => { item.Favorite = !item.Favorite; return true; };
        ToggleFavorite(found[1]);
        Checks.Require(Searching && search.Text == "games", "favoriting lost the current query");
    }
}
