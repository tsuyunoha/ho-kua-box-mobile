// Covers for the phone: which picture stands for a folder or video, made small (C# 5)
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

public static partial class PhoneServer
{
    static string Cover(string dir, int depth)
    {
        try
        {
            foreach (string f in Sorted(Directory.GetFiles(dir)))
                if (Type(f) != null && Type(f).StartsWith("image/")) return f;
            foreach (string f in Sorted(Directory.GetFiles(dir)))
            { string t = Thumb(f); if (t != null) return t; }
            if (depth > 0)
                foreach (string d in Sorted(Directory.GetDirectories(dir)))
                { string c = Cover(d, depth - 1); if (c != null) return c; }
        }
        catch (Exception) { }
        return null;
    }

    static Dictionary<string, byte[]> shrunk = new Dictionary<string, byte[]>();

    // small covers, kept in memory only; null = send the original
    static byte[] Shrink(string file)
    {
        byte[] result;
        string id = file + "|" + File.GetLastWriteTimeUtc(file).Ticks; // a replaced cover is made again
        lock (shrunk) if (shrunk.TryGetValue(id, out result)) return result;
        try
        {
            using (FileStream s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (System.Drawing.Image img = System.Drawing.Image.FromStream(s))
            {
                if (img.Width > 320)
                    using (System.Drawing.Bitmap small = new System.Drawing.Bitmap(img, 320, img.Height * 320 / img.Width))
                    using (MemoryStream m = new MemoryStream())
                    { small.Save(m, System.Drawing.Imaging.ImageFormat.Jpeg); result = m.ToArray(); }
            }
        }
        catch (Exception) { }
        lock (shrunk)
        {
            if (shrunk.Count >= 2000) shrunk.Clear(); // keeps memory use bounded
            shrunk[id] = result;
        }
        return result;
    }

    static string Hash(string text)
    {
        using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text)), 0, 8).Replace("-", "").ToLowerInvariant();
    }

    // same naming as the desktop app: cover chosen by the user first, then the automatic one
    static string Thumb(string file)
    {
        string type = Type(file);
        if (type == null || !type.StartsWith("video/")) return null;
        FileInfo info = new FileInfo(file);
        string name = Hash(info.Length + "|" + info.LastWriteTimeUtc.Ticks) + ".jpg";
        string custom = Path.Combine(data, "covers", name);
        if (File.Exists(custom)) return custom;
        // the desktop app keeps one thumbs folder per library
        string thumbs = Path.Combine(data, "cache", "thumbs");
        if (Directory.Exists(thumbs))
            foreach (string d in Directory.GetDirectories(thumbs))
                if (File.Exists(Path.Combine(d, name))) return Path.Combine(d, name);
        return null;
    }
}
