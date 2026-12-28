using System;
using System.Windows.Input;
using Microsoft.Win32;

// Both executables use the same per-user value. Saving a shortcut never races
// a catalog scan or a pending edit to Layout.xml.
sealed class ShortcutBinding
{
    const string Settings = @"HKEY_CURRENT_USER\Software\ceLLro\App Grid";
    public static readonly string Prefix = @"Local\" + Environment.UserName + ".AppGrid.Key.";
    public readonly bool Enabled;
    public readonly uint Modifiers, Key;

    public ShortcutBinding(bool enabled, uint modifiers, uint key)
    {
        Enabled = enabled;
        Modifiers = modifiers;
        Key = key;
    }

    public static readonly ShortcutBinding Default = new ShortcutBinding(false, 2, 32);

    public static string KeyText(uint modifiers, uint key)
    {
        if (modifiers == 0 && (key == 0x5B || key == 0x5C)) return "Windows key";
        string name = KeyInterop.KeyFromVirtualKey((int)key).ToString();
        if (name.Length == 2 && name.StartsWith("D") && char.IsDigit(name[1])) name = name.Substring(1);
        return ((modifiers & 2) != 0 ? "Ctrl + " : "") + ((modifiers & 1) != 0 ? "Alt + " : "") +
            ((modifiers & 4) != 0 ? "Shift + " : "") + name;
    }

    // Bits 0-7 hold the virtual key, 8-10 the modifiers, and 16 the enabled flag.
    // An invalid value must never register an unmodified typing key at sign-in.
    internal int Value { get { return (Enabled ? 0x10000 : 0) | (int)(Modifiers << 8) | (int)Key; } }

    static bool Valid(uint m, uint key)
    {
        if (m == 0) return key == 0x5B;
        if (m > 7 || (m & 3) == 0 || key < 8 || key >= 0xFF || key == 0x5B || key == 0x5C ||
            key == 0x7B || key == 0x1B || (m == 1 && key == 0x73) ||
            (key >= 0x10 && key <= 0x12) || (key >= 0xA0 && key <= 0xA5)) return false;
        return KeyInterop.KeyFromVirtualKey((int)key) != System.Windows.Input.Key.None;
    }

    internal static ShortcutBinding Decode(object value)
    {
        if (!(value is int) || ((int)value & ~0x107FF) != 0) return Default;
        int data = (int)value;
        uint m = (uint)((data >> 8) & 7), key = (uint)(data & 255);
        if (!Valid(m, key)) return Default;
        return new ShortcutBinding((data & 0x10000) != 0, m, key);
    }

    public static ShortcutBinding Read()
    {
        try { return Decode(Registry.GetValue(Settings, "Shortcut", null)); }
        catch (UnauthorizedAccessException) { return Default; }
        catch (System.Security.SecurityException) { return Default; }
        catch (System.IO.IOException) { return Default; }
    }

    public void Save()
    {
        if (!Valid(Modifiers, Key)) throw new ArgumentException("Choose a different shortcut.");
        Registry.SetValue(Settings, "Shortcut", Value, RegistryValueKind.DWord);
    }
}
