// Ana pencere. Gorunum Ana.xaml'de, burada yalniz davranis var.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace EndmgsLauncher
{
    public class Pencere
    {
        class Inis
        {
            public CancellationTokenSource Iptal = new CancellationTokenSource();
            public Ilerleme Son = new Ilerleme { Asama = "indiriliyor" };
        }

        class AcikOyun
        {
            public Process Surec;
            public DateTime Baslangic;
        }

        public readonly Window W;
        readonly Cekirdek cekirdek;
        Katalog katalog;
        Oyun secili;
        string inenId;
        Inis inis;
        bool kaldiriliyor;
        readonly Dictionary<string, AcikOyun> acik = new Dictionary<string, AcikOyun>();
        readonly Dictionary<string, string> hatalar = new Dictionary<string, string>();
        readonly HashSet<string> yarim = new HashSet<string>();
        readonly Dictionary<string, TextBlock> listeDurumlari = new Dictionary<string, TextBlock>();
        Action seritIsi;
        TaskCompletionSource<bool> onay;

        T Bul<T>(string ad) where T : class { return (T)W.FindName(ad); }
        TextBlock Yazi(string ad) { return Bul<TextBlock>(ad); }
        Button Tus(string ad) { return Bul<Button>(ad); }
        Brush Firca(string ad) { return (Brush)W.Resources[ad]; }

        static void Goster(object oge, bool acikMi)
        {
            ((UIElement)oge).Visibility = acikMi ? Visibility.Visible : Visibility.Collapsed;
        }

        public Pencere(Cekirdek c)
        {
            cekirdek = c;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Ana.xaml"))
                W = (Window)XamlReader.Load(s);

            var ikon = BitmapDecoder.Create(Assembly.GetExecutingAssembly().GetManifestResourceStream("ikon.ico"),
                BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            W.Icon = ikon.Frames.OrderByDescending(f => f.PixelWidth).First();
            Bul<Image>("Amblem").Source = W.Icon;
            Bul<Image>("BaslikSimgesi").Source = ikon.Frames.OrderBy(f => Math.Abs(f.PixelWidth - 24)).First();
            var manzara = BitmapFrame.Create(Assembly.GetExecutingAssembly().GetManifestResourceStream("manzara.jpg"),
                BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            Bul<Border>("Manzara").Background = new ImageBrush(manzara) { Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Bottom };
            KabarciklariBaslat();

            Tus("Kucult").Click += delegate { W.WindowState = WindowState.Minimized; };
            Tus("Buyut").Click += delegate { W.WindowState = W.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; };
            Tus("Kapat").Click += delegate { W.Close(); };
            W.StateChanged += delegate
            {
                bool b = W.WindowState == WindowState.Maximized;
                // Kenarliksiz pencere tam ekranda cerceve kadar disari tasar.
                Bul<Grid>("Kok").Margin = new Thickness(b ? 7 : 0);
                Tus("Buyut").Content = b ? "\uE923" : "\uE922";
            };

            Bul<ListBox>("Liste").SelectionChanged += delegate { SecimDegisti(); };
            Bul<ListBox>("Liste").PreviewMouseLeftButtonUp += delegate { AyarlariGoster(false); };
            Tus("AnaTus").Click += delegate { AnaTusaBasildi(); };
            Tus("KlasorTusu").Click += delegate { var k = cekirdek.Kurulu(secili.id); if (k != null) KlasorAc(k.klasor); };
            Tus("KisayolTusu").Click += delegate { OyunKisayolu(); };
            Tus("KaldirTusu").Click += delegate { KaldirSor(); };
            Tus("TekrarTusu").Click += delegate { Yenile(); };
            Tus("AyarTusu").Click += delegate { AyarlariGoster(true); };
            Tus("KutuphaneSec").Click += delegate { KutuphaneDegistir(); };
            Tus("KutuphaneAc").Click += delegate { Directory.CreateDirectory(cekirdek.Kutuphane); KlasorAc(cekirdek.Kutuphane); };
            Tus("DenetleTusu").Click += delegate { Denetle(); };
            Tus("KurTusuAyar").Click += delegate { LauncheriKur(); };
            Tus("SeritTus").Click += delegate { if (seritIsi != null) seritIsi(); };
            Tus("SeritKapat").Click += delegate
            {
                Goster(Bul<Border>("Serit"), false);
                if (!cekirdek.Durum.kurulumSoruldu) { cekirdek.Durum.kurulumSoruldu = true; cekirdek.DurumKaydet(); }
            };
            Tus("OnayEvet").Click += delegate { OnayBitir(true); };
            Tus("OnayHayir").Click += delegate { OnayBitir(false); };
            Bul<Grid>("Isikkutusu").MouseLeftButtonUp += delegate { Goster(Bul<Grid>("Isikkutusu"), false); };
            W.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    if (onay != null) OnayBitir(false);
                    else Goster(Bul<Grid>("Isikkutusu"), false);
                }
                else if (e.Key == Key.F5) Yenile();
            };
            W.Closing += Kapaniyor;
            W.Loaded += delegate { Yenile(); };
            Goster(Bul<ScrollViewer>("Sayfa"), false);
        }

        // Arkada agir agir yukselen kabarciklar. Pencere one gelmedigi surece durur, oyundan guc calmaz.
        void KabarciklariBaslat()
        {
            if (!SystemParameters.ClientAreaAnimation) return;
            var kap = Bul<Canvas>("Kabarciklar");
            var film = new Storyboard();
            Timeline.SetDesiredFrameRate(film, 30);
            double boy = SystemParameters.VirtualScreenHeight;
            // soldan uzaklik, cap, tam yolun suresi (sn)
            var olculer = new[] { new[] { 24.0, 46, 70 }, new[] { 92.0, 22, 52 }, new[] { 150.0, 64, 88 }, new[] { 205.0, 30, 61 }, new[] { 60.0, 34, 97 } };
            for (int i = 0; i < olculer.Length; i++)
            {
                var o = olculer[i];
                var img = new Image { Source = (ImageSource)W.Resources["Kabarcik"], Width = o[1], Height = o[1] };
                kap.Children.Add(img);
                var yuksel = new DoubleAnimation(boy, -o[1], TimeSpan.FromSeconds(o[2])) { RepeatBehavior = RepeatBehavior.Forever };
                var salin = new DoubleAnimation(o[0] - 12, o[0] + 12, TimeSpan.FromSeconds(5 + i)) { RepeatBehavior = RepeatBehavior.Forever, AutoReverse = true, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
                Storyboard.SetTarget(yuksel, img);
                Storyboard.SetTargetProperty(yuksel, new PropertyPath(Canvas.TopProperty));
                Storyboard.SetTarget(salin, img);
                Storyboard.SetTargetProperty(salin, new PropertyPath(Canvas.LeftProperty));
                film.Children.Add(yuksel);
                film.Children.Add(salin);
            }
            film.Begin(W, true);
            film.Seek(W, TimeSpan.FromSeconds(40), TimeSeekOrigin.BeginTime);   // acilista ekranda kabarcik olsun
            W.Activated += delegate { film.Resume(W); };
            W.Deactivated += delegate { film.Pause(W); };
        }

        // ---- katalog ------------------------------------------------------------------

        async void Yenile() { await YenileAsync(); }

        async Task<bool> YenileAsync()
        {
            bool cevrimici = true;
            Katalog yeni;
            Goster(Tus("TekrarTusu"), false);
            if (katalog == null)
            {
                Yazi("BosBaslik").Text = "Oyunlar yükleniyor";
                Yazi("BosYazi").Text = "";
            }
            try { yeni = await cekirdek.KatalogIndir(); }
            catch (Exception)
            {
                cevrimici = false;
                yeni = katalog ?? cekirdek.KayitliKatalog();
            }
            Goster(Bul<Border>("BaglantiKutusu"), !cevrimici && yeni != null);

            if (yeni == null || yeni.oyunlar.Count == 0)
            {
                Yazi("BosBaslik").Text = yeni == null ? "Oyun listesi alınamadı" : "Henüz oyun yok";
                Yazi("BosYazi").Text = yeni == null ? "İnternet bağlantını kontrol edip tekrar dene." : "Yeni oyunlar yayınlanınca burada görünecek.";
                Goster(Tus("TekrarTusu"), true);
                return cevrimici;
            }

            katalog = yeni;
            Goster(Bul<StackPanel>("BosDurum"), false);
            Goster(Bul<ScrollViewer>("Sayfa"), true);
            ListeyiDoldur();
            SeritiAyarla();
            return cevrimici;
        }

        void ListeyiDoldur()
        {
            var liste = Bul<ListBox>("Liste");
            string onceki = secili != null ? secili.id : null;
            listeDurumlari.Clear();
            liste.Items.Clear();
            foreach (var o in katalog.oyunlar)
            {
                var resim = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(3), BorderBrush = Brushes.White, BorderThickness = new Thickness(2), Background = Firca("Kenar") };
                var ad = new TextBlock { Text = o.ad, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = FontWeights.SemiBold };
                var durum = new TextBlock { FontSize = 12.5, Foreground = Firca("Soluk"), Margin = new Thickness(0, 1, 0, 0) };
                var yazilar = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                yazilar.Children.Add(ad);
                yazilar.Children.Add(durum);
                var satir = new DockPanel();
                satir.Children.Add(resim);
                satir.Children.Add(yazilar);
                var oge = new ListBoxItem { Content = satir, Tag = o };
                AutomationProperties.SetName(oge, o.ad);
                liste.Items.Add(oge);
                listeDurumlari[o.id] = durum;
                KucukResimYukle(resim, o.kucukResim);
            }
            int sira = Math.Max(0, katalog.oyunlar.FindIndex(o => o.id == onceki));
            liste.SelectedIndex = sira;
        }

        async void KucukResimYukle(Border hedef, string yol)
        {
            var r = await ResimAl(yol, 96);
            if (r != null) hedef.Background = new ImageBrush(r) { Stretch = Stretch.UniformToFill };
        }

        async Task<BitmapImage> ResimAl(string yol, int genislik)
        {
            string dosya = await cekirdek.GorselGetir(yol);
            if (dosya == null) return null;
            try
            {
                var b = new BitmapImage();
                b.BeginInit();
                b.CacheOption = BitmapCacheOption.OnLoad;
                if (genislik > 0) b.DecodePixelWidth = genislik;
                b.UriSource = new Uri(dosya);
                b.EndInit();
                b.Freeze();
                return b;
            }
            catch (Exception) { return null; }   // bozuk gorsel sayfayi dusurmesin
        }

        // ---- oyun sayfasi -----------------------------------------------------------------

        void SecimDegisti()
        {
            var oge = Bul<ListBox>("Liste").SelectedItem as ListBoxItem;
            if (oge == null) return;
            var o = (Oyun)oge.Tag;
            bool ayniOyun = secili != null && secili.id == o.id;
            secili = o;

            Color renk = Color.FromRgb(0xB3, 0x16, 0x0F);
            try { if (!string.IsNullOrEmpty(o.vurgu)) renk = (Color)ColorConverter.ConvertFromString(o.vurgu); }
            catch (FormatException) { }
            W.Resources["VurguRengi"] = Color.FromArgb(0xE6, (byte)(renk.R * 0.25), (byte)(renk.G * 0.25), (byte)(renk.B * 0.25));

            Yazi("OyunAdi").Text = o.ad;
            Yazi("Slogan").Text = o.slogan ?? "";
            Yazi("Aciklama").Text = o.aciklama ?? "";
            if (!ayniOyun) Bul<ScrollViewer>("Sayfa").ScrollToTop();

            var kunye = Bul<StackPanel>("Kunye");
            kunye.Children.Clear();
            Satir(kunye, "Tür", o.tur);
            Satir(kunye, "Sürüm", o.surum);
            DateTime t;
            Satir(kunye, "Yayın", DateTime.TryParse(o.tarih, out t) ? t.ToString("d MMMM yyyy", new System.Globalization.CultureInfo("tr-TR")) : o.tarih);
            Satir(kunye, "Gereksinim", o.gereksinim);
            if (o.kuruluBoyut > 0) Satir(kunye, "Diskte", Yardimci.Boyut(o.kuruluBoyut));

            var kontroller = Bul<StackPanel>("Kontroller");
            kontroller.Children.Clear();
            foreach (var k in o.kontroller ?? new List<Kontrol>()) TusSatiri(kontroller, k.tus, k.eylem);
            Goster(Bul<StackPanel>("KontrolKutusu"), kontroller.Children.Count > 0);

            var yenilikler = Bul<StackPanel>("Yenilikler");
            yenilikler.Children.Clear();
            Yazi("YenilikBasligi").Text = o.surum + " sürümündeki yenilikler";
            foreach (var y in o.yenilikler ?? new List<string>())
                yenilikler.Children.Add(new TextBlock { Text = y, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
            Goster(Bul<StackPanel>("YenilikKutusu"), yenilikler.Children.Count > 0);

            ArkaplanYukle(o, !ayniOyun);
            GoruntuleriYukle(o);
            DurumuCiz();
        }

        void Satir(Panel hedef, string sol, string sag)
        {
            if (string.IsNullOrEmpty(sag)) return;
            var g = new Grid { Margin = new Thickness(0, 0, 0, 9) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(new TextBlock { Text = sol, Foreground = Firca("Soluk"), TextWrapping = TextWrapping.Wrap });
            var s = new TextBlock { Text = sag, TextWrapping = TextWrapping.Wrap };
            Grid.SetColumn(s, 1);
            g.Children.Add(s);
            hedef.Children.Add(g);
        }

        void TusSatiri(Panel hedef, string tus, string eylem)
        {
            if (string.IsNullOrEmpty(tus) || string.IsNullOrEmpty(eylem)) return;
            var g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(new Border
            {
                Background = Firca("TusZemin"), BorderBrush = Firca("Kenar"), BorderThickness = new Thickness(1, 1, 1, 2),
                CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 1, 8, 2), MinWidth = 28,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = tus, FontSize = 12.5, TextAlignment = TextAlignment.Center }
            });
            var s = new TextBlock { Text = eylem, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(s, 1);
            g.Children.Add(s);
            hedef.Children.Add(g);
        }

        async void ArkaplanYukle(Oyun o, bool belir)
        {
            var afis = Bul<Border>("Arkaplan");
            if (belir) afis.Background = null;
            var r = await ResimAl(o.arkaplan, 0);
            if (secili != o || r == null) return;
            afis.Background = new ImageBrush(r) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top };
            if (belir && SystemParameters.ClientAreaAnimation)
                afis.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(450)));
        }

        async void GoruntuleriYukle(Oyun o)
        {
            var kap = Bul<System.Windows.Controls.Primitives.UniformGrid>("Goruntuler");
            kap.Children.Clear();
            var yollar = o.goruntuler ?? new List<string>();
            Goster(kap, yollar.Count > 0);
            for (int i = 0; i < yollar.Count; i++)
            {
                var r = await ResimAl(yollar[i], 0);
                if (secili != o) return;
                if (r == null) continue;
                var kucuk = new Image { Source = r, Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapScalingMode(kucuk, BitmapScalingMode.HighQuality);
                var tus = new Button
                {
                    Style = (Style)W.Resources["Foto"], Margin = new Thickness(7),
                    Content = kucuk
                };
                AutomationProperties.SetName(tus, o.ad + " ekran görüntüsü " + (i + 1));
                tus.Click += delegate
                {
                    Bul<Image>("BuyukGoruntu").Source = r;
                    Goster(Bul<Grid>("Isikkutusu"), true);
                };
                kap.Children.Add(tus);
            }
        }

        static string Sure(double saniye)
        {
            if (saniye < 60) return "1 dakikadan az oynandı";
            if (saniye < 3600) return (int)(saniye / 60) + " dakika oynandı";
            return (saniye / 3600).ToString("0.0") + " saat oynandı";
        }

        // Dugmeler, ilerleme ve liste durumu hep buradan cizilir.
        void DurumuCiz()
        {
            if (katalog == null || secili == null) return;
            foreach (var o in katalog.oyunlar)
            {
                TextBlock t;
                if (!listeDurumlari.TryGetValue(o.id, out t)) continue;
                var k = cekirdek.Kurulu(o.id);
                if (inenId == o.id) t.Text = inis.Son.Toplam > 0 && inis.Son.Asama == "indiriliyor"
                    ? "İndiriliyor %" + (int)(100.0 * inis.Son.Yapilan / inis.Son.Toplam) : "Kuruluyor";
                else if (acik.ContainsKey(o.id)) t.Text = "Oyun açık";
                else if (k == null) t.Text = "Kurulu değil";
                else t.Text = Yardimci.YeniMi(o.surum, k.surum) ? "Güncelleme var" : "Kurulu";
            }

            var kurulu = cekirdek.Kurulu(secili.id);
            bool iniyor = inenId == secili.id;
            bool oynaniyor = acik.ContainsKey(secili.id);
            var ana = Tus("AnaTus");
            var yan = Yazi("YanBilgi");
            ana.IsEnabled = !oynaniyor && !kaldiriliyor && (iniyor || kurulu != null || inenId == null);

            Goster(Bul<StackPanel>("IlerlemePaneli"), iniyor);
            Goster(yan, !iniyor);
            Goster(Bul<StackPanel>("KuruluEylemler"), kurulu != null && !iniyor);
            Tus("KaldirTusu").IsEnabled = !oynaniyor && !kaldiriliyor;

            if (iniyor)
            {
                bool iptalEdildi = inis.Iptal.IsCancellationRequested;
                ana.Content = iptalEdildi ? "Duruyor" : "Duraklat";
                ana.IsEnabled = !iptalEdildi;
                IlerlemeCiz();
            }
            else if (oynaniyor) { ana.Content = "Oyun açık"; yan.Text = "Oyunu kapatınca buradan devam edebilirsin."; }
            else if (kurulu == null)
            {
                ana.Content = yarim.Contains(secili.id) ? "Devam et" : "İndir";
                yan.Text = inenId != null ? "Önce diğer indirmenin bitmesi gerekiyor."
                    : secili.boyut > 0 ? Yardimci.Boyut(secili.boyut) + " indirilecek" : "";
            }
            else if (Yardimci.YeniMi(secili.surum, kurulu.surum) && inenId == null)
            {
                ana.Content = "Güncelle";
                yan.Text = kurulu.surum + " kurulu, " + secili.surum + " hazır\n" + Yardimci.Boyut(secili.boyut) + " indirilecek";
            }
            else
            {
                ana.Content = "Oyna";
                double s = cekirdek.OynananSaniye(secili.id);
                yan.Text = kurulu.sonOynama == null ? "Kurulu ve hazır" : Sure(s);
            }

            string hata;
            bool hataVar = hatalar.TryGetValue(secili.id, out hata);
            Goster(Bul<Border>("HataKutusu"), hataVar);
            Yazi("HataYazisi").Text = hata ?? "";
        }

        void IlerlemeCiz()
        {
            var i = inis.Son;
            double oran = i.Toplam > 0 ? (double)i.Yapilan / i.Toplam : 0;
            Bul<ProgressBar>("Cubuk").Value = oran;
            Yazi("IlerlemeSol").Text = i.Asama == "indiriliyor" ? "İndiriliyor %" + (int)(oran * 100)
                : i.Asama == "dogrulaniyor" ? "Dosya denetleniyor" : "Kuruluyor %" + (int)(oran * 100);
            Yazi("IlerlemeSag").Text = i.Asama != "indiriliyor" || i.Yapilan == 0 ? ""
                : Yardimci.Boyut(i.Yapilan) + " / " + Yardimci.Boyut(i.Toplam) +
                  (i.Hiz > 0 ? "  " + (i.Hiz / 1048576).ToString("0.0") + " MB/sn" : "");
        }

        // ---- eylemler ---------------------------------------------------------------------

        void AnaTusaBasildi()
        {
            if (secili == null) return;
            if (inenId == secili.id) { inis.Iptal.Cancel(); DurumuCiz(); return; }
            var k = cekirdek.Kurulu(secili.id);
            if (k != null && !(Yardimci.YeniMi(secili.surum, k.surum) && inenId == null)) Oyna(secili);
            else if (inenId == null) IndirVeKur(secili);
        }

        async void IndirVeKur(Oyun o)
        {
            hatalar.Remove(o.id);
            inenId = o.id;
            inis = new Inis();
            var bu = inis;
            DurumuCiz();
            var ilerleme = new Progress<Ilerleme>(i =>
            {
                if (inis != bu || inenId != o.id) return;
                bu.Son = i;
                DurumuCiz();
            });
            try
            {
                await cekirdek.Kur(o, ilerleme, bu.Iptal.Token);
                yarim.Remove(o.id);
            }
            catch (OperationCanceledException) { yarim.Add(o.id); }
            catch (LauncherHatasi e) { hatalar[o.id] = e.Message; }
            catch (Exception e) { hatalar[o.id] = "Kurulum tamamlanamadı: " + e.Message; }
            inenId = null;
            DurumuCiz();
        }

        void Oyna(Oyun o)
        {
            hatalar.Remove(o.id);
            try
            {
                var p = cekirdek.Baslat(o.id);
                var a = new AcikOyun { Surec = p, Baslangic = DateTime.UtcNow };
                acik[o.id] = a;
                p.EnableRaisingEvents = true;
                p.Exited += delegate { W.Dispatcher.BeginInvoke(new Action(() => OyunKapandi(o.id, a))); };
                if (p.HasExited) OyunKapandi(o.id, a);
            }
            catch (LauncherHatasi e) { hatalar[o.id] = e.Message; }
            DurumuCiz();
        }

        void OyunKapandi(string id, AcikOyun a)
        {
            AcikOyun simdiki;
            if (!acik.TryGetValue(id, out simdiki) || simdiki != a) return;
            acik.Remove(id);
            cekirdek.SureEkle(id, (DateTime.UtcNow - a.Baslangic).TotalSeconds);
            DurumuCiz();
        }

        async void KaldirSor()
        {
            var o = secili;
            if (!await Sor(o.ad + " kaldırılsın mı?",
                "Oyun dosyaları bu bilgisayardan silinir. Kayıtlı oyunların ve ayarların yerinde kalır, istediğin zaman yeniden indirebilirsin.", "Kaldır")) return;
            hatalar.Remove(o.id);
            kaldiriliyor = true;
            DurumuCiz();
            try
            {
                await cekirdek.Kaldir(o.id);
                Kurulum.KisayolSil(o.ad);
            }
            catch (Exception e) { hatalar[o.id] = e is LauncherHatasi ? e.Message : "Oyun kaldırılamadı: " + e.Message; }
            kaldiriliyor = false;
            DurumuCiz();
        }

        async void OyunKisayolu()
        {
            var k = cekirdek.Kurulu(secili.id);
            if (k == null) return;
            var tus = Tus("KisayolTusu");
            try
            {
                Kurulum.MasaustuKisayolu(secili.ad, Yardimci.IcYol(k.klasor, k.exe), k.parametreler);
                tus.Content = "Kısayol eklendi";
            }
            catch (Exception) { tus.Content = "Kısayol eklenemedi"; }
            await Task.Delay(2500);
            tus.Content = "Masaüstüne kısayol ekle";
        }

        static void KlasorAc(string yol)
        {
            try { Process.Start("explorer.exe", "\"" + yol + "\""); } catch (Exception) { }
        }

        Task<bool> Sor(string baslik, string yazi, string evet)
        {
            if (onay != null) return Task.FromResult(false);
            onay = new TaskCompletionSource<bool>();
            Yazi("OnayBaslik").Text = baslik;
            Yazi("OnayYazi").Text = yazi;
            Tus("OnayEvet").Content = evet;
            Goster(Bul<Grid>("OnayPerdesi"), true);
            Tus("OnayHayir").Focus();
            return onay.Task;
        }

        void OnayBitir(bool sonuc)
        {
            var o = onay;
            if (o == null) return;
            onay = null;
            Goster(Bul<Grid>("OnayPerdesi"), false);
            o.SetResult(sonuc);
        }

        // ---- ayarlar ve launcher'in kendisi ---------------------------------------------------

        void AyarlariGoster(bool ac)
        {
            Goster(Bul<Border>("AyarSayfasi"), ac);
            if (!ac) return;
            Yazi("KutuphaneYolu").Text = cekirdek.Kutuphane;
            Yazi("SurumYazisi").Text = "Sürüm " + Program.Surum;
            Goster(Tus("KurTusuAyar"), !Kurulum.KuruluYerdenCalisiyor);
        }

        void KutuphaneDegistir()
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog())
            {
                d.Description = "Oyunların kurulacağı klasörü seç";
                d.SelectedPath = cekirdek.Kutuphane;
                if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                try
                {
                    string deneme = Path.Combine(d.SelectedPath, ".endmgs-" + Guid.NewGuid().ToString("N"));
                    File.WriteAllText(deneme, "");
                    File.Delete(deneme);
                    cekirdek.Durum.kutuphane = d.SelectedPath;
                    cekirdek.DurumKaydet();
                    Yazi("KutuphaneYolu").Text = cekirdek.Kutuphane;
                }
                catch (Exception) { Yazi("KutuphaneYolu").Text = "Bu klasöre yazılamıyor, başka bir klasör seç. Şu anki: " + cekirdek.Kutuphane; }
            }
        }

        bool LauncherYeniMi()
        {
            return katalog != null && katalog.launcher != null && !string.IsNullOrEmpty(katalog.launcher.url)
                && Yardimci.YeniMi(katalog.launcher.surum, Program.Surum);
        }

        async void Denetle()
        {
            Tus("DenetleTusu").IsEnabled = false;
            Yazi("SurumYazisi").Text = "Denetleniyor";
            bool oldu = await YenileAsync();
            Tus("DenetleTusu").IsEnabled = true;
            Yazi("SurumYazisi").Text = !oldu ? "Sürüm " + Program.Surum + ". Sunucuya ulaşılamadı, internetini kontrol et."
                : LauncherYeniMi() ? "Sürüm " + Program.Surum + ". " + katalog.launcher.surum + " sürümü hazır."
                : "Sürüm " + Program.Surum + ". Launcher güncel.";
        }

        void SeritiAyarla()
        {
            if (LauncherYeniMi())
                SeritGoster("Launcher'ın " + katalog.launcher.surum + " sürümü hazır.", "Güncelle ve yeniden aç", LauncheriGuncelle);
            else if (!Kurulum.KuruluYerdenCalisiyor && !cekirdek.Durum.kurulumSoruldu)
                SeritGoster("Launcher'ı bu bilgisayara kur, masaüstüne ve Başlat menüsüne eklensin.", "Kur", LauncheriKur);
        }

        void SeritGoster(string yazi, string tus, Action isi)
        {
            Yazi("SeritYazi").Text = yazi;
            Tus("SeritTus").Content = tus;
            Tus("SeritTus").IsEnabled = true;
            seritIsi = isi;
            Goster(Bul<Border>("Serit"), true);
        }

        void LauncheriKur()
        {
            if (inenId != null) { SeritGoster("Önce indirmenin bitmesini bekle.", "Kur", LauncheriKur); return; }
            try
            {
                string exe = Kurulum.Kur();
                cekirdek.Durum.kurulumSoruldu = true;
                cekirdek.DurumKaydet();
                Program.YenidenBaslat(exe);
            }
            catch (Exception e) { SeritGoster("Kurulamadı: " + e.Message, "Tekrar dene", LauncheriKur); }
        }

        async void LauncheriGuncelle()
        {
            if (inenId != null || acik.Count > 0)
            {
                SeritGoster("Güncellemeden önce indirmenin bitmesi ve açık oyunun kapanması gerekiyor.", "Güncelle ve yeniden aç", LauncheriGuncelle);
                return;
            }
            Tus("SeritTus").IsEnabled = false;
            try
            {
                var p = new Progress<Ilerleme>(i =>
                {
                    if (i.Toplam > 0) Yazi("SeritYazi").Text = "Launcher güncelleniyor %" + (int)(100.0 * i.Yapilan / i.Toplam);
                });
                string yeni = await cekirdek.LauncherIndir(katalog.launcher, p);
                Program.YenidenBaslat(Kurulum.KendiniDegistir(yeni));
            }
            catch (Exception e) { SeritGoster("Güncellenemedi: " + e.Message, "Tekrar dene", LauncheriGuncelle); }
        }

        async void Kapaniyor(object s, System.ComponentModel.CancelEventArgs e)
        {
            if (inenId != null && !inis.Iptal.IsCancellationRequested)
            {
                e.Cancel = true;
                if (!await Sor("İndirme sürüyor", "Şimdi kapatırsan indirme durur. Launcher'ı yeniden açınca kaldığı yerden sürdürebilirsin.", "Yine de kapat")) return;
                if (inenId != null) inis.Iptal.Cancel();
                while (inenId != null) await Task.Delay(50);
                W.Close();
                return;
            }
            if (inenId != null) { e.Cancel = true; return; }
            foreach (var a in acik) cekirdek.SureEkle(a.Key, (DateTime.UtcNow - a.Value.Baslangic).TotalSeconds);
            acik.Clear();
        }
    }
}
