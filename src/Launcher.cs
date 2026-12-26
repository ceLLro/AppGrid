using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Path = System.IO.Path;
using System.Reflection;

[assembly: AssemblyTitle("App Grid")]
[assembly: AssemblyDescription("A customizable Windows application launcher")]
[assembly: AssemblyVersion("1.3.0.0")]
partial class Menu : Window
{
    Catalog book;
    public void Rebind(Catalog updated)
    {
        if (gesture != null || appMenu != null) { deferredScan = updated; return; }
        book = updated;
        RefreshGrid();
    }

    string[] Names, ColorsA;
    List<Item>[] Contents;
    public Action<string, string> Edit;
    void ReadApps()
    {
        Names = book.Groups.Select(g => g.Name).ToArray();
        ColorsA = book.Groups.Select(g => g.Color).ToArray();
        var grouped = book.Apps.Where(a => a.State == "Grid" && a.Exists).ToLookup(a => a.Group);
        Contents = book.Groups.Select(g => grouped[g.Id].ToList()).ToArray();
    }

    public void RefreshGrid()
    {
        if (closed)
            return;
        int previous = shown;
        string query = Overview && search != null ? search.Text : "";
        int position = highlight;
        ReadApps();
        Display(current);
        if (query.Length > 0 && Overview)
        {
            search.Text = query;
            search.CaretIndex = query.Length;
            search.Focus();
            SelectMatch(position, true);
        }
        else if (previous >= 0 && Overview && previous < Names.Length)
            OpenCategory(previous);
    }

    Image GroupIcon(int k, double size)
    {
        var group = book.Groups[k];
        var png = Path.Combine(Catalog.Dir, "Art", group.Id + ".png");
        if (File.Exists(png))
            return Art.Picture(png, size);
        if (Contents[k].Count > 0)
            return Art.Picture(Contents[k][0].Icon, size);
        return Art.Picture("", size);
    }

    void Options(string group = null, string file = null)
    {
        if (closed || configure)
            return;
        configure = true;
        CancelOpen();
        if (Edit != null)
            Edit(group, file);
        Dismiss();
    }

    readonly List<Button> tiles = new List<Button>();
    readonly System.Drawing.Point pointer = Forms.Cursor.Position;
    readonly System.Drawing.Rectangle monitor;
    readonly Border panel = new Border();
    readonly Grid pad = new Grid();
    int current;
    bool started, launching, closed;
    double zoom = 1;
    public static Brush Tint(string str)
    {
        var b = (SolidColorBrush)new BrushConverter().ConvertFromString(str);
        b.Freeze();
        return b;
    }

    public static TextBlock Text(string text, double size, Brush ink, bool bold = false)
    {
        return new TextBlock
        {
            Text = text,
            Foreground = ink,
            FontSize = size,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center
        };
    }

    public static TextBlock Symbol(string glyph, double size)
    {
        var t = Text(glyph, size, Tint("#E5E5EA"));
        t.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        return t;
    }

    static ControlTemplate template;
    public static ControlTemplate ButtonStyle()
    {
        if (template != null)
            return template;
        var t = new ControlTemplate(typeof(Button));
        var b = new FrameworkElementFactory(typeof(Border));
        b.Name = "surface";
        b.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        b.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        b.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
        b.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        presenter.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        b.AppendChild(presenter);
        t.VisualTree = b;
        var mouse = new Trigger
        {
            Property = IsMouseOverProperty,
            Value = true
        };
        mouse.Setters.Add(new Setter(Border.BackgroundProperty, Tint("#43495C"), "surface"));
        t.Triggers.Add(mouse);
        var key = new Trigger
        {
            Property = IsKeyboardFocusedProperty,
            Value = true
        };
        key.Setters.Add(new Setter(Border.BorderBrushProperty, Tint("#AEDCFF"), "surface"));
        t.Triggers.Add(key);
        var press = new Trigger
        {
            Property = ButtonBase.IsPressedProperty,
            Value = true
        };
        press.Setters.Add(new Setter(Border.BackgroundProperty, Tint("#48536D"), "surface"));
        t.Triggers.Add(press);
        template = t;
        return t;
    }

    static Button Clicker(string title, UIElement content, double width, double height, Action action)
    {
        var b = new Button
        {
            Width = width,
            Height = height,
            Content = content,
            Template = ButtonStyle(),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            ToolTip = title,
            FocusVisualStyle = null
        };
        AutomationProperties.SetName(b, title);
        ToolTipService.SetInitialShowDelay(b, 500);
        b.Click += delegate
        {
            action();
        };
        return b;
    }

