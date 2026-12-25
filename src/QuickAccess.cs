using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

static class AppSearch
{
    // Match whole words before substrings. Preserve the user's display name and
    // also allow original names, category names and abbreviations such as "vsc".
    static int Score(Item app, string group, string[] words)
    {
        string title = app.Name.ToLowerInvariant();
        string original = app.Original.ToLowerInvariant();
        string query = string.Join(" ", words);
        if (title == query) return 0;
        if (title.StartsWith(query, StringComparison.Ordinal)) return 1;
        if (query.Length == 1)
            return title.Split(' ').Any(word => word.StartsWith(query, StringComparison.Ordinal)) ? 2 : 99;
        string initials = new string(title.Split(new[] { ' ', '-', '.', '_' },
            StringSplitOptions.RemoveEmptyEntries).Select(p => p[0]).ToArray());
        if (initials == query || title.Split(' ').Contains(query)) return 2;
        if (title.Contains(query)) return 3;
        if (original.Contains(query)) return 4;
        string full = title + " " + original + " " + group.ToLowerInvariant();
        return words.All(full.Contains) ? 5 : 99;
    }

    public static List<Item> Match(Catalog book, IEnumerable<Item> apps, string query)
    {
        var words = query.ToLowerInvariant().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return apps.ToList();
        var groups = book.Groups.ToDictionary(g => g.Id, g => g.Name);
        return apps.Select(a => new { App = a, Score = Score(a, groups[a.Group], words) })
            .Where(m => m.Score < 99).OrderBy(m => m.Score).ThenByDescending(m => m.App.Favorite)
            .ThenBy(m => m.App.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(m => m.App).ToList();
    }
}

partial class Menu
{
    TextBox search;
    Grid browser;
    ScrollViewer matches;
    readonly List<Button> resultRows = new List<Button>();
    List<Item> found = new List<Item>();
    int highlight;
    bool Searching { get { return Overview && search != null && !string.IsNullOrWhiteSpace(search.Text); } }
    public Func<Item, bool> FavoriteChanged;

    FrameworkElement SearchBox()
    {
        var input = new TextBox
        {
            Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            Foreground = Brushes.White, CaretBrush = Brushes.White, Padding = new Thickness(0),
            FontSize = 12.5, VerticalContentAlignment = VerticalAlignment.Center, MaxLength = 100
        };
        search = input;
        AutomationProperties.SetName(input, "Search apps");
        var hint = Text("Search apps", 12.5, Tint("#C6CBDB"));
        hint.HorizontalAlignment = HorizontalAlignment.Left;
        hint.IsHitTestVisible = false;
        var field = new Grid();
        field.Children.Add(hint);
        field.Children.Add(input);
        var shell = new DockPanel();
        var lens = Symbol("\uE721", 13);
        lens.Margin = new Thickness(10, 0, 7, 0);
        shell.Children.Add(lens);
        var clear = Clicker("Clear search", Symbol("\uE711", 10), 23, 24, () => { input.Clear(); input.Focus(); });
        clear.Visibility = Visibility.Collapsed;
        clear.Focusable = false;
        DockPanel.SetDock(clear, Dock.Right);
        shell.Children.Add(clear);
        shell.Children.Add(field);
        input.TextChanged += delegate
        {
            if (input != search) return;
            hint.Visibility = input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            clear.Visibility = input.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            UpdateSearch();
        };
        return new Border
        {
            Width = undoDrop == null ? 176 : 142, Height = 31, Margin = new Thickness(0, 0, 10, 0),
            Background = Tint("#4712141F"), CornerRadius = new CornerRadius(8),
            BorderBrush = Tint("#24FFFFFF"), BorderThickness = new Thickness(1), Child = shell
        };
    }

