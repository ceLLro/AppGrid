using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Threading;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;

// A second click signals the existing UI process before WPF or the catalog need to load.
static class Popup
{
    const string Name = LaunchSignal.Name;
    static readonly string[] Commands =
    {
        "",
        "--options",
        "--quit",
        "Launchers",
        "Games",
        "VR & Mods",
        "Programs",
        "Media",
        "Dev Tools",
        "Utilities",
        "PC Tools",
        SignIn.Argument
    };
    [STAThread]
    public static void Main(string[] args)
    {
        int index = args.Length == 0 ? 0 : Math.Max(0, Array.FindIndex(Commands, s => string.Equals(s, args[0], StringComparison.OrdinalIgnoreCase)));
        bool primary;
        using (var mutex = new Mutex(true, Name + "Instance", out primary))
        {
            if (!primary)
            {
                if (Commands[index] == SignIn.Argument) return;
                for (int attempt = 0; attempt < 35; attempt++)
                {
                    if (LaunchSignal.Send(index))
                        return;
                    Thread.Sleep(20);
                }

                return;
            }

            if (index == 2)
                return;
            using (var owner = MemoryMappedFile.CreateOrOpen(Name + "Owner", 4))
            {
                using (var view = owner.CreateViewAccessor())
                    view.Write(0, Process.GetCurrentProcess().Id);
                var signals = Commands.Select((key, i) => new EventWaitHandle(false, EventResetMode.AutoReset, Name + i)).ToArray();
                try
                {
                    new Host().Run(Commands[index], signals, Commands);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "App Grid", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                finally
                {
                    foreach (var signal in signals)
                        signal.Dispose();
                }
            }
        }
    }
}

sealed class Host
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SetCurrentProcessExplicitAppUserModelID(string appId);
    readonly Application app = new Application
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown
    };
    Catalog book;
    Menu menu;
    Options editor;
    DateTime scanned = DateTime.MinValue;
    DateTime packageScan = DateTime.MinValue;
    bool scanning;
    public void Run(string command, EventWaitHandle[] signals, string[] commands)
    {
        SetCurrentProcessExplicitAppUserModelID("AppGrid.Launcher");
        book = Catalog.Read();
        var listener = new Thread(delegate ()
        {
            try
            {
                while (true)
                {
                    string incoming = commands[WaitHandle.WaitAny(signals)];
                    if (app.Dispatcher.HasShutdownStarted)
                        return;
                    app.Dispatcher.BeginInvoke(new Action(() => Open(incoming)));
                }
            }
            catch (ObjectDisposedException)
            {
            }
        })
        {
            IsBackground = true,
            Name = "Launch requests"
        };
        listener.Start();
        // Sign-in starts the host quietly. Explicit opens show the grid first.
        if (command != SignIn.Argument) Open(command);
        app.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
        {
            try { SignIn.RestoreShortcut(); }
            catch (Exception e) { Trace.TraceWarning("Could not restore App Grid shortcut. " + e.Message); }
            if (command == SignIn.Argument) CheckExit();
        }));
        app.Run();
    }

    void Open(string command)
    {
        if (command == "--quit")
        {
            if (editor == null)
                app.Shutdown();
            else
                editor.Activate();
            return;
        }

        if (editor != null)
        {
            if (editor.WindowState == WindowState.Minimized)
                editor.WindowState = WindowState.Normal;
            editor.Activate();
            return;
        }

        if (command == "--options")
        {
            ShowOptions(null);
            if (menu != null)
                menu.Close();
            return;
        }

        int group = book.Groups.FindIndex(g => g.Id.Equals(command, StringComparison.OrdinalIgnoreCase));
        var old = menu;
        var next = new Menu(book, group);
        menu = next;
        next.Edit = ShowOptions;
        next.CommitDrop = move =>
        {
            var result = move.Commit(book);
            if (result != null) book = result.Model;
            return result;
        };
        next.Closed += delegate
        {
            if (menu == next)
                menu = null;
            CheckExit();
        };
        if (old != null)
            old.Close();
        next.Show();
        if ((book.Auto || !book.Initialized) && (DateTime.UtcNow - scanned).TotalSeconds > 3)
            app.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Scan));
    }

    void CheckExit()
    {
        if (!book.Warm && menu == null && editor == null && !scanning)
            app.Shutdown();
    }

    void Scan()
    {
        if (scanning || editor != null || app.Dispatcher.HasShutdownStarted)
            return;
        scanning = true;
        var model = book.Copy();
        bool packages = !book.PackagesInitialized || (DateTime.UtcNow - packageScan).TotalSeconds >= 60;
        var worker = new Thread(delegate ()
        {
            bool changed = false;
            string error = null;
            try
            {
                if (Discovery.Scan(model, packages) > 0)
                    changed = model.Save(true);
            }
            catch (Exception e)
            {
                error = e.Message;
            }

            app.Dispatcher.BeginInvoke(new Action(delegate
            {
                scanning = false;
                scanned = DateTime.UtcNow;
                if (packages && error == null) packageScan = scanned;
                if (changed && model.Revision > book.Revision)
                {
                    book = model;
                    if (menu != null)
                        menu.Rebind(model);
                    if (editor != null)
                        editor.MergeNew(model.Copy());
                }

                if (error != null && editor != null)
                    editor.Note(error);
                CheckExit();
            }));
        })
        {
            IsBackground = true,
            Name = "App discovery"
        };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
    }

    void ShowOptions(string group, string file = null)
    {
        editor = new Options(book.Copy(), group, file);
        var win = editor;
        win.Closed += delegate
        {
            editor = null;
            if (win.Saved)
            {
                book = win.Model;
                scanned = DateTime.MinValue;
            }

            if (win.Quit)
            {
                app.Shutdown();
                return;
            }

            if (win.Saved)
                Open("");
            else
                CheckExit();
        };
        win.Show();
        win.Activate();
    }
}
