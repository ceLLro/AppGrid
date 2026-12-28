using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;

class Checks
{
    public static void Require(bool ok, string msg)
    {
        if (!ok)
            throw new Exception(msg);
    }

    public static void Draw(FrameworkElement el, string name)
    {
        var size = new Size(el.Width, el.Height);
        el = (FrameworkElement)((Window)el).Content;
        el.Measure(size);
        el.Arrange(new Rect(size));
        el.UpdateLayout();
        var bmp = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
            dc.DrawRectangle(new VisualBrush(el) { AutoLayoutContent = false, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(size) }, null, new Rect(size));
        bmp.Render(visual);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using (var f = File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name + ".png")))
            png.Save(f);
    }

    static Item Entry(string file)
    {
        return new Item
        {
            Name = Path.GetFileNameWithoutExtension(file),
            Original = Path.GetFileNameWithoutExtension(file),
            File = file,
            Source = "Start"
        };
    }

    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            var app = new Application
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown
            };
            var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "check-" + Guid.NewGuid().ToString("N"));
            Catalog.Root = dir;
            Directory.CreateDirectory(dir);
            var m = Catalog.Read();
            Require(m.Groups.Count == 8 && m.Apps.Count == 0, "fresh library");
            var list = new[]
            {
                "Steam",
                "OBS Studio",
                "PowerToys",
                "Visual Studio Code",
                "VRChat",
                "Example Browser",
                "Task Manager",
                "Minecraft"
            }.Select(name =>
            {
                string f = Path.Combine(dir, name + ".lnk");
                File.WriteAllBytes(f, new byte[0]);
                return Entry(f);
            }).ToList();
            Discovery.Merge(m, list, true);
            Require(m.Groups.All(g => m.Count(g) == 1), "classification");
            var custom = m.AddCategory("Design");
            custom.Keywords = "canvas, drawing";
            var candidate = Entry(Path.Combine(dir, "Canvas Studio.lnk"));
            File.WriteAllBytes(candidate.File, new byte[0]);
            Discovery.Merge(m, new[] { candidate }, true);
            Require(candidate.Group == custom.Id, "new app via custom rule");
            candidate.Group = "Utilities";
            candidate.Manual = true;
            candidate.Name = "Sketch";
            var hidden = list.First();
            hidden.State = "Hidden";
            Discovery.Merge(m, new[] { Entry(candidate.File), Entry(hidden.File) }, true);
            Require(m.Apps.Count == 9 && candidate.Group == "Utilities" && hidden.State == "Hidden", "preserve hidden and manual assignments");
            m.AddFile(candidate.File, custom.Id);
            Require(candidate.Group == custom.Id, "assign chosen category");
            m.Groups.Remove(custom);
            m.Groups.Insert(0, custom);
            m.OpenDelay = 390;
            m.CloseDelay = 475;
            m.Counts = true;
            m.Save();
            var copy = Catalog.Read();
            Require(copy.Groups[0].Name == "Design" && copy.OpenDelay == 390 && copy.CloseDelay == 475 && copy.Apps.Count == 9, "persist layout");
            copy.Save();
            Require(File.Exists(Catalog.SettingsFile + ".bak") && !m.Save(true), "backup and stale scanner protection");
            var editor = new Options(copy.Copy());
            editor.Exercise();
            var menu = new Menu(copy, -1);
            menu.Exercise();
            QualityChecks.Run(copy.Copy(), dir);
            copy.DeleteCategory(copy.Groups[0]);
            Require(copy.Apps.Last().Group == "Programs" && copy.Groups.Count == 8, "safe removal");
            var seeded = Catalog.Seed();
            seeded.Apps.Add(new Item { File = list[0].File, Original = "Steam", Name = "Steam", Group = "Launchers" });
            Discovery.Merge(seeded, new[] { Entry(list[1].File) }, false);
            Require(seeded.Apps.Last().State == "Available", "existing setup protected");
            Console.WriteLine("Passed discovery, sorting, overrides, categories, persistence, editor and popup layout.");
            Require(Gaming.IsGame("example", "", "UnityWndClass"), "recognize Unity");
            Require(Gaming.IsGame("generic", @"C:\Games\title.exe", ""), "recognize game folder");
            Require(!Gaming.IsGame("notepad", @"C:\Windows\notepad.exe", ""), "allow ordinary app");
            Console.WriteLine("Passed game classifier checks.");
            ShortcutChecks.Run();
            DragChecks.Run(dir);
            FavoriteChecks.Run(dir);
            AppMenuChecks.Run(dir);
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return 1;
        }
    }
}

partial class Menu
{
    public void Exercise()
    {
        Checks.Require(tiles.Count == book.Groups.Count, "tiles");
        pad.Width = Width;
        pad.Height = Height;
        Checks.Draw(this, "Home");
        var pos = panel.TranslatePoint(new Point(), pad);
        for (int i = 0; i < book.Groups.Count; i++)
        {
            OpenCategory(i);
            pad.Measure(new Size(Width, Height));
            pad.Arrange(new Rect(0, 0, Width, Height));
            pad.UpdateLayout();
            Checks.Require(shown == i && shortcuts.Count == book.Count(book.Groups[i]), "bad flyout");
            Checks.Require(Math.Abs(panel.TranslatePoint(new Point(), pad).Y - pos.Y) < 2 && panel.ActualHeight > 200 && fly.ActualHeight > 0, "menu moved, y=" + pos.Y + " now " + panel.TranslatePoint(new Point(), pad).Y + " panel " + panel.ActualHeight + " fly " + fly.ActualHeight);
            if (i == 0)
                Checks.Draw(this, "Flyout");
            GoBack();
            Checks.Require(shown == -1, "Back failed");
        }

        QueueOpen(0, new System.Drawing.Point(1, 1));
        Checks.Require(pending == 0 && dwell.Interval.TotalMilliseconds == book.OpenDelay, "hover setting");
        CancelOpen();
        book.Hover = false;
        QueueOpen(0, new System.Drawing.Point(1, 1));
        Checks.Require(pending == -1, "hover disabled");
        TrackPointer(new Point(14, 15), 50);
        TrackPointer(new Point(-30, -30), 300);
        TrackPointer(new Point(8, 4), 310);
        Checks.Require(!closed && leftAt < 0, "pointer grace");
    }
}

partial class Options
{
    public void Exercise()
    {
        for (int i = 0; i < 3; i++)
        {
            Page(i);
            Checks.Draw(this, "Options" + i);
        }

        Page(1);
        search = "example";
        ShowApps();
        search = "";
        filter = "@hidden";
        ShowApps();
        Page(2);
        var first = Model.Groups[0];
        MoveGroup(first, 1);
        Checks.Require(Model.Groups[1] == first, "reorder");
        MoveGroup(first, -1);
        Page(0);
    }
}
