using System;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Threading;

static class LaunchSignal
{
    public const string Name = @"Local\AppGrid.Launcher.v1.";
    [DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int pid);
    public static bool Send(int index)
    {
        EventWaitHandle ev;
        if (!EventWaitHandle.TryOpenExisting(Name + index, out ev))
            return false;
        using (ev)
        {
            try
            {
                using (var map = MemoryMappedFile.OpenExisting(Name + "Owner", MemoryMappedFileRights.Read))
                using (var view = map.CreateViewAccessor(0, 4, MemoryMappedFileAccess.Read))
                    AllowSetForegroundWindow(view.ReadInt32(0));
            }
            catch (System.IO.IOException)
            {
            }

            return ev.Set();
        }
    }
}