    double BrowseArea(StackPanel body, ScrollViewer grid)
    {
        browser = new Grid();
        double extra = 0;
        var normal = new StackPanel();
        var stars = Contents.SelectMany(a => a).Where(a => a.Favorite).ToList();
        if (stars.Count > 0)
        {
            var strip = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var a in stars)
            {
                var app = a;
                var b = Clicker(app.Name, Art.Picture(app.Icon, 25), 42, 38, () => RunApp(app));
                strip.Children.Add(WithFavorite(b, app));
            }
            var scroll = new ScrollViewer
            {
                Content = strip, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false
            };
            scroll.PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - Math.Sign(e.Delta) * 84);
                e.Handled = true;
            };
            var bar = new DockPanel();
            var badge = Symbol("\uE735", 15);
            badge.Foreground = Tint("#FFD37D");
            badge.Margin = new Thickness(13, 0, 8, 0);
            badge.ToolTip = "Favorites";
            bar.Children.Add(badge);
            if (stars.Count > 9)
            {
                var next = Clicker("More favorites", Symbol("\uE76C", 11), 24, 32, () => scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset + 294));
                var prev = Clicker("Previous favorites", Symbol("\uE76B", 11), 24, 32, () => scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - 294));
                DockPanel.SetDock(next, Dock.Right);
                DockPanel.SetDock(prev, Dock.Right);
                bar.Children.Add(next);
                bar.Children.Add(prev);
            }
            bar.Children.Add(scroll);
            normal.Children.Add(new Border
            {
                Background = Tint("#30000000"), Margin = new Thickness(15, 0, 15, 7),
                CornerRadius = new CornerRadius(9), Child = bar, Height = 40
            });
            extra = 47;
        }
        normal.Children.Add(grid);
        matches = new ScrollViewer
        {
            Visibility = Visibility.Collapsed, Margin = new Thickness(13, 0, 13, 12),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false
        };
        browser.Height = grid.Height + grid.Margin.Bottom + extra;
        browser.Children.Add(normal);
        browser.Children.Add(matches);
        body.Children.Add(browser);
        return extra;
    }

    Button WithFavorite(Button button, Item app)
    {
        Draggable(button, app);
        button.ToolTip = app.Name + Environment.NewLine + "Drag to move  ·  " +
            (app.Favorite ? "Right-click to unpin" : "Right-click to favorite");
        button.PreviewMouseRightButtonUp += delegate(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (gesture == null) ToggleFavorite(app);
        };
        return button;
    }

    void ToggleFavorite(Item item)
    {
        if (closed || FavoriteChanged == null || !FavoriteChanged(item)) return;
        RefreshGrid();
    }

    void UpdateSearch()
    {
        if (browser == null || !Overview) return;
        CollapseCategory();
        browser.Children[0].Visibility = Searching ? Visibility.Collapsed : Visibility.Visible;
        matches.Visibility = Searching ? Visibility.Visible : Visibility.Collapsed;
        found.Clear();
        resultRows.Clear();
        matches.Content = null;
        if (!Searching) return;
        found = AppSearch.Match(book, Contents.SelectMany(g => g), search.Text);
        var list = new StackPanel();
        var groups = book.Groups.ToDictionary(g => g.Id);
        if (found.Count == 0)
        {
            var empty = Text("No matching apps", 14, Tint("#C6CBDB"));
            empty.Margin = new Thickness(0, 50, 0, 0);
            list.Children.Add(empty);
        }
        for (int i = 0; i < found.Count; i++)
        {
            int n = i;
            var app = found[n];
            var group = groups[app.Group];
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            line.Children.Add(Art.Picture(app.Icon, 25));
            var name = Text(app.Name, 13, Brushes.White, true);
            name.Width = 187;
            name.Margin = new Thickness(11, 0, 7, 0);
            name.TextAlignment = TextAlignment.Left;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            line.Children.Add(name);
            var cat = Text(group.Name, 12, Tint(group.Color));
            cat.Width = 103;
            cat.TextAlignment = TextAlignment.Right;
            cat.TextTrimming = TextTrimming.CharacterEllipsis;
            line.Children.Add(cat);
            var row = WithFavorite(Clicker(app.Name, line, 354, 46, () => RunApp(app)), app);
            row.Focusable = false;
            row.MouseMove += delegate { SelectMatch(n, false); };
            var star = Symbol(app.Favorite ? "\uE735" : "\uE734", 15);
            star.Foreground = Tint(app.Favorite ? "#FFD37D" : "#B9C2D3");
            var toggle = Clicker(app.Favorite ? "Unpin favorite" : "Add to favorites", star, 34, 36, () => ToggleFavorite(app));
            toggle.Focusable = false;
            var result = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            result.Children.Add(row);
            result.Children.Add(toggle);
            result.Margin = new Thickness(0, 1, 0, 1);
            resultRows.Add(row);
            list.Children.Add(result);
        }
        matches.Content = list;
        matches.ScrollToTop();
        highlight = -1;
        SelectMatch(0, false);
    }

    void SelectMatch(int n, bool scroll)
    {
        if (resultRows.Count == 0) return;
        if (highlight == n && !scroll) return;
        if (highlight >= 0 && highlight < resultRows.Count) resultRows[highlight].Background = Brushes.Transparent;
        highlight = Math.Max(0, Math.Min(n, resultRows.Count - 1));
        resultRows[highlight].Background = Tint("#394F6B");
        if (scroll) resultRows[highlight].BringIntoView();
    }

    bool SearchInput(KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (!Overview) Display(-1);
            search.Focus(); search.SelectAll();
            return true;
        }
        if (!Overview || search == null) return false;
        if (!Searching) return false;
        if (e.Key == Key.Escape || e.Key == Key.BrowserBack) { search.Clear(); return true; }
        if (e.Key == Key.Down || e.Key == Key.Up)
        {
            SelectMatch(highlight + (e.Key == Key.Down ? 1 : -1), true);
            return true;
        }
        if (e.Key == Key.Enter || (e.Key == Key.D && Keyboard.Modifiers == ModifierKeys.Control))
        {
            if (found.Count > 0)
            {
                if (e.Key == Key.Enter) RunApp(found[highlight]);
                else ToggleFavorite(found[highlight]);
            }
            return true;
        }
        return false;
    }

    void AttachSearch()
    {
        PreviewTextInput += delegate(object sender, TextCompositionEventArgs e)
        {
            if (gesture != null || !Overview || search == null || search.IsKeyboardFocused ||
                string.IsNullOrWhiteSpace(e.Text) || e.Text.Any(char.IsControl) ||
                (Keyboard.Modifiers & (ModifierKeys.Alt | ModifierKeys.Control)) != 0) return;
            search.Focus();
            search.SelectedText = e.Text;
            search.CaretIndex = search.Text.Length;
            e.Handled = true;
        };
    }
}
