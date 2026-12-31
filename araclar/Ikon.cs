// src/ikon.ico dosyasini src/Logo.cs'deki isaretten uretir.
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using EndmgsLauncher;

static class Ikon
{
    static byte[] Png(int n)
    {
        var v = new DrawingVisual();
        using (var d = v.RenderOpen())
        {
            d.PushTransform(new ScaleTransform(n / 100.0, n / 100.0));
            d.DrawDrawing(Logo.Ciz(Color.FromRgb(0xA9, 0xC2, 0x5A), Color.FromRgb(0x3C, 0x5A, 0x2B), Colors.White, n < 32 ? 15 : 12.5));
        }
        var b = new RenderTargetBitmap(n, n, 96, 96, PixelFormats.Pbgra32);
        b.Render(v);
        var e = new PngBitmapEncoder();
        e.Frames.Add(BitmapFrame.Create(b));
        using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); }
    }

    [STAThread]
    static void Main(string[] a)
    {
        var boylar = new[] { 16, 20, 24, 32, 48, 64, 256 };
        var pngler = boylar.Select(Png).ToArray();
        using (var w = new BinaryWriter(File.Create(a[0])))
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
