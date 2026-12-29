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

// Small QR encoder (bytes, level L, versions 1-5 = up to 106 bytes), so the address never leaves this computer
static class Qr
{
    static int Mul(int a, int b)
    {
        int z = 0;
        for (int i = 7; i >= 0; i--) z = (z << 1) ^ ((z >> 7) * 0x11D) ^ (((b >> i) & 1) * a);
        return z;
    }
    public static bool[,] Make(string text)
    {
        byte[] d = Encoding.UTF8.GetBytes(text);
        int[] cap = { 19, 34, 55, 80, 108 }, ecc = { 7, 10, 15, 20, 26 };
        int v = 0;
        while (v < 5 && d.Length + 2 > cap[v]) v++;
        if (v == 5) return null;

        // mode 0100, 8-bit length, data, terminator, padding
        byte[] all = new byte[cap[v] + ecc[v]];
        all[0] = (byte)(0x40 | d.Length >> 4);
        int prev = d.Length;
        for (int i = 0; i < d.Length; i++) { all[i + 1] = (byte)(prev << 4 | d[i] >> 4); prev = d[i]; }
        all[d.Length + 1] = (byte)(prev << 4);
        for (int i = d.Length + 2; i < cap[v]; i++) all[i] = (byte)((i - d.Length) % 2 == 0 ? 0xEC : 0x11);

        // Reed-Solomon error correction, appended after the data
        int e = ecc[v], root = 1;
        int[] gen = new int[e], rem = new int[e];
        gen[e - 1] = 1;
        for (int i = 0; i < e; i++, root = Mul(root, 2))
            for (int j = 0; j < e; j++) gen[j] = Mul(gen[j], root) ^ (j + 1 < e ? gen[j + 1] : 0);
        for (int i = 0; i < cap[v]; i++)
        {
            int f = all[i] ^ rem[0];
            for (int j = 0; j < e; j++) rem[j] = (j + 1 < e ? rem[j + 1] : 0) ^ Mul(gen[j], f);
        }
        for (int i = 0; i < e; i++) all[cap[v] + i] = (byte)rem[i];

        int n = 21 + 4 * v;
        bool[,] m = new bool[n, n], used = new bool[n, n];
        Action<int, int, bool> set = (x, y, on) => { m[x, y] = on; used[x, y] = true; };
        for (int i = 0; i < n; i++) { set(6, i, i % 2 == 0); set(i, 6, i % 2 == 0); }
        foreach (int[] c in new[] { new[] { 3, 3 }, new[] { n - 4, 3 }, new[] { 3, n - 4 } })
            for (int b = -4; b <= 4; b++)
                for (int a = -4; a <= 4; a++)
                {
                    int x = c[0] + a, y = c[1] + b, far = Math.Max(Math.Abs(a), Math.Abs(b));
                    if (x >= 0 && x < n && y >= 0 && y < n) set(x, y, far != 2 && far != 4);
                }
        if (v > 0)
            for (int b = -2; b <= 2; b++)
                for (int a = -2; a <= 2; a++) set(n - 7 + a, n - 7 + b, Math.Max(Math.Abs(a), Math.Abs(b)) != 1);

        // format bits: level L, mask 0
        Func<int, bool> bit = i => (0x77C4 >> i & 1) != 0;
        for (int i = 0; i < 6; i++) set(8, i, bit(i));
        set(8, 7, bit(6)); set(8, 8, bit(7)); set(7, 8, bit(8));
        for (int i = 9; i < 15; i++) set(14 - i, 8, bit(i));
        for (int i = 0; i < 8; i++) set(n - 1 - i, 8, bit(i));
        for (int i = 8; i < 15; i++) set(8, n - 15 + i, bit(i));
        set(8, n - 8, true);

        // data zigzags up and down in two-module columns from the right
        int at = 0;
        for (int right = n - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (int step = 0; step < n; step++)
                for (int j = 0; j < 2; j++)
                {
                    int x = right - j, y = ((right + 1) & 2) == 0 ? n - 1 - step : step;
                    if (used[x, y]) continue;
                    bool on = at < all.Length * 8 && (all[at >> 3] >> (7 - (at & 7)) & 1) != 0;
                    at++;
                    m[x, y] = on ^ ((x + y) % 2 == 0);
                }
        }
        return m;
    }
}

