using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

static class DragChecks
{
    static Item Add(Catalog catalog, string dir, string label, string group)
    {
        string path = Path.Combine(dir, label + ".lnk");
        File.WriteAllBytes(path, new byte[0]);
        return catalog.AddFile(path, group);
    }

    public static void Run(string dir)
    {
        Catalog.Root = Path.Combine(dir, "drag-fixture");
        var data = Catalog.Seed();
        var moved = Add(data, dir, "Sample 1", "Programs");
        moved.Favorite = true;
        moved.Manual = false;
        Add(data, dir, "Sample 2", "Programs");
        Add(data, dir, "Sample 3", "Programs");
        Add(data, dir, "Existing tool", "Utilities");
        string[] initial = data.Groups.Select(g => g.Id).ToArray();
        data.Save();

        // Simulate a scan that commits after mouse down and before mouse up.
        var scanned = data.Copy();
        Add(scanned, dir, "Newly discovered", "Media");
        scanned.Save();
        var appMove = GridMove.App(moved, "Utilities");
        var result = appMove.Commit(data);
        var disk = Catalog.Read();
        var item = disk.Apps.Single(a => a.File == moved.File);
        Checks.Require(item.Group == "Utilities" && item.Manual && item.Favorite &&
            disk.Apps.Count == 5 && disk.Apps.Last(a => a.Group == "Utilities") == item,
            "move should append, keep favorite and retain scanned apps");
        Checks.Require(moved.Group == "Programs" && appMove.Apply(disk) == null, "stale move");
        Checks.Require(GridMove.App(item, "Utilities").Apply(disk) == null &&
            GridMove.App(item, "unknown").Apply(disk) == null, "invalid target");
        disk = result.Undo.Commit(disk).Model;
        Checks.Require(disk.Apps[0].File == moved.File && !disk.Apps[0].Manual, "undo app placement");
        var shifted = GridMove.Category("Games", "Utilities").Commit(disk);
        disk = Catalog.Read();
        Checks.Require(disk.Groups[6].Id == "Games" && disk.Groups[1].Id == initial[2] &&
            disk.Groups.Count == initial.Length, "insert rather than swap");
        disk = shifted.Undo.Commit(disk).Model;
        Checks.Require(disk.Groups.Select(g => g.Id).SequenceEqual(initial), "undo category reorder");
        var direct = new Menu(disk, 3);
        direct.CheckDirectDrag();
        var menu = new Menu(Catalog.Read(), -1);
        menu.CheckDragging();
        var many = Catalog.Read();
        many.Scale = 85;
        for (int i = 0; i < 12; i++) many.AddCategory("Extra " + i);
        new Menu(many, -1).CheckScrolling();
        Console.WriteLine("Passed app moves, category order, app order, undo, search drag, cancellation and scan collisions.");
    }
}

partial class Menu
{
    void LayoutDrag()
    {
        pad.Width = Width;
        pad.Height = Height;
        pad.Measure(new Size(Width, Height));
        pad.Arrange(new Rect(0, 0, Width, Height));
        pad.UpdateLayout();
    }

    Point Center(FrameworkElement el)
    {
        Rect rect = BoundsOf(el);
        return new Point(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2);
    }

    void TestDrag(Button source, Item app, int category = -1)
    {
        Point p = Center(source);
        Arm(source, app, category, p);
        Checks.Require(!PassedThreshold(new Point(p.X + 1, p.Y + 1)), "click tolerance");
        Checks.Require(PassedThreshold(new Point(p.X + 32, p.Y)), "drag threshold");
        StartDrag();
        LayoutDrag();
    }

    public void CheckDirectDrag()
    {
        LayoutDrag();
        TestDrag(tiles[0], Contents[current][0]);
        ShowTarget(Center(tabTargets[6]));
        Checks.Require(gesture.Move != null && gesture.Move.Destination == "Utilities", "direct tab target");
        EndDrag(false);
    }

    public void CheckScrolling()
    {
        LayoutDrag();
        TestDrag(categories[0], null, 0);
        Rect bounds = BoundsOf(mainScroll);
        Point lowerEdge = new Point(bounds.Left + 42, bounds.Bottom - 4);
        for (int i = 0; i < 15; i++)
        {
            ScrollEdge(mainScroll, lowerEdge);
            LayoutDrag();
        }
        Checks.Require(mainScroll.VerticalOffset > 0, "drag near bottom scrolls more categories into view");
        ShowTarget(Center(categories.Last()));
        Checks.Require(gesture.Move != null && gesture.Move.Destination == book.Groups.Last().Id,
            "scaled, scrolled target detection");
        var scan = book.Copy();
        scan.Revision++;
        Rebind(scan);
        Checks.Require(book != scan && gesture.Active, "scanner must wait for an active gesture");
        EndDrag(false);
        Checks.Require(book == scan, "deferred scan applied after cancellation");
    }

    public void CheckDragging()
    {
        CommitDrop = move => move.Commit(book);
        OpenCategory(3);
        LayoutDrag();
        int before = book.Revision;
        TestDrag(shortcuts[0], Contents[3][0]);
        QueueOpen(7, new System.Drawing.Point());
        Checks.Require(pending == -1 && shown == 3, "hover must pause");
        ShowTarget(new Point(-32, -40));
        EndDrag(true);
        Checks.Require(book.Revision == before && gesture == null && shown == 3, "outside drop");
        TestDrag(shortcuts[0], Contents[3][0]);
        ShowTarget(Center(categories[6]));
        Checks.Require(gesture.Move.Destination == "Utilities", "app target");
        Checks.Draw(this, "DragApp");
        EndDrag(true);
        LayoutDrag();
        Checks.Require(shown == 6 && Contents[6].Last().Name == "Sample 1" &&
            Contents[3].Count == 2 && undoDrop != null, "app move in grid");
        ApplyDrop(undoDrop, true);
        LayoutDrag();
        Checks.Require(shown == 3 && Contents[3][0].Name == "Sample 1", "undo from menu");
        TestDrag(shortcuts[0], Contents[3][0]);
        ShowTarget(Center(shortcuts[2]));
        EndDrag(true);
        LayoutDrag();
        Checks.Require(Contents[3][2].Name == "Sample 1", "reorder app within open category");
        ApplyDrop(undoDrop, true);
        LayoutDrag();
        TestDrag(categories[5], null, 5);
        ShowTarget(Center(categories[0]));
        Checks.Draw(this, "DragCategory");
        EndDrag(true);
        LayoutDrag();
        Checks.Require(Names[0] == "Dev Tools" && Names[1] == "Launchers" &&
            Catalog.Read().Groups[0].Id == "Dev Tools", "drag category earlier");
        ApplyDrop(undoDrop, true);
        LayoutDrag();
        search.Text = "sample 2";
        LayoutDrag();
        TestDrag(resultRows[0], found[0]);
        ShowTarget(Center(categories[4]));
        EndDrag(false);
        Checks.Require(Searching && matches.Visibility == Visibility.Visible, "restore search after cancellation");
        LayoutDrag();
        TestDrag(resultRows[0], found[0]);
        ShowTarget(Center(categories[4]));
        EndDrag(true);
        Checks.Require(!Searching && shown == 4 && Contents[4].Last().Name == "Sample 2", "drop search result");
    }
}
