using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls;
using System.Threading;
using System.Xml;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Forms = System.Windows.Forms;

static class Gaming
{
    [DllImport("user32.dll")]
    internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr w, StringBuilder text, int n);
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr w, out int pid);
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr window, out Box box);
    [DllImport("shell32.dll")]
    static extern int SHQueryUserNotificationState(out int mode);
    [StructLayout(LayoutKind.Sequential)]
    struct Box
    {
        public int left, top, right, bottom;
    }

    static IntPtr previous;
    static int lastPid;
    static bool game;
    static DateTime lastRead;
    static readonly HashSet<string> games = new HashSet<string>();
    static string Normalize(string name)
    {
        return Regex.Replace(name.ToLowerInvariant(), @"[^\p{L}\p{N}]", "");
    }

    // Include local game names without publishing a user's library or storing it twice.
    static bool Listed(string process)
    {
        try
        {
            string data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string file = Path.Combine(data, "Start Menu Groups", "Popup", "Layout.xml");
            if (!File.Exists(file))
                file = Path.Combine(data, "App Grid", "Popup", "Layout.xml");
            if (!File.Exists(file))
                return false;
            DateTime stamp = File.GetLastWriteTimeUtc(file);
            if (lastRead != stamp)
            {
                var doc = new XmlDocument
                {
                    XmlResolver = null
                };
                doc.Load(file);
                games.Clear();
                foreach (XmlNode n in doc.SelectNodes("/Catalog/Apps/Item[Group='Games' and State='Grid']"))
                {
                    string name = n["Original"].InnerText;
                    string key = Normalize(name.Split('(')[0]);
                    if (key.Length > 2)
                        games.Add(key);
                    var initials = new StringBuilder();
                    foreach (var part in name.Split(' '))
                        if (part.Length > 0)
                            initials.Append(part[0]);
                    if (initials.Length >= 3)
                        games.Add(Normalize(initials.ToString()));
                    string path = n["File"].InnerText;
                    if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        games.Add(Normalize(Path.GetFileNameWithoutExtension(path)));
                }

                lastRead = stamp;
            }

            string id = Normalize(process);
            if (games.Contains(id))
                return true;
            foreach (var key in games)
                if (key.Length >= 5 && id.Contains(key))
                    return true;
        }
        catch (Exception)
        {
        }

        return false;
    }

    internal static bool IsGame(string title, string path, string cls)
    {
        title = title.ToLowerInvariant();
        path = path.ToLowerInvariant();
        cls = cls.ToLowerInvariant();
        if (cls == "unitywndclass" || cls == "unrealwindow" || cls == "valve001" || cls == "sdl_app")
            return true;
        string[] prefixes =
        {
            "wow",
            "tslgame",
            "pathofexile",
            "eurotrucks2",
            "worldofwarcraft",
            "starcraft",
            "warframe",
            "destiny2",
            "baldursgate",
            "bfv",
            "robloxplayerbeta",
            "cs2",
            "valorant",
            "fortniteclient",
            "overwatch",
            "diablo",
            "eldenring",
            "minecraft",
            "rocketleague",
            "bf2042",
            "r5apex",
            "gta5",
            "league of legends",
            "dota2",
            "cyberpunk2077",
            "helldivers2",
            "cod22",
            "cod23",
            "cod24",
            "wrath",
            "vrcompositor",
            "vrmonitor",
            "halflife",
            "hl2",
            "hlvr"
        };
        foreach (string name in prefixes)
            if (title.StartsWith(name, StringComparison.Ordinal))
                return true;
        if (title == "cod" || title.EndsWith("-shipping") || title.Contains("win64-shipping"))
            return true;
        foreach (string part in new[]
        {
            @"\steamapps\common\",
            @"\games\",
            @"\epic games\",
            @"\xboxgames\",
            @"\world of warcraft\",
            @"\gog games\",
            @"\game\binaries\",
            @"\gamepass\",
            @"\riot games\",
            @"\ea games\",
            @"\ubisoft game launcher\games\",
            @"\oculus\software\software\"
        }

        )
        {
            if (path.Contains(part) && !path.Contains(@"\epic games\launcher\"))
                return true;
        }

        return false;
    }

    internal static bool Block(bool force = false)
    {
        try
        {
            IntPtr w = GetForegroundWindow();
            if (w == IntPtr.Zero)
                return true;
            int mode;
            if (SHQueryUserNotificationState(out mode) == 0 && mode >= 1 && mode <= 4)
                return true;
            var text = new StringBuilder(160);
            GetClassName(w, text, text.Capacity);
            string cls = text.ToString();
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd")
                return false;
            Box b;
            var r = Forms.Screen.FromHandle(w).Bounds;
            if (GetWindowRect(w, out b) && b.left <= r.Left && b.top <= r.Top && b.right >= r.Right && b.bottom >= r.Bottom)
                return true;
            int pid;
            GetWindowThreadProcessId(w, out pid);
            if (pid <= 0)
                return true;
            if (force || previous != w || lastPid != pid)
            {
                using (var p = Process.GetProcessById(pid))
                {
                    string path = p.MainModule.FileName;
                    game = IsGame(p.ProcessName, path, cls) || Listed(p.ProcessName);
                    lastPid = pid;
                    previous = w;
                }
            }

            return game;
        }
        catch
        {
            return true;
        }
    }
}

sealed class GridKey : IDisposable
{
    static readonly string Prefix = ShortcutBinding.Prefix;
    const int Id = 0x40b8;
    public const string Label = "App Grid shortcut";
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mod, uint key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    delegate void WinEvent(IntPtr hook, uint what, IntPtr hwnd, int obj, int child, uint tid, uint time);
    [DllImport("user32.dll")]
    static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr dll, WinEvent callback, uint process, uint tid, uint flags);
    [DllImport("user32.dll")]
    static extern bool UnhookWinEvent(IntPtr hook);
    readonly HwndSource sink;
    readonly DispatcherTimer timer = new DispatcherTimer();
    readonly WinEvent changed;
    readonly IntPtr hook;
    readonly WindowsKey windows;
    Action recordWindows;
    readonly EventWaitHandle edit, stop, active, paused, conflict;
    bool registered, enabled, editing, closing;
    uint mod, vk;
    bool WindowsOnly { get { return mod == 0 && vk == WindowsTap.Left; } }
    Window config;
    readonly string target = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App Grid.exe");
    static EventWaitHandle Event(string name)
    {
        return new EventWaitHandle(false, EventResetMode.ManualReset, Prefix + name);
    }

    public GridKey(bool start, ShortcutBinding binding)
    {
        mod = binding.Modifiers;
        vk = binding.Key;
        enabled = start || binding.Enabled;
        windows = new WindowsKey(delegate
        {
            if (editing)
            {
                if (config != null && config.IsActive && recordWindows != null) recordWindows();
            }
            else if (WindowsOnly) OpenGrid();
        });
        sink = new HwndSource(new HwndSourceParameters("App Grid shortcut events") { ParentWindow = new IntPtr(-3), WindowStyle = 0, Width = 0, Height = 0 });
        sink.AddHook(Messages);
        edit = Event("Settings");
        stop = Event("Stop");
        active = Event("Registered");
        paused = Event("Suspended");
        conflict = Event("Conflict");
        stop.Reset();
        edit.Reset();
        active.Reset();
        paused.Reset();
        conflict.Reset();
        changed = delegate
        {
            if (!closing)
                Refresh();
        };
        // Release both kinds of shortcut as soon as a game takes focus.
        hook = SetWinEventHook(3, 3, IntPtr.Zero, changed, 0, 0, 0);
        timer.Interval = TimeSpan.FromMilliseconds(350);
        timer.Tick += delegate
        {
            if (stop.WaitOne(0))
            {
                Application.Current.Shutdown();
                return;
            }

            if (edit.WaitOne(0))
            {
                edit.Reset();
                Settings();
                return;
            }

            Refresh();
        };
        timer.Start();
        if (start) Refresh();
        else Application.Current.Dispatcher.BeginInvoke(new Action(Settings));
    }

    void Release()
    {
        windows.Stop();
        if (registered && !WindowsOnly)
            UnregisterHotKey(sink.Handle, Id);
        registered = false;
        active.Reset();
    }

    void Refresh()
    {
        if (closing || editing)
            return;
        if (!enabled)
        {
            Release();
            return;
        }

        var foreground = Gaming.GetForegroundWindow();
        if (Gaming.Block())
        {
            if (registered)
                Release();
            paused.Set();
            conflict.Reset();
            return;
        }

        paused.Reset();
        if (!registered || WindowsOnly)
        {
            registered = WindowsOnly ? windows.Listen(foreground) :
                RegisterHotKey(sink.Handle, Id, mod | 0x4000, vk);
            if (registered)
            {
                active.Set();
                conflict.Reset();
            }
            else
            {
                active.Reset();
                conflict.Set();
            }
        }
    }

    IntPtr Messages(IntPtr w, int msg, IntPtr wp, IntPtr lp, ref bool handled)
    {
        if (msg == 0x312 && wp.ToInt32() == Id)
        {
            handled = true;
            if (!WindowsOnly) OpenGrid();
        }
        return IntPtr.Zero;
    }

    void OpenGrid()
    {
        if (!registered || editing || !enabled || closing)
            return;
        if (Gaming.Block(true))
        {
            Release();
            paused.Set();
            return;
        }

        try
        {
            if (!LaunchSignal.Send(0) && File.Exists(target))
            {
                using (var p = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(target) }))
                {
                }
            }
        }
        catch
        {
            MessageBox.Show("Could not open App Grid.", Label);
        }
    }

    public void Dispose()
    {
        closing = true;
        timer.Stop();
        if (hook != IntPtr.Zero)
            UnhookWinEvent(hook);
        Release();
        sink.Dispose();
        foreach (var evt in new[]
        {
            edit,
            stop,
            active,
            paused,
            conflict
        }

        )
            evt.Dispose();
    }

    static Brush ColorBrush(string name)
    {
        return (Brush)new BrushConverter().ConvertFromString(name);
    }

    static TextBlock Text(string text, double size, string color)
    {
        return new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            FontSize = size,
            Foreground = ColorBrush(color),
            Margin = new Thickness(0, 0, 0, 12)
        };
    }

    static Button Button(string text, bool primary)
    {
        var b = new Button
        {
            Content = text,
            Height = 35,
            Width = 94,
            Cursor = Cursors.Hand,
            Background = ColorBrush(primary ? "#9ADAFF" : "#404048"),
            BorderThickness = new Thickness(0),
            Foreground = primary ? Brushes.Black : Brushes.White,
            Margin = new Thickness(0, 0, 8, 0)
        };
        b.MouseEnter += delegate
        {
            b.Foreground = Brushes.Black;
        };
        b.MouseLeave += delegate
        {
            b.Foreground = primary ? Brushes.Black : Brushes.White;
        };
        return b;
    }

    void Settings()
    {
        if (config != null)
        {
            config.Activate();
            return;
        }

        uint draftMod = mod, draftKey = vk;
        editing = true;
        Release();
        config = new Window
        {
            Title = Label,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = ColorBrush("#26262E"),
            FontFamily = new FontFamily("Segoe UI"),
            ResizeMode = ResizeMode.NoResize,
            Width = 423,
            SizeToContent = SizeToContent.Height,
            Topmost = true
        };
        var stack = new StackPanel
        {
            Margin = new Thickness(23, 21, 23, 20)
        };
        config.Content = stack;
        var title = Text("Open App Grid", 20, "#FFFFFF");
        title.FontWeight = FontWeights.SemiBold;
        stack.Children.Add(title);
        stack.Children.Add(Text("Tap either Windows key or press a shortcut with Ctrl or Alt, then select Save.", 13, "#DEDFE7"));
        var entry = Text(ShortcutBinding.KeyText(mod, vk), 18, "#C5E7FF");
        entry.Margin = new Thickness(12);
        entry.TextAlignment = TextAlignment.Center;
        var useWindows = Button("Use Windows key", false);
        useWindows.Width = 138;
        useWindows.Margin = new Thickness(10, 0, 0, 0);
        var shortcuts = new DockPanel { Margin = new Thickness(0, 0, 0, 13) };
        DockPanel.SetDock(useWindows, Dock.Right);
        shortcuts.Children.Add(useWindows);
        shortcuts.Children.Add(new Border { Child = entry, Background = ColorBrush("#19191F"), CornerRadius = new CornerRadius(7), BorderBrush = ColorBrush("#71BEEA"), BorderThickness = new Thickness(1) });
        stack.Children.Add(shortcuts);
        const string winHint = "Tapping Win opens App Grid instead of Start. Win+E and other shortcuts still work. Ctrl+Esc opens Start.";
        const string normalHint = "You can include Shift with Ctrl or Alt.";
        var status = Text(WindowsOnly ? winHint : normalHint, 13, "#C5E7FF");
        status.MinHeight = 38;
        stack.Children.Add(status);
        stack.Children.Add(Text("App Grid remembers this shortcut and pauses it in games and full-screen apps. Enable Start with Windows in General to use it at sign-in.", 13, "#D0CFDC"));
        recordWindows = delegate
        {
            draftMod = 0;
            draftKey = WindowsTap.Left;
            entry.Text = ShortcutBinding.KeyText(draftMod, draftKey);
            status.Text = winHint;
        };
        useWindows.Click += delegate { recordWindows(); };
        // While recording, a Win tap only updates the draft in this dialog.
        config.Activated += delegate { windows.Listen(new WindowInteropHelper(config).Handle); };
        config.Deactivated += delegate { windows.Stop(); };
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal
        };
        var save = Button("Save", true);
        var cancel = Button("Cancel", false);
        var off = Button("Turn off", false);
        save.IsDefault = true;
        cancel.IsCancel = true;
        row.Children.Add(save);
        row.Children.Add(cancel);
        row.Children.Add(off);
        stack.Children.Add(row);
        config.PreviewKeyDown += delegate (object sender, KeyEventArgs e)
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Escape)
            {
                e.Handled = true;
                config.Close();
                return;
            }

            if (key == Key.LWin || key == Key.RWin || (Keyboard.Modifiers & ModifierKeys.Windows) != 0)
                return;
            var m = (uint)Keyboard.Modifiers;
            if ((m & 3) == 0 || key == Key.LeftCtrl || key == Key.RightCtrl || key == Key.LeftAlt || key == Key.RightAlt || key == Key.LeftShift || key == Key.RightShift)
                return;
            if (key == Key.F4 && m == 1)
                return;
            e.Handled = true;
            int code = KeyInterop.VirtualKeyFromKey(key);
            if (code <= 0 || code == 123)
            {
                status.Text = "Choose a different combination.";
                return;
            }

            draftMod = m;
            draftKey = (uint)code;
            entry.Text = ShortcutBinding.KeyText(draftMod, draftKey);
            status.Text = normalHint;
        };
        save.Click += delegate
        {
            if (draftMod == 0)
            {
                if (!windows.Listen(new WindowInteropHelper(config).Handle))
                {
                    status.Text = "Windows key mapping is unavailable. Try a Ctrl or Alt shortcut.";
                    return;
                }
            }
            else if (!RegisterHotKey(sink.Handle, Id, draftMod | 0x4000, draftKey))
            {
                status.Text = "Windows could not register that combination. Choose another.";
                return;
            }
            else UnregisterHotKey(sink.Handle, Id);
            try { new ShortcutBinding(true, draftMod, draftKey).Save(); }
            catch (Exception e) { status.Text = "Could not save the shortcut. " + e.Message; return; }
            mod = draftMod;
            vk = draftKey;
            enabled = true;
            config.Close();
        };
        cancel.Click += delegate
        {
            config.Close();
        };
        off.Click += delegate
        {
            try { new ShortcutBinding(false, mod, vk).Save(); }
            catch (Exception e) { status.Text = "Could not turn off the shortcut. " + e.Message; return; }
            enabled = false;
            config.Close();
        };
        config.Closed += delegate
        {
            windows.Stop();
            recordWindows = null;
            config = null;
            editing = false;
            if (!enabled)
            {
                Application.Current.Shutdown();
                return;
            }

            Refresh();
        };
        config.Show();
        config.Activate();
    }

    [STAThread]
    public static void Main(string[] args)
    {
        bool restore = args.Length == 1 && args[0] == "--restore";
        bool start = restore || (args.Length == 1 && args[0] == "--enable");
        bool stopMode = args.Length == 1 && args[0] == "--stop";
        bool first;
        using (var mutex = new Mutex(true, Prefix + "Instance", out first))
        {
            if (!first)
            {
                EventWaitHandle ev;
                if (!start && EventWaitHandle.TryOpenExisting(Prefix + (stopMode ? "Stop" : "Settings"), out ev))
                {
                    using (ev)
                        ev.Set();
                }

                return;
            }

            try
            {
                if (stopMode)
                    return;
                var binding = ShortcutBinding.Read();
                if (restore && !binding.Enabled) return;
                var app = new Application
                {
                    ShutdownMode = ShutdownMode.OnExplicitShutdown
                };
                using (var grid = new GridKey(start, binding))
                    app.Run();
            }
            finally
            {
                mutex.ReleaseMutex();
            }
        }
    }
}
