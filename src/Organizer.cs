using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Collections.Generic;
using Microsoft.Win32;

partial class Options
{
    StackPanel results;
    Grid details;
    TextBlock tally;
    string Destination
    {
        get
        {
            return Model.Groups.Any(g => g.Id == filter) ? filter : Model.Groups.Any(g => g.Id == chosen) ? chosen : "Programs";
        }
    }

    static ScrollViewer Scroll(UIElement child, double h)
    {
        return new ScrollViewer
        {
            Content = child,
            Height = h,
            Focusable = false,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
    }

    static Button Choice(string label, string current, IEnumerable<KeyValuePair<string, string>> choices, double width, Action<string> select)
    {
        var popup = new PopupSelector();
        var trigger = ActionButton(current, width, delegate
        {
            popup.IsOpen = true;
        });
        trigger.Content = Pair(Label(current), Glyph("\uE70D", 11, Muted), 28);
        ((DockPanel)trigger.Content).Width = width - 24;
        AutomationProperties.SetName(trigger, label);
        var list = Column();
        foreach (var pair in choices)
        {
            var value = pair;
            var option = ActionButton(value.Value, width - 23, delegate
            {
                popup.IsOpen = false;
                select(value.Key);
            });
            option.Background = current == value.Value ? Ink(Accent) : Brushes.Transparent;
            var text = Label(value.Value);
            text.Width = width - 44;
            option.Content = text;
            list.Children.Add(option);
        }

        popup.PlacementTarget = trigger;
        popup.Child = Card(Scroll(list, Math.Min(290, list.Children.Count * 34)), 5, "#202532");
        return trigger;
    }

    // A native WPF popup keeps the picker within the current monitor.
    sealed class PopupSelector : System.Windows.Controls.Primitives.Popup
    {
        public PopupSelector()
        {
            AllowsTransparency = true;
            Placement = PlacementMode.Bottom;
            StaysOpen = false;
            VerticalOffset = 3;
        }
    }

    List<KeyValuePair<string, string>> Choices()
    {
        return Model.Groups.Select(g => new KeyValuePair<string, string>(g.Id, g.Name)).ToList();
    }

    void AppsPage()
    {
        var filters = Choices();
        filters.InsertRange(0, new[] { new KeyValuePair<string, string>("", "All grid apps"), new KeyValuePair<string, string>("@available", "Available apps"), new KeyValuePair<string, string>("@hidden", "Hidden apps") });
        if (!filters.Any(f => f.Key == filter))
            filter = "";
        var find = Field(search, 100);
        find.Width = 243;
        find.ToolTip = "Search apps by name";
        AutomationProperties.SetName(find, "Search apps");
        var pick = Choice("Show apps", filters.First(f => f.Key == filter).Value, filters, 186, id =>
        {
            filter = id;
            if (Model.Groups.Any(g => g.Id == id))
                chosen = id;
            selection = null;
            search = "";
            Page(1);
        });
        var add = ActionButton("Add app", 112, AddApps, "\uE710", true);
        add.ToolTip = "Add one or more .exe, .lnk or .url files";
        var line = Line(Gap(Glyph("\uE721", 17), 0, 0, 9), find, Gap(pick, 10), Gap(ActionButton("Scan", 88, Rescan, "\uE72C"), 10));
        var toolbar = Pair(line, add, 36);
        results = Column();
        details = new Grid
        {
            Width = 302,
            Height = 331
        };
        tally = Label("", 12, Muted);
        var drop = Card(Column(Gap(tally, 10, 0, 0, 8), Scroll(results, 315)), 9);
        drop.Width = 470;
        drop.Height = 369;
        drop.AllowDrop = true;
        drop.DragOver += delegate (object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        drop.Drop += delegate (object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                AddPaths((string[])e.Data.GetData(DataFormats.FileDrop));
        };
        page.Children.Add(Column(toolbar, Gap(Line(drop, Gap(Card(details, 14), 14)), 0, 15)));
        find.TextChanged += delegate
        {
            search = find.Text;
            ShowApps();
        };
        ShowApps();
    }

    void AddApps()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Add apps to " + Model.Find(Destination).Name,
            Multiselect = true,
            DereferenceLinks = false,
            Filter = "Apps and shortcuts|*.exe;*.lnk;*.url|Applications|*.exe|Shortcuts|*.lnk;*.url"
        };
        if (dlg.ShowDialog(this) == true)
            AddPaths(dlg.FileNames);
    }

    void AddPaths(string[] paths)
    {
        int added = 0;
        string id = Destination;
        foreach (string path in paths)
        {
            if (!File.Exists(path) || !Discovery.Allowed(path))
                continue;
            selection = Model.AddFile(path, id);
            added++;
        }

        if (added == 0)
        {
            Note("Choose an .exe, .lnk or .url file.");
            return;
        }

        chosen = filter = id;
        search = "";
        Page(1);
        Note("Added to " + Model.Find(id).Name + ". Save to keep your changes.");
    }

