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
    public partial class Pencere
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

        class ListeSatiri
        {
            public TextBlock Ad, Durum;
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
        readonly Dictionary<string, ListeSatiri> satirlar = new Dictionary<string, ListeSatiri>();
        Action seritIsi;
        TaskCompletionSource<bool> onay;

        T Bul<T>(string ad) where T : class { return (T)W.FindName(ad); }
        TextBlock Yazi(string ad) { return Bul<TextBlock>(ad); }
        Button Tus(string ad) { return Bul<Button>(ad); }

        // Tema degisince kendiliginden yenilenen firca.
        static void Boya(FrameworkElement oge, DependencyProperty ozellik, string firca) { oge.SetResourceReference(ozellik, firca); }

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
            Tema.Bul(cekirdek.Durum.tema).Uygula(W.Resources);
            RenkleriDoldur();
            Yazi("AltSurum").Text = "Sürüm " + Program.Surum;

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
            Bul<ListBox>("Liste").PreviewMouseLeftButtonUp += delegate { SayfaAc("kutuphane"); };
            Tus("AnaTus").Click += delegate { AnaTusaBasildi(); };
            Tus("KlasorTusu").Click += delegate { var k = cekirdek.Kurulu(secili.id); if (k != null) KlasorAc(k.klasor); };
            Tus("KisayolTusu").Click += delegate { OyunKisayolu(); };
            Tus("KaldirTusu").Click += delegate { KaldirSor(); };
            Tus("TekrarTusu").Click += delegate { Yenile(); };
            Tus("KutuphaneTusu").Click += delegate { SayfaAc("kutuphane"); };
            Tus("OzelRenkTusu").Click += delegate { OzelRenkSec(); };
            var oynaRengi = Bul<CheckBox>("OynaTemaRenginde");
            oynaRengi.IsChecked = cekirdek.Durum.oynaTemaRenginde;
            RoutedEventHandler oynaRengiDegisti = delegate
            {
                cekirdek.Durum.oynaTemaRenginde = oynaRengi.IsChecked == true;
                cekirdek.DurumKaydet();
                DurumuCiz();
            };
            oynaRengi.Checked += oynaRengiDegisti;
            oynaRengi.Unchecked += oynaRengiDegisti;
            Tus("AyarTusu").Click += delegate { SayfaAc("ayarlar"); };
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
            SosyalKur();
            W.Closing += Kapaniyor;
            W.Loaded += delegate { Yenile(); };
            Goster(Bul<ScrollViewer>("Sayfa"), false);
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
            Yazi("BaglantiYazisi").Text = cevrimici ? "Çevrimiçi"
                : yeni == null ? "İnternet yok" : "İnternet yok, kurulu oyunlarını oynayabilirsin";
            Boya(Bul<System.Windows.Shapes.Rectangle>("BaglantiIsigi"), System.Windows.Shapes.Shape.FillProperty, cevrimici ? "Vurgu" : "Soluk");

            if (yeni == null || yeni.oyunlar.Count == 0)
            {
                Yazi("BosBaslik").Text = yeni == null ? "Oyun listesi alınamadı" : "Henüz oyun yok";
                Yazi("BosYazi").Text = yeni == null ? "İnternet bağlantını kontrol edip tekrar dene." : "Yeni oyunlar yayınlanınca burada görünecek.";
                Goster(Tus("TekrarTusu"), true);
                return cevrimici;
            }

            katalog = yeni;
            sosyal.Ayarla(yeni.sosyal);
            YoklaSimdi();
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
            satirlar.Clear();
            liste.Items.Clear();
            Yazi("OyunSayisi").Text = "(" + katalog.oyunlar.Count + ")";
            foreach (var o in katalog.oyunlar)
            {
                var resim = new Border { Width = 34, Height = 34 };
                Boya(resim, Border.BackgroundProperty, "Cerceve");
                var ad = new TextBlock { Text = o.ad, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = FontWeights.SemiBold };
                var durum = new TextBlock { FontFamily = new FontFamily("Tahoma"), FontSize = 11.5, Margin = new Thickness(0, 1, 0, 0) };
                var yazilar = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                yazilar.Children.Add(ad);
                yazilar.Children.Add(durum);
                var satir = new DockPanel();
                satir.Children.Add(resim);
                satir.Children.Add(yazilar);
                var oge = new ListBoxItem { Content = satir, Tag = o };
                AutomationProperties.SetName(oge, o.ad);
                liste.Items.Add(oge);
                satirlar[o.id] = new ListeSatiri { Ad = ad, Durum = durum };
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
            Goster(Bul<Border>("KontrolKutusu"), kontroller.Children.Count > 0);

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
            var e = new TextBlock { Text = sol, TextWrapping = TextWrapping.Wrap };
            Boya(e, TextBlock.ForegroundProperty, "Soluk");
            g.Children.Add(e);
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
            var kutu = new Border
            {
                BorderThickness = new Thickness(1, 1, 1, 2), Padding = new Thickness(7, 1, 7, 2), MinWidth = 26,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = tus, FontFamily = new FontFamily("Tahoma"), FontSize = 11.5, TextAlignment = TextAlignment.Center }
            };
            Boya(kutu, Border.BackgroundProperty, "Dugme");
            Boya(kutu, Border.BorderBrushProperty, "Isik");
            g.Children.Add(kutu);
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
                    Style = (Style)W.Resources["Goruntu"], Margin = new Thickness(5),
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
            if (saniye < 60) return "1 dakikadan az";
            if (saniye < 3600) return (int)(saniye / 60) + " dakika";
            return (saniye / 3600).ToString("0.0") + " saat";
        }

        static string Gun(string kayit)
        {
            DateTime t;
            if (!DateTime.TryParse(kayit, out t)) return null;
            int fark = (DateTime.Today - t.Date).Days;
            return fark == 0 ? "Bugün" : fark == 1 ? "Dün"
                : t.ToString(t.Year == DateTime.Today.Year ? "d MMMM" : "d MMMM yyyy", new System.Globalization.CultureInfo("tr-TR"));
        }

        // Kumanda cubugundaki "SON OYNAMA / Bugun" ikilileri.
        void Istatistik(params string[] ikililer)
        {
            var kap = Bul<StackPanel>("Istatistik");
            kap.Children.Clear();
            for (int i = 0; i < ikililer.Length; i += 2)
            {
                if (string.IsNullOrEmpty(ikililer[i + 1])) continue;
                var k = new StackPanel { Margin = new Thickness(0, 0, 34, 0) };
                var ust = new TextBlock { Text = ikililer[i], FontFamily = new FontFamily("Tahoma"), FontSize = 11, FontWeight = FontWeights.Bold };
                Boya(ust, TextBlock.ForegroundProperty, "Soluk");
                k.Children.Add(ust);
                k.Children.Add(new TextBlock { Text = ikililer[i + 1], FontSize = 15, Margin = new Thickness(0, 2, 0, 0) });
                kap.Children.Add(k);
            }
        }

        // Dugmeler, ilerleme ve liste durumu hep buradan cizilir.
        void DurumuCiz()
        {
            if (katalog == null || secili == null) return;
            foreach (var o in katalog.oyunlar)
            {
                ListeSatiri satir;
                if (!satirlar.TryGetValue(o.id, out satir)) continue;
                var t = satir.Durum;
                var k = cekirdek.Kurulu(o.id);
                bool yeniVar = k != null && Yardimci.YeniMi(o.surum, k.surum);
                if (inenId == o.id) t.Text = IndirmeYazisi();
                else if (acik.ContainsKey(o.id)) t.Text = "Oyun açık";
                else if (k == null) t.Text = "Kurulu değil";
                else t.Text = yeniVar ? "Güncelleme var" : "Kurulu";
                Boya(t, TextBlock.ForegroundProperty, inenId == o.id || acik.ContainsKey(o.id) || yeniVar ? "Vurgu" : "Soluk");
                Boya(satir.Ad, TextBlock.ForegroundProperty, k != null || inenId == o.id ? "Yazi" : "Soluk");
            }

            var inen = inenId == null ? null : katalog.oyunlar.FirstOrDefault(x => x.id == inenId);
            Yazi("AltIndirme").Text = inen == null ? "Süren indirme yok" : inen.ad + ": " + IndirmeYazisi().ToLower(new System.Globalization.CultureInfo("tr-TR"));
            Goster(Bul<ProgressBar>("AltCubuk"), inen != null);
            if (inen != null) Bul<ProgressBar>("AltCubuk").Value = Oran(inis.Son);

            var kurulu = cekirdek.Kurulu(secili.id);
            bool iniyor = inenId == secili.id;
            bool oynaniyor = acik.ContainsKey(secili.id);
            var ana = Tus("AnaTus");
            var yan = Yazi("YanBilgi");
            ana.IsEnabled = !oynaniyor && !kaldiriliyor && (iniyor || kurulu != null || inenId == null);

            Goster(Bul<StackPanel>("IlerlemePaneli"), iniyor);
            yan.Text = "";
            Istatistik();
            ana.Tag = null;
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
                if (inenId != null) yan.Text = "Önce diğer indirmenin bitmesi gerekiyor.";
                else if (secili.boyut > 0) Istatistik("İNDİRME BOYUTU", Yardimci.Boyut(secili.boyut), "DİSKTE", Yardimci.Boyut(secili.kuruluBoyut));
            }
            else if (Yardimci.YeniMi(secili.surum, kurulu.surum) && inenId == null)
            {
                ana.Content = "Güncelle";
                Istatistik("KURULU SÜRÜM", kurulu.surum, "YENİ SÜRÜM", secili.surum, "İNDİRME BOYUTU", Yardimci.Boyut(secili.boyut));
            }
            else
            {
                ana.Content = "Oyna";
                ana.Tag = cekirdek.Durum.oynaTemaRenginde ? null : "oyna";
                if (kurulu.sonOynama == null) Istatistik("SON OYNAMA", "Henüz oynanmadı");
                else Istatistik("SON OYNAMA", Gun(kurulu.sonOynama), "OYNAMA SÜRESİ", Sure(cekirdek.OynananSaniye(secili.id)));
            }

            string hata;
            bool hataVar = hatalar.TryGetValue(secili.id, out hata);
            Goster(Bul<Border>("HataKutusu"), hataVar);
            Yazi("HataYazisi").Text = hata ?? "";
        }

        static double Oran(Ilerleme i) { return i.Toplam > 0 ? (double)i.Yapilan / i.Toplam : 0; }

        string IndirmeYazisi()
        {
            var i = inis.Son;
            return i.Asama == "indiriliyor" ? "İndiriliyor %" + (int)(Oran(i) * 100)
                : i.Asama == "dogrulaniyor" ? "Dosya denetleniyor" : "Kuruluyor %" + (int)(Oran(i) * 100);
        }

        void IlerlemeCiz()
        {
            var i = inis.Son;
            Bul<ProgressBar>("Cubuk").Value = Oran(i);
            Yazi("IlerlemeSol").Text = IndirmeYazisi();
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
                else YoklaSimdi();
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
            YoklaSimdi();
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

        void SayfaAc(string ad)
        {
            Goster(Bul<Border>("AyarSayfasi"), ad == "ayarlar");
            Goster(Bul<Border>("ArkadasSayfasi"), ad == "arkadaslar");
            Tus("KutuphaneTusu").Tag = ad == "kutuphane" ? "acik" : null;
            Tus("ArkadasTusu").Tag = ad == "arkadaslar" ? "acik" : null;
            Tus("AyarTusu").Tag = ad == "ayarlar" ? "acik" : null;
            if (ad != "ayarlar") return;
            Yazi("KutuphaneYolu").Text = cekirdek.Kutuphane;
            Yazi("SurumYazisi").Text = "Sürüm " + Program.Surum;
            Goster(Tus("KurTusuAyar"), !Kurulum.KuruluYerdenCalisiyor);
        }

        void TemaSec(Tema t)
        {
            t.Uygula(W.Resources);
            cekirdek.Durum.tema = t.Id;
            cekirdek.DurumKaydet();
        }

        void RenkleriDoldur()
        {
            var kap = Bul<WrapPanel>("Renkler");
            kap.Children.Clear();
            var simdiki = Tema.Bul(cekirdek.Durum.tema);
            foreach (var t in Tema.Hazir.Contains(simdiki) ? Tema.Hazir : Tema.Hazir.Concat(new[] { simdiki }))
            {
                var tema = t;
                var d = new RadioButton
                {
                    Style = (Style)W.Resources["Renk"], GroupName = "tema", Content = t.Ad, IsChecked = t == simdiki,
                    Background = new SolidColorBrush(t.Cerceve), BorderBrush = new SolidColorBrush(t.Vurgu)
                };
                AutomationProperties.SetAutomationId(d, "Tema-" + (t.Id[0] == '#' ? "ozel" : t.Id));
                d.Checked += delegate { TemaSec(tema); };
                kap.Children.Add(d);
            }
        }

        void OzelRenkSec()
        {
            var v = Tema.Bul(cekirdek.Durum.tema).Vurgu;
            using (var d = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(v.R, v.G, v.B) })
            {
                if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                TemaSec(Tema.Ozel(Color.FromRgb(d.Color.R, d.Color.G, d.Color.B)));
                RenkleriDoldur();
            }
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
            SosyalKapat();
        }
    }
}
