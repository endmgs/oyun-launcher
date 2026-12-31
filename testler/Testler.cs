using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using EndmgsLauncher;

static class Testler
{
    static int gecti, kaldi;
    static readonly System.Diagnostics.Stopwatch sayac = System.Diagnostics.Stopwatch.StartNew();
    static string kok, site, taban;
    static void Bak(string ad, bool ok) { if (ok) gecti++; else kaldi++; Console.WriteLine((ok ? "GECTI  " : "KALDI  ") + ad + (sayac.ElapsedMilliseconds > 2000 ? "  (" + sayac.ElapsedMilliseconds / 1000 + " sn)" : "")); sayac.Restart(); }
    static string Hata(Action a)
    {
        try { a(); return null; }
        catch (AggregateException e) { return e.InnerException.GetType().Name + ": " + e.InnerException.Message; }
        catch (Exception e) { return e.GetType().Name + ": " + e.Message; }
    }
    class P : IProgress<Ilerleme> { public Action<Ilerleme> A; public void Report(Ilerleme i) { if (A != null) A(i); } }

    static Oyun Paket(string id, string surum, string yol, params string[] dosyalar)
    {
        string zip = Path.Combine(site, id + "-" + surum + ".zip");
        if (File.Exists(zip)) File.Delete(zip);
        var veri = new byte[1500000]; new Random(surum.GetHashCode()).NextBytes(veri);
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
            foreach (var d in dosyalar) using (var s = z.CreateEntry(d).Open()) s.Write(veri, 0, veri.Length);
        string sha; using (var h = SHA256.Create()) sha = string.Concat(h.ComputeHash(File.ReadAllBytes(zip)).Select(b => b.ToString("x2")));
        return new Oyun { id = id, ad = id, surum = surum, exe = "oyun.exe", url = taban + yol + Path.GetFileName(zip), sha256 = sha, boyut = new FileInfo(zip).Length };
    }

    // Temanin en dusuk yazi karsitligi (WCAG): yazilar cerceve ve sayfada, beyaz yazi ana dugmede.
    static double EnDusuk(Tema t)
    {
        var r = new ResourceDictionary();
        t.Uygula(r);
        Func<string, Color> renk = ad => ((SolidColorBrush)r[ad]).Color;
        double en = Tema.Karsitlik(Colors.White, ((GradientBrush)r["Ana"]).GradientStops[0].Color);
        foreach (var yazi in new[] { "Yazi", "Soluk", "Vurgu" })
            foreach (var zemin in new[] { "Cerceve", "Liste", "Panel", "Sayfa" })
                en = Math.Min(en, Tema.Karsitlik(renk(yazi), renk(zemin)));
        return en;
    }

    static void TemaTestleri()
    {
        Bak("hazir temalarda yazilar okunur", Tema.Hazir.All(t => EnDusuk(t) >= 4.5));
        double en = 99;
        for (int r = 0; r <= 255; r += 51) for (int g = 0; g <= 255; g += 51) for (int b = 0; b <= 255; b += 51)
            en = Math.Min(en, EnDusuk(Tema.Ozel(Color.FromRgb((byte)r, (byte)g, (byte)b))));
        Bak("secilen her renkte yazilar okunur (en dusuk " + en.ToString("0.00") + ")", en >= 4.5);
        var rnd = new Random(1); bool ayni = true;
        for (int i = 0; i < 500; i++)
        {
            var c = Color.FromRgb((byte)rnd.Next(256), (byte)rnd.Next(256), (byte)rnd.Next(256));
            double h, s, l; Tema.Ayir(c, out h, out s, out l); var d = Tema.Hsl(h, s, l);
            ayni &= Math.Abs(c.R - d.R) <= 1 && Math.Abs(c.G - d.G) <= 1 && Math.Abs(c.B - d.B) <= 1;
        }
        Bak("renk cevrimi geri donuyor", ayni);
        Bak("tema kaydi geri okunur, bozuksa ilk tema", Tema.Bul(Tema.Ozel(Colors.Teal).Id).Vurgu == Tema.Ozel(Colors.Teal).Vurgu
            && Tema.Bul("mor").Id == "mor" && Tema.Bul(null) == Tema.Hazir[0] && Tema.Bul("#bozuk") == Tema.Hazir[0] && Tema.Bul("yok") == Tema.Hazir[0]);
    }

