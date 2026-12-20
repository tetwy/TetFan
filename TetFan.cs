using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace TetFan
{
    static class Wmi
    {
        static ManagementObject obj;
        static readonly object gate = new object();

        static ManagementObject Get()
        {
            if (obj != null) return obj;
            var s = new ManagementObjectSearcher(new ManagementScope(@"root\WMI"),
                new ObjectQuery("SELECT * FROM AWCCWmiMethodFunction"));
            foreach (ManagementObject o in s.Get()) { obj = o; break; }
            if (obj == null) throw new Exception("AWCC WMI arayuzu bulunamadi");
            return obj;
        }

        static uint Call(string method, uint arg2)
        {
            lock (gate)
            {
                var o = Get();
                var p = o.GetMethodParameters(method);
                p["arg2"] = arg2;
                var r = o.InvokeMethod(method, p, null);
                return Convert.ToUInt32(r["argr"]);
            }
        }

        public static uint Control(uint a) { return Call("Thermal_Control", a); }
        public static uint Info(uint a) { return Call("Thermal_Information", a); }
    }

    static class Fan
    {
        // Selftest sonucuna gore bu makinede desteklenenler
        public static readonly bool ManualSupported = true;

        public const uint Custom = 0x00, Dengeli = 0xA0, Performans = 0xA1, Serin = 0xA2,
            Sessiz = 0xA3, TamHiz = 0xA4, Pil = 0xA5, GMode = 0xAB;
        public const uint Fan1 = 0x32, Fan2 = 0x33;

        public static readonly uint[] Modes = { Sessiz, Dengeli, Performans, GMode };

        public static string ModeName(uint m)
        {
            switch (m)
            {
                case Custom: return "Manuel";
                case Dengeli: return "Dengeli";
                case Performans: return "Performans";
                case Serin: return "Serin";
                case Sessiz: return "Sessiz";
                case TamHiz: return "Tam hız";
                case Pil: return "Pil";
                case GMode: return "Full (G-Mode)";
            }
            return "Bilinmiyor (0x" + m.ToString("X2") + ")";
        }

        public static uint SetMode(uint mode) { return Wmi.Control((mode << 8) | 1); }
        public static uint GetMode() { return Wmi.Info(0x0B); }
        public static uint Rpm(uint fan) { return Wmi.Info((fan << 8) | 5); }
        public static uint Temp(uint sensor) { return Wmi.Info((sensor << 8) | 4); }
        public static uint Boost(uint fan, uint val) { return Wmi.Control((val << 16) | (fan << 8) | 2); }
        public static uint Pct(int p) { return (uint)Math.Round(p * 255.0 / 100.0); }
    }

    static class SelfTest
    {
        static StreamWriter log;
        static void L(string s) { log.WriteLine(s); log.Flush(); }
        static string H(uint v) { return "0x" + v.ToString("X"); }

        public static int Run(string path)
        {
            log = new StreamWriter(path, false, new UTF8Encoding(false));
            try
            {
                L("TetFan selftest " + DateTime.Now.ToString("s"));
                uint init = Fan.GetMode();
                L("baslangic modu: " + H(init) + " " + Fan.ModeName(init));
                L("sicaklik CPU(0x01)=" + H(Fan.Temp(0x01)) + " GPU(0x06)=" + H(Fan.Temp(0x06)));
                L("rpm fan1(0x32)=" + Fan.Rpm(0x32) + " fan2(0x33)=" + Fan.Rpm(0x33));
                uint[] modes = { Fan.Dengeli, Fan.Performans, Fan.Serin, Fan.Sessiz, Fan.TamHiz, Fan.Pil, Fan.GMode, Fan.Custom };
                foreach (uint m in modes)
                {
                    uint r = Fan.SetMode(m);
                    Thread.Sleep(1500);
                    uint back = Fan.GetMode();
                    L("MOD kod=" + H(m) + " " + Fan.ModeName(m) + " argr=" + H(r) + " geri=" + H(back) + (back == m ? " ESLESTI" : " ESLESMEDI"));
                }
                // Manuel takviye (Custom moddayken)
                Fan.SetMode(Fan.Custom); Thread.Sleep(1500);
                L("manuel oncesi rpm: " + Fan.Rpm(0x32) + " / " + Fan.Rpm(0x33) + " mod=" + H(Fan.GetMode()));
                uint a1 = Fan.Boost(0x32, 255), a2 = Fan.Boost(0x33, 255);
                L("takviye %100 argr: " + H(a1) + " " + H(a2));
                Thread.Sleep(6000);
                L("takviye %100 sonrasi rpm: " + Fan.Rpm(0x32) + " / " + Fan.Rpm(0x33) + " mod=" + H(Fan.GetMode()));
                uint b1 = Fan.Boost(0x32, 0), b2 = Fan.Boost(0x33, 0);
                L("takviye %0 argr: " + H(b1) + " " + H(b2));
                Thread.Sleep(6000);
                L("takviye %0 sonrasi rpm: " + Fan.Rpm(0x32) + " / " + Fan.Rpm(0x33) + " mod=" + H(Fan.GetMode()));
                // geri yukle
                uint rr = Fan.SetMode(init);
                Thread.Sleep(1500);
                uint fin = Fan.GetMode();
                L("geri yukleme argr=" + H(rr) + " son mod=" + H(fin) + (fin == init ? " DOGRULANDI" : " DOGRULANAMADI"));
                L("bitti");
                log.Close();
                return 0;
            }
            catch (Exception e)
            {
                L("HATA: " + e);
                log.Close();
                return 1;
            }
        }
    }

    // ------------------------------------------------------------------
    // Sahne: "kor ve rüzgâr". Tüm çizim burada; pencere ve --shot aynı kodu kullanır.
    // Koordinatlar 440x620 mantıksal pikseldir, Scale ile DPI'ya büyütülür.
    // ------------------------------------------------------------------
    class Scene
    {
        public const int W = 440, H = 620;
        public const float CX = 220f, CY = 268f;
        const float RShroud = 128f, RBladeIn = 44f, RBladeOut = 114f, RHub = 54f;
        public const float RModeIn = 135f, RModeOut = 157f;
        public const float RBoost = 181f, BoostStart = 135f, BoostSweep = 270f;
        public static readonly float[] SegMid = { 225f, 315f, 45f, 135f };
        public const float SegHalf = 42f;
        static readonly string[] SegLabel = { "SESSİZ", "DENGELİ", "PERFORMANS", "FULL" };
        public const int HitMin = 1, HitClose = 2, HitSeg = 10, HitBoost = 20;

        public float Scale = 1f;

        // Gerçek veriler (NaN = okunamadı)
        public float Cpu = float.NaN, Gpu = float.NaN, R1 = float.NaN, R2 = float.NaN;
        public uint Mode = 0xFFFFFFFF, Pending = 0xFFFFFFFF;
        public int Boost;
        public bool BoostDrag;
        public int Hover;
        public string Status = "Sensörler okunuyor…";
        public int StatusKind = 1; // 0 normal, 1 çalışıyor, 2 hata, 3 başarılı
        public string Hint = "Pencereyi kapatmak fan modunu değiştirmez.";

        // Yumuşatılmış görüntü değerleri
        float dCpu = 52f, dGpu = 48f, dR1, dR2, dHeat = 0.2f, rot, t;
        readonly float[] act = new float[4], hov = new float[4];
        float boostHover;
        bool snapped;

        // Parçacıklar (kor/kırağı) ve rüzgâr çizgileri
        const int NP = 60, NS = 24;
        readonly float[] px = new float[NP], py = new float[NP], pvx = new float[NP], pvy = new float[NP],
            plife = new float[NP], pmax = new float[NP], psz = new float[NP];
        float emitAcc;
        readonly float[] sr = new float[NS], sa = new float[NS], sl = new float[NS], sf = new float[NS], salpha = new float[NS];
        readonly Random rnd;

        static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        static readonly Font FNum = new Font("Segoe UI Light", 56f, GraphicsUnit.Pixel);
        static readonly Font FDeg = new Font("Segoe UI Light", 24f, GraphicsUnit.Pixel);
        static readonly Font FTiny = new Font("Segoe UI Semibold", 9.5f, GraphicsUnit.Pixel);
        static readonly Font FArc = new Font("Segoe UI Semibold", 10.5f, GraphicsUnit.Pixel);
        static readonly Font FVal = new Font("Segoe UI Light", 23f, GraphicsUnit.Pixel);
        static readonly Font FUnit = new Font("Segoe UI", 11f, GraphicsUnit.Pixel);
        static readonly Font FBrand = new Font("Segoe UI Semibold", 12f, GraphicsUnit.Pixel);
        static readonly Font FBrandL = new Font("Segoe UI Light", 12f, GraphicsUnit.Pixel);
        static readonly Font FStatus = new Font("Segoe UI", 12f, GraphicsUnit.Pixel);
        static readonly Font FHint = new Font("Segoe UI", 10.5f, FontStyle.Italic, GraphicsUnit.Pixel);
        static readonly Font FBoostVal = new Font("Segoe UI Light", 17f, GraphicsUnit.Pixel);
        static readonly StringFormat Typo;
        static readonly GraphicsPath Blade = BuildBlade();

        static Scene()
        {
            Typo = (StringFormat)StringFormat.GenericTypographic.Clone();
            Typo.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoClip;
        }

        public Scene(int seed)
        {
            rnd = new Random(seed);
            for (int i = 0; i < NS; i++) ResetStreak(i, true);
        }

        // ---------------- yardımcılar ----------------
        static float Clamp(float v, float a, float b) { return v < a ? a : (v > b ? b : v); }
        static float Lerp(float a, float b, float k) { return a + (b - a) * k; }
        static Color Mix(Color a, Color b, float k)
        {
            k = Clamp(k, 0, 1);
            return Color.FromArgb((int)Lerp(a.A, b.A, k), (int)Lerp(a.R, b.R, k), (int)Lerp(a.G, b.G, k), (int)Lerp(a.B, b.B, k));
        }
        static Color A(Color c, float alpha) { return Color.FromArgb((int)Clamp(alpha, 0, 255), c.R, c.G, c.B); }
        static PointF Polar(float r, float deg)
        {
            double a = deg * Math.PI / 180.0;
            return new PointF(CX + (float)(r * Math.Cos(a)), CY + (float)(r * Math.Sin(a)));
        }
        static float AngDiff(float a, float b) { float d = Math.Abs(a - b) % 360f; return d > 180 ? 360 - d : d; }

        public static float HeatOf(float temp) { return float.IsNaN(temp) ? 0.25f : Clamp((temp - 40f) / 55f, 0, 1); }

        static readonly float[] HStop = { 0f, 0.24f, 0.46f, 0.72f, 1f };
        static readonly Color[] HCol = {
            Color.FromArgb(92, 224, 230),   // buz turkuazı
            Color.FromArgb(214, 236, 226),  // soğuk beyaz
            Color.FromArgb(255, 188, 84),   // kehribar
            Color.FromArgb(255, 122, 26),   // kor turuncusu
            Color.FromArgb(232, 34, 44)     // kızıl
        };
        public static Color HeatColor(float h)
        {
            h = Clamp(h, 0, 1);
            for (int i = 1; i < HStop.Length; i++)
                if (h <= HStop[i]) return Mix(HCol[i - 1], HCol[i], (h - HStop[i - 1]) / (HStop[i] - HStop[i - 1]));
            return HCol[HCol.Length - 1];
        }

        public static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
        {
            var p = new GraphicsPath();
            float d = r * 2;
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        static GraphicsPath BuildBlade()
        {
            // Yerel koordinat: göbek merkezi (0,0), 0 derece +x. Kanat ucu geriye kıvrılır.
            var pts = new List<PointF>();
            const int n = 22;
            Func<float, float, PointF> P = delegate (float r, float deg)
            {
                double a = deg * Math.PI / 180.0;
                return new PointF((float)(r * Math.Cos(a)), (float)(r * Math.Sin(a)));
            };
            for (int i = 0; i <= n; i++)
            {
                float s = i / (float)n, r = RBladeIn + (RBladeOut - RBladeIn) * s;
                float c = -38f * s * s;
                float taper = s > 0.8f ? (float)Math.Sqrt(Math.Max(0.02, 1 - (s - 0.8f) / 0.2f * 0.96f)) : 1f;
                float hw = 19f * (1 - 0.5f * s) * taper;
                pts.Add(P(r, c + hw * 0.75f));
            }
            for (int i = n; i >= 0; i--)
            {
                float s = i / (float)n, r = RBladeIn + (RBladeOut - RBladeIn) * s;
                float c = -38f * s * s;
                float taper = s > 0.8f ? (float)Math.Sqrt(Math.Max(0.02, 1 - (s - 0.8f) / 0.2f * 0.96f)) : 1f;
                float hw = 19f * (1 - 0.5f * s) * taper;
                pts.Add(P(r, c - hw * 1.25f));
            }
            var gp = new GraphicsPath();
            gp.AddClosedCurve(pts.ToArray(), 0.3f);
            return gp;
        }

        void ResetStreak(int i, bool init)
        {
            bool outer = i >= 16;
            sr[i] = outer ? 196f + (float)rnd.NextDouble() * 30f : 62f + (float)rnd.NextDouble() * 54f;
            sa[i] = (float)rnd.NextDouble() * 360f;
            sl[i] = outer ? 18f + (float)rnd.NextDouble() * 40f : 14f + (float)rnd.NextDouble() * 34f;
            sf[i] = outer ? 0.18f + (float)rnd.NextDouble() * 0.15f : 0.9f + (float)rnd.NextDouble() * 0.8f;
            salpha[i] = init ? (float)rnd.NextDouble() : 0f;
        }

        // ---------------- güncelleme ----------------
        public void Snap()
        {
            if (!float.IsNaN(Cpu)) dCpu = Cpu;
            if (!float.IsNaN(Gpu)) dGpu = Gpu;
            dR1 = float.IsNaN(R1) ? 0 : R1; dR2 = float.IsNaN(R2) ? 0 : R2;
            dHeat = HeatOf(Cpu);
            for (int i = 0; i < 4; i++) act[i] = Fan.Modes[i] == Mode ? 1 : 0;
            snapped = true;
        }

        public float Rpm { get { return (dR1 + dR2) * 0.5f; } }

        public void Update(float dt)
        {
            t += dt;
            float k = 1 - (float)Math.Exp(-dt * 2.5);
            if (!float.IsNaN(Cpu)) dCpu += (Cpu - dCpu) * k;
            if (!float.IsNaN(Gpu)) dGpu += (Gpu - dGpu) * k;
            dR1 += ((float.IsNaN(R1) ? 0 : R1) - dR1) * k;
            dR2 += ((float.IsNaN(R2) ? 0 : R2) - dR2) * k;
            float hTarget = float.IsNaN(Cpu) ? 0.25f : HeatOf(dCpu);
            dHeat += (hTarget - dHeat) * k;

            float omega = Rpm * 0.075f; // derece/sn: 5000 rpm -> 375°/sn
            if (omega < 6f) omega = 6f; // okunamazken bile ağır bir nefes
            rot = (rot + omega * dt) % 360f;

            float ka = 1 - (float)Math.Exp(-dt * 7);
            float kh = 1 - (float)Math.Exp(-dt * 14);
            for (int i = 0; i < 4; i++)
            {
                act[i] += ((Fan.Modes[i] == Mode ? 1f : 0f) - act[i]) * ka;
                hov[i] += ((Hover == HitSeg + i ? 1f : 0f) - hov[i]) * kh;
            }
            boostHover += (((Hover == HitBoost || BoostDrag) ? 1f : 0f) - boostHover) * kh;

            // rüzgâr çizgileri
            for (int i = 0; i < NS; i++)
            {
                sa[i] = (sa[i] + omega * sf[i] * dt) % 360f;
                salpha[i] += dt * (0.35f + 0.25f * sf[i]);
                if (salpha[i] > 2f) ResetStreak(i, false);
            }

            // parçacıklar: sıcakken yukarı uçan kor, serinken yavaş süzülen kırağı
            float rate = 3f + dHeat * 26f + Rpm / 1000f;
            emitAcc += rate * dt;
            for (int i = 0; i < NP && emitAcc >= 1f; i++)
            {
                if (plife[i] > 0) continue;
                emitAcc -= 1f;
                float a = (float)(rnd.NextDouble() * Math.PI * 2);
                float r = RBladeOut + (float)rnd.NextDouble() * 10f;
                px[i] = CX + (float)Math.Cos(a) * r; py[i] = CY + (float)Math.Sin(a) * r;
                float tang = 18f + Rpm * 0.012f;
                pvx[i] = (float)(-Math.Sin(a)) * tang + (float)Math.Cos(a) * 14f;
                pvy[i] = (float)Math.Cos(a) * tang + (float)Math.Sin(a) * 14f - dHeat * 28f;
                pmax[i] = plife[i] = 1.6f + (float)rnd.NextDouble() * 2.2f;
                psz[i] = 0.9f + (float)rnd.NextDouble() * (1.2f + dHeat * 1.4f);
            }
            if (emitAcc > 3f) emitAcc = 3f;
            for (int i = 0; i < NP; i++)
            {
                if (plife[i] <= 0) continue;
                plife[i] -= dt;
                pvy[i] -= dHeat * 22f * dt;                 // sıcak hava yükselir
                pvx[i] += (float)Math.Sin(t * 2.1 + i) * 6f * dt; // hafif titreme
                px[i] += pvx[i] * dt; py[i] += pvy[i] * dt;
            }
        }

        // ---------------- arka plan önbelleği ----------------
        Bitmap baseBg;
        readonly Dictionary<int, Bitmap> bgCache = new Dictionary<int, Bitmap>();

        Bitmap BuildBase()
        {
            int pw = (int)Math.Ceiling(W * Scale), ph = (int)Math.Ceiling(H * Scale);
            var b = new Bitmap(pw, ph, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(Scale, Scale);
                using (var lg = new LinearGradientBrush(new RectangleF(0, 0, W, H), Color.FromArgb(21, 23, 29), Color.FromArgb(11, 12, 15), 90f))
                    g.FillRectangle(lg, -1, -1, W + 2, H + 2);

                // izotermler: rotorun çevresinde dalgalı ısı çizgileri
                for (int ring = 0; ring < 14; ring++)
                {
                    float r0 = 202f + ring * 21f;
                    var pts = new PointF[180];
                    for (int j = 0; j < pts.Length; j++)
                    {
                        double a = j * Math.PI * 2 / pts.Length;
                        double r = r0 + 5.5 * Math.Sin(3 * a + r0 * 0.07) + 3.0 * Math.Sin(7 * a + ring) + 1.6 * Math.Sin(13 * a + r0);
                        pts[j] = new PointF(CX + (float)(r * Math.Cos(a)), CY + (float)(r * Math.Sin(a)));
                    }
                    int alpha = Math.Max(5, 20 - ring);
                    using (var pen = new Pen(Color.FromArgb(alpha, 255, 255, 255), 0.8f))
                        g.DrawClosedCurve(pen, pts, 0.5f, FillMode.Alternate);
                }

                // ince ızgara noktaları
                using (var dot = new SolidBrush(Color.FromArgb(14, 255, 255, 255)))
                    for (int y = 70; y < H - 20; y += 22)
                        for (int x = 22; x < W; x += 22)
                        {
                            float dx = x - CX, dy = y - CY;
                            if (dx * dx + dy * dy < 196f * 196f) continue;
                            g.FillRectangle(dot, x, y, 1f, 1f);
                        }

                // vinyet
                using (var p = new GraphicsPath())
                {
                    p.AddEllipse(-W * 0.4f, -H * 0.3f, W * 1.8f, H * 1.55f);
                    using (var pg = new PathGradientBrush(p))
                    {
                        pg.CenterPoint = new PointF(CX, CY);
                        pg.CenterColor = Color.FromArgb(0, 0, 0, 0);
                        pg.SurroundColors = new[] { Color.FromArgb(235, 0, 0, 0) };
                        pg.FocusScales = new PointF(0.35f, 0.35f);
                        g.FillRectangle(pg, -1, -1, W + 2, H + 2);
                    }
                }
            }
            AddGrain(b, 6);
            return b;
        }

        static void AddGrain(Bitmap b, int amp)
        {
            var rect = new Rectangle(0, 0, b.Width, b.Height);
            var data = b.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
            int n = data.Stride * b.Height;
            var buf = new byte[n];
            Marshal.Copy(data.Scan0, buf, 0, n);
            var r = new Random(1234);
            for (int i = 0; i < n; i += 4)
            {
                int d = r.Next(-amp, amp + 1);
                for (int c = 0; c < 3; c++)
                {
                    int v = buf[i + c] + d;
                    buf[i + c] = (byte)(v < 0 ? 0 : (v > 255 ? 255 : v));
                }
            }
            Marshal.Copy(buf, 0, data.Scan0, n);
            b.UnlockBits(data);
        }

        Bitmap BgFor(float heat)
        {
            int q = (int)Math.Round(Clamp(heat, 0, 1) * 24);
            Bitmap b;
            if (bgCache.TryGetValue(q, out b)) return b;
            if (bgCache.Count > 6)
            {
                foreach (var v in bgCache.Values) v.Dispose();
                bgCache.Clear();
            }
            if (baseBg == null) baseBg = BuildBase();
            b = new Bitmap(baseBg);
            Color hc = HeatColor(q / 24f);
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(Scale, Scale);
                // kor ışıması
                using (var p = new GraphicsPath())
                {
                    float r = 270f;
                    p.AddEllipse(CX - r, CY - r, r * 2, r * 2);
                    using (var pg = new PathGradientBrush(p))
                    {
                        pg.CenterPoint = new PointF(CX, CY);
                        pg.CenterColor = A(hc, 46 + 40 * (q / 24f));
                        pg.SurroundColors = new[] { A(hc, 0) };
                        var bl = new Blend(4);
                        bl.Factors = new[] { 0f, 0.25f, 0.7f, 1f };
                        bl.Positions = new[] { 0f, 0.35f, 0.7f, 1f };
                        pg.Blend = bl;
                        g.FillEllipse(pg, CX - r, CY - r, r * 2, r * 2);
                    }
                }
                // rotor yuvası (kafes)
                using (var br = new SolidBrush(Color.FromArgb(236, 12, 13, 17)))
                    g.FillEllipse(br, CX - RShroud, CY - RShroud, RShroud * 2, RShroud * 2);
                using (var p = new GraphicsPath())
                {
                    float r = RShroud;
                    p.AddEllipse(CX - r, CY - r, r * 2, r * 2);
                    using (var pg = new PathGradientBrush(p))
                    {
                        pg.CenterPoint = new PointF(CX, CY - 20);
                        pg.CenterColor = Color.FromArgb(0, 0, 0, 0);
                        pg.SurroundColors = new[] { A(hc, 26) };
                        g.FillEllipse(pg, CX - r, CY - r, r * 2, r * 2);
                    }
                }
                using (var pen = new Pen(Color.FromArgb(26, 255, 255, 255), 1f))
                    g.DrawEllipse(pen, CX - RShroud, CY - RShroud, RShroud * 2, RShroud * 2);
                // takviye halkası izleri
                using (var pen = new Pen(Color.FromArgb(30, 255, 255, 255), 1.5f))
                    g.DrawArc(pen, CX - RBoost, CY - RBoost, RBoost * 2, RBoost * 2, BoostStart, BoostSweep);
                using (var pen = new Pen(Color.FromArgb(46, 255, 255, 255), 1f))
                    for (int i = 0; i <= 20; i++)
                    {
                        float a = BoostStart + BoostSweep * i / 20f;
                        float len = i % 5 == 0 ? 7f : 3.5f;
                        g.DrawLine(pen, Polar(RBoost + 5, a), Polar(RBoost + 5 + len, a));
                    }
            }
            bgCache[q] = b;
            return b;
        }

        // ---------------- metin ----------------
        static float[] CharWidths(Graphics g, string s, Font f, out float total, float sp)
        {
            var w = new float[s.Length];
            total = 0;
            for (int i = 0; i < s.Length; i++)
            {
                w[i] = g.MeasureString(s[i].ToString(), f, 1000, Typo).Width;
                total += w[i] + (i > 0 ? sp : 0);
            }
            return w;
        }

        static void Spaced(Graphics g, string s, Font f, Brush b, float x, float y, float sp, int align)
        {
            float total;
            var w = CharWidths(g, s, f, out total, sp);
            if (align == 1) x -= total / 2; else if (align == 2) x -= total;
            for (int i = 0; i < s.Length; i++)
            {
                g.DrawString(s[i].ToString(), f, b, x, y, Typo);
                x += w[i] + sp;
            }
        }

        static float TextW(Graphics g, string s, Font f) { return g.MeasureString(s, f, 1000, Typo).Width; }

        static void ArcText(Graphics g, string s, Font f, Brush b, float r, float mid, float sp)
        {
            bool bottom = mid > 0 && mid < 180;
            float total;
            var w = CharWidths(g, s, f, out total, sp);
            const float RAD = 180f / (float)Math.PI;
            float a = bottom ? mid + total / 2 / r * RAD : mid - total / 2 / r * RAD;
            float fh = f.GetHeight(g);
            for (int i = 0; i < s.Length; i++)
            {
                float half = w[i] / 2 / r * RAD;
                float ac = bottom ? a - half : a + half;
                var st = g.Save();
                PointF p = Polar(r, ac);
                g.TranslateTransform(p.X, p.Y);
                g.RotateTransform(bottom ? ac - 90 : ac + 90);
                g.DrawString(s[i].ToString(), f, b, -w[i] / 2, -fh * 0.52f, Typo);
                g.Restore(st);
                float step = (w[i] + sp) / r * RAD;
                a = bottom ? a - step : a + step;
            }
        }

        // ---------------- çizim ----------------
        public void Render(Graphics g)
        {
            if (!snapped) Snap();
            g.ResetTransform();
            g.CompositingQuality = CompositingQuality.HighSpeed;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImageUnscaled(BgFor(dHeat), 0, 0);
            g.ScaleTransform(Scale, Scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            Color hc = HeatColor(dHeat);
            DrawOuterWind(g, hc);
            DrawBoost(g, hc);
            DrawModes(g, hc);
            DrawRotor(g, hc);
            DrawParticles(g, hc);
            DrawChrome(g, hc);
        }

        void DrawOuterWind(Graphics g, Color hc)
        {
            using (var pen = new Pen(Color.White, 1f))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                for (int i = 16; i < NS; i++)
                {
                    float life = salpha[i];
                    float al = (life < 1 ? life : 2 - life) * (14 + Rpm / 300f);
                    if (al < 1) continue;
                    pen.Color = A(Mix(Color.White, hc, 0.5f), al);
                    g.DrawArc(pen, CX - sr[i], CY - sr[i], sr[i] * 2, sr[i] * 2, sa[i], sl[i]);
                }
            }
        }

        void DrawBoost(Graphics g, Color hc)
        {
            bool manual = Mode == Fan.Custom;
            float sweep = BoostSweep * Boost / 100f;
            float strength = manual ? 1f : 0.42f;
            if (Boost > 0)
            {
                using (var glow = new Pen(A(hc, 38 * strength), 9f))
                    g.DrawArc(glow, CX - RBoost, CY - RBoost, RBoost * 2, RBoost * 2, BoostStart, sweep);
                using (var lg = new Pen(A(Mix(hc, Color.White, 0.15f), 235 * strength), 2.6f))
                {
                    lg.StartCap = LineCap.Round; lg.EndCap = LineCap.Round;
                    g.DrawArc(lg, CX - RBoost, CY - RBoost, RBoost * 2, RBoost * 2, BoostStart, Math.Max(0.5f, sweep));
                }
            }
            // düğme
            PointF k = Polar(RBoost, BoostStart + sweep);
            float kr = 6.5f + 2.5f * boostHover;
            using (var br = new SolidBrush(A(hc, 40 + 50 * boostHover)))
                g.FillEllipse(br, k.X - kr - 5, k.Y - kr - 5, (kr + 5) * 2, (kr + 5) * 2);
            using (var br = new SolidBrush(Color.FromArgb(16, 18, 22)))
                g.FillEllipse(br, k.X - kr, k.Y - kr, kr * 2, kr * 2);
            using (var pen = new Pen(A(Mix(hc, Color.White, 0.2f), 160 + 95 * Math.Max(strength, boostHover)), 2f))
                g.DrawEllipse(pen, k.X - kr, k.Y - kr, kr * 2, kr * 2);
            using (var br = new SolidBrush(A(hc, 255)))
                g.FillEllipse(br, k.X - 2f, k.Y - 2f, 4f, 4f);

            // etiket (alttaki boşlukta)
            float ly = CY + RBoost - 18;
            using (var br = new SolidBrush(Color.FromArgb(manual ? 150 : 105, 200, 205, 215)))
                Spaced(g, manual ? "MANUEL TAKVİYE" : "TAKVİYE", FTiny, br, CX, ly, 2.2f, 1);
            string v = "%" + Boost;
            using (var br = new SolidBrush(manual ? Color.FromArgb(240, 236, 230) : Color.FromArgb(120, 200, 205, 215)))
            {
                float w = TextW(g, v, FBoostVal);
                g.DrawString(v, FBoostVal, br, CX - w / 2, ly + 12, Typo);
            }
        }

        void DrawModes(Graphics g, Color hc)
        {
            float rm = (RModeIn + RModeOut) / 2f, bw = RModeOut - RModeIn;
            var rect = new RectangleF(CX - rm, CY - rm, rm * 2, rm * 2);
            Color baseC = Color.FromArgb(25, 28, 35), hovC = Color.FromArgb(40, 44, 54);
            Color core = Mix(hc, Color.White, 0.08f);
            for (int i = 0; i < 4; i++)
            {
                float start = SegMid[i] - SegHalf, sweep = SegHalf * 2;
                float a = act[i], h = hov[i];
                bool pending = Pending == Fan.Modes[i] && Mode != Pending;
                float pulse = pending ? 0.5f + 0.5f * (float)Math.Sin(t * 7) : 0f;

                if (a > 0.02f)
                {
                    using (var glow = new Pen(A(hc, 55 * a), bw + 16))
                        g.DrawArc(glow, rect, start + 1, sweep - 2);
                    using (var glow = new Pen(A(hc, 70 * a), bw + 6))
                        g.DrawArc(glow, rect, start, sweep);
                }
                Color restC = Mix(baseC, hovC, h);
                using (var lgb = new LinearGradientBrush(Polar(rm, start), Polar(rm, start + sweep),
                    Mix(restC, Mix(core, Color.FromArgb(120, 20, 10), 0.45f), a), Mix(restC, Mix(core, Color.FromArgb(255, 236, 190), 0.25f), a)))
                using (var pen = new Pen(lgb, bw))
                {
                    lgb.WrapMode = WrapMode.TileFlipXY;
                    g.DrawArc(pen, rect, start, sweep);
                }
                if (a > 0.02f)
                {
                    // korun içinde parlayan ince damar
                    using (var pen = new Pen(A(Mix(core, Color.FromArgb(255, 240, 200), 0.6f), 140 * a), 1.2f))
                        g.DrawArc(pen, CX - RModeIn - 3, CY - RModeIn - 3, (RModeIn + 3) * 2, (RModeIn + 3) * 2, start + 2, sweep - 4);
                }
                if (pending)
                    using (var pen = new Pen(A(hc, 90 + 140 * pulse), 2f))
                    {
                        g.DrawArc(pen, CX - RModeOut - 3, CY - RModeOut - 3, (RModeOut + 3) * 2, (RModeOut + 3) * 2, start, sweep);
                        g.DrawArc(pen, CX - RModeIn + 3, CY - RModeIn + 3, (RModeIn - 3) * 2, (RModeIn - 3) * 2, start, sweep);
                    }
                // kenar uç çentikleri
                using (var pen = new Pen(Color.FromArgb((int)(40 + 60 * h), 255, 255, 255), 1f))
                {
                    g.DrawLine(pen, Polar(RModeIn, start), Polar(RModeOut, start));
                    g.DrawLine(pen, Polar(RModeIn, start + sweep), Polar(RModeOut, start + sweep));
                }
                Color txt = Mix(Mix(Color.FromArgb(128, 136, 150), Color.FromArgb(225, 228, 236), h), Color.FromArgb(28, 14, 8), a);
                using (var br = new SolidBrush(txt))
                    ArcText(g, SegLabel[i], FArc, br, rm, SegMid[i], 2.6f);
            }
        }

        void DrawRotor(Graphics g, Color hc)
        {
            // termometre çentikleri: sıcaklık arttıkça yanar
            int lit = float.IsNaN(Cpu) ? 0 : (int)Math.Round(dHeat * 72);
            using (var on = new Pen(A(hc, 210), 1.6f))
            using (var off = new Pen(Color.FromArgb(22, 255, 255, 255), 1f))
                for (int i = 0; i < 72; i++)
                {
                    float a = 270f + i * 5f;
                    float r0 = i % 6 == 0 ? 118.5f : 121f;
                    g.DrawLine(i < lit ? on : off, Polar(r0, a), Polar(125f, a));
                }

            float omega = Rpm * 0.075f;
            // iç rüzgâr
            using (var pen = new Pen(Color.White, 1.1f))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                for (int i = 0; i < 16; i++)
                {
                    float life = salpha[i];
                    float al = (life < 1 ? life : 2 - life) * (18 + Rpm / 110f);
                    if (al < 1) continue;
                    pen.Color = A(Mix(Color.White, hc, 0.35f), al);
                    float len = sl[i] * (0.4f + Rpm / 6000f);
                    g.DrawArc(pen, CX - sr[i], CY - sr[i], sr[i] * 2, sr[i] * 2, sa[i], len);
                }
            }

            // kanatlar: hız izi + gövde
            var st = g.Save();
            g.TranslateTransform(CX, CY);
            float trail = Clamp(omega * 0.02f, 0.5f, 8.5f);
            using (var tb = new SolidBrush(Color.Black))
                for (int kk = 5; kk >= 1; kk--)
                {
                    tb.Color = A(hc, 46f * (1 - kk / 6.5f) * Clamp(omega / 120f, 0.2f, 1f));
                    for (int b = 0; b < 3; b++)
                    {
                        var s2 = g.Save();
                        g.RotateTransform(rot + b * 120f - kk * trail);
                        g.FillPath(tb, Blade);
                        g.Restore(s2);
                    }
                }
            using (var lg = new LinearGradientBrush(new PointF(18, 0), new PointF(RBladeOut + 4, 0),
                Color.FromArgb(255, 26, 29, 36), Mix(hc, Color.White, 0.12f)))
            using (var edge = new Pen(A(Mix(hc, Color.White, 0.35f), 170), 1f))
            {
                var bl = new Blend(3);
                bl.Factors = new[] { 0f, 0.25f, 1f };
                bl.Positions = new[] { 0f, 0.55f, 1f };
                lg.Blend = bl;
                for (int b = 0; b < 3; b++)
                {
                    var s2 = g.Save();
                    g.RotateTransform(rot + b * 120f);
                    g.FillPath(lg, Blade);
                    g.DrawPath(edge, Blade);
                    g.Restore(s2);
                }
            }
            g.Restore(st);

            // göbek
            using (var p = new GraphicsPath())
            {
                p.AddEllipse(CX - RHub, CY - RHub, RHub * 2, RHub * 2);
                using (var pg = new PathGradientBrush(p))
                {
                    pg.CenterPoint = new PointF(CX, CY - 14);
                    pg.CenterColor = Color.FromArgb(255, 30, 33, 41);
                    pg.SurroundColors = new[] { Color.FromArgb(255, 11, 12, 15) };
                    g.FillPath(pg, p);
                }
            }
            using (var pen = new Pen(A(hc, 60), 6f))
                g.DrawEllipse(pen, CX - RHub - 1, CY - RHub - 1, RHub * 2 + 2, RHub * 2 + 2);
            using (var pen = new Pen(A(Mix(hc, Color.White, 0.25f), 200), 1.4f))
                g.DrawEllipse(pen, CX - RHub, CY - RHub, RHub * 2, RHub * 2);
            using (var pen = new Pen(Color.FromArgb(18, 255, 255, 255), 1f))
                g.DrawEllipse(pen, CX - RHub + 6, CY - RHub + 6, (RHub - 6) * 2, (RHub - 6) * 2);

            // sıcaklık
            string num = float.IsNaN(Cpu) ? "—" : ((int)Math.Round(dCpu)).ToString();
            Font nf = float.IsNaN(Cpu) ? FVal : FNum;
            float nw = TextW(g, num, nf);
            float ny = float.IsNaN(Cpu) ? CY - 20 : CY - 42;
            using (var br = new SolidBrush(Color.FromArgb(244, 240, 234)))
                g.DrawString(num, nf, br, CX - nw / 2 - (float.IsNaN(Cpu) ? 0 : 4), ny, Typo);
            if (!float.IsNaN(Cpu))
                using (var br = new SolidBrush(Mix(hc, Color.White, 0.1f)))
                    g.DrawString("°", FDeg, br, CX + nw / 2 - 3, ny + 6, Typo);
            using (var br = new SolidBrush(Color.FromArgb(130, 200, 205, 215)))
                Spaced(g, "CPU", FTiny, br, CX, CY + 22, 3f, 1);
        }

        void DrawParticles(Graphics g, Color hc)
        {
            Color hot = Mix(hc, Color.FromArgb(255, 240, 200), 0.35f);
            using (var br = new SolidBrush(Color.White))
                for (int i = 0; i < NP; i++)
                {
                    if (plife[i] <= 0) continue;
                    float k = plife[i] / pmax[i];
                    float al = (k > 0.8f ? (1 - k) / 0.2f : k) * (150 + 90 * dHeat);
                    float s = psz[i] * (0.6f + 0.4f * k);
                    br.Color = A(hc, al * 0.28f);
                    g.FillEllipse(br, px[i] - s * 2.4f, py[i] - s * 2.4f, s * 4.8f, s * 4.8f);
                    br.Color = A(hot, al);
                    g.FillEllipse(br, px[i] - s, py[i] - s, s * 2, s * 2);
                }
        }

        void DrawChrome(Graphics g, Color hc)
        {
            // başlık
            float pulse = 0.6f + 0.4f * (float)Math.Sin(t * 2.2);
            using (var br = new SolidBrush(A(hc, 60 * pulse)))
                g.FillEllipse(br, 26 - 8, 28 - 8, 16, 16);
            using (var br = new SolidBrush(Mix(hc, Color.White, 0.2f)))
                g.FillEllipse(br, 26 - 3.5f, 28 - 3.5f, 7, 7);
            using (var br = new SolidBrush(Color.FromArgb(238, 234, 228)))
                Spaced(g, "TET", FBrand, br, 40, 20, 3.2f, 0);
            using (var br = new SolidBrush(Color.FromArgb(140, 200, 205, 215)))
                Spaced(g, "FAN", FBrandL, br, 76, 20, 3.2f, 0);
            using (var pen = new Pen(Color.FromArgb(40, 255, 255, 255), 1f))
                g.DrawLine(pen, 112, 28.5f, 140, 28.5f);
            string ms = Mode == 0xFFFFFFFF ? "MOD OKUNAMADI" : Fan.ModeName(Mode).ToUpper(Tr);
            using (var br = new SolidBrush(Color.FromArgb(120, 200, 205, 215)))
                Spaced(g, ms, FTiny, br, 148, 22, 2f, 0);

            // pencere denetimleri
            DrawCtl(g, W - 62, 28, Hover == HitMin, false);
            DrawCtl(g, W - 32, 28, Hover == HitClose, true);

            // alt panel
            float py0 = 478;
            Col(g, 80, py0, "FAN 1", float.IsNaN(R1) ? "—" : ((int)Math.Round(dR1)).ToString("N0", Tr), "rpm",
                float.IsNaN(R1) ? 0 : dR1 / 5500f, hc);
            Col(g, 220, py0, "FAN 2", float.IsNaN(R2) ? "—" : ((int)Math.Round(dR2)).ToString("N0", Tr), "rpm",
                float.IsNaN(R2) ? 0 : dR2 / 5500f, hc);
            Col(g, 360, py0, "GPU", float.IsNaN(Gpu) ? "—" : ((int)Math.Round(dGpu)).ToString(), "°C",
                float.IsNaN(Gpu) ? 0 : HeatOf(dGpu), HeatColor(HeatOf(dGpu)));
            using (var pen = new Pen(Color.FromArgb(22, 255, 255, 255), 1f))
            {
                g.DrawLine(pen, 150, py0 + 4, 150, py0 + 50);
                g.DrawLine(pen, 290, py0 + 4, 290, py0 + 50);
                g.DrawLine(pen, 28, 556, W - 28, 556);
            }

            // durum
            Color sc;
            switch (StatusKind)
            {
                case 1: sc = A(hc, 255 * (0.45f + 0.55f * (0.5f + 0.5f * (float)Math.Sin(t * 6)))); break;
                case 2: sc = Color.FromArgb(255, 86, 74); break;
                case 3: sc = Color.FromArgb(120, 226, 160); break;
                default: sc = Color.FromArgb(110, 200, 190); break;
            }
            using (var br = new SolidBrush(sc))
                g.FillEllipse(br, 30, 573, 6, 6);
            using (var br = new SolidBrush(StatusKind == 2 ? Color.FromArgb(255, 150, 140) : Color.FromArgb(214, 218, 226)))
            {
                var r = new RectangleF(44, 567, W - 70, 18);
                using (var sf2 = new StringFormat(Typo))
                {
                    sf2.Trimming = StringTrimming.EllipsisCharacter;
                    sf2.FormatFlags |= StringFormatFlags.NoWrap;
                    sf2.FormatFlags &= ~StringFormatFlags.NoClip;
                    g.DrawString(Status, FStatus, br, r, sf2);
                }
            }
            using (var br = new SolidBrush(Color.FromArgb(104, 112, 126)))
                g.DrawString(Hint, FHint, br, 44, 590, Typo);

            // kenar
            using (var p = RoundRect(0.5f, 0.5f, W - 1, H - 1, 22))
            using (var pen = new Pen(Color.FromArgb(30, 255, 255, 255), 1f))
                g.DrawPath(pen, p);
        }

        void DrawCtl(Graphics g, float x, float y, bool hover, bool close)
        {
            if (hover)
                using (var br = new SolidBrush(close ? Color.FromArgb(210, 200, 46, 46) : Color.FromArgb(26, 255, 255, 255)))
                    g.FillEllipse(br, x - 12, y - 12, 24, 24);
            using (var pen = new Pen(hover ? Color.White : Color.FromArgb(140, 200, 205, 215), 1.4f))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                if (close) { g.DrawLine(pen, x - 4, y - 4, x + 4, y + 4); g.DrawLine(pen, x + 4, y - 4, x - 4, y + 4); }
                else g.DrawLine(pen, x - 5, y, x + 5, y);
            }
        }

        void Col(Graphics g, float cx, float y, string label, string val, string unit, float frac, Color c)
        {
            using (var br = new SolidBrush(Color.FromArgb(120, 200, 205, 215)))
                Spaced(g, label, FTiny, br, cx, y, 2.6f, 1);
            float vw = TextW(g, val, FVal), uw = TextW(g, unit, FUnit);
            float x0 = cx - (vw + 4 + uw) / 2;
            using (var br = new SolidBrush(Color.FromArgb(240, 236, 230)))
                g.DrawString(val, FVal, br, x0, y + 13, Typo);
            using (var br = new SolidBrush(Color.FromArgb(120, 200, 205, 215)))
                g.DrawString(unit, FUnit, br, x0 + vw + 4, y + 24, Typo);
            float bw = 84, bx = cx - bw / 2, by = y + 47;
            using (var br = new SolidBrush(Color.FromArgb(22, 255, 255, 255)))
                g.FillRectangle(br, bx, by, bw, 2);
            float f = Clamp(frac, 0, 1);
            if (f > 0)
            {
                using (var br = new SolidBrush(A(c, 60)))
                    g.FillRectangle(br, bx, by - 1.5f, bw * f, 5);
                using (var br = new SolidBrush(c))
                    g.FillRectangle(br, bx, by, bw * f, 2);
            }
        }

        // ---------------- isabet testi ----------------
        public int Hit(float x, float y)
        {
            if (Dist(x, y, W - 32, 28) <= 13) return HitClose;
            if (Dist(x, y, W - 62, 28) <= 13) return HitMin;
            float r = Dist(x, y, CX, CY);
            float a = AngleOf(x, y);
            if (r >= RModeIn - 3 && r <= RModeOut + 3)
                for (int i = 0; i < 4; i++)
                    if (AngDiff(a, SegMid[i]) <= SegHalf) return HitSeg + i;
            if (r >= RBoost - 13 && r <= RBoost + 14)
            {
                float rel = (a - BoostStart + 720f) % 360f;
                if (rel <= BoostSweep + 4) return HitBoost;
            }
            return 0;
        }

        public int BoostAt(float x, float y)
        {
            float rel = (AngleOf(x, y) - BoostStart + 720f) % 360f;
            if (rel > BoostSweep) rel = rel > BoostSweep + (360 - BoostSweep) / 2 ? 0 : BoostSweep;
            return (int)Math.Round(rel / BoostSweep * 100f);
        }

        static float Dist(float x, float y, float cx, float cy) { float dx = x - cx, dy = y - cy; return (float)Math.Sqrt(dx * dx + dy * dy); }
        static float AngleOf(float x, float y)
        {
            float a = (float)(Math.Atan2(y - CY, x - CX) * 180 / Math.PI);
            return a < 0 ? a + 360 : a;
        }
    }

    class MainForm : Form
    {
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        readonly Scene sc = new Scene(Environment.TickCount);
        readonly System.Windows.Forms.Timer anim, poll;
        readonly Stopwatch clock = Stopwatch.StartNew();
        double last;
        volatile bool busy;
        DateTime holdUntil = DateTime.MinValue;
        bool keyBoost;

        public MainForm()
        {
            float s;
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) s = g.DpiX / 96f;
            if (s < 1f) s = 1f;
            sc.Scale = s;

            Text = "Tet Fan";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size((int)Math.Ceiling(Scene.W * s), (int)Math.Ceiling(Scene.H * s));
            BackColor = Color.FromArgb(16, 18, 22);
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            using (var p = Scene.RoundRect(0, 0, Scene.W, Scene.H, 22))
            using (var m = new Matrix())
            {
                m.Scale(s, s);
                p.Transform(m);
                Region = new Region(p);
            }

            anim = new System.Windows.Forms.Timer { Interval = 33 };
            anim.Tick += delegate { Step(); };
            poll = new System.Windows.Forms.Timer { Interval = 2000 };
            poll.Tick += delegate { Poll(); };
            Shown += delegate { anim.Start(); poll.Start(); Poll(); };
            Activated += delegate { anim.Interval = 33; };
            Deactivate += delegate { anim.Interval = 80; };
            Resize += delegate
            {
                if (WindowState == FormWindowState.Minimized) anim.Stop();
                else if (!anim.Enabled) { last = clock.Elapsed.TotalSeconds; anim.Start(); Invalidate(); }
            };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.Style |= 0x20000; // WS_MINIMIZEBOX: görev çubuğundan küçült/geri getir
                return cp;
            }
        }

        void Step()
        {
            double now = clock.Elapsed.TotalSeconds;
            float dt = (float)Math.Min(0.1, now - last);
            last = now;
            sc.Update(dt);
            if (DateTime.Now > holdUntil && sc.StatusKind == 3) { sc.StatusKind = 0; RestoreStatus(); }
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { sc.Render(e.Graphics); }

        float LX(int x) { return x / sc.Scale; }
        float LY(int y) { return y / sc.Scale; }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            float x = LX(e.X), y = LY(e.Y);
            if (sc.BoostDrag) { sc.Boost = sc.BoostAt(x, y); return; }
            int h = sc.Hit(x, y);
            sc.Hover = h;
            Cursor = h != 0 ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e) { if (!sc.BoostDrag) sc.Hover = 0; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            float x = LX(e.X), y = LY(e.Y);
            int h = sc.Hit(x, y);
            if (h == Scene.HitClose) { Close(); return; }
            if (h == Scene.HitMin) { WindowState = FormWindowState.Minimized; return; }
            if (h >= Scene.HitSeg && h < Scene.HitSeg + 4) { ApplyMode(Fan.Modes[h - Scene.HitSeg]); return; }
            if (h == Scene.HitBoost) { sc.BoostDrag = true; sc.Boost = sc.BoostAt(x, y); Capture = true; return; }
            ReleaseCapture();
            SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); // pencereyi sürükle
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (!sc.BoostDrag) return;
            sc.BoostDrag = false;
            Capture = false;
            ApplyBoost(sc.Boost);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D4) ApplyMode(Fan.Modes[e.KeyCode - Keys.D1]);
            else if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) { sc.Boost = Math.Max(0, sc.Boost - 5); keyBoost = true; }
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) { sc.Boost = Math.Min(100, sc.Boost + 5); keyBoost = true; }
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (keyBoost && (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right || e.KeyCode == Keys.Up || e.KeyCode == Keys.Down))
            {
                keyBoost = false;
                ApplyBoost(sc.Boost);
            }
        }

        static float T(uint t) { return (t == 0xFFFFFFFF || t == 0 || t > 150) ? float.NaN : t; }
        static float R(uint r) { return r == 0xFFFFFFFF ? float.NaN : r; }

        void Poll()
        {
            if (busy) return;
            busy = true;
            var th = new Thread(delegate ()
            {
                string err = null; uint cpu = 0xFFFFFFFF, gpu = 0xFFFFFFFF, f1 = 0xFFFFFFFF, f2 = 0xFFFFFFFF, mode = 0xFFFFFFFF;
                try { cpu = Fan.Temp(0x01); gpu = Fan.Temp(0x06); f1 = Fan.Rpm(Fan.Fan1); f2 = Fan.Rpm(Fan.Fan2); mode = Fan.GetMode(); }
                catch (Exception e) { err = e.Message; }
                busy = false;
                try { BeginInvoke((Action)delegate { Show_(cpu, gpu, f1, f2, mode, err); }); } catch { }
            });
            th.IsBackground = true; th.Start();
        }

        void Show_(uint cpu, uint gpu, uint f1, uint f2, uint mode, string err)
        {
            if (err != null)
            {
                sc.Cpu = sc.Gpu = sc.R1 = sc.R2 = float.NaN;
                sc.Mode = 0xFFFFFFFF;
                Status("Okuma hatası: " + err, 2, 0);
                return;
            }
            sc.Cpu = T(cpu); sc.Gpu = T(gpu); sc.R1 = R(f1); sc.R2 = R(f2);
            sc.Mode = mode;
            if (DateTime.Now > holdUntil || sc.StatusKind == 2 && holdUntil == DateTime.MinValue) RestoreStatus();
        }

        void RestoreStatus()
        {
            sc.StatusKind = 0;
            sc.Status = sc.Mode == 0xFFFFFFFF ? "Mod okunamadı." : "Okunan mod: " + Fan.ModeName(sc.Mode) + ". Değerler 2 sn'de bir yenilenir.";
        }

        void Status(string s, int kind, int holdSec)
        {
            sc.Status = s; sc.StatusKind = kind;
            holdUntil = holdSec > 0 ? DateTime.Now.AddSeconds(holdSec) : DateTime.MinValue;
        }

        void Run(string what, Func<string> work)
        {
            if (busy) { Status("Bir işlem sürüyor, biraz bekle.", 2, 3); return; }
            busy = true;
            Status(what + "…", 1, 60);
            var th = new Thread(delegate ()
            {
                string msg; bool bad; uint mode = 0xFFFFFFFF;
                try
                {
                    msg = work();
                    Thread.Sleep(800);
                    mode = Fan.GetMode();
                    bad = msg != null && msg.StartsWith("!");
                    if (bad) msg = msg.Substring(1);
                }
                catch (Exception e) { msg = "Hata: " + e.Message; bad = true; }
                busy = false;
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        sc.Pending = 0xFFFFFFFF;
                        if (mode != 0xFFFFFFFF) sc.Mode = mode;
                        Status(msg, bad ? 2 : 3, bad ? 10 : 5);
                    });
                }
                catch { }
            });
            th.IsBackground = true; th.Start();
        }

        void ApplyMode(uint mode)
        {
            if (busy) { Status("Bir işlem sürüyor, biraz bekle.", 2, 3); return; }
            sc.Pending = mode;
            Run(Fan.ModeName(mode) + " uygulanıyor", delegate
            {
                uint r = Fan.SetMode(mode);
                Thread.Sleep(800);
                uint back = Fan.GetMode();
                if (r != 0 || back != mode)
                    return "!Mod uygulanamadı (istenen: " + Fan.ModeName(mode) + ", gerçek: " + Fan.ModeName(back) + ").";
                return "Mod uygulandı: " + Fan.ModeName(back) + ".";
            });
        }

        void ApplyBoost(int pct)
        {
            Run("Takviye %" + pct + " uygulanıyor", delegate
            {
                uint r0 = Fan.SetMode(Fan.Custom);
                Thread.Sleep(500);
                uint v = Fan.Pct(pct);
                uint r1 = Fan.Boost(Fan.Fan1, v), r2 = Fan.Boost(Fan.Fan2, v);
                if (r0 != 0 || r1 != 0 || r2 != 0) return "!Takviye uygulanamadı (BIOS reddetti).";
                uint back = Fan.GetMode();
                if (back != Fan.Custom) return "!Takviye yazıldı ama mod Manuel olmadı (gerçek: " + Fan.ModeName(back) + ").";
                return "Manuel mod, takviye %" + pct + " uygulandı.";
            });
        }
    }

    static class Shot
    {
        // WMI ve yükseltme olmadan örnek verilerle sahneyi PNG'ye çizer.
        public static int Run(string path, string state, float scale)
        {
            var sc = new Scene(42);
            sc.Scale = scale;
            switch (state)
            {
                case "serin":
                    sc.Cpu = 44; sc.Gpu = 39; sc.R1 = 2350; sc.R2 = 2290; sc.Mode = Fan.Sessiz;
                    sc.Status = "Okunan mod: Sessiz. Değerler 2 sn'de bir yenilenir."; sc.StatusKind = 0; sc.Hover = Scene.HitSeg + 1;
                    break;
                case "sicak":
                    sc.Cpu = 97; sc.Gpu = 86; sc.R1 = 5010; sc.R2 = 4960; sc.Mode = Fan.GMode;
                    sc.Status = "Mod uygulandı: Full (G-Mode)."; sc.StatusKind = 3;
                    break;
                case "manuel":
                    sc.Cpu = 81; sc.Gpu = 72; sc.R1 = 4820; sc.R2 = 4770; sc.Mode = Fan.Custom; sc.Boost = 65; sc.Hover = Scene.HitBoost;
                    sc.Status = "Manuel mod, takviye %65 uygulandı."; sc.StatusKind = 3;
                    break;
                case "hata":
                    sc.Status = "Okuma hatası: AWCC WMI arayuzu bulunamadi"; sc.StatusKind = 2;
                    sc.Pending = Fan.Performans; sc.Boost = 0;
                    break;
                default: // ilik
                    sc.Cpu = 68; sc.Gpu = 61; sc.R1 = 4310; sc.R2 = 4240; sc.Mode = Fan.Dengeli;
                    sc.Status = "Okunan mod: Dengeli. Değerler 2 sn'de bir yenilenir."; sc.StatusKind = 0;
                    break;
            }
            sc.Snap();
            for (int i = 0; i < 150; i++) sc.Update(1f / 30f);

            int w = (int)Math.Ceiling(Scene.W * scale), h = (int)Math.Ceiling(Scene.H * scale);
            using (var raw = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            using (var outp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(raw)) sc.Render(g);
                using (var g = Graphics.FromImage(outp))
                using (var tb = new TextureBrush(raw))
                using (var p = Scene.RoundRect(0, 0, w, h, 22 * scale))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.FillPath(tb, p);
                }
                outp.Save(path, ImageFormat.Png);
            }
            return 0;
        }
    }

    static class DeviceGuard
    {
        const string SupportedModel = "dellg167630";

        static string Norm(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? "") if (!char.IsWhiteSpace(c)) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }

        public static bool Supported()
        {
            string maker = "?", model = "?";
            try
            {
                var s = new ManagementObjectSearcher(new ManagementScope(@"root\CIMV2"),
                    new ObjectQuery("SELECT Manufacturer, Model FROM Win32_ComputerSystem"));
                foreach (ManagementObject o in s.Get())
                {
                    maker = Convert.ToString(o["Manufacturer"]);
                    model = Convert.ToString(o["Model"]);
                    break;
                }
            }
            catch { }

            bool ok = Norm(model) == SupportedModel;
            if (ok)
            {
                try { new ManagementClass(new ManagementScope(@"root\WMI"), new ManagementPath("AWCCWmiMethodFunction"), null).Get(); }
                catch (ManagementException ex)
                {
                    if (ex.ErrorCode == ManagementStatus.NotFound || ex.ErrorCode == ManagementStatus.InvalidClass) ok = false;
                }
                catch { }
            }
            if (!ok) ShowUnsupported(maker, model);
            return ok;
        }

        static void ShowUnsupported(string maker, string model)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var f = new Form())
            {
                f.Text = "Tet Fan";
                f.StartPosition = FormStartPosition.CenterScreen;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false; f.MinimizeBox = false;
                f.ClientSize = new Size(420, 190);
                var l = new Label
                {
                    Left = 20, Top = 16, Width = 380, Height = 120,
                    Font = new Font("Segoe UI", 10f),
                    Text = "Bu cihaz desteklenmiyor.\r\n\r\nAlgılanan cihaz: " + maker + " " + model +
                           "\r\n\r\nTet Fan yalnız Dell G16 7630 için yapıldı ve test edildi. Fanlara hiçbir ayar yazılmadı."
                };
                var b = new Button { Text = "Kapat", Width = 90, Height = 30, Left = 310, Top = 146, DialogResult = DialogResult.OK };
                f.Controls.Add(l); f.Controls.Add(b);
                f.AcceptButton = b;
                f.ShowDialog();
            }
        }
    }

    static class Program
    {
        static bool IsAdmin()
        {
            using (var id = WindowsIdentity.GetCurrent())
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }

        static string Quote(string a) { return "\"" + a.Replace("\"", "\\\"") + "\""; }

        static int Relaunch(List<string> args, bool wait)
        {
            args.Add("--elevated");
            var sb = new StringBuilder();
            foreach (var a in args) { if (sb.Length > 0) sb.Append(' '); sb.Append(Quote(a)); }
            var psi = new ProcessStartInfo(Application.ExecutablePath, sb.ToString())
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = Path.GetDirectoryName(Application.ExecutablePath)
            };
            try
            {
                var p = Process.Start(psi);
                if (wait && p != null) { p.WaitForExit(); return p.ExitCode; }
                return 0;
            }
            catch (Win32Exception)
            {
                if (!wait)
                    MessageBox.Show("Fan ayarlarına erişmek için yönetici izni gerekiyor. İzin verilmediği için Tet Fan kapanıyor.",
                        "Tet Fan", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 5;
            }
        }

        [STAThread]
        static int Main(string[] argv)
        {
            var args = new List<string>(argv);
            bool elevated = args.Remove("--elevated");

            if (args.Count >= 2 && args[0] == "--shot")
            {
                string state = "ilik"; float scale = 1f;
                int i = args.IndexOf("--shot-state"); if (i >= 0 && i + 1 < args.Count) state = args[i + 1];
                i = args.IndexOf("--shot-scale"); if (i >= 0 && i + 1 < args.Count) float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out scale);
                if (scale < 0.5f || scale > 4f) scale = 1f;
                return Shot.Run(Path.GetFullPath(args[1]), state, scale);
            }

            bool selftest = args.Count >= 2 && args[0] == "--selftest";
            if (selftest) args[1] = Path.GetFullPath(args[1]);

            if (!DeviceGuard.Supported()) return 6;

            if (!IsAdmin())
            {
                if (elevated)
                {
                    if (!selftest)
                        MessageBox.Show("Yönetici hakkı alınamadı. Tet Fan fanlara erişemiyor.", "Tet Fan", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return 5;
                }
                return Relaunch(args, selftest);
            }

            if (selftest) return SelfTest.Run(args[1]);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }
    }
}
