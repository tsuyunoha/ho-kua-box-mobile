// Autostart, firewall, addresses, starting the server, rebuilding itself (C# 5)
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
    static bool Autostart()
    {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k.GetValue(Name_) != null;
    }
    static void SetAutostart(bool on)
    {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            if (on) k.SetValue(Name_, "\"" + Application.ExecutablePath + "\" /startup");
            else k.DeleteValue(Name_, false);
    }

    // Tailscale gives this computer an address in 100.64.0.0/10, reachable from anywhere
    static string AwayUrl()
    {
        try
        {
            foreach (IPAddress a in Dns.GetHostAddresses(Dns.GetHostName()))
            {
                byte[] b = a.GetAddressBytes();
                if (b.Length == 4 && b[0] == 100 && b[1] >= 64 && b[1] < 128)
                    return "http://" + a + ":8765/" + File.ReadAllText(Path.Combine(Dir, "key.txt")).Trim() + "/";
            }
        }
        catch { }
        return "";
    }

    // ---- firewall ----
    // asks for administrator rights once: opens port 8765 for this program, to the home network and Tailscale only
    const string Rule = Name_ + "-app";
    static void OpenFirewall()
    {
        try
        {
            if (RuleReady()) return;
            MessageBox.Show("接下來 Windows 會詢問權限，請按「是」，手機才連得到這台電腦。", Name_);
            using (Process p = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "/firewall")
                { Verb = "runas", UseShellExecute = true }))
                p.WaitForExit();
        }
        catch { } // refused: asked again next start
    }
    // the rule names the full path of this program, so it is needed again after the folder was moved
    static bool RuleReady()
    {
        using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\FirewallRules"))
        {
            if (k == null) return Netsh("show rule name=" + Rule) == 0;
            foreach (string name in k.GetValueNames())
            {
                string rule = Environment.ExpandEnvironmentVariables(k.GetValue(name) + "");
                if (rule.IndexOf("|Name=" + Rule + "|", StringComparison.OrdinalIgnoreCase) >= 0
                    && rule.IndexOf("|App=" + Application.ExecutablePath + "|", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
        }
        return false;
    }
    // runs elevated. Removing by program also clears a block rule left by a cancelled Windows prompt
    static void SetFirewall()
    {
        string program = " program=\"" + Application.ExecutablePath + "\"";
        Netsh("delete rule name=all dir=in" + program);
        Netsh("delete rule name=" + Rule); // the one for the old place of the folder
        Netsh("delete rule name=" + Name_); // the port rule of the earlier version
        Netsh("add rule name=" + Rule + " dir=in action=allow protocol=TCP localport=8765 remoteip=localsubnet,100.64.0.0/10 profile=any" + program);
    }
    static int Netsh(string arguments)
    {
        using (Process p = Process.Start(new ProcessStartInfo("netsh", "advfirewall firewall " + arguments)
            { UseShellExecute = false, CreateNoWindow = true }))
        {
            p.WaitForExit();
            return p.ExitCode;
        }
    }

    // the address of the network card that reaches the router; phones may not understand .local names
    static string LanHost()
    {
        foreach (System.Net.NetworkInformation.NetworkInterface n in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
        {
            if (n.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up || n.GetIPProperties().GatewayAddresses.Count == 0) continue;
            foreach (System.Net.NetworkInformation.UnicastIPAddressInformation a in n.GetIPProperties().UnicastAddresses)
                if (a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) return a.Address.ToString();
        }
        return Dns.GetHostName() + ".local";
    }

    // ---- server ----
    // runs inside this program (PhoneServer.cs); the background thread ends when the program quits
    void StartServer()
    {
        try
        {
            string file = Path.Combine(Dir, "key.txt"); // the passcode in the address
            if (!File.Exists(file) || File.ReadAllText(file).Trim() == "")
                File.WriteAllText(file, Guid.NewGuid().ToString("N").Substring(0, 8) + "\r\n");
            string key = File.ReadAllText(file).Trim();
            PhoneServer.data = Path.Combine(Dir, @"..\ho-kua-box\UserData");
            new Thread(delegate()
            {
                try { PhoneServer.Run(key, Path.Combine(Dir, "app.html"), 8765); }
                catch (Exception e) { ServerFailed(e); }
            }) { IsBackground = true }.Start();
        }
        catch (Exception e) { ServerFailed(e); }
    }
    static void ServerFailed(Exception e) { MessageBox.Show("手機連線功能啟動失敗：" + e.Message, Name_); }
    static string Address()
    {
        try { return "http://" + LanHost() + ":8765/" + File.ReadAllText(Path.Combine(Dir, "key.txt")).Trim() + "/"; }
        catch { return "啟動中…"; }
    }
    static string DesktopFolder()
    {
        try
        {
            Match m = Regex.Match(File.ReadAllText(Path.Combine(Dir, @"..\ho-kua-box\UserData\settings.json"), Encoding.UTF8), "\"lastRoot\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
            if (m.Success) return Regex.Unescape(m.Groups[1].Value);
        }
        catch { }
        return "";
    }

    // on start: if the source or icon is newer than this exe, rebuild and start the new one; a failed build keeps the old one
    static bool SelfUpdate()
    {
        string exe = Application.ExecutablePath, fresh = Path.Combine(Dir, Exe + ".new.exe");
        string source = Path.Combine(Dir, "src"), icon = Path.Combine(Dir, "ho-kua-box.ico");
        DateTime built = File.GetLastWriteTimeUtc(exe);
        if (!Directory.Exists(source)) return false;
        bool changed = File.GetLastWriteTimeUtc(icon) > built;
        foreach (string f in Directory.GetFiles(source, "*.cs")) changed |= File.GetLastWriteTimeUtc(f) > built;
        if (!changed) return false;
        ProcessStartInfo info = new ProcessStartInfo(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "csc.exe"),
            "/nologo /target:winexe /codepage:65001 /win32icon:ho-kua-box.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:" + Exe + ".new.exe src\\*.cs")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, WorkingDirectory = Dir };
        using (Process p = Process.Start(info))
        {
            string output = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0) { MessageBox.Show(output, "編譯失敗"); return false; }
        }
        try
        {
            string old = Path.Combine(Dir, Exe + ".old.exe");
            File.Delete(old);
            File.Move(exe, old);
            File.Move(fresh, exe);
        }
        catch { return false; }
        single.Dispose();
        Process.Start(exe, quiet ? "/startup" : "");
        return true;
    }
}
