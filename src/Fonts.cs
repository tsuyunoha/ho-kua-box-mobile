// Fonts of the desktop window (C# 5)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

partial class App
{
    // ---- Claude-Manager's woff2 fonts, unpacked by DirectWrite ----
    [DllImport("dwrite.dll")] static extern int DWriteCreateFactory(int type, ref Guid iid, out IntPtr factory);
    delegate int Unpack(IntPtr self, int container, byte[] data, uint size, out IntPtr stream);
    delegate int GetSize(IntPtr self, out ulong size);
    delegate int ReadPart(IntPtr self, out IntPtr start, ulong offset, ulong size, out IntPtr context);
    static readonly Dictionary<string, FontFamily> loaded = new Dictionary<string, FontFamily>();
    static readonly List<PrivateFontCollection> kept = new List<PrivateFontCollection>();

    static T Method<T>(IntPtr com, int index)
    {
        IntPtr p = Marshal.ReadIntPtr(Marshal.ReadIntPtr(com), index * IntPtr.Size);
        return (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T));
    }
    static FontFamily Family(string name)
    {
        FontFamily result;
        if (loaded.TryGetValue(name, out result)) return result;
        try
        {
            string path = Path.Combine(Dir, @"fonts\" + name + ".woff2"); // comes with the ZIP for other people
            if (!File.Exists(path)) path = Path.Combine(Dir, @"..\claude-manager\fonts\" + name + ".woff2");
            if (!File.Exists(path)) path = Path.Combine(Dir, @"..\ho-kua-box\app\web\fonts\" + name + ".woff2");
            byte[] data = File.ReadAllBytes(path);
            Guid iid = new Guid("958DB99A-BE2A-4F09-AF7D-65189803D1D3"); // IDWriteFactory5
            IntPtr factory, stream, start, context;
            ulong length;
            Marshal.ThrowExceptionForHR(DWriteCreateFactory(0, ref iid, out factory));
            Marshal.ThrowExceptionForHR(Method<Unpack>(factory, 47)(factory, 2, data, (uint)data.Length, out stream));
            Marshal.ThrowExceptionForHR(Method<GetSize>(stream, 5)(stream, out length));
            Marshal.ThrowExceptionForHR(Method<ReadPart>(stream, 3)(stream, out start, 0, length, out context));
            PrivateFontCollection fonts = new PrivateFontCollection();
            fonts.AddMemoryFont(start, (int)length);
            kept.Add(fonts); // the stream stays open: GDI+ reads from its memory
            result = fonts.Families[0];
        }
        catch { result = new FontFamily("Microsoft JhengHei UI"); }
        return loaded[name] = result;
    }
}
