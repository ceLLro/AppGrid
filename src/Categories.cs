using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using Forms = System.Windows.Forms;

partial class Menu
{
    readonly StackPanel surfaces = new StackPanel
    {
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Bottom,
        Margin = new Thickness(0, 0, 0, 16)
    };
    readonly Border fly = new Border
    {
        Width = 448,
        Margin = new Thickness(0, 0, 0, 9),
        Visibility = Visibility.Collapsed,
        CornerRadius = new CornerRadius(14),
        BorderThickness = new Thickness(1)
    };
    readonly List<Button> categories = new List<Button>();
    readonly List<Button> shortcuts = new List<Button>();
    readonly DispatcherTimer dwell = new DispatcherTimer(DispatcherPriority.Input);
    readonly DispatcherTimer departure = new DispatcherTimer(DispatcherPriority.Background);
    readonly Stopwatch age = Stopwatch.StartNew();
    int shown = -1, pending = -1;
    bool entered, configure;
    long leftAt = -1;
    System.Drawing.Point candidateAt;
    double factor = 1;
    bool Overview
    {
        get
        {
            return current < 0;
        }
    }

    void MonitorPanels()
    {
        dwell.Tick += delegate
        {
            dwell.Stop();
            int idx = pending;
            pending = -1;
            if (closed || !Overview || idx < 0 || idx >= categories.Count || !categories[idx].IsMouseOver)
                return;
            OpenCategory(idx);
        };
        departure.Interval = TimeSpan.FromMilliseconds(50);
        departure.Tick += delegate
        {
            if (gesture != null || appMenu != null || closed || launching || configure || !IsVisible || !Overview || !book.Dismiss)
                return;
            var screen = Forms.Cursor.Position;
            TrackPointer(surfaces.PointFromScreen(new Point(screen.X, screen.Y)), age.ElapsedMilliseconds);
        };
        Loaded += delegate
        {
            if (Overview && book.Dismiss)
                departure.Start();
        };
        Closing += delegate
        {
            dwell.Stop();
            departure.Stop();
        };
        PreviewMouseDown += delegate (object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.XButton1)
                e.Handled = true;
        };
        PreviewMouseUp += delegate (object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.XButton1)
            {
                e.Handled = true;
                GoBack();
            }
        };
        CommandBindings.Add(new CommandBinding(NavigationCommands.BrowseBack, delegate (object sender, ExecutedRoutedEventArgs e)
        {
            e.Handled = true;
            GoBack();
        }));
    }

    void TrackPointer(Point point, long now)
    {
        bool inside = point.X >= -3 && point.X <= surfaces.ActualWidth + 3 && point.Y >= -3 && point.Y <= surfaces.ActualHeight + 3;
        if (inside)
        {
            entered = true;
            leftAt = -1;
        }
        else if (entered)
        {
            if (leftAt < 0)
                leftAt = now;
            if (now - leftAt >= book.CloseDelay)
                Dismiss();
        }
    }

    void Dismiss()
    {
        if (!closed)
            Close();
    }

    void GoBack()
    {
        if (appMenu != null) { appMenu.IsOpen = false; return; }
        if (gesture != null) { EndDrag(false); return; }
        if (closed)
            return;
        if (!Overview)
        {
            Display(-1);
            return;
        }

        if (Searching) { search.Clear(); return; }
        if (shown >= 0)
        {
            int prev = shown;
            CollapseCategory();
            if (categories.Count > prev)
                categories[prev].Focus();
            return;
        }

        Dismiss();
    }

    void CancelOpen()
    {
        dwell.Stop();
        pending = -1;
    }

    void QueueOpen(int i, System.Drawing.Point where)
    {
        if (gesture != null || appMenu != null || !book.Hover || !Overview || Searching || i == shown || closed)
            return;
        if (pending == i && Math.Abs(candidateAt.X - where.X) <= 5 && Math.Abs(candidateAt.Y - where.Y) <= 5)
            return;
        CancelOpen();
        pending = i;
        candidateAt = where;
        // The extra pause lets the pointer cross the first row on its way up from the second.
        dwell.Interval = TimeSpan.FromMilliseconds(book.OpenDelay + (shown / 4 > i / 4 ? 120 : 0));
        dwell.Start();
    }

    Button AttachHover(int i, Button button)
    {
        button.ToolTip = null;
        Draggable(button, null, i);
        button.PreviewMouseRightButtonUp += delegate(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (gesture == null) Options(book.Groups[i].Id);
        };
        button.MouseEnter += delegate
        {
            QueueOpen(i, Forms.Cursor.Position);
        };
        button.MouseMove += delegate
        {
            if (pending == i)
                QueueOpen(i, Forms.Cursor.Position);
        };
        button.MouseLeave += delegate
        {
            if (pending == i)
                CancelOpen();
        };
        return button;
    }

    void CollapseCategory()
    {
        CancelOpen();
        if (shown >= 0 && shown < categories.Count)
            categories[shown].Background = Brushes.Transparent;
        shown = -1;
        flyScroll = null;
        shortcuts.Clear();
        fly.Child = null;
        fly.Visibility = Visibility.Collapsed;
        entered = false;
        leftAt = -1;
    }

    void OpenCategory(int k)
    {
        if (!Overview || closed || k < 0 || k >= categories.Count)
            return;
        CancelOpen();
        if (k == shown)
            return;
        if (shown >= 0)
            categories[shown].Background = Brushes.Transparent;
        shortcuts.Clear();
        shown = k;
        categories[k].Background = Tint("#31" + ColorsA[k].Substring(1));
        var contents = new StackPanel();
        var header = new DockPanel
        {
            Height = 54,
            LastChildFill = true,
            Margin = new Thickness(22, 0, 12, 0)
        };
        var hide = Clicker("Back to categories", Symbol("\uE70D", 14), 32, 32, CollapseCategory);
        DockPanel.SetDock(hide, Dock.Right);
        header.Children.Add(hide);
        var plus = Clicker("Add or organize apps", Symbol("\uE710", 14), 32, 32, () => Options(book.Groups[k].Id));
        DockPanel.SetDock(plus, Dock.Right);
        header.Children.Add(plus);
        var mark = GroupIcon(k, 21);
        mark.Margin = new Thickness(0, 1, 10, 0);
        header.Children.Add(mark);
        var title = Text(Names[k], 16, Brushes.White, true);
        title.HorizontalAlignment = HorizontalAlignment.Left;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        header.Children.Add(title);
        contents.Children.Add(header);
        var rows = Math.Max(1, (Contents[k].Count + 3) / 4);
        var grid = new UniformGrid
        {
            Columns = 4,
            Rows = rows,
            Width = 416,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        foreach (var entry in Contents[k])
        {
            var tile = AppTile(entry);
            shortcuts.Add(tile);
            grid.Children.Add(tile);
        }

        var sc = new ScrollViewer
        {
            Focusable = false,
            Content = grid,
            Height = Math.Min(rows, 4) * 84,
            Margin = new Thickness(0, 0, 0, 10),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        flyScroll = sc;
        if (shortcuts.Count == 0)
        {
            flyScroll = null;
            var add = Clicker("Add apps", Text("Add your first app", 14, Tint(ColorsA[k]), true), 396, 76, () => Options(book.Groups[k].Id));
            add.Margin = new Thickness(0, 0, 0, 18);
            contents.Children.Add(add);
        }
        else
            contents.Children.Add(sc);
        fly.Background = panel.Background;
        fly.BorderBrush = Tint("#65" + ColorsA[k].Substring(1));
        fly.Height = 66 + Math.Min(rows, 4) * 84;
        fly.Child = contents;
        fly.Visibility = Visibility.Visible;
        AutomationProperties.SetName(fly, Names[k]);
        leftAt = -1;
    }

    Button OptionsButton()
    {
        var line = new StackPanel
        {
            Orientation = Orientation.Horizontal
        };
        line.Children.Add(Symbol("\uE713", 15));
        var label = Text("Options", 12, Tint("#F0F0F6"), true);
        label.Margin = new Thickness(7, 0, 0, 0);
        line.Children.Add(label);
        var b = Clicker("Options", line, 87, 30, () => Options());
        b.Background = Tint("#10FFFFFF");
        b.Margin = new Thickness(0, 0, 6, 0);
        return b;
    }

    void Navigate(object sender, KeyEventArgs e)
    {
        if (appMenu != null) return;
        if (gesture != null)
        {
            if (e.Key == Key.Escape) EndDrag(false);
            e.Handled = true;
            return;
        }
        if ((e.Key == Key.Apps || ((e.Key == Key.F10 || e.SystemKey == Key.F10) && Keyboard.Modifiers == ModifierKeys.Shift)) &&
            OpenFocusedAppMenu())
        {
            e.Handled = true;
            return;
        }
        if (undoDrop != null && !Searching && e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control)
        {
            ApplyDrop(undoDrop, true);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.OemComma && Keyboard.Modifiers == ModifierKeys.Control)
        {
            Options();
            e.Handled = true;
            return;
        }
        if (SearchInput(e))
        {
            e.Handled = true;
            return;
        }
        if (Overview && search != null && search.IsKeyboardFocused &&
            (Searching || (e.Key == Key.Back && search.Text.Length > 0))) return;
        if (e.Key == Key.Escape)
        {
            Dismiss();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Back || e.Key == Key.BrowserBack || (e.SystemKey == Key.Left && (Keyboard.Modifiers & ModifierKeys.Alt) != 0))
        {
            GoBack();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Home)
        {
            if (!Overview)
                Display(-1);
            else
                CollapseCategory();
            e.Handled = true;
            return;
        }

        int next = -1;
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key >= Key.D1 && e.Key <= Key.D8)
            next = e.Key - Key.D1;
        if (e.Key == Key.PageDown || e.Key == Key.PageUp)
            next = (Overview && shown < 0 && e.Key == Key.PageUp) ? Names.Length - 1 :
                ((Overview ? shown : current) + (e.Key == Key.PageDown ? 1 : Names.Length - 1)) % Names.Length;
        if (next >= 0)
        {
            if (Overview)
                OpenCategory(next);
            else
                Display(next);
            e.Handled = true;
            return;
        }

        int step = e.Key == Key.Left ? -1 : e.Key == Key.Right ? 1 : e.Key == Key.Down ? 4 : e.Key == Key.Up ? -4 : 0;
        if (step == 0)
            return;
        var list = Overview && shown >= 0 && shortcuts.Count > 0 ? shortcuts : tiles;
        if (list.Count == 0)
            return;
        int n = list.FindIndex(b => b.IsKeyboardFocused);
        int target = n < 0 ? 0 : Math.Max(0, Math.Min(list.Count - 1, n + step));
        list[target].Focus();
        list[target].BringIntoView();
        e.Handled = true;
    }

    void SizePanel()
    {
        var source = PresentationSource.FromVisual(this);
        zoom = source == null ? 1 : source.CompositionTarget.TransformToDevice.M11;
        double maxH = Overview ? panel.Height + 9 + 402 : panel.Height;
        factor = Math.Min(book.Scale / 100.0, Math.Min((monitor.Width / zoom - 32) / 448, (monitor.Height / zoom - 32) / maxH));
        surfaces.LayoutTransform = new ScaleTransform(factor, factor);
        Width = Math.Ceiling(448 * factor + 32);
        Height = Math.Ceiling(maxH * factor + 32);
    }

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    internal static System.Drawing.Point BottomCenter(System.Drawing.Rectangle area, int width, int height)
    {
        // The panel has a bottom margin for its shadow. Keep that gap above
        // the work area edge as the category flyout expands upwards.
        return new System.Drawing.Point(area.Left + Math.Max(0, (area.Width - width) / 2),
            Math.Max(area.Top, area.Bottom - height));
    }

    void Position()
    {
        SizePanel();
        int w = (int)Math.Ceiling(Width * zoom), h = (int)Math.Ceiling(Height * zoom);
        var anchor = BottomCenter(monitor, w, h);
        SetWindowPos(new WindowInteropHelper(this).Handle, IntPtr.Zero, anchor.X, anchor.Y, w, h, 0x0014);
    }
}
