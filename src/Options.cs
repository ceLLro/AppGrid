using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Automation;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;
using Path = System.IO.Path;

partial class Options : Window
{
    public readonly Catalog Model;
    public bool Saved, Quit;
    const string White = "#F4F6FC", Muted = "#A9B2C7", Blue = "#94D7FF", Panel = "#252933", Base = "#191C24", Accent = "#345377";
    readonly StackPanel root = new StackPanel
    {
        Width = 872,
        Height = 636
    };
    readonly Grid page = new Grid
    {
        Width = 816,
        Height = 420
    };
    readonly TextBlock status = Label("", 12, Muted);
    readonly List<Button> tabs = new List<Button>();
    int tab;
    string filter = "", search = "", chosen = "";
    bool busy;
    Item selection;
    readonly bool initialStartup;
    bool startWithWindows;
    TextBlock shortcutName;
    static SolidColorBrush Ink(string hex)
    {
        return (SolidColorBrush)Menu.Tint(hex);
    }

    static Thickness M(double left = 0, double top = 0, double right = 0, double bottom = 0)
    {
        return new Thickness(left, top, right, bottom);
    }

    static TextBlock Label(string text, double size = 13, string color = White, bool bold = false)
    {
        return new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = Ink(color),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal
        };
    }

    static TextBlock Glyph(string glyph, double size = 15, string color = Blue)
    {
        var label = Label(glyph, size, color);
        label.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        return label;
    }

    static StackPanel Line(params UIElement[] elements)
    {
        var p = new StackPanel
        {
            Orientation = Orientation.Horizontal
        };
        foreach (var e in elements)
            p.Children.Add(e);
        return p;
    }

    static StackPanel Column(params UIElement[] elements)
    {
        var p = new StackPanel();
        foreach (var e in elements)
            p.Children.Add(e);
        return p;
    }

    static T Gap<T>(T el, double l = 0, double t = 0, double r = 0, double b = 0)
        where T : FrameworkElement
    {
        el.Margin = M(l, t, r, b);
        return el;
    }

    static Border Card(UIElement content, double pad = 18, string bg = Panel)
    {
        return new Border
        {
            Background = Ink(bg),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(pad),
            Child = content,
            BorderBrush = Ink("#13FFFFFF"),
            BorderThickness = new Thickness(1)
        };
    }

    static Button ActionButton(string name, double w, Action action, string icon = null, bool primary = false)
    {
        var line = Line();
        if (icon != null)
            line.Children.Add(Gap(Glyph(icon, 14, primary ? White : Blue), 0, 0, string.IsNullOrEmpty(name) ? 0 : 8));
        if (!string.IsNullOrEmpty(name))
            line.Children.Add(Label(name, 13, White, true));
        var button = new Button
        {
            Width = w,
            Height = 34,
            Template = Menu.ButtonStyle(),
            Content = line,
            Background = Ink(primary ? "#28659B" : "#353B49"),
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        button.Click += delegate
        {
            action();
        };
        AutomationProperties.SetName(button, name);
        return button;
    }

    static Button Square(string icon, string title, Action action)
    {
        var b = ActionButton("", 32, action, icon);
        b.ToolTip = title;
        AutomationProperties.SetName(b, title);
        return b;
    }

    static DockPanel Pair(FrameworkElement left, FrameworkElement right, double height = 38)
    {
        var row = new DockPanel
        {
            Height = height,
            LastChildFill = true
        };
        DockPanel.SetDock(right, Dock.Right);
        row.Children.Add(right);
        row.Children.Add(left);
        return row;
    }

    static TextBox Field(string text, int max = 64)
    {
        var box = new TextBox
        {
            Text = text,
            Height = 34,
            MaxLength = max,
            VerticalContentAlignment = VerticalAlignment.Center,
            Foreground = Ink(White),
            CaretBrush = Ink(White),
            Background = Ink("#191D26"),
            BorderBrush = Ink("#495064"),
            SelectionBrush = Ink("#398BCC"),
            BorderThickness = new Thickness(1),
            Padding = M(9, 1, 7, 1),
            FontSize = 13
        };
        return box;
    }

    static Button Switch(bool on, string name, Action<bool> apply)
    {
        var track = new Grid
        {
            Width = 42,
            Height = 22
        };
        var knob = new Border
        {
            Margin = new Thickness(4),
            Width = 14,
            Height = 14,
            CornerRadius = new CornerRadius(7)
        };
        var fill = new Border
        {
            CornerRadius = new CornerRadius(12)
        };
        track.Children.Add(fill);
        track.Children.Add(knob);
        Action render = delegate
        {
            knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            knob.Background = Ink(on ? "#183251" : White);
            fill.Background = Ink(on ? Blue : "#535C70");
        };
        var b = ActionButton(name, 48, delegate
        {
            on = !on;
            render();
            apply(on);
        });
        b.Background = Brushes.Transparent;
        b.Content = track;
        render();
        return b;
    }

    static StackPanel Blurb(string title, string detail)
    {
        var text = Label(detail, 12, Muted);
        text.TextWrapping = TextWrapping.Wrap;
        var col = Column(Label(title, 13.5, White, true), Gap(text, 0, 3));
        col.VerticalAlignment = VerticalAlignment.Center;
        return col;
    }

    static StackPanel Heading(string icon, string title)
    {
        return Gap(Line(Gap(Glyph(icon, 18), 0, 0, 10), Label(title, 17, White, true)), 0, 0, 0, 9);
    }

    static StackPanel Range(string name, int value, int low, int high, int step, string suffix, Action<int> change)
    {
        var amount = Label(value + suffix, 13, Blue, true);
        var slider = new Slider
        {
            Minimum = low,
            Maximum = high,
            Value = value,
            TickFrequency = step,
            IsSnapToTickEnabled = true,
            IsMoveToPointEnabled = true,
            Height = 23,
            Cursor = Cursors.Hand
        };
        AutomationProperties.SetName(slider, name);
        slider.ValueChanged += delegate
        {
            int v = (int)slider.Value;
            amount.Text = v + suffix;
            change(v);
        };
        return Column(Pair(Label(name), amount, 29), slider);
    }

    public void Note(string message)
    {
        status.Text = message;
        status.ToolTip = message;
    }

    public Options(Catalog c, string group = null, string file = null)
    {
        Model = c;
        initialStartup = startWithWindows = SignIn.Enabled;
        Activated += delegate { ShowShortcut(); };
        Title = "App Grid options";
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 13;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        UseLayoutRounding = true;
        var work = SystemParameters.WorkArea;
        double scale = Math.Min(1, Math.Min((work.Width - 24) / 874, (work.Height - 24) / 638));
        Width = 874 * scale;
        Height = 638 * scale;
        var frame = Card(root, 0, Base);
        frame.BorderBrush = Ink("#535A6A");
        Content = new Viewbox
        {
            Child = frame,
            Stretch = Stretch.Uniform
        };
        var icon = new Image
        {
            Width = 28,
            Height = 28
        };
        using (var current = Process.GetCurrentProcess())
        using (var ico = System.Drawing.Icon.ExtractAssociatedIcon(current.MainModule.FileName))
        {
            if (ico != null)
            {
                icon.Source = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                Icon = icon.Source;
            }
        }

        var header = Line(icon, Gap(Label("App Grid", 20, White, true), 12), Gap(Label("/", 18, "#606B82"), 12, 0, 12), Label("Options", 20, Muted));
        var close = Square("\uE711", "Cancel and close", Close);
        close.Background = Brushes.Transparent;
        var title = Pair(header, close, 72);
        title.Background = Brushes.Transparent;
        title.MouseLeftButtonDown += delegate (object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
                DragMove();
        };
        root.Children.Add(Gap(title, 28, 0, 22));
        var nav = Line();
        int i = 0;
        foreach (string name in new[]
        {
            "General",
            "Apps",
            "Categories"
        }

        )
        {
            int id = i++;
            var b = ActionButton(name, id == 2 ? 140 : 118, () => Page(id), new[] { "\uE713", "\uE71D", "\uE8B7" }[id]);
            nav.Children.Add(Gap(b, 0, 0, 6));
            tabs.Add(b);
        }

        root.Children.Add(Gap(nav, 28, 0, 0, 19));
        root.Children.Add(page);
        var actions = Line(ActionButton("Cancel", 88, Close), Gap(ActionButton("Save changes", 135, Save, "\uE73E", true), 10));
        var exit = ActionButton("Quit App Grid", 124, Exit, "\uE7E8");
        exit.Background = Brushes.Transparent;
        status.Width = 410;
        root.Children.Add(Gap(Pair(Line(exit, Gap(status, 12)), actions, 38), 28, 24, 28));
        if (file != null)
        {
            selection = c.Apps.FirstOrDefault(a => a.File.Equals(file, StringComparison.OrdinalIgnoreCase));
            if (selection != null) group = selection.Group;
        }
        chosen = group ?? c.Groups[0].Id;
        filter = group ?? "";
        Page(group == null ? 0 : 1);
        if (selection != null && file != null)
            Loaded += delegate { if (displayName != null) { displayName.Focus(); displayName.SelectAll(); } };
        PreviewKeyDown += delegate (object s, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
            else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
            {
                if (tab != 1) Page(1);
                findField.Focus();
                findField.SelectAll();
                e.Handled = true;
            }
            else if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
            {
                Save();
                e.Handled = true;
            }
        };
        if (!c.Initialized)
            Loaded += delegate
            {
                Rescan();
            };
    }

    void Page(int id)
    {
        tab = id;
        for (int i = 0; i < tabs.Count; i++)
            tabs[i].Background = i == id ? Ink(Accent) : Brushes.Transparent;
        page.Children.Clear();
        Note(busy ? "Scanning for apps…" : "");
        if (id == 0)
            General();
        else if (id == 1)
            AppsPage();
        else
            GroupsPage();
    }

    void ShowShortcut()
    {
        if (shortcutName == null) return;
        var binding = ShortcutBinding.Read();
        shortcutName.Text = binding.Enabled ? ShortcutBinding.KeyText(binding.Modifiers, binding.Key) : "No shortcut set";
        shortcutName.ToolTip = shortcutName.Text;
    }

    void General()
    {
        var left = Column(Pair(Heading("\uE7C9", "Menu behavior"), ActionButton("Reset", 86, delegate
        {
            Model.DefaultsForMenu();
            Page(0);
        }, "\uE777")), Pair(Blurb("Open on hover", "Click a category any time to open it."), Switch(Model.Hover, "Open on hover", x => Model.Hover = x), 52), Gap(Range("Hover delay", Model.OpenDelay, 0, 1200, 10, " ms", x => Model.OpenDelay = x), 0, 7), Gap(Pair(Blurb("Close when the pointer leaves", "Move between both panels freely."), Switch(Model.Dismiss, "Close on exit", x => Model.Dismiss = x), 52), 0, 9), Gap(Range("Close delay", Model.CloseDelay, 0, 2000, 25, " ms", x => Model.CloseDelay = x), 0, 7), Gap(Range("Menu size", Model.Scale, 75, 140, 5, "%", x => Model.Scale = x), 0, 12), Gap(Pair(Label("Show app counts"), Switch(Model.Counts, "App counts", x => Model.Counts = x), 36), 0, 10));
        var leftCard = Card(left, 18);
        leftCard.Width = 399;
        leftCard.Height = 420;
        shortcutName = Label("", 13, Blue, true);
        ShowShortcut();
        var shortcutText = Column(shortcutName, Gap(Label("Pauses in games and full-screen apps.", 12, Muted), 0, 3));
        shortcutText.VerticalAlignment = VerticalAlignment.Center;
        var shortcut = Card(Column(Heading("\uE765", "Keyboard shortcut"),
            Pair(shortcutText, ActionButton("Set shortcut", 107, Shortcut), 44)), 15);
        shortcut.Height = 106;
        var scan = Card(Column(Heading("\uE8B7", "App discovery"), Pair(Blurb("Automatically add new apps", "Check Start, desktop, Store apps and installed Steam games."), Switch(Model.Auto, "Auto-discovery", x => Model.Auto = x), 63), Gap(Line(ActionButton("Scan now", 115, Rescan, "\uE72C"), Gap(ActionButton("Available apps", 149, delegate
        {
            filter = "@available";
            search = "";
            selection = null;
            Page(1);
        }, "\uE71D"), 9)), 0, 7)), 16);
        scan.Height = 163;
        var startup = Card(Column(
            Pair(Blurb("Start with Windows", "Start quietly and restore your shortcut at sign-in."),
                Switch(startWithWindows, "Start with Windows", x => startWithWindows = x), 47),
            Gap(Pair(Blurb("Keep App Grid ready", "Stay in memory for faster opens."),
                Switch(Model.Warm, "Keep ready", x => Model.Warm = x), 47), 0, 3)), 15);
        startup.Height = 129;
        var right = Column(shortcut, Gap(scan, 0, 11), Gap(startup, 0, 11));
        right.Width = 401;
        page.Children.Add(Line(leftCard, Gap(right, 16)));
    }

    void Shortcut()
    {
        try
        {
            Process.Start(new ProcessStartInfo(SignIn.Helper, "--settings") { UseShellExecute = true });
            Note("Shortcut changes take effect immediately.");
        }
        catch (Exception e)
        {
            Note(e.Message);
        }
    }

    void Exit()
    {
        try
        {
            if (File.Exists(SignIn.Helper))
                Process.Start(new ProcessStartInfo(SignIn.Helper, "--stop") { UseShellExecute = true });
        }
        catch
        {
        }

        Quit = true;
        Close();
    }

    void Save()
    {
        if (busy)
        {
            Note("Let the scan finish before saving.");
            return;
        }

        if (Model.Groups.Any(g => string.IsNullOrWhiteSpace(g.Name)) || Model.Groups.GroupBy(g => g.Name.Trim(), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
        {
            Page(2);
            Note("Give each category a unique name.");
            return;
        }

        foreach (var g in Model.Groups)
            g.Name = g.Name.Trim();
        foreach (var a in Model.Apps)
            a.Name = string.IsNullOrWhiteSpace(a.Name) ? a.Original : a.Name.Trim();
        try
        {
            bool changeStartup = initialStartup != startWithWindows;
            if (changeStartup) SignIn.Set(startWithWindows);
            try { Model.Save(); }
            catch
            {
                if (changeStartup) SignIn.Set(initialStartup);
                throw;
            }
            Saved = true;
            Close();
        }
        catch (Exception e)
        {
            Note(e.Message);
        }
    }

    public void MergeNew(Catalog updates)
    {
        var known = new HashSet<string>(Model.Apps.Select(a => a.File), StringComparer.OrdinalIgnoreCase);
        foreach (var update in updates.Apps)
        {
            var current = Model.Apps.FirstOrDefault(a => a.File.Equals(update.File, StringComparison.OrdinalIgnoreCase));
            if (current == null && (update.Source == "Start" || update.Source == "Desktop"))
                current = Model.Apps.FirstOrDefault(a => (a.Source == "Start" || a.Source == "Desktop")
                    && !a.Exists && Discovery.Key(a.Original) == Discovery.Key(update.Original));
            if (current != null)
            {
                if (update.Source == "Start" || update.Source == "Desktop")
                {
                    current.File = update.File;
                    current.Source = update.Source;
                }
                current.Missing = update.Missing;
                current.GameIcon = update.GameIcon;
                current.Manifest = update.Manifest;
                if (current.State == "Available" && !current.Manual && Model.Groups.Any(g => g.Id == update.Group))
                    current.Group = update.Group;
            }
            else if (known.Add(update.File))
            {
                if (!Model.Groups.Any(g => g.Id == update.Group)) update.Group = "Programs";
                Model.Apps.Add(update);
            }
        }

        Model.Aliases = Model.Aliases.Union(updates.Aliases).ToList();
        Model.Initialized |= updates.Initialized;
        Model.PackagesInitialized |= updates.PackagesInitialized;
        if (!busy)
            Page(tab);
    }

    void Rescan()
    {
        if (busy)
            return;
        busy = true;
        Note("Scanning for apps…");
        var copy = Model.Copy();
        int count = copy.Apps.Count;
        var thread = new Thread(delegate ()
        {
            string message;
            try
            {
                Discovery.Scan(copy);
                int added = copy.Apps.Count - count;
                int missing = copy.Apps.Count(a => !a.Exists && a.State != "Hidden");
                message = copy.Apps.Count + " checked   ·   " + added + " new   ·   " + missing + " missing" + (added > 0 ? "   ·   Save to keep changes" : "");
            }
            catch (Exception e)
            {
                message = e.Message;
            }

            Dispatcher.BeginInvoke(new Action(delegate
            {
                busy = false;
                MergeNew(copy);
                Note(message);
            }));
        })
        {
            IsBackground = true,
            Name = "Scan now"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }
}
