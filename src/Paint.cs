// Painting of the desktop window (C# 5)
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
        "2. 只在家裡看可以跳過。要在外面看：電腦和手機都裝 Tailscale、登入同一帳號，再按「分享電腦 IP」。\n在打開的網頁點這台電腦右邊的「⋯」→ Edit subnet routes → 勾選 IP → Save。\n用途：在家和外出用同一個網址，在家直接走 Wi-Fi，外出才經過 Tailscale。",
        "3. 安裝手機 APP：手機連同一個 Wi-Fi，掃 QRCode。\niPhone：分享 → 加入主畫面（打開「以網頁 App 打開」）\nAndroid：右上角「⋮」→ 加到主畫面",
        "4. 手機要看的時候：電腦（別睡眠）和這個程式要開著。\n在家連 Wi-Fi 不用開 Tailscale，外出時手機再打開。" };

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

        Box(m, y, w, S(598), S(9), t[1], t[3]);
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
        Chip("電腦下載 Tailscale", small, x, y + S(18), S(170), S(30), true, delegate { Process.Start("https://tailscale.com/download"); });
        Chip(Everywhere ? "✓ 已分享電腦 IP" : "分享電腦 IP", small, x, y + S(62), S(170), S(30), !Everywhere, ShareIp);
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
        // the shared home address needs Tailscale only outside; the Tailscale address needs it always
        string url = away != "" && !Everywhere ? away : lan;
        int side = S(160), right = x + side + S(14);
        if (qr != null && qrUrl == url) DrawQr(qr, x, y, side);
        else
        {
            Box(x, y, side, side, S(6), t[2], t[3]);
            Say("產生 QRCode", big, x, y + S(20), side, S(36), t[6], StringAlignment.Center);
            Say("要在外面看的話，請先做完步驟 2 再產生", small, x + S(10), y + S(60), side - S(20), S(84), t[4], StringAlignment.Center, true);
            Hit(x, y, side, side, delegate { if (url.StartsWith("http")) { qr = Qr.Make(url); qrUrl = url; } });
        }
        UrlRow(small, url, right, y);
    }

    // which address the QR code on screen holds, and below it the button to take it away
    void UrlRow(Font small, string url, int x, int y)
    {
        int[] t = Themes[theme];
        int width = Width - x - S(29);
        if (qr == null || qrUrl != url) { Say("尚未產生 QRCode", small, x, y, width, S(26), t[5]); return; }
        string label = "當前 QRCode 連線網址（" + (Everywhere ? "在家、外出都能用" : away != "" ? "在家也要開 Tailscale" : "僅限同一 Wi-Fi") + "）";
        Say(label, small, x, y, width, S(26), t[4]);
        Say(url, small, x, y + S(28), width, S(26), t[5]);
        int top = y + S(62), w = S(120), h = S(30);
        bool over = new Rectangle(x, top, w, h).Contains(mouse);
        Box(x, top, w, h, S(6), over ? 0xe9a19d : 0xf3c4c1, -1); // light red in every theme
        Say("移除 QRCode", small, x, top, w, h, 0x7a2320, StringAlignment.Center);
        Hit(x, top, w, h, delegate { qr = null; });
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
}