    static string Al(string url) { using (var w = new System.Net.WebClient { Encoding = System.Text.Encoding.UTF8 }) return w.DownloadString(url); }

    static void SosyalTestleri(string sunucu)
    {
        var ayar = new SosyalAyar { url = sunucu, anahtar = "sb_publishable_deneme" };
        Bak("sosyal ayar: yalniz supabase.co ya da bu bilgisayar", Sosyal.GecerliAyar(ayar) && Sosyal.GecerliAyar(new SosyalAyar { url = "https://abc.supabase.co", anahtar = "x" })
            && !Sosyal.GecerliAyar(new SosyalAyar { url = "http://abc.supabase.co", anahtar = "x" }) && !Sosyal.GecerliAyar(new SosyalAyar { url = "https://supabase.co.kotu.com", anahtar = "x" })
            && !Sosyal.GecerliAyar(new SosyalAyar { url = "https://abc.supabase.co" }) && !Sosyal.GecerliAyar(null));
        string veri = Path.Combine(kok, "sosyal"); Directory.CreateDirectory(veri);
        var s = new Sosyal(veri); s.Ayarla(ayar);
        Action<string> tarayici = u => ThreadPool.QueueUserWorkItem(_ => { try { Al(u); } catch (Exception) { } });
        Bak("giris yokken cagri reddedilir", (Hata(() => s.Yokla(null).Wait()) ?? "").StartsWith("OturumBitti"));

        Al(sunucu + "/test/reddet");
        Bak("discord'da izin verilmezse", (Hata(() => s.Giris(tarayici, CancellationToken.None).Wait()) ?? "").Contains("izin vermen") && !s.GirisVar);
        var iptal = new CancellationTokenSource(300);
        Bak("giris iptal edilir, kapi bosalir", (Hata(() => s.Giris(u => { }, iptal.Token).Wait()) ?? "").Contains("Cancel") && !s.GirisVar);
        // Tarayicilar once bos baglanti acar; giris bunlara takilmamali.
        s.Giris(u => ThreadPool.QueueUserWorkItem(_ => {
            int kapi = new Uri(Uri.UnescapeDataString(u.Substring(u.IndexOf("redirect_to=") + 12).Split('&')[0])).Port;
            var bos = new System.Net.Sockets.TcpClient("127.0.0.1", kapi);
            try { Al("http://127.0.0.1:" + kapi + "/favicon.ico"); } catch (System.Net.WebException) { }
            tarayici(u);
        }), CancellationToken.None).Wait();
        Bak("discord girisi (PKCE)", s.GirisVar);
        var y = s.Yokla("deneme-oyun").Result;
        Bak("yoklama okunur", y.ben.ad == "deneme" && y.arkadaslar.Count == 1 && y.arkadaslar[0].ad == "ayşe" && y.arkadaslar[0].oyun == "deneme-oyun" && y.gelen.Count == 0);
        Bak("sunucunun mesaji oyuncuya gider", Hata(() => s.Cagir("istek_gonder", new { p_ad = "x" }).Wait()) == "SosyalHata: Bu adda bir oyuncu bulunamadı.");

        string dosya = Path.Combine(veri, "oturum.dat");
        Bak("oturum dosyasi sifreli", !System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(dosya)).Contains("yenileme"));
        Al(sunucu + "/test/sure?sn=5");   // yeni anahtarlar hep "bitmek uzere" gelir, her cagri yeniler
        var s2 = new Sosyal(veri); s2.Ayarla(ayar);
        Bak("oturum kapanip acilinca surer", s2.GirisVar && s2.Yokla(null).Result.ben != null);
        var s3 = new Sosyal(veri); s3.Ayarla(new SosyalAyar { url = "https://baska.supabase.co", anahtar = "x" });
        Bak("oturum baska sunucuya gonderilmez", !s3.GirisVar);

