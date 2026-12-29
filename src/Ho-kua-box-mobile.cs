// Tray window for the phone server, drawn like Claude-Manager. Built by build.bat with the C# 5 compiler that ships with Windows.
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

partial class App : Form
{
    const string Name_ = "Ho-kua-box-mobile", RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Exe = "HoKuaBoxMobile"; // file name of the program
    static readonly string Dir = Path.GetDirectoryName(Application.ExecutablePath);
    static Mutex single;
    static EventWaitHandle wake;
    static bool quiet; // started by Windows at logon: stay in the tray. Started by the user: show the window

    // window, panel, raise, line, text, dim, accent, button fill, text on fill
    static readonly string[] ThemeNames = { "松影", "深海", "米紙", "青瓷" };
    static readonly int[][] Themes = {
        new[] { 0x232624, 0x2b2f2c, 0x3a403b, 0x454b46, 0xcfcdc4, 0xa5a79e, 0xa3c4aa, 0x4b6954, 0xf0f4ee },
        new[] { 0x161d27, 0x1e2734, 0x2a3546, 0x344154, 0xd9e1ea, 0x94a3b5, 0x86b7dc, 0x86b7dc, 0x0f1b27 },
        new[] { 0xf3ede2, 0xfaf6ee, 0xe6dccb, 0xd8ccb8, 0x40382e, 0x6f6555, 0xa3622a, 0xa3622a, 0xfffaf2 },
        new[] { 0xebf0ed, 0xf7faf8, 0xd9e3dd, 0xc6d3cb, 0x2f3b35, 0x5b6a62, 0x3f7a60, 0x3f7a60, 0xf6fbf8 } };
    static readonly string[,] Fonts = { { "noto-sans-tc", "思源黑體" }, { "noto-serif-tc", "思源宋體" }, { "chocolate-classical-sans", "朱古力黑體" },
        { "cactus-classical-serif", "仙人掌明體" }, { "chiron-goround-tc", "昭源環方" }, { "huninn", "粉圓體" },
        { "lxgw-wenkai-tc", "霞鶩文楷" }, { "iansui", "芫荽" }, { "system-ui", "系統字型" } };

