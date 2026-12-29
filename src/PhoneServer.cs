// View-only LAN server for phones, compiled into HoKuaBoxMobile.exe (C# 5)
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
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    static extern int StrCmpLogicalW(string a, string b);
    static string key, page;
    public static string data; // desktop UserData, read only
    // shared folders: name shown on the phone, full path. Replaced as a whole on reload
    static volatile List<KeyValuePair<string, string>> shared = new List<KeyValuePair<string, string>>();

    // re-read folders.txt (written by the desktop window), so changes need no restart
    static void Reload()
    {
        try
        {
            string list = Path.Combine(Path.GetDirectoryName(page), "folders.txt");
            List<string> folders = new List<string>();
            if (File.Exists(list)) folders.AddRange(File.ReadAllLines(list, Encoding.UTF8));
            else
            {
                string json = File.ReadAllText(Path.Combine(data, "settings.json"), Encoding.UTF8);
                System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(json, "\"lastRoot\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
                if (m.Success) folders.Add(System.Text.RegularExpressions.Regex.Unescape(m.Groups[1].Value));
            }
            List<KeyValuePair<string, string>> next = new List<KeyValuePair<string, string>>();
            Dictionary<string, bool> used = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in folders)
            {
                if (line.Trim() == "" || !Directory.Exists(line.Trim())) continue;
                string full = Path.GetFullPath(line.Trim()).TrimEnd('\\');
                string leaf = full.EndsWith(":") ? full.TrimEnd(':') : Path.GetFileName(full), name = leaf;
                for (int i = 2; used.ContainsKey(name); i++) name = leaf + " (" + i + ")";
                used[name] = true;
                next.Add(new KeyValuePair<string, string>(name, full));
            }
            shared = next;
        }
        catch (Exception) { /* being saved right now: keep the old list */ }
    }

    static string Root(string name)
    {
        foreach (KeyValuePair<string, string> f in shared)
            if (f.Key.Equals(name, StringComparison.OrdinalIgnoreCase)) return f.Value;
        return null;
    }

    static string Names()
    {
        List<string> names = new List<string>();
        foreach (KeyValuePair<string, string> f in shared) names.Add(Js(f.Key));
        return "[" + string.Join(",", names.ToArray()) + "]";
    }

    public static void Run(string password, string html, int port)
    {
        key = password; page = html;
        Reload();
        TcpListener listener = new TcpListener(IPAddress.IPv6Any, port);
        listener.Server.DualMode = true; // .local names often resolve to IPv6 first
        listener.Start();
        while (true)
        {
            Thread t = new Thread(Serve);
            TcpClient client = listener.AcceptTcpClient();
            t.IsBackground = true;
            t.Start(client);
        }
    }

    static void Serve(object state)
    {
        try
        {
            using (TcpClient client = (TcpClient)state)
            using (NetworkStream net = client.GetStream())
            {
                client.ReceiveTimeout = 30000;
                client.NoDelay = true; // seeking: send the first bytes at once
                StreamReader reader = new StreamReader(net, Encoding.ASCII);
                while (true) // keep the connection for the next file
                {
                string first = reader.ReadLine(), line, range = null;
                if (first == null) return;
                while (!string.IsNullOrEmpty(line = reader.ReadLine()))
                    if (line.StartsWith("Range:", StringComparison.OrdinalIgnoreCase)) range = line.Substring(6).Trim();
                string[] parts = first.Split(' ');
                if (parts.Length != 3 || parts[0] != "GET" || !parts[1].StartsWith("/" + key + "/"))
                { Head(net, "403 Forbidden", "text/plain", 0, ""); return; }
                string url = parts[1].Substring(key.Length + 2);
                Reload(); // every request, so a removed folder is cut off at once
                if (url == "") Send(net, "text/html; charset=utf-8", File.ReadAllBytes(page));
                else if (url == "ho-kua-box.png") SendFile(net, Path.Combine(Path.GetDirectoryName(page), url), null); // home screen icon
                else if (System.Text.RegularExpressions.Regex.IsMatch(url, "^web/[a-z]+\\.(css|js)$")) // parts of app.html
                {
                    string part = Path.Combine(Path.GetDirectoryName(page), url);
                    if (File.Exists(part)) Send(net, (url.EndsWith(".css") ? "text/css" : "text/javascript") + "; charset=utf-8", File.ReadAllBytes(part));
                    else Head(net, "404 Not Found", "text/plain", 0, "");
                }
                else if (url == "roots")
                    Send(net, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(Names()));
                else if (url.StartsWith("list?p="))
                {
                    string dir = Safe(url.Substring(7));
                    if (url == "list?p=") // top level: the shared folders
                        Send(net, "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"root\":" + Js("\u597d\u770b\u6ac3") + ",\"dirs\":" + Names() + ",\"files\":[]}"));
                    else if (dir != null && Directory.Exists(dir)) Send(net, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(List(dir)));
                    else Head(net, "404 Not Found", "text/plain", 0, "");
                }
                else if (url == "font/iansui.woff2" || url == "font/huninn.woff2" || url == "font/lxgw-wenkai-tc.woff2")
                {
                    string font = Path.Combine(Path.GetDirectoryName(page), "fonts\\" + url.Substring(5)); // comes with the ZIP for other people
                    if (!File.Exists(font)) font = Path.Combine(data, "..\\app\\web\\fonts\\" + url.Substring(5));
                    if (File.Exists(font)) SendFile(net, font, null);
                    else Head(net, "404 Not Found", "text/plain", 0, "");
                }
                else if (url.StartsWith("c/"))
                {
                    string p = Safe(url.Substring(2));
                    string c = p == null ? null : Directory.Exists(p) ? Cover(p, 2) : File.Exists(p) ? Thumb(p) : null;
                    byte[] small = c == null ? null : Shrink(c);
                    if (small != null) Send(net, "image/jpeg", small);
                    else if (c != null) SendFile(net, c, null);
                    else Head(net, "404 Not Found", "text/plain", 0, "");
                }
                else if (url.StartsWith("f/"))
                {
                    string file = Safe(url.Substring(2));
                    if (file != null && File.Exists(file) && Type(file) != null) SendFile(net, file, range);
                    else Head(net, "404 Not Found", "text/plain", 0, "");
                }
                else Head(net, "404 Not Found", "text/plain", 0, "");
                }
            }
        }
        catch (Exception) { /* players drop connections when seeking */ }
    }

    // never leave the shared folders; the first part of the path is the folder name
    static string Safe(string encoded)
    {
        string rel = Uri.UnescapeDataString(encoded).Replace('/', '\\').Trim('\\');
        int cut = rel.IndexOf('\\');
        string root = Root(cut < 0 ? rel : rel.Substring(0, cut));
        if (root == null) return null;
        string full = Path.GetFullPath(root + "\\" + (cut < 0 ? "" : rel.Substring(cut + 1))).TrimEnd('\\');
        if (!full.Equals(root, StringComparison.OrdinalIgnoreCase) && !full.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) return null;
        return full.EndsWith(":") ? full + "\\" : full;
    }

    static string[] Sorted(string[] items) { Array.Sort(items, StrCmpLogicalW); return items; }

    static string List(string dir)
    {
        List<string> dirs = new List<string>(), files = new List<string>();
        foreach (string d in Sorted(Directory.GetDirectories(dir)))
        {
            // $RECYCLE.BIN and the like, when a whole drive is shared
            const FileAttributes system = FileAttributes.Hidden | FileAttributes.System;
            if ((File.GetAttributes(d) & system) == system) continue;
            dirs.Add(Js(Path.GetFileName(d))); // covers are looked up later, so the list shows at once
        }
        foreach (string f in Sorted(Directory.GetFiles(dir)))
        {
            string type = Type(f);
            if (type != null) files.Add("{\"n\":" + Js(Path.GetFileName(f)) + ",\"t\":\"" + type.Split('/')[0] + "\"}");
        }
        return "{\"root\":" + Js("\u597d\u770b\u6ac3") + ",\"dirs\":[" + string.Join(",", dirs.ToArray()) + "],\"files\":[" + string.Join(",", files.ToArray()) + "]}";
    }

    static string Js(string s) { return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""; }

    static void Send(Stream net, string type, byte[] body)
    {
        Head(net, "200 OK", type, body.Length, "");
        net.Write(body, 0, body.Length);
    }

    static void SendFile(Stream net, string file, string range)
    {
        using (FileStream source = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            long length = source.Length, start = 0, end = length - 1, a, b;
            bool partial = false;
            if (range != null && range.StartsWith("bytes="))
            {
                string[] r = range.Substring(6).Split('-');
                if (r.Length == 2 && r[0] == "" && long.TryParse(r[1], out b)) { start = Math.Max(0, length - b); partial = true; }
                else if (r.Length == 2 && long.TryParse(r[0], out a))
                { start = a; partial = true; if (long.TryParse(r[1], out b)) end = Math.Min(b, length - 1); }
            }
            if (partial && (start < 0 || start > end)) { Head(net, "416 Range Not Satisfiable", "text/plain", 0, "Content-Range: bytes */" + length + "\r\n"); return; }
            Head(net, partial ? "206 Partial Content" : "200 OK", Type(file), end - start + 1,
                partial ? "Content-Range: bytes " + start + "-" + end + "/" + length + "\r\n" : "");
            source.Position = start;
            byte[] buffer = new byte[65536];
            for (long left = end - start + 1; left > 0;)
            {
                int read = source.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
                if (read <= 0) break;
                net.Write(buffer, 0, read);
                left -= read;
            }
        }
    }

    static void Head(Stream net, string status, string type, long length, string extra)
    {
        if (type.StartsWith("image/") || type.StartsWith("font/")) extra += "Cache-Control: max-age=86400\r\n";
        else if (type.StartsWith("text/")) extra += "Cache-Control: no-cache\r\n"; // page, css and js always match
        byte[] head = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: " + type + "\r\nContent-Length: " + length +
            "\r\nAccept-Ranges: bytes\r\nConnection: keep-alive\r\n" + extra + "\r\n");
        net.Write(head, 0, head.Length);
    }

    // null = not a media file, never sent
    static string Type(string file)
    {
        switch (Path.GetExtension(file).ToLowerInvariant())
        {
            case ".woff2": return "font/woff2";
            case ".jpg": case ".jpeg": return "image/jpeg";
            case ".png": return "image/png";
            case ".webp": return "image/webp";
            case ".gif": return "image/gif";
            case ".bmp": return "image/bmp";
            case ".avif": return "image/avif";
            case ".mp4": case ".m4v": return "video/mp4";
            case ".mov": return "video/quicktime";
            case ".webm": return "video/webm";
            case ".mkv": return "video/x-matroska";
            case ".mp3": return "audio/mpeg";
            case ".m4a": return "audio/mp4";
            case ".flac": return "audio/flac";
            case ".wav": return "audio/wav";
            case ".ogg": case ".opus": return "audio/ogg";
            case ".aac": return "audio/aac";
            default: return null;
        }
    }
}
