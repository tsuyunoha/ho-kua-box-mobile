# View-only LAN server for phones. ASCII only (PowerShell 5.1 reads BOM-less files as ANSI).
$settings = Join-Path $PSScriptRoot '..\ho-kua-box\UserData\settings.json'
$root = (Get-Content -Raw -Encoding UTF8 $settings | ConvertFrom-Json).lastRoot
if (-not $root -or -not (Test-Path -LiteralPath $root)) { Write-Host "Folder not found: $root"; exit 1 }
# password is created once, so the home screen icon keeps working
$keyFile = Join-Path $PSScriptRoot 'key.txt'
if (-not (Test-Path $keyFile)) { [guid]::NewGuid().ToString('N').Substring(0, 8) | Set-Content $keyFile }
$key = (Get-Content $keyFile -TotalCount 1).Trim()

Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

public static class PhoneServer
{
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    static extern int StrCmpLogicalW(string a, string b);
    static string root, key, page;

    public static void Run(string folder, string password, string html, int port)
    {
        root = Path.GetFullPath(folder).TrimEnd('\\'); key = password; page = html;
        TcpListener listener = new TcpListener(IPAddress.Any, port);
        listener.Start();
        Console.WriteLine("Folder: " + root);
        Console.WriteLine("Open on your phone (same Wi-Fi):");
        foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (n.OperationalStatus != OperationalStatus.Up || n.GetIPProperties().GatewayAddresses.Count == 0) continue;
            foreach (UnicastIPAddressInformation a in n.GetIPProperties().UnicastAddresses)
                if (a.Address.AddressFamily == AddressFamily.InterNetwork)
                    Console.WriteLine("  http://" + a.Address + ":" + port + "/" + key + "/");
        }
        Console.WriteLine("Fixed address (try this first, works even if the IP changes):");
        Console.WriteLine("  http://" + Dns.GetHostName() + ".local:" + port + "/" + key + "/");
        Console.WriteLine("Close this window to stop.");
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
                StreamReader reader = new StreamReader(net, Encoding.ASCII);
                string first = reader.ReadLine(), line, range = null;
                if (first == null) return;
                while (!string.IsNullOrEmpty(line = reader.ReadLine()))
                    if (line.StartsWith("Range:", StringComparison.OrdinalIgnoreCase)) range = line.Substring(6).Trim();
                string[] parts = first.Split(' ');
                if (parts.Length != 3 || parts[0] != "GET" || !parts[1].StartsWith("/" + key + "/"))
                { Head(net, "403 Forbidden", "text/plain", 0, ""); return; }
                string url = parts[1].Substring(key.Length + 2);
                if (url == "") Send(net, "text/html; charset=utf-8", File.ReadAllBytes(page));
                else if (url.StartsWith("list?p="))
                {
                    string dir = Safe(url.Substring(7));
                    if (dir != null && Directory.Exists(dir)) Send(net, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(List(dir)));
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
        catch (Exception) { /* players drop connections when seeking */ }
    }

    // never leave the library folder
    static string Safe(string encoded)
    {
        string rel = Uri.UnescapeDataString(encoded).Replace('/', '\\').Trim('\\');
        string full = Path.GetFullPath(Path.Combine(root, rel)).TrimEnd('\\');
        return full.Equals(root, StringComparison.OrdinalIgnoreCase) || full.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase) ? full : null;
    }

    static string[] Sorted(string[] items) { Array.Sort(items, StrCmpLogicalW); return items; }

    static string Cover(string dir, int depth)
    {
        try
        {
            foreach (string f in Sorted(Directory.GetFiles(dir)))
                if (Type(f) != null && Type(f).StartsWith("image/")) return f;
            if (depth > 0)
                foreach (string d in Sorted(Directory.GetDirectories(dir)))
                { string c = Cover(d, depth - 1); if (c != null) return c; }
        }
        catch (Exception) { }
        return null;
    }

    static string List(string dir)
    {
        List<string> dirs = new List<string>(), files = new List<string>();
        foreach (string d in Sorted(Directory.GetDirectories(dir)))
        {
            string c = Cover(d, 2);
            dirs.Add("{\"n\":" + Js(Path.GetFileName(d)) + ",\"c\":" + (c == null ? "null" : Js(c.Substring(root.Length + 1).Replace('\\', '/'))) + "}");
        }
        foreach (string f in Sorted(Directory.GetFiles(dir)))
        {
            string type = Type(f);
            if (type != null) files.Add("{\"n\":" + Js(Path.GetFileName(f)) + ",\"t\":\"" + type.Split('/')[0] + "\"}");
        }
        return "{\"dirs\":[" + string.Join(",", dirs.ToArray()) + "],\"files\":[" + string.Join(",", files.ToArray()) + "]}";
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
        byte[] head = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: " + type + "\r\nContent-Length: " + length +
            "\r\nAccept-Ranges: bytes\r\nConnection: close\r\n" + extra + "\r\n");
        net.Write(head, 0, head.Length);
    }

    // null = not a media file, never sent
    static string Type(string file)
    {
        switch (Path.GetExtension(file).ToLowerInvariant())
        {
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
'@

[PhoneServer]::Run($root, $key, (Join-Path $PSScriptRoot 'app.html'), 8765)
