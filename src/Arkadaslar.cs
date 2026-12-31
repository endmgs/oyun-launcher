// Pencerenin arkadaslik kismi: giris, kullanici adi, arkadas listesi, istekler.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace EndmgsLauncher
{
    public partial class Pencere
    {
        // Steam'deki gibi: oyundaki arkadas her temada yesil.
        static readonly Brush OyundaRengi = new SolidColorBrush(Color.FromRgb(0xB2, 0xD6, 0x56));

        Sosyal sosyal;
        Yoklama yoklama;               // sunucudan gelen son liste
        bool yoklaniyor, yenidenYokla, sunucuyaUlasildi = true;
        CancellationTokenSource giris; // tarayicida giris beklenirken dolu
        string sonListe, sonIstekler, sonAvatar;
        DispatcherTimer yoklayici;

        void SosyalKur()
        {
            sosyal = new Sosyal(cekirdek.VeriKlasoru);
            Tus("ArkadasTusu").Click += delegate { ArkadaslariAc(); };
            Tus("AltArkadas").Click += delegate { ArkadaslariAc(); };
            Tus("BenTusu").Click += delegate { ArkadaslariAc(); };
            Tus("GirisTusu").Click += delegate { if (giris != null) giris.Cancel(); else GirisYap(); };
            Tus("GizlilikTusu").Click += delegate { AdresAc(katalog.sosyal.gizlilik); };
            Tus("AdKaydet").Click += delegate { AdKaydet(); };
            Tus("EkleTusu").Click += delegate { ArkadasEkle(); };
            Enter("AdGirdi", AdKaydet);
            Enter("EkleGirdi", ArkadasEkle);
            Tus("CikisTusu").Click += async delegate { var t = sosyal.Cikis(); OturumKapandi(null); await t; };
            Tus("HesapSilTusu").Click += delegate { HesapSil(); };

            var goster = Bul<CheckBox>("OyunuGoster");
            goster.IsChecked = !cekirdek.Durum.oyunuGizle;
            RoutedEventHandler degisti = delegate
            {
                cekirdek.Durum.oyunuGizle = goster.IsChecked != true;
                cekirdek.DurumKaydet();
                YoklaSimdi();
            };
            goster.Checked += degisti;
            goster.Unchecked += degisti;

            yoklayici = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
            yoklayici.Tick += delegate { YoklaSimdi(); };
            yoklayici.Start();
        }

        void Enter(string girdi, Action isi)
        {
            Bul<TextBox>(girdi).KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) isi(); };
        }

        static void AdresAc(string url)
        {
            try { Sosyal.TarayicidaAc(url); } catch (Exception) { }
        }

        void SosyalKapat()
        {
            yoklayici.Stop();
            if (giris != null) giris.Cancel();
            sosyal.Cevrimdisi();
        }

        void ArkadaslariAc()
        {
            SayfaAc("arkadaslar");
            YoklaSimdi();
        }

        // ---- sunucuyla esitleme ----

        string OynananId()
        {
            if (cekirdek.Durum.oyunuGizle || acik.Count == 0) return null;
            return acik.OrderByDescending(a => a.Value.Baslangic).First().Key;
        }

        // "Buradayim, sunu oynuyorum" der ve listeyi alir. Ayni anda tek istek gider.
        async void YoklaSimdi()
        {
            if (!sosyal.Hazir || !sosyal.GirisVar) { SosyalCiz(); return; }
            if (yoklaniyor) { yenidenYokla = true; return; }
            yoklaniyor = true;
            do
            {
                yenidenYokla = false;
                try
                {
                    var y = await sosyal.Yokla(OynananId());
                    if (sosyal.GirisVar) yoklama = y;
                    sunucuyaUlasildi = true;
                }
                catch (OturumBitti e) { yoklama = null; Yazi("GirisYazisi").Text = e.Message; }
                catch (Exception) { sunucuyaUlasildi = false; }
            } while (yenidenYokla && sosyal.Hazir && sosyal.GirisVar);
            yoklaniyor = false;
            SosyalCiz();
        }

        void OturumKapandi(string mesaj)
        {
            yoklama = null;
            sonListe = sonIstekler = sonAvatar = null;
            sunucuyaUlasildi = true;
            Yazi("GirisYazisi").Text = mesaj ?? "";
            Yazi("EkleYazisi").Text = "Arkadaşının kullanıcı adını yaz.";
            Bul<TextBox>("AdGirdi").Text = Bul<TextBox>("EkleGirdi").Text = Yazi("AdHata").Text = "";
            SosyalCiz();
        }

        // ---- cizim ----

        void SosyalCiz()
        {
            bool girisVar = sosyal.GirisVar;
            var ben = yoklama != null ? yoklama.ben : null;
            Goster(Tus("ArkadasTusu"), sosyal.Hazir);
            if (!sosyal.Hazir && Bul<Border>("ArkadasSayfasi").Visibility == Visibility.Visible) SayfaAc("kutuphane");

            Goster(Bul<StackPanel>("GirisKutusu"), !girisVar || (yoklama == null && !sunucuyaUlasildi));
            Goster(Bul<StackPanel>("AdKutusu"), girisVar && yoklama != null && ben == null);
            Goster(Bul<ScrollViewer>("ArkadasAna"), girisVar && ben != null);
            Goster(Tus("GizlilikTusu"), katalog != null && katalog.sosyal != null && !string.IsNullOrEmpty(katalog.sosyal.gizlilik));
            Tus("GirisTusu").Content = giris != null ? "Vazgeç" : "Discord ile giriş yap";
            Goster(Tus("GirisTusu"), !girisVar);
            if (girisVar && yoklama == null && !sunucuyaUlasildi)
                Yazi("GirisYazisi").Text = "Arkadaşlık sunucusuna ulaşılamıyor. Bağlanınca liste kendiliğinden gelecek.";
            Goster(Yazi("ArkadasBaglanti"), !sunucuyaUlasildi);

            Goster(Tus("BenTusu"), sosyal.Hazir && ben != null);
            Goster(Bul<StackPanel>("HesapBolumu"), sosyal.Hazir && ben != null);
            Goster(Tus("AltArkadas"), sosyal.Hazir && ben != null);
            Tus("ArkadasTusu").Content = "ARKADAŞLAR" + (ben != null && yoklama.gelen.Count > 0 ? " (" + yoklama.gelen.Count + ")" : "");
            if (ben == null) return;

            Yazi("BenAdi").Text = ben.ad;
            Yazi("HesapYazisi").Text = ben.ad + " olarak Discord ile giriş yaptın.";
            if (sonAvatar != ben.id + ben.avatar) { sonAvatar = ben.id + ben.avatar; AvatarYukle(Bul<Border>("BenResim"), ben); }

            int acikSayisi = sunucuyaUlasildi ? yoklama.arkadaslar.Count(k => k.cevrimici) : 0;
            Tus("AltArkadas").Content = !sunucuyaUlasildi ? "Arkadaşlara ulaşılamıyor" : acikSayisi == 0 ? "Çevrimiçi arkadaş yok" : acikSayisi + " arkadaş çevrimiçi";

            ListeyiCiz();
            IstekleriCiz();
        }

        string DurumYazisi(Kisi k)
        {
            if (!sunucuyaUlasildi) return "Durumu bilinmiyor";
            if (k.cevrimici)
            {
                if (string.IsNullOrEmpty(k.oyun)) return "Çevrimiçi";
                var o = katalog.oyunlar.FirstOrDefault(x => x.id == k.oyun);
                return (o != null ? o.ad : "Bir oyun") + " oynuyor";
            }
            long dk = k.once / 60;
            return "Son görülme: " + (dk < 2 ? "az önce" : dk < 60 ? dk + " dakika önce" : dk < 1440 ? dk / 60 + " saat önce" : dk / 1440 + " gün önce");
        }

        // Yalniz degisince yeniden kurulur; yoksa her yoklamada odak ve fare durumu kaybolurdu.
        void ListeyiCiz()
        {
            Func<Kisi, int> grup = k => !sunucuyaUlasildi || !k.cevrimici ? 2 : string.IsNullOrEmpty(k.oyun) ? 1 : 0;
            string imza = string.Join("\n", yoklama.arkadaslar.Select(k => grup(k) + k.id + k.ad + k.avatar + DurumYazisi(k)));
            if (sonListe == imza) return;
            sonListe = imza;
            var kap = Bul<StackPanel>("ArkadasListesi");
            kap.Children.Clear();
            if (yoklama.arkadaslar.Count == 0)
            {
                var bos = new TextBlock { Text = "Henüz arkadaşın yok. Sağdaki kutuya bir kullanıcı adı yazarak başla.", TextWrapping = TextWrapping.Wrap };
                Boya(bos, TextBlock.ForegroundProperty, "Soluk");
                kap.Children.Add(bos);
                return;
            }
            var adlar = new[] { "Oyunda", "Çevrimiçi", sunucuyaUlasildi ? "Çevrimdışı" : "Arkadaşların" };
            foreach (var g in yoklama.arkadaslar.GroupBy(grup).OrderBy(x => x.Key))
            {
                kap.Children.Add(GrupBasligi(adlar[g.Key] + " (" + g.Count() + ")", kap.Children.Count == 0 ? 0 : 18));
                foreach (var k in g)
                {
                    var kisi = k;
                    var satir = KisiSatiri(k, DurumYazisi(k), g.Key, 40);
                    SatiraTus(satir, "Engelle", "SatirTusu", () => Engelle(kisi));
                    SatiraTus(satir, "Çıkar", "SatirTusu", () => Cikar(kisi));
                    kap.Children.Add(satir);
                }
            }
        }

        void IstekleriCiz()
        {
            string imza = string.Join("\n", new[] { yoklama.gelen, yoklama.giden, yoklama.engelli }.Select(l => string.Join(",", l.Select(k => k.id + k.avatar))));
            if (sonIstekler == imza) return;
            sonIstekler = imza;
            var kap = Bul<StackPanel>("IstekListesi");
            kap.Children.Clear();
            IstekKutusu(kap, "Gelen istekler", yoklama.gelen, (satir, k) =>
            {
                SatiraTus(satir, "Reddet", "Duz", () => Islem("arkadas_sil", new { p_kim = k.id }));
                SatiraTus(satir, "Kabul et", "Duz", () => Islem("istek_kabul", new { p_kim = k.id }));
            });
            IstekKutusu(kap, "Gönderdiğin istekler", yoklama.giden, (satir, k) =>
                SatiraTus(satir, "Geri çek", "Duz", () => Islem("arkadas_sil", new { p_kim = k.id })));
            IstekKutusu(kap, "Engellediklerin", yoklama.engelli, (satir, k) =>
                SatiraTus(satir, "Engeli kaldır", "Duz", () => Islem("engel_kaldir", new { p_kim = k.id })));
        }

        void IstekKutusu(Panel kap, string baslik, List<Kisi> kisiler, Action<DockPanel, Kisi> tuslar)
        {
            if (kisiler.Count == 0) return;
            var ic = new StackPanel();
            ic.Children.Add(GrupBasligi(baslik, 0));
            foreach (var k in kisiler)
            {
                var ust = KisiSatiri(k, null, 1, 28);
                ic.Children.Add(ust);
                var alt = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 10) };
                tuslar(alt, k);
                foreach (Button t in alt.Children) DockPanel.SetDock(t, Dock.Left);
                for (int i = 0; i < alt.Children.Count; i++) ((Button)alt.Children[i]).Margin = new Thickness(i == 0 ? 0 : 6, 0, 0, 0);
                ic.Children.Add(alt);
            }
            var kutu = new Border { Padding = new Thickness(16, 14, 16, 6), Margin = new Thickness(0, 12, 0, 0), Child = ic };
            Boya(kutu, Border.BackgroundProperty, "Panel");
            kap.Children.Add(kutu);
        }

        DockPanel GrupBasligi(string yazi, double ust)
        {
            var d = new DockPanel { Margin = new Thickness(0, ust, 0, 8) };
            d.Children.Add(new TextBlock { Text = yazi, Style = (Style)W.Resources["AltBaslik"] });
            d.Children.Add(new System.Windows.Shapes.Rectangle { Style = (Style)W.Resources["AltCizgi"] });
            return d;
        }

        // grup: 0 oyunda, 1 cevrimici, 2 cevrimdisi
        DockPanel KisiSatiri(Kisi k, string durum, int grup, double boy)
        {
            var satir = new DockPanel { Background = Brushes.Transparent, Margin = new Thickness(0, 0, 0, 8) };
            AutomationProperties.SetName(satir, k.ad);
            var serit = new System.Windows.Shapes.Rectangle { Width = 3 };
            if (grup == 0) serit.Fill = OyundaRengi;
            else Boya(serit, System.Windows.Shapes.Shape.FillProperty, grup == 1 ? "Vurgu" : "Cerceve");
            var resim = new Border { Width = boy, Height = boy, Opacity = grup == 2 ? 0.55 : 1 };
            AvatarYukle(resim, k);
            var yazilar = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var ad = new TextBlock { Text = k.ad, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
            Boya(ad, TextBlock.ForegroundProperty, grup == 2 ? "Soluk" : "Yazi");
            yazilar.Children.Add(ad);
            if (durum != null)
            {
                var d = new TextBlock { Text = durum, FontFamily = new FontFamily("Tahoma"), FontSize = 12, Margin = new Thickness(0, 1, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
                if (grup == 0) d.Foreground = OyundaRengi;
                else Boya(d, TextBlock.ForegroundProperty, grup == 1 ? "Vurgu" : "Soluk");
                yazilar.Children.Add(d);
            }
            var sol = new DockPanel();
            sol.Children.Add(serit);
            sol.Children.Add(resim);
            sol.Children.Add(yazilar);
            yazilar.Margin = new Thickness(11, 0, 11, 0);
            satir.Children.Add(sol);
            return satir;
        }

        void SatiraTus(DockPanel satir, string yazi, string stil, Action isi)
        {
            var t = new Button { Content = yazi, Style = (Style)W.Resources[stil], Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            string kim = AutomationProperties.GetName(satir);
            if (kim != "") AutomationProperties.SetName(t, yazi + ": " + kim);
            DockPanel.SetDock(t, Dock.Right);
            t.Click += delegate { isi(); };
            satir.Children.Insert(0, t);   // ad kismi en sonda kalip bosalan yeri doldurur
        }

        // Resim gelene kadar (ya da hic gelmezse) adin ilk harfi durur.
        async void AvatarYukle(Border hedef, Kisi k)
        {
            Boya(hedef, Border.BackgroundProperty, "Cerceve");
            hedef.Child = new TextBlock { Text = k.ad.Substring(0, 1).ToUpperInvariant(), FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            if (!Sosyal.GecerliAvatar(k.avatar)) return;
            var r = await ResimAl(k.avatar, 80);
            if (r == null) return;
            hedef.Child = null;
            hedef.Background = new ImageBrush(r) { Stretch = Stretch.UniformToFill };
        }

        // ---- eylemler ----

        async void GirisYap()
        {
            giris = new CancellationTokenSource();
            Yazi("GirisYazisi").Text = "Tarayıcında Discord açıldı. İzin verince buraya dönebilirsin.";
            SosyalCiz();
            string mesaj = "";
            try
            {
                await sosyal.Giris(Sosyal.TarayicidaAc, giris.Token);
                W.Activate();
            }
            catch (OperationCanceledException) { }
            catch (LauncherHatasi e) { mesaj = e.Message; }
            catch (Exception) { mesaj = "Giriş yapılamadı. İnternetini kontrol edip tekrar dene."; }
            giris = null;
            Yazi("GirisYazisi").Text = mesaj;
            sunucuyaUlasildi = true;
            YoklaSimdi();
        }

        async void AdKaydet()
        {
            var tus = Tus("AdKaydet");
            if (!tus.IsEnabled) return;
            tus.IsEnabled = false;
            Yazi("AdHata").Text = "";
            Yazi("AdHata").Text = await Dene("profil_olustur", new { p_ad = Bul<TextBox>("AdGirdi").Text }) ?? "";
            tus.IsEnabled = true;
            YoklaSimdi();
        }

        async void ArkadasEkle()
        {
            var tus = Tus("EkleTusu");
            var girdi = Bul<TextBox>("EkleGirdi");
            string ad = girdi.Text.Trim();
            if (ad == "" || !tus.IsEnabled) return;
            tus.IsEnabled = false;
            string hata = await Dene("istek_gonder", new { p_ad = ad });
            Yazi("EkleYazisi").Text = hata ?? (sonYanit.Contains("eklendi") ? ad + " artık arkadaşın." : ad + " kişisine istek gönderildi.");
            if (hata == null) girdi.Text = "";
            tus.IsEnabled = true;
            YoklaSimdi();
        }

        string sonYanit = "";

        // Hata metnini, sorun yoksa null dondurur.
        async Task<string> Dene(string islev, object govde)
        {
            try { sonYanit = await sosyal.Cagir(islev, govde); return null; }
            catch (LauncherHatasi e) { return e.Message; }
            catch (Exception) { return "Arkadaşlık sunucusuna ulaşılamadı. İnternetini kontrol edip tekrar dene."; }
        }

        async void Islem(string islev, object govde)
        {
            Yazi("EkleYazisi").Text = await Dene(islev, govde) ?? "";
            YoklaSimdi();
        }

        async void Cikar(Kisi k)
        {
            if (await Sor(k.ad + " arkadaşlıktan çıkarılsın mı?", "Birbirinizin durumunu artık göremezsiniz. Sonra yeniden ekleyebilirsin.", "Çıkar"))
                Islem("arkadas_sil", new { p_kim = k.id });
        }

        async void Engelle(Kisi k)
        {
            if (await Sor(k.ad + " engellensin mi?", "Arkadaşlığınız biter ve sana yeniden istek gönderemez. Engellediğini ona söylemeyiz.", "Engelle"))
                Islem("engelle", new { p_kim = k.id });
        }

        async void HesapSil()
        {
            if (!await Sor("Arkadaşlık hesabın silinsin mi?", "Kullanıcı adın, arkadaşların ve isteklerin sunucudan kalıcı olarak silinir. Bu geri alınamaz. Oyunların bu bilgisayarda kalır.", "Hesabımı sil")) return;
            try { await sosyal.HesapSil(); }
            catch (Exception e)
            {
                Yazi("HesapYazisi").Text = e is LauncherHatasi ? e.Message : "Hesap silinemedi. İnternetini kontrol edip tekrar dene.";
                return;
            }
            OturumKapandi("Hesabın silindi.");
            SayfaAc("arkadaslar");
        }
    }
}
