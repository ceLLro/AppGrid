using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Interop;

public static class Icons
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct FileInfoW
    {
        public IntPtr Icon;
        public int Index;
        public uint Attr;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string Type;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(string path, uint attribs, ref FileInfoW info, uint cb, uint flags);
    [DllImport("shell32.dll", EntryPoint = "SHGetImageList")]
    static extern int GetList(int size, ref Guid iid, out IntPtr list);
    [DllImport("comctl32.dll")]
    static extern IntPtr ImageList_GetIcon(IntPtr list, int index, int flags);
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);
    static IntPtr large, regular;
    static Icons()
    {
        Guid iid = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950");
        GetList(2, ref iid, out large);
        GetList(0, ref iid, out regular);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHParseDisplayName(string name, IntPtr context, out IntPtr pidl, uint attrIn, IntPtr attrOut);
    [DllImport("shell32.dll", EntryPoint = "SHGetFileInfoW")]
    static extern IntPtr GetInfo(IntPtr pidl, uint attribs, ref FileInfoW info, uint cb, uint flags);
    public static BitmapSource Get(string path)
    {
        FileInfoW info = new FileInfoW();
        if (path.StartsWith(@"shell:AppsFolder\", StringComparison.OrdinalIgnoreCase))
        {
            IntPtr pidl;
            if (SHParseDisplayName(path, IntPtr.Zero, out pidl, 0, IntPtr.Zero) != 0 || pidl == IntPtr.Zero)
                return null;
            try
            {
                if (GetInfo(pidl, 0, ref info, (uint)Marshal.SizeOf(info), 0x4008) == IntPtr.Zero)
                    return null;
            }
            finally
            {
                Marshal.FreeCoTaskMem(pidl);
            }
        }
        else if (SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf(info), 0x4000) == IntPtr.Zero)
            return null;
        IntPtr icon = large == IntPtr.Zero ? IntPtr.Zero : ImageList_GetIcon(large, info.Index, 1);
        if (icon == IntPtr.Zero && regular != IntPtr.Zero)
            icon = ImageList_GetIcon(regular, info.Index, 1);
        if (icon == IntPtr.Zero)
            return null;
        try
        {
            var b = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            b.Freeze();
            return b;
        }
        finally
        {
            DestroyIcon(icon);
        }
    }

    public static void Cache(string path, string file)
    {
        BitmapSource b = Get(path);
        if (b == null)
            throw new IOException("No icon for " + path);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(b));
        using (var stream = File.Create(file))
            encoder.Save(stream);
    }
}
