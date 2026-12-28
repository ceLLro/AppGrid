using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;

// Track only the two Windows keys and whether the current press became a chord.
// In particular, auto-repeat must not turn a chord back into a tap.
sealed class WindowsTap
{
    public const int Left = 0x5B, Right = 0x5C;
    int held;
    bool candidate;

    public void Reset()
    {
        held = 0;
        candidate = false;
    }

    public bool Update(int key, bool down, bool eligible)
    {
        int side = key == Left ? 1 : key == Right ? 2 : 0;
        if (side == 0)
        {
            candidate = false;
            return false;
        }
        if (down)
        {
            if ((held & side) == 0)
                candidate = held == 0 && eligible;
            held |= side;
            return false;
        }
        bool tap = candidate && held == side && eligible;
        held &= ~side;
        candidate = false;
        return tap;
    }
}

// RegisterHotKey handles ordinary shortcuts. Only a standalone Windows key
// needs to distinguish the release from a Windows shortcut before Start opens.
sealed class WindowsKey
{
    const int KeyboardHook = 13, KeyDown = 0x100, SystemKeyDown = 0x104;
    const uint Extended = 1, KeyUp = 2;
    const ushort Mask = 0xFF;
    delegate IntPtr KeyboardProc(int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr SetWindowsHookEx(int type, KeyboardProc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")]
    static extern bool UnhookWindowsHookEx(IntPtr handle);
    [DllImport("user32.dll")]
    static extern IntPtr CallNextHookEx(IntPtr handle, int code, IntPtr message, IntPtr data);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]
    static extern uint SendInput(uint count, Input[] events, int size);

    // INPUT contains a union whose largest member is MOUSEINPUT (32 bytes on x64).
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct Input
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public ushort Key;
        [FieldOffset(10)] public ushort Scan;
        [FieldOffset(12)] public uint Flags;
    }

    readonly WindowsTap tap = new WindowsTap();
    readonly KeyboardProc callback;
    readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
    readonly Action activate;
    IntPtr hook, foreground;
    int generation;

    public WindowsKey(Action action)
    {
        activate = action;
        callback = OnKey;
    }

    public bool Listen(IntPtr window)
    {
        if (window == IntPtr.Zero) { Stop(); return false; }
        if (foreground != window)
        {
            generation++;
            tap.Reset();
            foreground = window;
        }
        if (hook == IntPtr.Zero)
            hook = SetWindowsHookEx(KeyboardHook, callback, GetModuleHandle(null), 0);
        return hook != IntPtr.Zero;
    }

    public void Stop()
    {
        generation++;
        foreground = IntPtr.Zero;
        tap.Reset();
        if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
        hook = IntPtr.Zero;
    }

    static bool NoModifiers()
    {
        return GetAsyncKeyState(0x10) >= 0 && GetAsyncKeyState(0x11) >= 0 &&
            GetAsyncKeyState(0x12) >= 0; // Shift, Ctrl, Alt held before Win
    }

    static bool ReleaseWithoutStart(int key)
    {
        // The real down event always passes through so Win+E, Win+L, etc.
        // work normally. For a tap, mark Win as used with an inert key pair
        // and release the same side in one batch. Never leave Win held if
        // Windows rejects the batch (e.g. at an elevated window).
        var inputs = new[] {
            new Input { Type = 1, Key = Mask },
            new Input { Type = 1, Key = Mask, Flags = KeyUp },
            new Input { Type = 1, Key = (ushort)key, Scan = (ushort)key, Flags = Extended | KeyUp }
        };
        return SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input))) == inputs.Length;
    }

    IntPtr OnKey(int code, IntPtr message, IntPtr data)
    {
        if (code == 0 && hook != IntPtr.Zero)
        {
            int key = Marshal.ReadInt32(data);
            bool down = message.ToInt32() == KeyDown || message.ToInt32() == SystemKeyDown;
            bool eligible = (key == WindowsTap.Left || key == WindowsTap.Right) &&
                Gaming.GetForegroundWindow() == foreground && NoModifiers();
            if (tap.Update(key, down, eligible) && ReleaseWithoutStart(key))
            {
                // The replacement release cannot match again because Update
                // has cleared the candidate. Keep I/O out of the callback.
                int current = generation;
                dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate
                {
                    if (current == generation && foreground == Gaming.GetForegroundWindow()) activate();
                }));
                return new IntPtr(1);
            }
        }
        return CallNextHookEx(hook, code, message, data);
    }
}
