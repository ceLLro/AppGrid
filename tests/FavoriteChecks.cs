using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

static class FavoriteChecks
{
    public static void Run(string dir)
    {
        Catalog.Root = Path.Combine(dir, "favorites-fixture");
        var model = Catalog.Seed();
        foreach (var name in new[] { "Zulu", "Alpha", "Delta", "Beta" })
        {
            string path = Path.Combine(dir, name + ".lnk");
            File.WriteAllBytes(path, new byte[0]);
            model.AddFile(path, "Programs");
        }
        model.Save();
        var menu = new Menu(model, -1);
        menu.CheckFavorites();
        var disk = Catalog.Read();
        Checks.Require(disk.Apps.All(a => a.Group == "Programs") &&
            disk.Apps.Select(a => a.Name).SequenceEqual(model.Apps.Select(a => a.Name)),
            "Favorite operations must not move category shortcuts");
        var order = disk.Favorites().Select(a => a.File).ToList();
        disk.SortGroup("Programs");
        disk.Groups.Reverse();
        Checks.Require(disk.Favorites().Select(a => a.File).SequenceEqual(order), "order independent of category sorting");

        // Legacy layouts only have the Favorite boolean.
        var old = model.Copy();
        old.Apps[0].Favorite = old.Apps[1].Favorite = true;
        old.Save();
        var migrated = Catalog.Read();
        Checks.Require(migrated.Favorites().First().Name == "Zulu" &&
            migrated.Apps[1].FavoriteOrder == 1, "preserve pre-1.3 order");

        for (int i = 0; i < 13; i++)
        {
            string path = Path.Combine(dir, "Other " + i + ".lnk");
            File.WriteAllBytes(path, new byte[0]);
            var item = migrated.AddFile(path, "Utilities");
            GridMove.Pin(item).Apply(migrated);
        }
        migrated.Scale = 85;
        new Menu(migrated, -1).CheckPinScroll();
        Console.WriteLine("Passed pinning, manual and A-Z order, drag-out, undo, legacy layouts and favorites overflow.");
    }
}

partial class Menu
{
    void AssertPins(string expected)
    {
        LayoutDrag();
        string onScreen = string.Join(",", pins.Select(a => a.Name));
        string onDisk = string.Join(",", Catalog.Read().Favorites().Select(a => a.Name));
        Checks.Require(onScreen == expected && onDisk == expected,
            "Expected " + expected + ", got " + onScreen + " and saved " + onDisk);
    }

    void DragPin(int source, FrameworkElement destination, bool cancel = false)
    {
        TestDrag(pinButtons[source], pins[source]);
        ShowTarget(Center(destination));
        EndDrag(!cancel);
    }

    public void CheckFavorites()
    {
        CommitDrop = move => move.Commit(book);
        OpenCategory(3);
        LayoutDrag();
        Checks.Require(pinBar.ActualHeight > 0 && pins.Count == 0, "bar available before first pin");
        TestDrag(shortcuts[0], Contents[3][0]);
        ShowTarget(Center(pinBar));
        Checks.Require(gesture.Move != null && gesture.Move.ChangesFavorites, "first pin drop target");
        EndDrag(true);
        AssertPins("Zulu");

        search.Text = "alpha";
        LayoutDrag();
        TestDrag(resultRows[0], found[0]);
        ShowTarget(Center(pinBar));
        EndDrag(true);
        AssertPins("Zulu,Alpha");
        Checks.Require(!Searching, "show the pins after a search drag");
        OpenCategory(3);
        LayoutDrag();
        TestDrag(shortcuts[2], Contents[3][2]);
        var end = Center(pinButtons[0]);
        ShowTarget(new Point(end.X + 8, end.Y));
        EndDrag(true);
        AssertPins("Zulu,Delta,Alpha");
        DragPin(0, pinButtons[2]);
        AssertPins("Delta,Alpha,Zulu");
        DragPin(2, pinButtons[0]);
        AssertPins("Zulu,Delta,Alpha");
        DragPin(0, categories[1], true);
        AssertPins("Zulu,Delta,Alpha");
        DragPin(0, categories[1]);
        AssertPins("Delta,Alpha");
        Checks.Require(book.Apps[0].Group == "Programs" && !book.Apps[0].Favorite, "unpin over category");
        ApplyDrop(undoDrop, true);
        AssertPins("Zulu,Delta,Alpha");

        sortPins.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        AssertPins("Alpha,Delta,Zulu");
        Checks.Require(Catalog.Read().FavoritesAZ, "alphabetical preference saved");
        ToggleFavorite(Contents[3][3]);
        AssertPins("Alpha,Beta,Delta,Zulu");
        sortPins.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        AssertPins("Zulu,Delta,Alpha,Beta");
        sortPins.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        LayoutDrag();
        DragPin(3, pinButtons[0]);
        AssertPins("Zulu,Alpha,Beta,Delta");
        Checks.Require(!book.FavoritesAZ, "manual reorder leaves A-Z mode");
        ApplyDrop(undoDrop, true);
        AssertPins("Alpha,Beta,Delta,Zulu");
        Checks.Require(book.FavoritesAZ, "undo restores A-Z mode");
        TestDrag(pinButtons[0], pins[0]);
        ShowTarget(new Point(-40, -40));
        EndDrag(true);
        AssertPins("Beta,Delta,Zulu");
    }

    public void CheckPinScroll()
    {
        LayoutDrag();
        TestDrag(pinButtons[0], pins[0]);
        var bounds = BoundsOf(pinScroll);
        var edge = new Point(bounds.Right - 2, bounds.Top + 8);
        for (int i = 0; i < 20; i++)
        {
            ScrollPins(edge);
            LayoutDrag();
        }
        Checks.Require(pinScroll.HorizontalOffset > 0, "scroll long favorites while dragging");
        ShowTarget(Center(pinButtons.Last()));
        Checks.Require(gesture.Move != null && gesture.Move.TargetFile == pins.Last().File, "drop on last favorite");
        EndDrag(false);
    }
}
