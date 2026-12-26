using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

partial class Menu
{
    ContextMenu appMenu;
    static ResourceDictionary menuStyles;

    // Load the embedded templates only on the first right-click. App names and
    // category names are always plain text, never part of the template markup.
    static ControlTemplate MenuTemplate(string name)
    {
        if (menuStyles == null)
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("AppMenu.xaml"))
                menuStyles = (ResourceDictionary)XamlReader.Load(stream);
        return (ControlTemplate)menuStyles[name];
    }

    Button AppButton(Button button, Item app, bool favoriteBar = false)
    {
        Draggable(button, app);
        button.ToolTip = app.Name + Environment.NewLine +
            (favoriteBar ? "Drag to reorder or drag out to unpin" : "Drag to move") + "  ·  Right-click for options";
        AttachAppMenu(button, app);
        return button;
    }

    void AttachAppMenu(Button button, Item app)
    {
        button.Tag = app;
        button.PreviewMouseRightButtonUp += delegate(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            ShowAppMenu(button, false);
        };
    }

    bool OpenFocusedAppMenu()
    {
        var target = Searching && found.Count > 0 ? resultRows[highlight] : Keyboard.FocusedElement as Button;
        if (target == null || !(target.Tag is Item)) return false;
        ShowAppMenu(target, true);
        return true;
    }

    void ShowAppMenu(Button button, bool keyboard)
    {
        if (closed || launching || configure || gesture != null || appMenu != null) return;
        CancelOpen();
        leftAt = -1;
        var menu = CreateAppMenu((Item)button.Tag);
        menu.PlacementTarget = button;
        menu.Placement = keyboard ? PlacementMode.Bottom : PlacementMode.MousePoint;
        menu.Closed += delegate
        {
            appMenu = null;
            // A menu can extend outside both panels. Allow time to return after
            // closing it, and let WPF deliver the command before applying scans.
            leftAt = age.ElapsedMilliseconds + 500;
            if (deferredScan != null)
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(FlushScan));
        };
        appMenu = menu;
        menu.IsOpen = true;
        if (keyboard) ((MenuItem)menu.Items[0]).Focus();
    }

    static TextBlock MenuLabel(string label, string color, bool bold = false)
    {
        var text = Text(label, 13, Tint(color), bold);
        text.TextAlignment = TextAlignment.Left;
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        text.MaxWidth = 210;
        return text;
    }

    static MenuItem Command(ItemsControl parent, string label, string glyph, Action action = null,
        bool enabled = true, string color = "#E8EAF2")
    {
        var icon = Symbol(glyph, 15);
        icon.Foreground = Tint(color);
        var item = new MenuItem
        {
            Header = MenuLabel(label, "#F3F4F8"), Icon = icon, MinWidth = 209,
            Template = MenuTemplate("Action"), IsEnabled = enabled
        };
        AutomationProperties.SetName(item, label);
        if (action != null) item.Click += delegate { action(); };
        parent.Items.Add(item);
        return item;
    }

    static void Divide(ItemsControl parent)
    {
        parent.Items.Add(new Separator { Template = MenuTemplate("Line") });
    }

    ContextMenu CreateAppMenu(Item app)
    {
        var group = book.Find(app.Group);
        var heading = new StackPanel { Orientation = Orientation.Horizontal };
        heading.Children.Add(Art.Picture(app.Icon, 27));
        var labels = new StackPanel { Margin = new Thickness(10, 0, 0, 0) };
        labels.Children.Add(MenuLabel(app.Name, "#FFFFFF", true));
        var category = MenuLabel(group.Name, group.Color);
        category.FontSize = 11.5;
        labels.Children.Add(category);
        heading.Children.Add(labels);
        var menu = new ContextMenu
        {
            Template = MenuTemplate("Menu"), Tag = heading, FontFamily = FontFamily,
            HasDropShadow = false, StaysOpen = false
        };
        AutomationProperties.SetName(menu, app.Name);
        Command(menu, "Open", "\uE8A7", () => RunApp(app));
        if (!app.Package && !app.IsSteam)
        {
            string ext = Path.GetExtension(app.File);
            if (ext.Equals(".exe", StringComparison.OrdinalIgnoreCase) || ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase))
                Command(menu, "Run as administrator", "\uEA18", () => RunApp(app, true));
            Command(menu, "Open file location", "\uE838", () => OpenLocation(app));
        }
        Command(menu, app.Package || app.IsSteam ? "Copy launch address" : "Copy path", "\uE8C8", delegate
        {
            try { Clipboard.SetText(app.File); }
            catch (System.Runtime.InteropServices.ExternalException e)
            {
                MessageBox.Show(this, e.Message, "Could not copy to clipboard");
            }
        });
        Divide(menu);
        Command(menu, app.Favorite ? "Remove from favorites" : "Add to favorites",
            app.Favorite ? "\uE735" : "\uE734", () => ToggleFavorite(app), true, Gold);
        var destinations = Command(menu, "Move to category", "\uE8DE");
        foreach (var destination in book.Groups)
        {
            var g = destination;
            bool selected = g.Id == app.Group;
            Command(destinations, g.Name, selected ? "\uE73E" : "\uE91F",
                () => ApplyDrop(GridMove.App(app, g.Id), false), !selected, g.Color);
        }
        var arrange = Command(menu, "Arrange", "\uE8CB");
        var peers = Contents[book.Groups.IndexOf(group)];
        int index = peers.IndexOf(app);
        Command(arrange, "Earlier in category", "\uE74A",
            () => ApplyDrop(GridMove.App(app, app.Group, peers[index - 1].File), false), index > 0);
        Command(arrange, "Later in category", "\uE74B",
            () => ApplyDrop(GridMove.App(app, app.Group, peers[index + 1].File), false), index + 1 < peers.Count);
        Command(arrange, "Sort category A–Z", "\uE8CB",
            () => ApplyDrop(GridMove.SortCategory(app), false), peers.Count > 1);
        if (app.Favorite)
        {
            Divide(arrange);
            var favorites = Overview ? pins : book.Favorites().Where(a => a.State == "Grid" && a.Exists).ToList();
            int position = favorites.IndexOf(app);
            Command(arrange, "Move left in favorites", "\uE72B",
                () => ApplyDrop(GridMove.Pin(app, favorites[position - 1]), false), position > 0);
            Command(arrange, "Move right in favorites", "\uE72A",
                () => ApplyDrop(GridMove.Pin(app, favorites[position + 1], true), false), position + 1 < favorites.Count);
            Command(arrange, book.FavoritesAZ ? "Restore manual order" : "Sort favorites A–Z",
                "\uE8CB", () => ApplyDrop(GridMove.ToggleAZ(), false));
        }
        Divide(menu);
        Command(menu, "Rename or edit app…", "\uE70F", () => Options(app.Group, app.File));
        Command(menu, "Hide from grid", "\uED1A", () => ApplyDrop(GridMove.Hide(app), false), true, "#FFA6A1");
        return menu;
    }

    void OpenLocation(Item app)
    {
        launching = true;
        try
        {
            if (!File.Exists(app.File)) throw new FileNotFoundException("The selected file no longer exists.");
            Process.Start("explorer.exe", "/select,\"" + Path.GetFullPath(app.File) + "\"");
            Close();
        }
        catch (Exception e)
        {
            MessageBox.Show(this, e.Message, "Could not open file location");
            launching = false;
        }
    }
}