    class Spot { public Rectangle R; public Action Run; }
    readonly List<Spot> spots = new List<Spot>();
    int theme, size = 100, slide, trackX, trackW = 1;
    string font = "iansui", toast = "", away = "", lan = "";
    readonly List<string> folders = new List<string>(); // shared with the phone
    DateTime toastUntil;
    int scroll, rows = 1;
    bool prefs, quitting, sliding;
    float dpi = 1, shrink = 1; // shrink: smaller than chosen when the screen is too short
    bool[,] qr; // shown only while qrUrl is still the install address
    string qrUrl = "";
    Point mouse;
    Graphics g;
    NotifyIcon tray;
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr w, int msg, IntPtr wp, IntPtr lp);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr w, int attr, ref int value, int bytes);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr w);

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "/firewall") { SetFirewall(); return; } // the elevated copy of this program
        quiet = args.Length > 0 && args[0] == "/startup";
        bool first;
        single = new Mutex(true, Name_, out first);
        wake = new EventWaitHandle(false, EventResetMode.AutoReset, Name_ + "-show");
        if (!first) { if (!quiet) wake.Set(); return; } // already running: just show it
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        if (SelfUpdate()) return; // a newer build has been started
        App app = new App();
        Application.Run();
        GC.KeepAlive(app);
    }

    App()
    {
        Text = Name_;
        ShowInTaskbar = false; // not on the taskbar, not in Alt+Tab
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        ResizeRedraw = true;
        LoadPrefs();
        try { File.Delete(Path.Combine(Dir, Exe + ".old.exe")); } catch { }
        // replace the shortcut made by the earlier autostart.bat
        string old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "ho-kua-box-mobile.lnk");
        if (File.Exists(old)) { File.Delete(old); SetAutostart(true); }

        if (Autostart()) SetAutostart(true); // point it at this exe, which may have been renamed, with /startup

        Icon = MakeIcon();
        tray = new NotifyIcon { Icon = Icon, Text = Name_, Visible = true, ContextMenu = new ContextMenu() };
        tray.ContextMenu.MenuItems.Add("開啟", delegate { Open(); });
        tray.ContextMenu.MenuItems.Add("結束（手機會連不到）", delegate { Quit(); });
        tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Open(); };

        OpenFirewall();
        StartServer();
        LoadFolders();
        FindAddress();
        using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero)) dpi = screen.DpiX / 96f;
        Fit();
        int ticks = 0;
        timer.Interval = 500;
        timer.Tick += delegate
        {
            if (wake.WaitOne(0)) Open();
            if (Visible && ++ticks % 2 == 0) { FindAddress(); Invalidate(); }
            if (Visible && ticks % 20 == 1) ThreadPool.QueueUserWorkItem(CheckShare);
        };
        timer.Start();
        if (!quiet) Open();
    }

    // once a second, not on every repaint: listing the network cards is slow
    void FindAddress() { away = AwayUrl(); lan = Address(); }
    bool Everywhere { get { return away != "" && sharedIp != "" && lan.Contains("//" + sharedIp + ":"); } }

    // ---- window ----
    float K { get { return dpi * 1.2f * size / 100f * shrink; } }
    int S(float v) { return (int)(v * K + 0.5f); }
    void Fit()
    {
        Rectangle area = (IsHandleCreated ? Screen.FromControl(this) : Screen.PrimaryScreen).WorkingArea;
        shrink = 1;
        shrink = Math.Min(1f, area.Height / (K * 807)); // 767 + one folder row
        int room = (int)((area.Height / K - 767) / 40);
        rows = Math.Max(1, Math.Min(folders.Count, room)); // the rest is reached with the mouse wheel
        scroll = Math.Max(0, Math.Min(scroll, folders.Count - rows));
        MinimumSize = new Size(S(580), S(807));
        if (WindowState == FormWindowState.Maximized) return;
        // wide enough that no line of the instructions wraps, as far as the screen allows
        float longest = 0;
        using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
        using (Font text = new Font(Family(font), S(18), GraphicsUnit.Pixel))
        {
            screen.TextRenderingHint = TextRenderingHint.AntiAlias; // measure the way it is painted
            foreach (string step in Steps) longest = Math.Max(longest, screen.MeasureString(step, text).Width);
        }
        // Size, not ClientSize: the thick frame is all client area (see WndProc)
        Size = new Size(Math.Min(area.Width, Math.Max(S(716), (int)longest + S(80))), S(767 + 40 * rows));
        if (Visible && Right > area.Right) Left = Math.Max(area.Left, area.Right - Width);
        if (Visible && Bottom > area.Bottom) Top = Math.Max(area.Top, area.Bottom - Height);
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        scroll = Math.Max(0, Math.Min(scroll - Math.Sign(e.Delta), folders.Count - rows));
        Invalidate();
    }
    void Open() { Show(); Activate(); }
    void Tuck() { Hide(); }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2; // rounded corners (Windows 11)
        DwmSetWindowAttribute(Handle, 33, ref round, 4);
        int none = -2; // no system border, OnPaint draws its own
        DwmSetWindowAttribute(Handle, 34, ref none, 4);
    }
    protected override CreateParams CreateParams
    {
        get { CreateParams p = base.CreateParams; p.Style |= 0x40000; return p; } // WS_THICKFRAME, as in Claude-Manager
    }
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!quitting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Tuck(); }
        else tray.Visible = false;
        base.OnFormClosing(e);
    }
    void Quit() { quitting = true; tray.Visible = false; Application.Exit(); }
    void Zoom()
    {
        Screen s = Screen.FromControl(this);
        Rectangle area = s.WorkingArea;
        area.Offset(-s.Bounds.X, -s.Bounds.Y);
        MaximizedBounds = area;
        WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x83) // WM_NCCALCSIZE: no system frame; stay inside the work area when maximized
        {
            if (m.WParam != IntPtr.Zero && IsZoomed(m.HWnd))
            {
                Rectangle a = Screen.FromHandle(m.HWnd).WorkingArea;
                int[] r = { a.Left, a.Top, a.Right, a.Bottom };
                Marshal.Copy(r, 0, m.LParam, 4);
            }
            m.Result = IntPtr.Zero;
            return;
        }
        if (m.Msg == 0x86) m.LParam = (IntPtr)(-1); // WM_NCACTIVATE: no frame repaint on focus changes
        base.WndProc(ref m);
        if (m.Msg != 0x84 || WindowState == FormWindowState.Maximized) return; // resize by the edges
        Point p = PointToClient(Cursor.Position);
        int e = S(6), x = p.X < e ? 1 : p.X >= Width - e ? 2 : 0, y = p.Y < e ? 3 : p.Y >= Height - e ? 6 : 0;
        if (x + y > 0) m.Result = (IntPtr)(9 + x + y); // HTLEFT (10) ... HTBOTTOMRIGHT (17)
    }

    // ---- mouse ----
    Spot At(Point p) { return spots.Find(delegate(Spot s) { return s.R.Contains(p); }); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (prefs && new Rectangle(trackX - S(7), S(78), trackW + S(14), S(22)).Contains(e.Location)) { sliding = true; OnMouseMove(e); }
        else if (At(e.Location) == null) { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); } // drag
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        mouse = e.Location;
        if (sliding) slide = Math.Max(80, Math.Min(140, 80 + ((e.X - trackX) * 60 / trackW + 2) / 5 * 5));
        Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (sliding) { sliding = false; size = slide; Fit(); Save(); }
        else { Spot s = At(e.Location); if (s != null) s.Run(); }
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) { mouse = new Point(-1, -1); Invalidate(); }

    // ---- shared folders ----
    static string FolderFile { get { return Path.Combine(Dir, "folders.txt"); } }
    void LoadFolders()
    {
        try
        {
            // first run: start with the folder open in the desktop app
            string[] lines = File.Exists(FolderFile) ? File.ReadAllLines(FolderFile, Encoding.UTF8) : new[] { DesktopFolder() };
            foreach (string line in lines) if (line.Trim() != "") folders.Add(line.Trim());
        }
        catch { }
    }
    void PickFolder(int at)
    {
        string picked;
        using (FolderBrowserDialog d = new FolderBrowserDialog { Description = "選擇要給手機看的資料夾", SelectedPath = at < 0 ? "" : folders[at] })
        {
            if (d.ShowDialog(this) != DialogResult.OK || folders.Contains(d.SelectedPath)) return;
            picked = d.SelectedPath;
        }
        if (at < 0) { folders.Add(picked); scroll = folders.Count; Changed("已新增資料夾"); }
        else { folders[at] = picked; Changed("已更換，手機看不到原本的資料夾了"); }
    }
    // saved at once: the server re-reads the list on every request
    void Changed(string message)
    {
        try { File.WriteAllLines(FolderFile, folders.ToArray()); toast = message; }
        catch (Exception e) { toast = ""; MessageBox.Show(e.Message, "存檔失敗"); }
        toastUntil = DateTime.UtcNow.AddSeconds(4);
        Fit();
        Invalidate();
    }

    // ---- settings ----
    void Save()
    {
        try { File.WriteAllText(Path.Combine(Dir, "gui.ini"), theme + " " + font + " " + size); } catch { }
    }
    void LoadPrefs()
    {
        try
        {
            string[] p = File.ReadAllText(Path.Combine(Dir, "gui.ini")).Split(' ');
            theme = int.Parse(p[0]) % 4;
            for (int i = 0; i < 9; i++) if (Fonts[i, 0] == p[1]) font = p[1];
            size = Math.Max(80, Math.Min(140, int.Parse(p[2])));
        }
        catch { }
    }

    static Icon MakeIcon()
    {
        try { return new Icon(Path.Combine(Dir, "ho-kua-box.ico"), SystemInformation.SmallIconSize); }
        catch { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
    }
}
