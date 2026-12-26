using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

partial class Menu
{
    sealed class Gesture
    {
        public Button Source;
        public Point Start;
        public Item App;
        public int Category;
        public bool Active, FromSearch, FromBar;
        public GridMove Move;
    }

    Gesture gesture;
    GridMove undoDrop;
    Catalog deferredScan;
    public Func<GridMove, GridMove.Result> CommitDrop;
    readonly List<Button> tabTargets = new List<Button>();
    ScrollViewer mainScroll, flyScroll;
    readonly Canvas dragLayer = new Canvas { IsHitTestVisible = false, ClipToBounds = true };
    readonly Border outline = new Border { CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(2) };
    readonly Border insertion = new Border { CornerRadius = new CornerRadius(2) };
    readonly Border badge = new Border
    {
        CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1),
        Background = Tint("#FB20232E"), Padding = new Thickness(10, 7, 12, 7)
    };
    TextBlock dragLabel;
    readonly DispatcherTimer edgeScroll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(85) };

    // The WPF button handles the ordinary click. Transfer capture only after crossing
    // the Windows drag threshold, so a click still launches the app exactly once.
    Button Draggable(Button source, Item app, int category = -1)
    {
        source.PreviewMouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
        {
            if (closed || launching || configure || gesture != null) return;
            Arm(source, app, category, e.GetPosition(pad));
        };
        return source;
    }

    void Arm(Button source, Item app, int category, Point position)
    {
        CancelOpen();
        gesture = new Gesture { Source = source, App = app, Category = category,
            Start = position, FromSearch = Searching, FromBar = pinButtons.Contains(source) };
    }

    bool PassedThreshold(Point p)
    {
        var start = gesture.Start;
        return Math.Abs(start.X - p.X) >= Math.Max(5, SystemParameters.MinimumHorizontalDragDistance) ||
            Math.Abs(start.Y - p.Y) >= Math.Max(5, SystemParameters.MinimumVerticalDragDistance);
    }

    void AttachDragging()
    {
        pad.Children.Add(dragLayer);
        dragLayer.Visibility = Visibility.Collapsed;
        dragLayer.Children.Add(outline);
        dragLayer.Children.Add(insertion);
        dragLayer.Children.Add(badge);
        PreviewMouseMove += delegate(object sender, MouseEventArgs e)
        {
            if (gesture == null) return;
            if (e.LeftButton != MouseButtonState.Pressed) { EndDrag(false); return; }
            var p = e.GetPosition(pad);
            if (!gesture.Active)
            {
                if (!PassedThreshold(p)) return;
                if (!Mouse.Capture(this, CaptureMode.Element)) { EndDrag(false); return; }
                StartDrag();
            }
            e.Handled = true;
            ShowTarget(p);
        };
        PreviewMouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
        {
            if (gesture == null) return;
            if (gesture.Active)
            {
                e.Handled = true;
                ShowTarget(e.GetPosition(pad));
                EndDrag(true);
            }
            else
            {
                gesture = null;
                // Let the normal button Click run before refreshing its visual tree.
                if (deferredScan != null) Dispatcher.BeginInvoke(new Action(FlushScan));
            }
        };
        LostMouseCapture += delegate(object sender, MouseEventArgs e)
        {
            if (gesture == null) return;
            if (gesture.Active && e.OriginalSource == this && !IsMouseCaptured) EndDrag(false);
            else if (!gesture.Active && e.OriginalSource == gesture.Source && Mouse.Captured != this)
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (gesture != null && !gesture.Active && Mouse.Captured != gesture.Source)
                        EndDrag(false);
                }));
        };
        Deactivated += delegate { EndDrag(false); };
        Closing += delegate { deferredScan = null; EndDrag(false); };
        edgeScroll.Tick += delegate
        {
            if (gesture == null || !gesture.Active) return;
            var point = Mouse.GetPosition(pad);
            if (ScrollPins(point) || (!gesture.FromBar && (ScrollEdge(mainScroll, point) || ScrollEdge(flyScroll, point))))
            {
                pad.UpdateLayout();
                ShowTarget(point);
            }
        };
    }

    void StartDrag()
    {
        Gesture g = gesture;
        g.Active = true;
        CancelOpen();
        leftAt = -1;
        g.Source.Opacity = 0.4;
        ToolTipService.SetIsEnabled(g.Source, false);
        if (g.FromSearch)
        {
            browser.Children[0].Visibility = Visibility.Visible;
            matches.Visibility = Visibility.Collapsed;
            pad.UpdateLayout();
        }
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        content.Children.Add(g.App == null ? GroupIcon(g.Category, 20) : Art.Picture(g.App.Icon, 20));
        dragLabel = Text("", 12, Brushes.White, true);
        dragLabel.Margin = new Thickness(9, 0, 0, 0);
        dragLabel.MaxWidth = 224;
        dragLabel.TextTrimming = TextTrimming.CharacterEllipsis;
        content.Children.Add(dragLabel);
        badge.Child = content;
        dragLayer.Visibility = Visibility.Visible;
        edgeScroll.Start();
    }

    // Work in the pad's coordinate space. Transforming the bounds accounts for
    // menu size, monitor scale, the flyout's variable height and scroll offsets.
    Rect BoundsOf(FrameworkElement element)
    {
        return element.TransformToAncestor(pad).TransformBounds(
            new Rect(0, 0, element.ActualWidth, element.ActualHeight));
    }

    bool ScrollEdge(ScrollViewer viewer, Point p)
    {
        if (viewer == null || viewer.ScrollableHeight <= 0) return false;
        Rect bounds = BoundsOf(viewer);
        if (!bounds.Contains(p)) return false;
        int direction = p.Y < bounds.Top + 18 ? -1 : p.Y > bounds.Bottom - 18 ? 1 : 0;
        if (direction == 0) return false;
        viewer.ScrollToVerticalOffset(viewer.VerticalOffset + direction * 26);
        return true;
    }

    static void Place(FrameworkElement element, double x, double y)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
    }

    void ShowTarget(Point p)
    {
        var g = gesture;
        g.Move = null;
        outline.Visibility = insertion.Visibility = Visibility.Collapsed;
        string label = g.App == null ? Names[g.Category] : g.App.Name;
        string color = "#96CFFF";
        Rect target = Rect.Empty;
        int direction = 0;
        bool favoriteTarget = TargetFavorites(p, ref target, ref direction, ref color, ref label);
        var destinations = Overview ? categories : tabTargets;
        if (!favoriteTarget && (!Overview || (mainScroll != null && BoundsOf(mainScroll).Contains(p))))
        {
            for (int i = 0; i < destinations.Count; i++)
            {
                var rect = BoundsOf(destinations[i]);
                if (!rect.Contains(p)) continue;
                string group = book.Groups[i].Id;
                if (g.App != null && g.App.Group != group)
                {
                    g.Move = GridMove.App(g.App, group);
                    label = "Move to " + Names[i];
                }
                else if (g.App == null && i != g.Category)
                {
                    g.Move = GridMove.Category(book.Groups[g.Category].Id, group);
                    label = Names[g.Category] + "  ·  Position " + (i + 1);
                    direction = i.CompareTo(g.Category);
                }
                if (g.Move != null)
                {
                    color = ColorsA[i];
                    target = rect;
                    if (Overview) target.Intersect(BoundsOf(mainScroll));
                }
                break;
            }
        }

        // Moving onto an app places the source in its slot, shifting its neighbors.
        int open = Overview ? shown : current;
        var viewer = Overview ? flyScroll : mainScroll;
        if (!favoriteTarget && g.Move == null && g.App != null && open >= 0 && viewer != null && BoundsOf(viewer).Contains(p))
        {
            var buttons = Overview ? shortcuts : tiles;
            for (int i = 0; i < buttons.Count; i++)
            {
                var rect = BoundsOf(buttons[i]);
                if (!rect.Contains(p)) continue;
                Item dest = Contents[open][i];
                if (dest == g.App) break;
                g.Move = GridMove.App(g.App, book.Groups[open].Id, dest.File);
                color = ColorsA[open];
                label = Names[open] + "  ·  Position " + (i + 1);
                int old = Contents[open].IndexOf(g.App);
                direction = old < 0 ? -1 : i.CompareTo(old);
                target = rect;
                target.Intersect(BoundsOf(viewer));
                break;
            }
        }
        if (!target.IsEmpty)
        {
            Place(outline, target.X, target.Y);
            outline.Width = target.Width;
            outline.Height = target.Height;
            outline.BorderBrush = Tint(color);
            outline.Background = Tint("#29" + color.Substring(1));
            outline.Visibility = Visibility.Visible;
            if (direction != 0)
            {
                insertion.Width = 4;
                insertion.Height = Math.Max(0, target.Height - 10);
                insertion.Background = Tint(color);
                Place(insertion, (direction < 0 ? target.Left : target.Right) - 2, target.Y + 5);
                insertion.Visibility = Visibility.Visible;
            }
        }
        Cursor = g.Move == null ? Cursors.No : Cursors.SizeAll;
        if (dragLabel.Text != label)
        {
            dragLabel.Text = label;
            // Measure the new caption before choosing which side of the cursor fits.
            badge.Child.InvalidateMeasure();
            badge.InvalidateMeasure();
        }
        badge.BorderBrush = Tint(color);
        badge.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double w = badge.DesiredSize.Width, h = badge.DesiredSize.Height;
        double x = p.X + 15 + w <= pad.ActualWidth ? p.X + 15 : p.X - w - 15;
        Place(badge, Math.Max(0, Math.Min(pad.ActualWidth - w, x)), Math.Max(0, Math.Min(p.Y - h - 10, pad.ActualHeight - h)));
    }

    void FlushScan()
    {
        if (deferredScan == null || gesture != null || appMenu != null || closed) return;
        var latest = deferredScan;
        deferredScan = null;
        if (latest.Revision > book.Revision) Rebind(latest);
    }

    void EndDrag(bool drop)
    {
        var g = gesture;
        if (g == null) return;
        gesture = null;
        edgeScroll.Stop();
        if (g.Active)
        {
            dragLayer.Visibility = Visibility.Collapsed;
            badge.Child = null;
            Cursor = null;
            g.Source.Opacity = 1;
            ToolTipService.SetIsEnabled(g.Source, true);
            if (g.FromSearch)
            {
                browser.Children[0].Visibility = Visibility.Collapsed;
                matches.Visibility = Visibility.Visible;
            }
        }
        if (IsMouseCaptured) ReleaseMouseCapture();
        else if (Mouse.Captured == g.Source) g.Source.ReleaseMouseCapture();
        leftAt = -1;
        if (drop && g.Active && g.Move != null && !closed) ApplyDrop(g.Move, false, g.FromSearch);
        FlushScan();
    }

    void ApplyDrop(GridMove move, bool undo, bool fromSearch = false)
    {
        if (move == null || CommitDrop == null) return;
        GridMove.Result result;
        try { result = CommitDrop(move); }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not save this change");
            return;
        }
        if (result == null) return;
        book = result.Model;
        undoDrop = undo ? null : result.Undo;
        if (move.ChangesFavorites)
        {
            if (fromSearch && search != null) search.Clear();
            RefreshFavorites(move);
            return;
        }
        int reveal = book.Groups.FindIndex(group => group.Id == move.RevealGroup);
        bool showApps = shown >= 0 || move.File != null;
        ReadApps();
        Display(Overview ? -1 : reveal);
        UpdateLayout();
        if (Overview)
        {
            if (IsActive) search.Focus();
            categories[reveal].BringIntoView();
            if (showApps) OpenCategory(reveal);
        }
        var buttons = Overview ? shortcuts : tiles;
        int moved = Contents[reveal].FindIndex(a => a.File == move.File);
        if (moved >= 0 && moved < buttons.Count)
        {
            UpdateLayout();
            buttons[moved].BringIntoView();
        }
    }

    Button UndoButton()
    {
        var b = Clicker("Undo last change (Ctrl+Z)", Symbol("\uE7A7", 15), 29, 30, () => ApplyDrop(undoDrop, true));
        b.Margin = new Thickness(0, 0, 5, 0);
        return b;
    }
}
