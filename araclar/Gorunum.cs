// Launcher'in iki gorselini cizer: src/manzara.jpg (pencerenin arkasi) ve src/ikon.ico.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

static class Gorunum
{
    const int G = 1920, Y = 1200;
    static readonly Random R = new Random(2009);

    static Color C(string s) { return (Color)ColorConverter.ConvertFromString(s); }
    static double Ara(double a, double b) { return a + R.NextDouble() * (b - a); }
    static Geometry Yol(string s) { return Geometry.Parse(s); }

    // "0 #fff 1 #000" -> duraklar
    static GradientStopCollection Dur(string s)
    {
        var p = s.Split(' ');
        var d = new GradientStopCollection();
        for (int i = 0; i < p.Length; i += 2)
            d.Add(new GradientStop(C(p[i + 1]), double.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture)));
        return d;
    }
    static Brush Dikey(string s) { return new LinearGradientBrush(Dur(s), 90); }
    static Brush Yatay(string s) { return new LinearGradientBrush(Dur(s), 0); }
    static Brush Isin(string s) { return new RadialGradientBrush(Dur(s)); }

    static Visual Katman(double bulanik, Action<DrawingContext> ciz)
    {
        var v = new DrawingVisual();
        if (bulanik > 0) v.Effect = new BlurEffect { Radius = bulanik, RenderingBias = RenderingBias.Quality };
        using (var d = v.RenderOpen()) ciz(d);
        return v;
    }

    static RenderTargetBitmap Bas(int g, int y, double olcek, params Visual[] katmanlar)
    {
        var b = new RenderTargetBitmap(g, y, 96, 96, PixelFormats.Pbgra32);
        foreach (var k in katmanlar)
        {
            var kap = new ContainerVisual { Transform = new ScaleTransform(olcek, olcek) };
            kap.Children.Add(k);
            b.Render(kap);
        }
        return b;
    }

    static void Kabarcik(DrawingContext d, double x, double y, double r)
    {
        var m = new Point(x, y);
        d.DrawEllipse(Isin("0 #00FFFFFF 0.62 #0CFFFFFF 0.86 #40D8F6FF 0.96 #B0FFFFFF 1 #50FFFFFF"), null, m, r, r);
        d.DrawEllipse(null, new Pen(new LinearGradientBrush(Dur("0 #90B6F3FF 0.35 #60FFC8F0 0.65 #60FFF6B0 1 #90A8FFD0"), 45), r * 0.05), m, r * 0.93, r * 0.93);
        d.PushTransform(new RotateTransform(-38, x, y));
        d.DrawEllipse(Dikey("0 #F2FFFFFF 1 #10FFFFFF"), null, new Point(x, y - r * 0.62), r * 0.46, r * 0.2);
        d.Pop();
        d.PushTransform(new RotateTransform(-38, x, y));
        d.DrawEllipse(Dikey("0 #00FFFFFF 1 #90FFFFFF"), null, new Point(x, y + r * 0.72), r * 0.36, r * 0.11);
        d.Pop();
    }

    static void Bulut(DrawingContext d, double x, double y, double o)
    {
        for (int i = 0; i < 26; i++)
        {
            double t = Ara(-1, 1), boy = (1 - t * t) * 62 * o + 14;
            d.DrawEllipse(new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)), null,
                new Point(x + t * 190 * o, y - Ara(0, boy)), Ara(34, 62) * o, Ara(22, 40) * o);
        }
    }

    // Tepenin sirtini verir, cimler buraya dikilir.
    static double Sirt(double x) { return 985 - 95 * Math.Sin((x + 260) / 610.0) + 28 * Math.Sin(x / 290.0) + x * 0.045; }

    static Geometry OnTepe()
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(-20, Y + 20), true, true);
            for (int x = -20; x <= G + 20; x += 10) c.LineTo(new Point(x, Sirt(x)), false, true);
            c.LineTo(new Point(G + 20, Y + 20), false, false);
        }
        return g;
    }

    static void Cim(DrawingContext d, double x, double y, double boy, Color renk)
    {
        double egim = Ara(-0.5, 0.75) * boy, en = boy * 0.055 + 0.7;
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(x - en, y), true, true);
            c.QuadraticBezierTo(new Point(x - en + egim * 0.2, y - boy * 0.6), new Point(x + egim, y - boy), false, true);
            c.QuadraticBezierTo(new Point(x + en + egim * 0.3, y - boy * 0.5), new Point(x + en, y), false, true);
        }
        var f = new LinearGradientBrush(Color.FromArgb(0, renk.R, renk.G, renk.B), renk, new Point(0, 1), new Point(0, 0.25));
        d.DrawGeometry(f, null, g);
    }

    static BitmapSource Manzara()
    {
        var alan = new Rect(0, 0, G, Y);
        var k = new List<Visual>();
        k.Add(Katman(0, d => d.DrawRectangle(Dikey("0 #0C5FB4 0.22 #1F8BDA 0.45 #58BDEE 0.64 #B4E8FA 0.76 #F2FDFF 1 #F2FDFF"), null, alan)));
        // gunes ve isiklari
        k.Add(Katman(0, d => d.DrawEllipse(Isin("0 #FFFFFFFF 0.08 #E0FFFFF4 0.3 #70FFFDE0 0.65 #20FFFFFF 1 #00FFFFFF"), null, new Point(470, 330), 560, 560)));
        k.Add(Katman(26, d =>
        {
            for (int i = 0; i < 9; i++)
            {
                double a = 0.25 + i * 0.27, e = Ara(0.03, 0.075);
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(470, 330), true, true);
                    c.LineTo(new Point(470 + 1500 * Math.Cos(a - e), 330 + 1500 * Math.Sin(a - e)), false, false);
                    c.LineTo(new Point(470 + 1500 * Math.Cos(a + e), 330 + 1500 * Math.Sin(a + e)), false, false);
                }
                d.DrawGeometry(new SolidColorBrush(Color.FromArgb(34, 255, 255, 255)), null, g);
            }
        }));
        // isik kurdeleleri
        k.Add(Katman(7, d =>
        {
            d.DrawGeometry(Yatay("0 #00FFFFFF 0.3 #78CFFBFF 0.7 #5AB8FFE0 1 #00FFFFFF"), null, Yol("M-40,250 C420,20 900,420 1960,60 C1300,520 760,150 -40,360 Z"));
            d.DrawGeometry(Yatay("0 #50FFFFFF 0.5 #609DF2FF 1 #20FFFFFF"), null, Yol("M-40,560 C520,250 1050,640 1960,250 C1350,660 700,430 -40,640 Z"));
            d.DrawGeometry(Yatay("0 #00FFFFFF 0.45 #60C6FFB0 1 #30FFFFFF"), null, Yol("M-40,120 C600,380 1100,40 1960,420 C1200,190 640,470 -40,190 Z"));
        }));
        k.Add(Katman(2, d =>
        {
            var p = new Pen(Yatay("0 #00FFFFFF 0.4 #B0FFFFFF 1 #00FFFFFF"), 2.5);
            d.DrawGeometry(null, p, Yol("M-40,250 C420,20 900,420 1960,60"));
            d.DrawGeometry(null, p, Yol("M-40,560 C520,250 1050,640 1960,250"));
        }));
        k.Add(Katman(22, d => { Bulut(d, 240, 770, 1.25); Bulut(d, 900, 800, 1.0); Bulut(d, 1530, 745, 1.5); Bulut(d, 1240, 180, 0.8); }));
        // uzak tepeler
        k.Add(Katman(3, d => d.DrawGeometry(Dikey("0 #A9DDC4 1 #5FB98A"), null, Yol("M-20,900 C300,780 560,930 900,860 C1250,790 1500,900 1960,800 L1960,1220 -20,1220 Z"))));
        k.Add(Katman(1.2, d => d.DrawGeometry(Dikey("0 #B9EC62 0.35 #6CC52E 1 #2E8E1C"), null, Yol("M-20,985 C420,1010 700,850 1180,880 C1520,900 1700,960 1960,890 L1960,1220 -20,1220 Z"))));
        // on tepe ve cimler
        var on = OnTepe();
        k.Add(Katman(0, d =>
        {
            d.DrawGeometry(Dikey("0 #B6EE45 0.22 #7ED321 0.6 #3FA312 1 #1D6E0C"), null, on);
            d.PushClip(on);
            d.DrawEllipse(Isin("0 #B0F6FFA0 1 #00F6FFA0"), null, new Point(420, 960), 620, 190);
            d.Pop();
        }));
        k.Add(Katman(0, d =>
        {
            for (int s = 0; s < 34; s++)
            {
                double t = s / 33.0;
                for (int i = 0; i < 330; i++)
                {
                    double x = Ara(-10, G + 10), y = Sirt(x) + 4 + t * 300 + Ara(-5, 5);
                    if (y > Y + 60) continue;
                    byte yes = (byte)(165 + 60 * (1 - t) + Ara(-35, 25)), kir = (byte)(yes * Ara(0.3, 0.72));
                    Cim(d, x, y, 13 + t * 62 + Ara(-4, 10), Color.FromArgb(200, kir, yes, (byte)Ara(12, 60)));
                }
            }
        }));
        // odak disi isiklar
        k.Add(Katman(3, d =>
        {
            for (int i = 0; i < 46; i++)
            {
                double r = Ara(6, 34), x = Ara(0, G), y = Ara(720, 1190);
                d.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)Ara(22, 70), 255, 255, (byte)Ara(190, 255))), null, new Point(x, y), r, r);
            }
        }));
        k.Add(Katman(0, d =>
        {
            Kabarcik(d, 118, 742, 74); Kabarcik(d, 286, 846, 50); Kabarcik(d, 62, 905, 32); Kabarcik(d, 222, 655, 25);
            Kabarcik(d, 335, 700, 17); Kabarcik(d, 700, 640, 64); Kabarcik(d, 860, 790, 36); Kabarcik(d, 1260, 560, 92);
            Kabarcik(d, 1450, 730, 48); Kabarcik(d, 1760, 610, 70); Kabarcik(d, 1640, 420, 30); Kabarcik(d, 1090, 420, 24);
        }));
        return new FormatConvertedBitmap(Bas(G, Y, 1, k.ToArray()), PixelFormats.Bgr24, null, 0);
    }

    // Cam bir kure: icinde yesil bir tepede acik duran isikli kapi.
    static BitmapSource Ikon(int n)
    {
        bool minik = n < 32;
        var orta = new Point(50, 50);
        var daire = new EllipseGeometry(orta, 47, 47);
        return Bas(n, n, n / 100.0, Katman(0, d =>
        {
            d.DrawGeometry(Dikey("0 #0B4FA3 0.45 #1E9BE6 0.8 #9BEBFF 1 #D8FBFF"), null, daire);
            d.PushClip(daire);
            d.DrawEllipse(Dikey("0 #B9F04A 0.3 #5DBB1B 1 #1C6E0A"), null, new Point(50, 104), 74, 40);
            if (!minik) d.DrawEllipse(Isin("0 #E0FFFFFF 0.4 #70FFFFE0 1 #00FFFFFF"), null, new Point(50, 48), 42, 46);
            d.DrawGeometry(Dikey("0 #F0FFFFD8 1 #00FFFFC0"), null, Yol("M36,74 L64,74 82,100 18,100 Z"));
            d.DrawRoundedRectangle(Brushes.White, minik ? null : new Pen(new SolidColorBrush(C("#0B5FA8")), 2.4), minik ? new Rect(34, 24, 32, 52) : new Rect(36, 27, 28, 48), 2, 2);
            if (!minik)
            {
                d.DrawGeometry(Dikey("0 #3FB2F0 1 #0A5CA8"), null, Yol("M36,27 L22,21 22,82 36,75 Z"));
                d.DrawEllipse(Brushes.White, null, new Point(25.5, 52), 1.7, 1.7);
            }
            d.DrawEllipse(Dikey("0 #E8FFFFFF 1 #18FFFFFF"), null, new Point(50, 20), 38, minik ? 13 : 19);
            d.Pop();
            d.DrawEllipse(null, new Pen(new SolidColorBrush(C("#0A3E7C")), minik ? 5 : 3), orta, 47, 47);
            if (!minik) d.DrawEllipse(null, new Pen(new SolidColorBrush(C("#90FFFFFF")), 1.8), orta, 44.4, 44.4);
        }));
    }

    static byte[] Kodla(BitmapEncoder e, BitmapSource b)
    {
        e.Frames.Add(BitmapFrame.Create(b));
        using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); }
    }

    [STAThread]
    static void Main(string[] a)
    {
        File.WriteAllBytes(Path.Combine(a[0], "manzara.jpg"), Kodla(new JpegBitmapEncoder { QualityLevel = 88 }, Manzara()));
        var boylar = new[] { 16, 24, 32, 48, 64, 256 };
        var pngler = boylar.Select(n => Kodla(new PngBitmapEncoder(), Ikon(n))).ToArray();
        using (var w = new BinaryWriter(File.Create(Path.Combine(a[0], "ikon.ico"))))
        {
            w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)boylar.Length);
            int yer = 6 + 16 * boylar.Length;
            for (int i = 0; i < boylar.Length; i++)
            {
                w.Write((byte)(boylar[i] % 256)); w.Write((byte)(boylar[i] % 256));
                w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)32);
                w.Write((uint)pngler[i].Length); w.Write((uint)yer);
                yer += pngler[i].Length;
            }
            foreach (var p in pngler) w.Write(p);
        }
    }
}
