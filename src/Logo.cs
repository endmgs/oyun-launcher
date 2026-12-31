// Launcher'in isareti: yana yatik, tek cizgilik bir "e". Hem pencerede (tema renginde) hem simgede kullanilir.
using System.Windows;
using System.Windows.Media;

namespace EndmgsLauncher
{
    public static class Logo
    {
        // 100x100 birimlik alanda cizilir. kalin: kucuk boylarda okunsun diye cizgi kalinligi.
        public static Drawing Ciz(Color ust, Color alt, Color harf, double kalin)
        {
            var g = new DrawingGroup();
            using (var d = g.Open())
            {
                var zemin = new LinearGradientBrush(ust, alt, new Point(0.1, 0), new Point(0.9, 1));
                d.DrawRoundedRectangle(zemin, null, new Rect(0, 0, 100, 100), 25, 25);
                d.PushTransform(new RotateTransform(-24, 50, 50));
                var kalem = new Pen(new SolidColorBrush(harf), kalin) { LineJoin = PenLineJoin.Round };
                d.DrawGeometry(null, kalem, Geometry.Parse("M24,50 H76 A26,26 0 1 0 65.5,70.9"));
                d.Pop();
            }
            g.Freeze();
            return g;
        }
    }
}