class App : Form
{
    const string Name_ = "Ho-kua-box-mobile", RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Exe = "HoKuaBoxMobile"; // file name of the program
    static readonly string Dir = Path.GetDirectoryName(Application.ExecutablePath);
    static Mutex single;
    static EventWaitHandle wake;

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
    string font = "iansui", toast = "", away = "";
    readonly List<string> folders = new List<string>(); // shared with the phone
    DateTime toastUntil;
    int scroll, rows = 1;
    bool prefs, quitting, sliding, shown = true;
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
        bool first;
        single = new Mutex(true, Name_, out first);
        wake = new EventWaitHandle(false, EventResetMode.AutoReset, Name_ + "-show");
        if (!first) { wake.Set(); return; } // already running: just show it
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
        LoadPrefs(); // first run has no gui.ini, so the window shows
        try { File.Delete(Path.Combine(Dir, Exe + ".old.exe")); } catch { }
        // replace the shortcut made by the earlier autostart.bat
        string old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "ho-kua-box-mobile.lnk");
        if (File.Exists(old)) { File.Delete(old); SetAutostart(true); }

        if (Autostart()) SetAutostart(true); // point it at this exe, which may have been renamed

        Icon = MakeIcon();
        tray = new NotifyIcon { Icon = Icon, Text = Name_, Visible = true, ContextMenu = new ContextMenu() };
        tray.ContextMenu.MenuItems.Add("開啟", delegate { Open(); });
        tray.ContextMenu.MenuItems.Add("結束（手機會連不到）", delegate { Quit(); });
        tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Open(); };

        OpenFirewall();
        StartServer();
        LoadFolders();
        away = AwayUrl();
        using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero)) dpi = screen.DpiX / 96f;
        Fit();
        int ticks = 0;
        timer.Interval = 500;
        timer.Tick += delegate
        {
            if (wake.WaitOne(0)) Open();
            if (Visible && ++ticks % 2 == 0) { away = AwayUrl(); Invalidate(); }
        };
        timer.Start();
        if (shown) Open();
    }

    // ---- window ----
    float K { get { return dpi * 1.2f * size / 100f * shrink; } }
    int S(float v) { return (int)(v * K + 0.5f); }
    void Fit()
    {
        Rectangle area = (IsHandleCreated ? Screen.FromControl(this) : Screen.PrimaryScreen).WorkingArea;
        shrink = 1;
        shrink = Math.Min(1f, area.Height / (K * 779)); // 739 + one folder row
        int room = (int)((area.Height / K - 739) / 40);
        rows = Math.Max(1, Math.Min(folders.Count, room)); // the rest is reached with the mouse wheel
        scroll = Math.Max(0, Math.Min(scroll, folders.Count - rows));
        MinimumSize = new Size(S(580), S(779));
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
        Size = new Size(Math.Min(area.Width, Math.Max(S(716), (int)longest + S(80))), S(739 + 40 * rows));
        if (Visible && Right > area.Right) Left = Math.Max(area.Left, area.Right - Width);
        if (Visible && Bottom > area.Bottom) Top = Math.Max(area.Top, area.Bottom - Height);
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        scroll = Math.Max(0, Math.Min(scroll - Math.Sign(e.Delta), folders.Count - rows));
        Invalidate();
    }
    void Open() { Show(); Activate(); shown = true; Save(); }
    void Tuck() { Hide(); shown = false; Save(); }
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

    // ---- painting ----
    static Color C(int rgb) { return Color.FromArgb(unchecked((int)0xff000000) | rgb); }
    void Box(int x, int y, int w, int h, int r, int fill, int edge, float thick = 1.2f, bool dash = false)
    {
        using (GraphicsPath p = new GraphicsPath())
        {
            int d = r * 2;
            p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            if (fill >= 0) using (Brush b = new SolidBrush(C(fill))) g.FillPath(b, p);
            if (edge >= 0) using (Pen pen = new Pen(C(edge), thick)) { if (dash) pen.DashStyle = DashStyle.Dash; g.DrawPath(pen, p); }
        }
    }
    void Say(string s, Font f, int x, int y, int w, int h, int color, StringAlignment align = StringAlignment.Near, bool wrap = false)
    {
        using (StringFormat fmt = new StringFormat { Alignment = align, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
        using (Brush b = new SolidBrush(C(color)))
        {
            if (!wrap) fmt.FormatFlags = StringFormatFlags.NoWrap;
            g.DrawString(s, f, b, new RectangleF(x, y, w, h), fmt);
        }
    }
    void Hit(int x, int y, int w, int h, Action run) { spots.Add(new Spot { R = new Rectangle(x, y, w, h), Run = run }); }
    void Chip(string s, Font f, int x, int y, int w, int h, bool on, Action run)
    {
        int[] t = Themes[theme];
        Box(x, y, w, h, S(6), on ? t[7] : t[2], -1);
        Say(s, f, x, y, w, h, on ? t[8] : t[4], StringAlignment.Center);
        Hit(x, y, w, h, run);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        int[] t = Themes[theme];
        g.Clear(C(t[0]));
        spots.Clear();
        using (Font big = new Font(Family(font), S(18), GraphicsUnit.Pixel))
        using (Font small = new Font(Family(font), S(15), GraphicsUnit.Pixel))
        {
            if (prefs) DrawPrefs(big, small); else DrawHome(big, small);
            DrawTitle(small);
        }
        // same radius as the corners Windows 11 cuts (8 px at 100% scaling)
        if (WindowState != FormWindowState.Maximized) Box(0, 0, Width - 1, Height - 1, (int)(8 * dpi + 0.5f), -1, t[3]);
    }

    void DrawTitle(Font small)
    {
        int[] t = Themes[theme];
        int y = S(10), w = S(30), h = S(26), gear = Width - S(36);
        Action[] acts = { Tuck, Zoom, Close };
        for (int i = 0; i < 4; i++)
        {
            int x = i == 3 ? gear : gear - S(6) - (3 - i) * (w + S(2));
            bool over = new Rectangle(x, y, w, h).Contains(mouse);
            if (over) Box(x, y, w, h, S(6), i == 2 ? 0xc93c37 : t[2], -1);
            Hit(x, y, w, h, i == 3 ? delegate { prefs = !prefs; } : acts[i]);
            int cx = x + w / 2, cy = y + h / 2, u = S(4);
            using (Pen pen = new Pen(C(over && i == 2 ? 0xffffff : t[4]), 1.2f))
            {
                if (i == 0) g.DrawLine(pen, cx - u, cy, cx + u, cy);
                if (i == 1) Box(cx - u, cy - u, u * 2, u * 2, 2, -1, t[4]);
                if (i == 2) { g.DrawLine(pen, cx - u, cy - u, cx + u, cy + u); g.DrawLine(pen, cx + u, cy - u, cx - u, cy + u); }
            }
            if (i == 3) Gear(cx, cy, t[4]);
        }
        Say(Name_, small, gear - S(336), y, S(230), h, t[5], StringAlignment.Far);
        if (DateTime.UtcNow < toastUntil) Say(toast, small, S(18), y, S(360), h, t[5]);
    }
    void Gear(int cx, int cy, int color)
    {
        float[] v = { 19.4f,13, 19.4f,11, 21.5f,9.4f, 19.5f,5.9f, 17,6.9f, 15.3f,5.9f, 15,3, 11,3, 10.6f,5.9f, 8.9f,6.9f, 6.4f,5.9f, 4.4f,9.4f,
            6.5f,11, 6.5f,13, 4.4f,14.6f, 6.4f,18.1f, 8.9f,17.1f, 10.6f,18.1f, 11,21, 15,21, 15.4f,18.1f, 17.1f,17.1f, 19.6f,18.1f, 21.6f,14.6f };
        float k = S(18) / 24f;
        PointF[] p = new PointF[v.Length / 2];
        for (int i = 0; i < p.Length; i++) p[i] = new PointF(cx + (v[i * 2] - 13) * k, cy + (v[i * 2 + 1] - 12) * k);
        using (GraphicsPath path = new GraphicsPath()) // alternate fill leaves the hole open
        using (Brush b = new SolidBrush(C(color)))
        {
            path.AddPolygon(p);
            path.AddEllipse(cx - 3.5f * k, cy - 3.5f * k, 7 * k, 7 * k);
            g.FillPath(b, path);
        }
    }

    static readonly string[] Steps = {
        "1. 按「新增資料夾」選要給手機看的資料夾。第一次啟動跳出權限詢問時，按「是」。",
        "2. 如果要用行動網路連回電腦：電腦和手機都裝 Tailscale、登入同一帳號。\n電腦按下面的按鈕下載，手機掃旁邊的 QRCode 下載。",
        "3. 安裝手機 APP（手機連同一個 Wi-Fi）：\niPhone：掃 QRCode → 分享 → 加入主畫面（打開「以網頁 App 打開」）\nAndroid：掃 QRCode → 右上角「⋮」→ 加到主畫面",
        "4. 手機要看的時候：電腦要開著（別睡眠）、要有網路，這個程式和 Tailscale（有用到的話）也要開著。\n在家連 Wi-Fi 時會走 Wi-Fi，不花行動流量。" };

    void DrawHome(Font big, Font small)
    {
        int[] t = Themes[theme];
        int m = S(13), R = Width, y = S(46), x = m + S(16), w = R - m * 2;

        // shared folders
        int height = rows * S(40) + S(48), ry = y + S(42);
        Box(m, y, w, height, S(9), t[1], t[3]);
        Say("要開放的資料夾", big, x, y + S(4), w - S(32), S(36), t[4]);
        if (folders.Count == 0) Say("還沒有資料夾，按下面的「新增資料夾」加入", small, x, ry, w - S(32), S(40), t[5]);
        for (int i = 0; i < rows && scroll + i < folders.Count; i++)
        {
            int n = scroll + i, top = ry + i * S(40);
            Say(folders[n], small, x, top, w - S(180), S(40), t[4]);
            Chip("更換", small, R - m - S(150), top + S(6), S(64), S(28), false, delegate { PickFolder(n); });
            Chip("移除", small, R - m - S(78), top + S(6), S(64), S(28), false, delegate { folders.RemoveAt(n); Changed("已移除，手機看不到這個資料夾了"); });
        }
        y += height + S(8);
        Box(m, y, w, S(46), S(9), -1, t[3], 1.2f, true);
        Say("＋ 新增資料夾", big, m, y, w, S(46), t[6], StringAlignment.Center);
        Hit(m, y, w, S(46), delegate { PickFolder(-1); });
        y += S(54);

        Box(m, y, w, S(570), S(9), t[1], t[3]);
        Say("使用說明", big, x, y + S(6), w - S(32), S(30), t[6]);
        using (Font text = new Font(Family(font), S(18), GraphicsUnit.Pixel))
            for (int i = 0, top = 38; i < Steps.Length; i++)
            {
                int tall = Steps[i].Split('\n').Length * 28;
                Say(Steps[i], text, x, y + S(top), w - S(32), S(tall), t[4], StringAlignment.Near, true);
                top += tall + 4;
                if (i == 1) { PhoneStore(small, x, y + S(top)); top += 118; }
                if (i == 2) { QrArea(big, small, x, y + S(top)); top += 168; }
            }
    }

    // Tailscale for this computer (button) and for the phone (QR code, a public page)
    static readonly bool[,] storeQr = Qr.Make("https://tailscale.com/download");
    void PhoneStore(Font small, int x, int y)
    {
        int side = S(110), qx = x + S(184);
        Chip("電腦下載 Tailscale", small, x, y + (side - S(30)) / 2, S(170), S(30), true, delegate { Process.Start("https://tailscale.com/download"); });
        DrawQr(storeQr, qx, y, side);
        Say("← 手機掃這個下載 Tailscale", small, qx + side + S(10), y, Width - qx - side - S(39), side, Themes[theme][5]);
    }

    void DrawQr(bool[,] code, int x, int y, int side)
    {
        int n = code.GetLength(0), dot = side / (n + 8), pad = (side - n * dot) / 2; // white margin for the scanner
        Box(x, y, side, side, S(6), 0xffffff, -1);
        g.SmoothingMode = SmoothingMode.None;
        for (int a = 0; a < n; a++)
            for (int b = 0; b < n; b++)
                if (code[a, b]) g.FillRectangle(Brushes.Black, x + pad + a * dot, y + pad + b * dot, dot, dot);
        g.SmoothingMode = SmoothingMode.AntiAlias;
    }

    // the square that makes the QR code, with the install address beside it
    void QrArea(Font big, Font small, int x, int y)
    {
        int[] t = Themes[theme];
        // one install address: with Tailscale its address works both at home and outside
        string url = away != "" ? away : Address();
        int side = S(160), right = x + side + S(14);
        if (qr != null && qrUrl == url) DrawQr(qr, x, y, side);
        else
        {
            Box(x, y, side, side, S(6), t[2], t[3]);
            Say("產生 QRCode", big, x, y + S(20), side, S(36), t[6], StringAlignment.Center);
            Say("要用行動網路連線的話，請等 Tailscale 連線完畢再產生", small, x + S(10), y + S(60), side - S(20), S(84), t[4], StringAlignment.Center, true);
            Hit(x, y, side, side, delegate { if (url.StartsWith("http")) { qr = Qr.Make(url); qrUrl = url; } });
        }
        UrlRow(small, url, right, y);
    }

    // which address the QR code on screen holds, and a quiet button to take it away
    void UrlRow(Font small, string url, int x, int y)
    {
        int[] t = Themes[theme];
        int width = Width - x - S(29);
        if (qr == null || qrUrl != url) { Say("尚未產生 QRCode", small, x, y, width, S(26), t[5]); return; }
        string label = "當前 QRCode 連線網址（" + (away != "" ? "Tailscale" : "僅限同一 Wi-Fi") + "）";
        Say(label, small, x, y, width, S(26), t[4]);
        Say(url, small, x, y + S(28), width, S(26), t[5]);
        using (Font tiny = new Font(Family(font), S(13), GraphicsUnit.Pixel))
        {
            int w = S(96), left = x + Math.Min((int)g.MeasureString(label, small).Width + S(8), width - w);
            bool over = new Rectangle(left, y, w, S(26)).Contains(mouse);
            if (over) Box(left, y, w, S(26), S(6), t[2], -1);
            Say("移除 QRCode", tiny, left, y, w, S(26), over ? 0xc93c37 : t[5], StringAlignment.Center);
            Hit(left, y, w, S(26), delegate { qr = null; });
        }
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

    void DrawPrefs(Font big, Font small)
    {
        int[] t = Themes[theme];
        int m = S(13), gap = S(8), cw = (Width - m * 2 - gap) / 2, top = S(46), y = top, pad = S(11);
        Box(m, y, cw, S(62), S(9), t[1], t[3]);
        Say("字體大小", big, m + pad, y + S(5), cw, S(30), t[4]);
        int value = sliding ? slide : size;
        trackX = m + pad + S(2); trackW = cw - pad * 2 - S(58);
        int ty = y + S(43), knob = trackX + trackW * (value - 80) / 60;
        Box(trackX, ty - S(3), trackW, S(6), S(3), t[2], t[3]);
        using (Brush fill = new SolidBrush(C(t[6])))
        {
            g.FillRectangle(fill, trackX, ty - S(3), knob - trackX, S(6));
            g.FillEllipse(fill, knob - S(7), ty - S(7), S(14), S(14));
        }
        Say(value + "%", small, trackX + trackW + S(10), ty - S(14), S(50), S(28), t[4]);
        y += S(70);
        bool auto = Autostart();
        Box(m, y, cw, S(46), S(9), t[1], t[3]);
        Say("開機時自動開啟", small, m + pad, y, cw, S(46), t[4]);
        Chip("開啟", small, m + cw - pad - S(115), y + S(11), S(55), S(25), auto, delegate { SetAutostart(true); });
        Chip("關閉", small, m + cw - pad - S(55), y + S(11), S(55), S(25), !auto, delegate { SetAutostart(false); });
        y += S(54);
        Box(m, y, cw, S(142), S(9), t[1], t[3]);
        Say("字體", big, m + pad, y + S(4), cw, S(30), t[4]);
        int fw = (cw - pad * 2 - S(10)) / 3;
        for (int i = 0; i < 9; i++)
        {
            string key = Fonts[i, 0];
            Chip(Fonts[i, 1], small, m + pad + i % 3 * (fw + S(5)), y + S(33) + i / 3 * S(35), fw, S(30), font == key, delegate { font = key; Save(); Fit(); });
        }
        y += S(142);
        int tx = m + cw + gap, tw = (cw - pad * 2 - S(6)) / 2;
        Box(tx, top, cw, y - top, S(9), t[1], t[3]);
        Say("主題", big, tx + pad, top + S(5), cw, S(30), t[4]);
        for (int i = 0; i < 4; i++)
        {
            int n = i, px = tx + pad + i % 2 * (tw + S(6)), py = top + S(36) + i / 2 * S(48);
            int[] c = Themes[i];
            Box(px, py, tw, S(43), S(6), c[0], i == theme ? c[6] : t[3], i == theme ? 2.4f : 1.2f);
            using (Brush dot = new SolidBrush(C(c[6]))) g.FillEllipse(dot, px + S(13), py + S(14), S(15), S(15));
            Say(ThemeNames[i], big, px + S(34), py, tw - S(34), S(43), c[4]);
            Hit(px, py, tw, S(43), delegate { theme = n; Save(); });
        }
    }

    // ---- settings ----
    void Save()
    {
        try { File.WriteAllText(Path.Combine(Dir, "gui.ini"), theme + " " + font + " " + size + " " + (shown ? 1 : 0)); } catch { }
    }
    void LoadPrefs()
    {
        try
        {
            string[] p = File.ReadAllText(Path.Combine(Dir, "gui.ini")).Split(' ');
            theme = int.Parse(p[0]) % 4;
            for (int i = 0; i < 9; i++) if (Fonts[i, 0] == p[1]) font = p[1];
            size = Math.Max(80, Math.Min(140, int.Parse(p[2])));
            shown = p.Length < 4 || p[3] != "0";
        }
        catch { }
    }
    static bool Autostart()
    {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k.GetValue(Name_) != null;
    }
    static void SetAutostart(bool on)
    {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            if (on) k.SetValue(Name_, "\"" + Application.ExecutablePath + "\"");
            else k.DeleteValue(Name_, false);
    }

    // ---- firewall ----
    // asks for administrator rights once: opens port 8765 for this program, to the home network and Tailscale only
    const string Rule = Name_ + "-app";
    static void OpenFirewall()
    {
        try
        {
            if (Netsh("show rule name=" + Rule) == 0) return; // already set up
            MessageBox.Show("接下來 Windows 會詢問權限，請按「是」，手機才連得到這台電腦。", Name_);
            using (Process p = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "/firewall")
                { Verb = "runas", UseShellExecute = true }))
                p.WaitForExit();
        }
        catch { } // refused: asked again next start
    }
    // runs elevated. Removing by program also clears a block rule left by a cancelled Windows prompt
    static void SetFirewall()
    {
        string program = " program=\"" + Application.ExecutablePath + "\"";
        Netsh("delete rule name=all dir=in" + program);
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
        string source = Path.Combine(Dir, Name_ + ".cs"), icon = Path.Combine(Dir, "ho-kua-box.ico");
        DateTime built = File.GetLastWriteTimeUtc(exe);
        string serving = Path.Combine(Dir, "PhoneServer.cs");
        if (!File.Exists(source) || (File.GetLastWriteTimeUtc(source) <= built && File.GetLastWriteTimeUtc(serving) <= built
            && File.GetLastWriteTimeUtc(icon) <= built)) return false;
        ProcessStartInfo info = new ProcessStartInfo(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "csc.exe"),
            "/nologo /target:winexe /codepage:65001 /win32icon:ho-kua-box.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:" + Exe + ".new.exe " + Name_ + ".cs PhoneServer.cs")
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
        Process.Start(exe);
        return true;
    }

    static Icon MakeIcon()
    {
        try { return new Icon(Path.Combine(Dir, "ho-kua-box.ico"), SystemInformation.SmallIconSize); }
        catch { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
    }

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
            string path = Path.Combine(Dir, @"..\claude-manager\fonts\" + name + ".woff2");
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
