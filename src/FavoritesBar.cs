using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

partial class Menu
{
    const string Gold = "#FFD37D";
    readonly List<Button> pinButtons = new List<Button>();
    List<Item> pins = new List<Item>();
    Border pinBar;
    ScrollViewer pinScroll;
    Button sortPins;

    Border FavoritesBar()
    {
        pins = book.Favorites().Where(a => a.State == "Grid" && a.Exists).ToList();
        var bar = new DockPanel();
        var star = Symbol("\uE735", 15);
        star.Foreground = Tint(Gold);
        star.Margin = new Thickness(12, 0, 9, 0);
        star.ToolTip = "Favorites";
        bar.Children.Add(star);

        var caption = Text("A–Z", 12, Tint(book.FavoritesAZ ? Gold : "#D0D6E3"), true);
        sortPins = Clicker(book.FavoritesAZ ? "Restore manual order" : "Sort favorites alphabetically",
            caption, 39, 28, () => ApplyDrop(GridMove.ToggleAZ(), false));
        sortPins.Background = Tint(book.FavoritesAZ ? "#33FFD37D" : "#10FFFFFF");
        sortPins.Margin = new Thickness(4, 0, 6, 0);
        DockPanel.SetDock(sortPins, Dock.Right);
        bar.Children.Add(sortPins);

        var strip = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var app in pins)
        {
            var item = app;
            var button = AppButton(Clicker(item.Name, Art.Picture(item.Icon, 25), 40, 38,
                () => RunApp(item)), item, true);
            pinButtons.Add(button);
            strip.Children.Add(button);
        }
        if (pins.Count == 0)
        {
            var hint = Text("Drag apps here to add favorites", 12, Tint("#BDC4D3"));
            hint.Margin = new Thickness(4, 0, 0, 0);
            strip.Children.Add(hint);
        }
        var scroll = new ScrollViewer
        {
            Content = strip, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        pinScroll = scroll;
        scroll.PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
        {
            scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - Math.Sign(e.Delta) * 80);
            e.Handled = true;
        };
        if (pins.Count > 8)
        {
            var next = Clicker("More favorites", Symbol("\uE76C", 11), 22, 32,
                () => scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset + 280));
            var prev = Clicker("Previous favorites", Symbol("\uE76B", 11), 22, 32,
                () => scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - 280));
            DockPanel.SetDock(next, Dock.Right);
            bar.Children.Add(next);
            bar.Children.Add(prev);
        }
        bar.Children.Add(scroll);
        pinBar = new Border
        {
            Background = Tint("#30000000"), Margin = new Thickness(15, 0, 15, 7),
            BorderBrush = Tint("#0DFFFFFF"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9), Child = bar, Height = 40
        };
        AutomationProperties.SetName(pinBar, "Favorites");
        return pinBar;
    }

    bool ScrollPins(Point point)
    {
        if (pinScroll == null || gesture.App == null || pinScroll.ScrollableWidth <= 0 ||
            !BoundsOf(pinBar).Contains(point)) return false;
        Rect view = BoundsOf(pinScroll);
        int step = point.X < view.Left + 12 ? -1 : point.X > view.Right - 12 ? 1 : 0;
        if (step == 0) return false;
        double offset = Math.Max(0, Math.Min(pinScroll.ScrollableWidth, pinScroll.HorizontalOffset + step * 20));
        if (offset == pinScroll.HorizontalOffset) return false;
        pinScroll.ScrollToHorizontalOffset(offset);
        return true;
    }

    // Dragging out of the bar only affects the pin. The app keeps its category
    // and position even if the pointer happens to be over a category on release.
    bool TargetFavorites(Point point, ref Rect target, ref int direction, ref string color, ref string label)
    {
        var g = gesture;
        if (g.App == null || pinBar == null) return false;
        Rect bounds = BoundsOf(pinBar);
        if (!bounds.Contains(point))
        {
            if (!g.FromBar) return false;
            color = "#FFA6A1";
            target = bounds;
            label = "Remove from favorites";
            g.Move = GridMove.Unpin(g.App);
            return true;
        }

        color = Gold;
        target = bounds;
        if (pins.Count == 0 || (!g.App.Favorite && book.FavoritesAZ))
        {
            label = book.FavoritesAZ ? "Add to favorites  ·  A–Z" : "Add to favorites";
            g.Move = GridMove.Pin(g.App);
            return true;
        }

        int old = pins.IndexOf(g.App);
        int index = pins.Count - 1;
        bool after = true;
        var viewport = BoundsOf(pinScroll);
        // The arrows scroll the strip. A drop over them must still target a visible icon.
        double x = Math.Max(viewport.Left + 1, Math.Min(viewport.Right - 1, point.X));
        for (int i = 0; i < pinButtons.Count; i++)
        {
            Rect cell = BoundsOf(pinButtons[i]);
            if (x >= cell.Right) continue;
            index = i;
            // Pinned icons move into the hovered slot. New pins can be placed
            // on either side of the target icon using its left or right half.
            after = old >= 0 ? old < i : x >= cell.Left + cell.Width / 2;
            break;
        }
        if (old == index)
        {
            label = "Already here";
            return true;
        }
        int slot = index + (after ? 1 : 0);
        if (old >= 0 && old < slot) slot--;
        label = (old < 0 ? "Add favorite" : "Move favorite") + "  ·  Position " + (slot + 1);
        g.Move = GridMove.Pin(g.App, pins[index], after);
        target = BoundsOf(pinButtons[index]);
        target.Intersect(viewport);
        direction = after ? 1 : -1;
        return true;
    }

    void RefreshFavorites(GridMove move)
    {
        double oldOffset = pinScroll == null ? 0 : pinScroll.HorizontalOffset;
        double oldApps = flyScroll == null ? 0 : flyScroll.VerticalOffset;
        double oldGrid = mainScroll == null ? 0 : mainScroll.VerticalOffset;
        RefreshGrid();
        UpdateLayout();
        if (mainScroll != null) mainScroll.ScrollToVerticalOffset(oldGrid);
        if (flyScroll != null) flyScroll.ScrollToVerticalOffset(oldApps);
        if (pinScroll == null || Searching) return;
        int index = pins.FindIndex(app => app.File == move.File);
        if (index >= 0)
        {
            double left = index * 40;
            double offset = Math.Max(left + 40 - pinScroll.ViewportWidth, Math.Min(oldOffset, left));
            pinScroll.ScrollToHorizontalOffset(offset);
        }
        else if (move.RemovesFavorite) pinScroll.ScrollToHorizontalOffset(oldOffset);
        if (IsActive) search.Focus();
    }
}