    void ShowApps()
    {
        results.Children.Clear();
        var apps = Model.Apps.Where(a => filter == "@available" ? a.State == "Available" : filter == "@hidden" ? a.State == "Hidden" : a.State == "Grid" && (filter == "" || filter == a.Group)).Where(a => a.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 || a.Original.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        if (filter == "" || filter.StartsWith("@"))
            apps = apps.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        tally.Text = apps.Count + (apps.Count == 1 ? " app" : " apps") + "    ·    Drop apps or shortcuts here";
        if (selection == null || !apps.Contains(selection))
            selection = apps.FirstOrDefault();
        Button selected = null;
        foreach (var row in apps)
        {
            var item = row;
            var group = Model.Find(item.Group);
            var b = ActionButton(item.Name, 430, delegate
            {
                selection = item;
                ShowApps();
            });
            b.Height = 44;
            b.Background = item == selection ? Ink(Accent) : Brushes.Transparent;
            if (item == selection)
                selected = b;
            var name = Label(item.Name, 13, White, true);
            name.Width = 221;
            var tag = Label(item.Exists ? group.Name : "Missing shortcut", 12, item.Exists ? group.Color : "#FFABA7");
            tag.Width = 140;
            tag.TextAlignment = TextAlignment.Right;
            b.Content = Line(Art.Picture(item.Icon, 24), Gap(name, 12), Gap(tag, 8));
            b.ToolTip = item.Name;
            results.Children.Add(b);
        }

        if (selected != null)
            selected.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() => selected.BringIntoView()));
        EditApp(selection);
    }

    void EditApp(Item item)
    {
        details.Children.Clear();
        if (item == null)
        {
            var blank = Column(Heading("\uE71D", "No matching apps"), Blurb("Add to " + Model.Find(Destination).Name, "Choose Add app or drop a shortcut into the list. You can also change the filter to see other apps."));
            blank.VerticalAlignment = VerticalAlignment.Center;
            details.Children.Add(blank);
            return;
        }

        var assigned = Model.Find(item.Group);
        var title = Label(item.Name, 16, White, true);
        title.Width = 254;
        var source = Label(item.Source + "  ·  " + (item.Manual ? "Custom placement" : item.State == "Available" ? "Suggested category" : "In your library"), 12, Muted);
        var intro = Line(Art.Picture(item.Icon, 34), Gap(Column(title, Gap(source, 0, 2)), 12));
        var name = Field(item.Name, 90);
        AutomationProperties.SetName(name, "App display name");
        name.TextChanged += delegate
        {
            item.Name = name.Text;
            title.Text = name.Text;
        };
        name.LostKeyboardFocus += delegate
        {
            if (string.IsNullOrWhiteSpace(item.Name))
            {
                item.Name = item.Original;
                name.Text = item.Name;
            }
        };
        var picker = Choice("Move to category", assigned.Name, Choices(), 302, id =>
        {
            item.Group = id;
            item.Manual = true;
            chosen = id;
            if (item.State == "Grid" && filter != "")
                filter = id;
            Page(1);
            Note("Category updated. Save to keep your changes.");
        });
        var buttons = Line();
        if (item.State == "Grid")
        {
            var up = Square("\uE74A", "Earlier in category", delegate
            {
                Model.MoveItem(item, -1);
                filter = item.Group;
                search = "";
                Page(1);
            });
            var down = Square("\uE74B", "Later in category", delegate
            {
                Model.MoveItem(item, 1);
                filter = item.Group;
                search = "";
                Page(1);
            });
            buttons.Children.Add(up);
            buttons.Children.Add(Gap(down, 7));
            buttons.Children.Add(Gap(ActionButton("Hide app", 113, delegate
            {
                item.State = "Hidden";
                item.Manual = true;
                ShowApps();
                Note("Restore it from Hidden apps at any time.");
            }, "\uED1A"), 12));
        }
        else
            buttons.Children.Add(ActionButton(item.State == "Hidden" ? "Restore to grid" : "Add to grid", 158, delegate
            {
                item.State = "Grid";
                item.Manual = true;
                chosen = filter = item.Group;
                search = "";
                Page(1);
            }, "\uE710", true));
        var path = Label(item.File, 11.5, Muted);
        path.Width = 302;
        path.ToolTip = item.File;
        var help = Label(item.State == "Grid" ? "Use the arrows to change the order in this category. Hiding an app keeps its shortcut on your PC." : "Choose a category, then add this app to your grid.", 12, Muted);
        help.TextWrapping = TextWrapping.Wrap;
        details.Children.Add(Column(intro, Gap(Label("Display name", 12, Muted), 0, 17, 0, 5), name, Gap(Label("Category", 12, Muted), 0, 12, 0, 5), picker, Gap(buttons, 0, 17), Gap(help, 0, 12), Gap(path, 0, 13)));
    }

    void GroupsPage()
    {
        if (!Model.Groups.Any(g => g.Id == chosen))
            chosen = Model.Groups[0].Id;
        var groups = Column();
        var add = ActionButton("New category", 151, delegate
        {
            string name = "New category";
            int n = 2;
            while (Model.Groups.Any(g => g.Name == name))
                name = "New category " + n++;
            chosen = Model.AddCategory(name).Id;
            Page(2);
            Note("Name your category, then choose Add apps.");
        }, "\uE710", true);
        Button selected = null;
        foreach (var entry in Model.Groups)
        {
            var g = entry;
            var b = ActionButton(g.Name, 322, delegate
            {
                chosen = g.Id;
                Page(2);
            });
            b.Height = 40;
            b.Background = g.Id == chosen ? Ink(Accent) : Brushes.Transparent;
            var label = Label(g.Name, 13.5, White, true);
            label.Width = 230;
            var count = Label(Model.Count(g).ToString(), 12, Muted);
            count.Width = 32;
            count.TextAlignment = TextAlignment.Right;
            b.Content = Line(Glyph("\uE91F", 13, g.Color), Gap(label, 11), count);
            if (g.Id == chosen)
                selected = b;
            groups.Children.Add(b);
        }

        var list = Card(Column(Pair(Label("Grid order", 16, White, true), add, 36), Gap(Scroll(groups, 338), 0, 12)), 15);
        list.Width = 376;
        list.Height = 420;
        var current = Model.Find(chosen);
        var title = Label(current.Name, 18, White, true);
        title.Width = 250;
        var move = Line(Square("\uE74A", "Move earlier", () => MoveGroup(current, -1)), Gap(Square("\uE74B", "Move later", () => MoveGroup(current, 1)), 7));
        var input = Field(current.Name, 27);
        AutomationProperties.SetName(input, "Category name");
        input.TextChanged += delegate
        {
            title.Text = current.Name = input.Text;
            ((TextBlock)((StackPanel)selected.Content).Children[1]).Text = input.Text;
        };
        var keywords = Field(current.Keywords, 220);
        AutomationProperties.SetName(keywords, "Auto-sort keywords");
        keywords.TextChanged += delegate
        {
            current.Keywords = keywords.Text;
        };
        var colors = Line();
        foreach (string tint in Catalog.Palette)
        {
            string hex = tint;
            var color = ActionButton("Color " + hex, 37, delegate
            {
                current.Color = hex;
                Page(2);
            });
            color.Content = new Border
            {
                Width = 21,
                Height = 21,
                CornerRadius = new CornerRadius(11),
                Background = Ink(hex),
                Child = current.Color == hex ? Glyph("\uE73E", 13, Base) : null,
                Padding = M(4)
            };
            color.Background = current.Color == hex ? Ink("#43536B") : Brushes.Transparent;
            colors.Children.Add(Gap(color, 0, 0, 6));
        }

        var rule = Label("Use commas to separate words. For new apps, the first matching category in the list wins.", 12, Muted);
        rule.TextWrapping = TextWrapping.Wrap;
        var actions = Line(ActionButton("Add apps", 119, delegate
        {
            chosen = filter = current.Id;
            search = "";
            selection = null;
            Page(1);
            AddApps();
        }, "\uE710", true), Gap(ActionButton("View apps", 104, delegate
        {
            filter = current.Id;
            search = "";
            selection = null;
            Page(1);
        }), 8));
        if (!Catalog.Defaults.Contains(current.Id))
        {
            actions.Children.Add(Gap(ActionButton("Remove", 92, delegate
            {
                Model.DeleteCategory(current);
                chosen = "Programs";
                Page(2);
                Note("Apps moved to " + Model.Find("Programs").Name + ". Cancel to undo.");
            }), 8));
        }

        var editor = Column(Pair(title, move), Gap(Label("Category name", 12, Muted), 0, 12, 0, 6), input, Gap(Label("Accent color", 12, Muted), 0, 16, 0, 4), colors, Gap(Label("Auto-sort keywords", 12, Muted), 0, 16, 0, 6), keywords, Gap(rule, 0, 8), Gap(actions, 0, 20));
        var card = Card(editor, 20);
        card.Width = 424;
        card.Height = 420;
        page.Children.Add(Line(list, Gap(card, 16)));
        if (selected != null)
            selected.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() => selected.BringIntoView()));
    }

    void MoveGroup(Group g, int step)
    {
        int index = Model.Groups.IndexOf(g) + step;
        if (index < 0 || index >= Model.Groups.Count)
            return;
        Model.Groups.Remove(g);
        Model.Groups.Insert(index, g);
        Page(2);
    }
}
