// Tema rengi. Iki renkten (cerceve ve vurgu) butun firca takimini uretir.
// Cerceve 2009 Steam'inin kabartmali mat yuzeyi, sayfa 2019 kutuphanesinin koyu zemini.
using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace EndmgsLauncher
{
    public class Tema
    {
        public string Id, Ad;
        public Color Cerceve, Vurgu;

        static Color C(string s) { return (Color)ColorConverter.ConvertFromString(s); }
        static Tema T(string id, string ad, string cerceve, string vurgu) { return new Tema { Id = id, Ad = ad, Cerceve = C(cerceve), Vurgu = C(vurgu) }; }

        public static readonly Tema[] Hazir =
        {
            T("yesil", "2009 yeşili", "#4C5844", "#C4B550"),
            T("mavi", "2019 mavisi", "#2A475E", "#66C0F4"),
            T("turkuaz", "Turkuaz", "#2F5353", "#5FD0C2"),
            T("mor", "Mor", "#453D63", "#AE94F5"),
            T("pembe", "Pembe", "#573A50", "#EE86C4"),
            T("kirmizi", "Kırmızı", "#5A3738", "#F0726A"),
            T("turuncu", "Turuncu", "#5A4436", "#F0974E"),
            T("gri", "Gri", "#4A4A4D", "#D0D0D4")
        };

        // Kayitli deger hazir temanin adi ya da oyuncunun sectigi #RRGGBB rengidir.
        public static Tema Bul(string kayit)
        {
            var h = Hazir.FirstOrDefault(t => t.Id == kayit);
            if (h != null) return h;
            if (!string.IsNullOrEmpty(kayit) && kayit[0] == '#')
            {
                try { return Ozel(C(kayit)); }
                catch (FormatException) { }
            }
            return Hazir[0];
        }

        public static Tema Ozel(Color c)
        {
            double h, s, l;
            Ayir(c, out h, out s, out l);
            return new Tema
            {
                Id = string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B), Ad = "Özel renk",
                Cerceve = Hsl(h, s * 0.34, 0.29), Vurgu = Hsl(h, Math.Min(s, 0.85), 0.66)
            };
        }

        // ---- renk hesabi ----

        public static void Ayir(Color c, out double h, out double s, out double l)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double enc = Math.Max(r, Math.Max(g, b)), enk = Math.Min(r, Math.Min(g, b)), f = enc - enk;
            l = (enc + enk) / 2;
            s = f == 0 ? 0 : f / (1 - Math.Abs(2 * l - 1));
            h = f == 0 ? 0 : enc == r ? ((g - b) / f + 6) % 6 : enc == g ? (b - r) / f + 2 : (r - g) / f + 4;
        }

        public static Color Hsl(double h, double s, double l)
        {
            s = Math.Max(0, Math.Min(1, s)); l = Math.Max(0, Math.Min(1, l));
            double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h % 2 - 1)), m = l - c / 2;
            double r = h < 1 || h >= 5 ? c : h < 2 || h >= 4 ? x : 0;
            double g = h >= 1 && h < 3 ? c : h < 4 ? x : 0;
            double b = h >= 3 && h < 5 ? c : h >= 2 ? x : 0;
            if (h < 1) { g = x; b = 0; }
            return Color.FromRgb((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
        }

        static double Isiklilik(Color c)
        {
            Func<byte, double> k = v => { double x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); };
            return 0.2126 * k(c.R) + 0.7152 * k(c.G) + 0.0722 * k(c.B);
        }

        public static double Karsitlik(Color a, Color b)
        {
            double x = Isiklilik(a), y = Isiklilik(b);
            return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
        }

        // Hangi renk secilirse secilsin yazi okunsun: karsitlik yetene kadar acar ya da koyultur.
        static Color Okunur(double h, double s, double l, double adim, Color karsi)
        {
            while (l > 0.02 && l < 0.98 && Karsitlik(Hsl(h, s, l), karsi) < 4.6) l += adim;
            return Hsl(h, s, l);
        }

        static Brush Duz(Color c) { var f = new SolidColorBrush(c); f.Freeze(); return f; }

        static Brush Gecis(double aci, params object[] d)
        {
            var g = new GradientStopCollection();
            for (int i = 0; i < d.Length; i += 2) g.Add(new GradientStop((Color)d[i + 1], Convert.ToDouble(d[i])));
            var f = new LinearGradientBrush(g, aci);
            f.Freeze();
            return f;
        }

        static Color Say(Color c, byte a) { return Color.FromArgb(a, c.R, c.G, c.B); }

        public void Uygula(ResourceDictionary r)
        {
            double h, s, l, vh, vs, vl;
            Ayir(Cerceve, out h, out s, out l);
            Ayir(Vurgu, out vh, out vs, out vl);
            Color cerceve = Cerceve, sayfa = Hsl(h, s * 1.05, 0.105), ust = Hsl(h, s * 1.1, 0.165);
            Color vurgu = Okunur(vh, vs, vl, 0.01, cerceve);

            r["Cerceve"] = Duz(cerceve);
            r["CerceveUst"] = Gecis(90, 0, Hsl(h, s, l + 0.055), 1, Hsl(h, s, l - 0.02));
            r["Isik"] = Duz(Hsl(h, s * 0.9, l + 0.15));
            r["Golge"] = Duz(Hsl(h, s, l * 0.5));
            r["Liste"] = Duz(Hsl(h, s, l * 0.66));
            r["Sayfa"] = Duz(sayfa);
            r["Kumanda"] = Gecis(90, 0, Hsl(h, s * 1.15, 0.225), 1, ust);
            r["Panel"] = Duz(ust);
            r["Yazi"] = Duz(Hsl(h, Math.Min(s, 0.2), 0.91));
            r["Soluk"] = Duz(Okunur(h, Math.Min(s, 0.2), 0.66, 0.01, cerceve));
            r["Vurgu"] = Duz(vurgu);
            r["Dugme"] = Gecis(90, 0, Hsl(h, s, l + 0.07), 1, Hsl(h, s, l + 0.005));
            r["DugmeUstunde"] = Gecis(90, 0, Hsl(h, s, l + 0.13), 1, Hsl(h, s, l + 0.05));
            r["Secim"] = Gecis(0, 0, Say(vurgu, 0x66), 1, Say(vurgu, 0x14));
            r["Ustunde"] = Duz(Color.FromArgb(0x14, 255, 255, 255));
            r["AfisAlt"] = Gecis(90, 0, Say(sayfa, 0), 0.45, Say(sayfa, 0x20), 0.8, Say(sayfa, 0xB0), 1, sayfa);
            r["AfisYan"] = Gecis(0, 0, Say(sayfa, 0xC0), 0.55, Say(sayfa, 0));
            r["Cizgi"] = Gecis(0, 0, Say(vurgu, 0x90), 1, Say(vurgu, 0));

            // Indir / Guncelle dugmesi: vurgunun beyaz yazi tasiyacak kadar koyusu.
            double bs = Math.Min(vs, 0.52), bl;
            double _h, _s;
            Ayir(Okunur(vh, bs, 0.5, -0.01, Colors.White), out _h, out _s, out bl);
            r["Ana"] = Gecis(35, 0, Hsl(vh, bs, bl), 1, Hsl(vh, bs, bl * 0.68));
            r["AnaUstunde"] = Gecis(35, 0, Hsl(vh, bs, bl + 0.05), 1, Hsl(vh, bs, bl * 0.82));

            // 2009'un bloklu ilerleme cubugu: dolunun ustune zemin renginde araliklar.
            var dilim = new DrawingBrush(new GeometryDrawing(r["Liste"] as Brush, null, new RectangleGeometry(new Rect(7, 0, 2, 10))))
            {
                TileMode = TileMode.Tile, Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top,
                ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 9, 10),
                ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 9, 10)
            };
            dilim.Freeze();
            r["Dilim"] = dilim;

            var logo = new DrawingImage(Logo.Ciz(Hsl(vh, vs, 0.6), Hsl(h, Math.Max(s, vs * 0.55), 0.27), Colors.White, 12.5));
            logo.Freeze();
            r["LogoResmi"] = logo;
        }
    }
}
