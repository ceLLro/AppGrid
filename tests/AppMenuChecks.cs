using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

static class AppMenuChecks
{
    public static void Run(string dir)
    {
        Catalog.Root = Path.Combine(dir, "context-fixture");
        var model = Catalog.Seed();
        foreach (var name in new[] { "One.lnk", "Two.lnk", "Web.url" })
        {
            string path = Path.Combine(dir, name);
            File.WriteAllBytes(path, new byte[0]);
            model.AddFile(path, "Programs");
        }
        model.Apps[1].Manual = false;
        model.AddCategory("Art_&_Design");
        model.Save();
        new Menu(model, -1).CheckAppMenu();
        new Menu(Catalog.Read(), 3).CheckDirectMenu();
        Console.WriteLine("Passed app menu commands, favorite and category order, hide, undo and editor selection.");
    }
}

partial class Menu
{
    static MenuItem FindCommand(ItemsControl parent, string label)
    {
        return parent.Items.OfType<MenuItem>().Single(i => AutomationProperties.GetName(i) == label);
    }

    static void InvokeCommand(ItemsControl parent, string label)
    {
        var command = FindCommand(parent, label);
        Checks.Require(command.IsEnabled, label + " is disabled");
        command.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
    }

    public void CheckAppMenu()
    {
        CommitDrop = move => move.Commit(book);
        OpenCategory(3);
        LayoutDrag();
        var second = (Item)shortcuts[1].Tag;
        var menu = CreateAppMenu(second);
        menu.ApplyTemplate();
        var open = FindCommand(menu, "Open");
        open.ApplyTemplate();
        Checks.Require(menu.Template.FindName("Heading", menu) != null &&
            open.Template.FindName("Row", open) != null, "app menu templates");
        Checks.Require(book.Revision == Catalog.Read().Revision && pins.Count == 0, "opening is read-only");
        Checks.Require(FindCommand(menu, "Run as administrator").IsEnabled, "shortcut actions");
        var web = CreateAppMenu(book.Apps[2]);
        Checks.Require(!web.Items.OfType<MenuItem>().Any(i => AutomationProperties.GetName(i) == "Run as administrator"),
            "URL must not offer elevation");
        var destinations = FindCommand(menu, "Move to category");
        Checks.Require(!FindCommand(destinations, "Programs").IsEnabled &&
            FindCommand(destinations, "Art_&_Design").IsEnabled, "current and custom categories");
        InvokeCommand(menu, "Add to favorites");
        AssertPins("Two");

        search.Text = "One";
        InvokeCommand(CreateAppMenu((Item)resultRows[0].Tag), "Add to favorites");
        Checks.Require(search.Text == "One", "keep query on favorite command");
        search.Clear();
        AssertPins("Two,One");
        menu = CreateAppMenu((Item)pinButtons[0].Tag);
        var arrange = FindCommand(menu, "Arrange");
        Checks.Require(!FindCommand(arrange, "Move left in favorites").IsEnabled, "first favorite");
        InvokeCommand(arrange, "Move right in favorites");
        AssertPins("One,Two");
        InvokeCommand(CreateAppMenu((Item)pinButtons[0].Tag), "Remove from favorites");
        AssertPins("Two");
        InvokeCommand(CreateAppMenu(pins[0]), "Hide from grid");
        Checks.Require(pins.Count == 0 && Catalog.Read().Apps[1].State == "Hidden" &&
            File.Exists(second.File), "hide must preserve shortcut");
        ApplyDrop(undoDrop, true);
        AssertPins("Two");
        Checks.Require(!book.Apps[1].Manual, "undo hide must restore discovery state");
        InvokeCommand(FindCommand(CreateAppMenu(pins[0]), "Arrange"), "Earlier in category");
        Checks.Require(book.Apps[0].Name == "Two", "change order in category");
        InvokeCommand(FindCommand(CreateAppMenu(pins[0]), "Arrange"), "Sort category A–Z");
        Checks.Require(book.Apps[0].Name == "One" && pins.Single().Name == "Two", "sort only category");
        var extra = book.Copy();
        extra.Apps.Insert(1, new Item { Name = "New", Group = "Programs", File = "new.lnk" });
        Checks.Require(undoDrop.Apply(extra) != null && extra.Apps[0].Name == "Two" && extra.Apps[1].Name == "New",
            "undo sort must preserve new entries");
        ApplyDrop(undoDrop, true);
        Checks.Require(book.Apps[0].Name == "Two", "undo sort order");
        InvokeCommand(FindCommand(CreateAppMenu(pins[0]), "Arrange"), "Later in category");
        InvokeCommand(FindCommand(CreateAppMenu(pins[0]), "Move to category"), "Art_&_Design");
        Checks.Require(shown == book.Groups.Count - 1 && shortcuts.Count == 1 &&
            pins.Single().Group == book.Groups.Last().Id, "move favorite to custom category");
        ApplyDrop(undoDrop, true);
        Checks.Require(book.Apps[1].Group == "Programs", "undo category move");
        Edit = (group, file) =>
        {
            Checks.Require(file == second.File && group == "Programs", "target of edit command");
            new Options(book.Copy(), group, file).CheckSelection(file);
        };
        InvokeCommand(CreateAppMenu(pins[0]), "Rename or edit app…");
        Checks.Require(configure, "edit command opens options");
    }

    public void CheckDirectMenu()
    {
        CommitDrop = move => move.Commit(book);
        LayoutDrag();
        InvokeCommand(CreateAppMenu((Item)tiles[1].Tag), "Remove from favorites");
        Checks.Require(current == 3 && !Catalog.Read().Apps[1].Favorite, "direct category context command");
    }
}

partial class Options
{
    public void CheckSelection(string file)
    {
        Checks.Require(tab == 1 && selection.File == file && displayName.Text == selection.Name,
            "open editor on the selected app");
    }
}