        var s4 = new Sosyal(Path.Combine(kok, "sosyal4")); Directory.CreateDirectory(Path.Combine(kok, "sosyal4")); s4.Ayarla(ayar);
        s4.Giris(tarayici, CancellationToken.None).Wait();
        var hepsi = Enumerable.Range(0, 8).Select(i => s4.Yokla(null)).ToArray();
        Bak("ayni anda sekiz cagri oturumu bozmaz", Hata(() => System.Threading.Tasks.Task.WaitAll(hepsi)) == null && s4.GirisVar);
        Al(sunucu + "/test/bozuk?n=1");
        Bak("sunucu bakimdayken oturum kalir", (Hata(() => s4.Yokla(null).Wait()) ?? "").StartsWith("LauncherHatasi") && s4.GirisVar && s4.Yokla(null).Result.ben != null);
        s4.Ayarla(new SosyalAyar { url = sunucu, anahtar = "yanlis" });
        Bak("anahtar yanlissa oturum silinmez", Hata(() => s4.Yokla(null).Wait()) != null && s4.GirisVar);
        s4.Ayarla(ayar);
        Al(sunucu + "/test/oturumlari-iptal");
        Bak("iptal edilen oturum kapanir", (Hata(() => s4.Yokla(null).Wait()) ?? "").StartsWith("OturumBitti") && !s4.GirisVar && !File.Exists(Path.Combine(kok, "sosyal4", "oturum.dat")));
        Al(sunucu + "/test/sure?sn=3600");
        s4.Giris(tarayici, CancellationToken.None).Wait(); s4.Cikis().Wait();
        Bak("cikis sunucuya da bildirilir", !s4.GirisVar && Al(sunucu + "/test/cagri").Contains("/auth/v1/logout?scope=local"));
        Bak("yabanci avatar adresi yuklenmez", Sosyal.GecerliAvatar("https://cdn.discordapp.com/avatars/1/a.png") && !Sosyal.GecerliAvatar("https://cdn.discordapp.com.kotu.com/a.png") && !Sosyal.GecerliAvatar(null));
    }

    [STAThread]
    static int Main(string[] a)
    {
        kok = Path.GetFullPath(a[0]); site = Path.Combine(kok, "site"); taban = a[1];
        Func<string, Cekirdek> yeni = ad => new Cekirdek(Path.Combine(kok, ad), taban + "katalog.json");
        var c = yeni("veri"); var bos = new P(); var yok = CancellationToken.None;

        var v1 = Paket("deneme", "1.0.0", "", "oyun.exe", "veri/a.bin");
        c.Kur(v1, bos, yok).Wait();
        Bak("kurulum", c.Kurulu("deneme").surum == "1.0.0" && File.Exists(Path.Combine(c.Kutuphane, "deneme", "veri", "a.bin")));
        Bak("zip ve gecici klasor temizlendi", !Directory.EnumerateFileSystemEntries(Path.Combine(c.VeriKlasoru, "indirilenler")).Any() && Directory.GetDirectories(c.Kutuphane).Length == 1);

        c.SureEkle("deneme", 120);
        var v2 = Paket("deneme", "1.1.0", "", "oyun.exe");
        c.Kur(v2, bos, yok).Wait();
        Bak("guncelleme eski dosyalari birakmaz", c.Kurulu("deneme").surum == "1.1.0" && !File.Exists(Path.Combine(c.Kutuphane, "deneme", "veri", "a.bin")));
        Bak("guncelleme oynama suresini korur", c.OynananSaniye("deneme") == 120);
        Bak("durum yeniden acilinca okunur", yeni("veri").Kurulu("deneme").surum == "1.1.0");

        using (File.Open(Path.Combine(c.Kutuphane, "deneme", "oyun.exe"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            string h = Hata(() => c.Kaldir("deneme").Wait());
            Bak("acik oyun kaldirilmaz", h != null && h.Contains("kullanımda") && c.Kurulu("deneme") != null);
            h = Hata(() => c.Kur(Paket("deneme", "1.2.0", "", "oyun.exe"), bos, yok).Wait());
            Bak("acik oyun guncellenmez, eskisi kalir", h != null && h.Contains("kullanımda") && c.Kurulu("deneme").surum == "1.1.0");
        }

        var bozuk = Paket("bozuk", "1.0.0", "", "oyun.exe"); bozuk.sha256 = new string('0', 64);
        string b = Hata(() => c.Kur(bozuk, bos, yok).Wait());
        Bak("sha256 tutmazsa kurulmaz", b != null && b.Contains("bozuk") && c.Kurulu("bozuk") == null);
        bozuk.sha256 = null;
        Bak("sha256 yoksa indirilmez", (Hata(() => c.Kur(bozuk, bos, yok).Wait()) ?? "").Contains("doğrulama"));

        var kacak = Paket("kacak", "1.0.0", "", "oyun.exe", "../../kacti.txt");
        Bak("klasor disina yazan zip reddedilir", Hata(() => c.Kur(kacak, bos, yok).Wait()) != null && !Directory.GetFiles(kok, "kacti.txt", SearchOption.AllDirectories).Any());
        var exesiz = Paket("exesiz", "1.0.0", "", "baska.exe");
        Bak("exe icermeyen paket reddedilir", (Hata(() => c.Kur(exesiz, bos, yok).Wait()) ?? "").Contains("bulunamadı") && !Directory.Exists(Path.Combine(c.Kutuphane, "exesiz")));
        var http = Paket("http", "1.0.0", "", "oyun.exe"); http.url = "http://example.com/x.zip";
        Bak("http adresi engellenir", (Hata(() => c.Kur(http, bos, yok).Wait()) ?? "").Contains("Güvenli olmayan"));
        var kayip = Paket("kayip", "1.0.0", "yok/", "oyun.exe");
        Bak("404 anlasilir hata verir", (Hata(() => c.Kur(kayip, bos, yok).Wait()) ?? "").Contains("bulunamadı"));

        var kopuk = Paket("kopuk", "1.0.0", "kopuk/", "oyun.exe");
        Bak("kopan baglanti hata verir", Hata(() => c.Kur(kopuk, bos, yok).Wait()) != null);
        c.Kur(kopuk, bos, yok).Wait();
        Bak("kopan indirme kaldigi yerden surer", c.Kurulu("kopuk") != null &&
            File.ReadAllLines(Path.Combine(site, "istekler.log")).Any(x => x.StartsWith("/kopuk/") && !x.EndsWith(" 0")));

        var yavas = Paket("yavas", "1.0.0", "yavas/", "oyun.exe", "b.bin", "c.bin");
        var ip = new CancellationTokenSource();
        string i = Hata(() => c.Kur(yavas, new P { A = x => ip.Cancel() }, ip.Token).Wait());
        Bak("duraklatma", i != null && i.Contains("Canceled") && Directory.GetFiles(Path.Combine(c.VeriKlasoru, "indirilenler"), "yavas*.part").Length == 1);
        c.Kur(yavas, bos, yok).Wait();
        Bak("duraklatilan indirme tamamlanir", c.Kurulu("yavas") != null);

        c.Kaldir("deneme").Wait();
        Bak("kaldirma", c.Kurulu("deneme") == null && !Directory.Exists(Path.Combine(c.Kutuphane, "deneme")) && c.OynananSaniye("deneme") == 120);

        Bak("katalog yokken hata", Hata(() => c.KatalogIndir().Wait()) != null && c.KayitliKatalog() == null);
        File.WriteAllText(Path.Combine(site, "katalog.json"), "{\"oyunlar\":[{\"id\":\"iyi\",\"ad\":\"Şişli\"},{\"id\":\"..\\\\kotu\",\"ad\":\"x\"}]}");
        var kat = c.KatalogIndir().Result;
        Bak("katalog okunur, gecersiz id elenir", kat.oyunlar.Count == 1 && kat.oyunlar[0].ad == "Şişli" && c.KayitliKatalog() != null);
        File.WriteAllText(Path.Combine(c.VeriKlasoru, "durum.json"), "{bozuk");
        Bak("bozuk durum dosyasi acilisi engellemez", yeni("veri").Durum != null && File.Exists(Path.Combine(c.VeriKlasoru, "durum.json.bozuk")));
        Bak("surum karsilastirma", Yardimci.YeniMi("1.10.0", "1.9.0") && !Yardimci.YeniMi("1.0.0", "1.0.0") && !Yardimci.YeniMi("1.0.0", "1.1.0"));

        TemaTestleri();
        SosyalTestleri(a[2]);

        Console.WriteLine(gecti + " gecti, " + kaldi + " kaldi");
        return kaldi == 0 ? 0 : 1;
    }
}