    void RunApp(Item app, bool elevated = false)
    {
        if (launching)
            return;
        launching = true;
        try
        {
            if (!app.Exists)
                throw new FileNotFoundException("The shortcut no longer exists.");
            var info = app.IsSteam ? new ProcessStartInfo(app.File) : app.Package ? new ProcessStartInfo("explorer.exe", "\"" + app.File + "\"") : new ProcessStartInfo(app.File)
            {
                WorkingDirectory = Path.GetDirectoryName(app.File)
            };
            info.UseShellExecute = true;
            if (elevated) info.Verb = "runas";
            Process.Start(info);
            Close();
        }
        catch (Exception e)
        {
            var error = e as System.ComponentModel.Win32Exception;
            if (!elevated || error == null || error.NativeErrorCode != 1223)
                MessageBox.Show(this, e.Message, "Could not open " + app.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            launching = false;
        }
    }

    Button AppTile(Item app)
    {
        var box = new StackPanel
        {
            Width = 100,
            Height = 78
        };
        var icon = Art.Picture(app.Icon, 34);
        icon.Margin = new Thickness(0, 6, 0, 6);
        box.Children.Add(icon);
        var caption = Text(app.Name, 12, Tint("#FAFAFC"));
        caption.TextWrapping = TextWrapping.Wrap;
        caption.LineHeight = 15;
        caption.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        caption.MaxHeight = 32;
        caption.TextTrimming = TextTrimming.CharacterEllipsis;
        box.Children.Add(caption);
        return AppButton(Clicker(app.Name, box, 103, 84, () => RunApp(app)), app);
    }

    Button GroupTile(int idx)
    {
        var body = new StackPanel
        {
            Width = 97,
            Height = 115
        };
        var mosaic = new UniformGrid
        {
            Rows = 2,
            Columns = 2,
            Width = 72,
            Height = 72
        };
        foreach (var a in Contents[idx].Take(4))
            mosaic.Children.Add(Art.Picture(a.Icon, 25));
        if (Contents[idx].Count == 0)
        {
            var add = Symbol("\uE710", 23);
            add.Foreground = Tint(ColorsA[idx]);
            mosaic.Rows = 1;
            mosaic.Columns = 1;
            mosaic.Children.Add(add);
        }

        var border = new Border
        {
            Child = mosaic,
            Width = 86,
            Height = 86,
            Background = Tint("#10FFFFFF"),
            BorderThickness = new Thickness(1),
            BorderBrush = Tint("#0EFFFFFF"),
            CornerRadius = new CornerRadius(9),
            Margin = new Thickness(0, 2, 0, 7)
        };
        body.Children.Add(border);
        var text = Text(Names[idx] + (book.Counts ? "  " + Contents[idx].Count : ""), 12.5, Tint("#FBFBFD"), true);
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        text.Width = 96;
        body.Children.Add(text);
        return AttachHover(idx, Clicker(Names[idx] + " (" + Contents[idx].Count + ")", body, 103, 126, () => OpenCategory(idx)));
    }

    UIElement Heading(int k)
    {
        var head = new DockPanel
        {
            Height = 57,
            LastChildFill = true,
            Margin = new Thickness(15, 0, 12, 0)
        };
        var close = Clicker("Close (Esc)", Symbol("\uE711", 13), 32, 32, Close);
        DockPanel.SetDock(close, Dock.Right);
        head.Children.Add(close);
        if (k < 0)
        {
            var settings = OptionsButton();
            DockPanel.SetDock(settings, Dock.Right);
            head.Children.Add(settings);
            if (undoDrop != null)
            {
                var undo = UndoButton();
                DockPanel.SetDock(undo, Dock.Right);
                head.Children.Add(undo);
            }
            var find = SearchBox();
            DockPanel.SetDock(find, Dock.Right);
            head.Children.Add(find);
        }

        if (k >= 0)
        {
            var back = Clicker("All groups", Symbol("\uE72B", 15), 32, 32, () => Display(-1));
            back.Margin = new Thickness(-5, 0, 6, 0);
            head.Children.Add(back);
        }

        var title = Text(k < 0 ? "App Grid" : Names[k], 17, Brushes.White, true);
        title.Margin = new Thickness(k < 0 ? 8 : 0, 0, 0, 1);
        title.HorizontalAlignment = HorizontalAlignment.Left;
        head.Children.Add(title);
        return head;
    }

    UIElement Tabs(int k)
    {
        var bar = new UniformGrid
        {
            Columns = 8,
            Rows = 1,
            Width = 412,
            Height = 48,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 5, 0, 6)
        };
        for (int i = 0; i < Math.Min(8, Names.Length); i++)
        {
            int next = i;
            var content = new Grid
            {
                Width = 40,
                Height = 40
            };
            var icon = GroupIcon(i, 23);
            icon.Opacity = k == i ? 1 : 0.86;
            icon.Margin = new Thickness(0, 0, 0, 2);
            content.Children.Add(icon);
            if (i == k)
                content.Children.Add(new Border { Width = 17, Height = 3, VerticalAlignment = VerticalAlignment.Bottom, Background = Tint(ColorsA[i]), CornerRadius = new CornerRadius(2) });
            var go = Clicker(Names[i] + " (Ctrl+" + (i + 1) + ")", content, 44, 43, () => Display(next));
            if (k == i)
                go.Background = Tint("#14FFFFFF");
            tabTargets.Add(go);
            bar.Children.Add(go);
        }

        return new Border
        {
            Child = bar,
            Background = Tint("#35000000"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            BorderBrush = Tint("#13FFFFFF"),
            CornerRadius = new CornerRadius(0, 0, 13, 13)
        };
    }

    public void Display(int k)
    {
        browser = null;
        search = null;
        found.Clear();
        resultRows.Clear();
        matches = null;
        CollapseCategory();
        pinButtons.Clear();
        pins.Clear();
        pinBar = null;
        pinScroll = null;
        sortPins = null;
        tabTargets.Clear();
        categories.Clear();
        current = k;
        tiles.Clear();
        var body = new StackPanel();
        body.Children.Add(Heading(k));
        if (k < 0)
        {
            for (int i = 0; i < Names.Length; i++)
                tiles.Add(GroupTile(i));
            categories.AddRange(tiles);
        }
        else
            foreach (var a in Contents[k])
                tiles.Add(AppTile(a));
        int rows = Math.Max(1, (tiles.Count + 3) / 4), rowHeight = k < 0 ? 126 : 84;
        var grid = new UniformGrid
        {
            Columns = 4,
            Rows = rows,
            Width = 416,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        foreach (var b in tiles)
            grid.Children.Add(b);
        var sc = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = grid,
            Height = Math.Min(rows, k < 0 ? 3 : 4) * rowHeight,
            Margin = new Thickness(0, 0, 0, k < 0 ? 17 : 10),
            Focusable = false
        };
        mainScroll = sc;
        double extra = 0;
        if (k < 0) extra = BrowseArea(body, sc);
        else body.Children.Add(sc);
        if (k >= 0)
            body.Children.Add(Tabs(k));
        var grad = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0.9, 1)
        };
        grad.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#35353D"), 0));
        grad.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#292930"), 0.54));
        grad.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#23232B"), 1));
        panel.Background = grad;
        panel.Child = body;
        Title = k < 0 ? "App Grid" : Names[k] + "  •  App groups";
        double h = 2 + 57 + sc.Height + sc.Margin.Bottom + extra + (k < 0 ? 0 : 60);
        panel.Width = 448;
        panel.Height = h;
        SizePanel();
        if (IsLoaded)
        {
            Position();
            if (Overview && book.Dismiss)
                departure.Start();
            else
                departure.Stop();
        }
    }

    public Menu(Catalog model, int k)
    {
        book = model;
        monitor = Forms.Screen.FromPoint(pointer).WorkingArea;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        ShowInTaskbar = false;
        ShowActivated = true;
        AllowsTransparency = true;
        Topmost = true;
        Background = Brushes.Transparent;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        panel.CornerRadius = new CornerRadius(14);
        panel.BorderThickness = new Thickness(1);
        panel.BorderBrush = Tint("#3CFFFFFF");
        panel.Effect = new DropShadowEffect
        {
            BlurRadius = 15,
            ShadowDepth = 3,
            Color = Colors.Black,
            Opacity = 0.46
        };
        fly.Effect = new DropShadowEffect
        {
            BlurRadius = 14,
            ShadowDepth = 3,
            Color = Colors.Black,
            Opacity = 0.46
        };
        surfaces.Children.Add(fly);
        surfaces.Children.Add(panel);
        pad.Children.Add(surfaces);
        Content = pad;
        MonitorPanels();
        AttachSearch();
        AttachDragging();
        ReadApps();
        Display(k);
        SourceInitialized += delegate
        {
            Position();
        };
        Loaded += delegate
        {
            Position();
            Activate();
            if (Overview && search != null) search.Focus();
            started = true;
        };
        Closing += delegate
        {
            closed = true;
            if (appMenu != null) appMenu.IsOpen = false;
        };
        Deactivated += delegate
        {
            if (!started || launching || configure || closed || Dispatcher.HasShutdownStarted)
                return;
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (!closed && !launching && !configure && !IsActive && IsVisible)
                    Close();
            }));
        };
        Closed += delegate
        {
            closed = true;
        };
        PreviewKeyDown += Navigate;
    }
}
