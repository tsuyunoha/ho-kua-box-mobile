// Small QR code encoder (C# 5)
using System;
using System.Text;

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
