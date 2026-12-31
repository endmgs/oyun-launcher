// Launcher'in arayuzden bagimsiz kismi: katalog, indirme, kurulum, ayarlar.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace EndmgsLauncher
{
    // ---- katalog.json modeli -------------------------------------------------

    public class Katalog
    {
        public LauncherSurumu launcher { get; set; }
        public List<Oyun> oyunlar { get; set; }
        public SosyalAyar sosyal { get; set; }
    }

    public class LauncherSurumu
    {
        public string surum { get; set; }
        public string url { get; set; }
        public string sha256 { get; set; }
        public long boyut { get; set; }
    }

    public class Oyun
    {
        public string id { get; set; }
        public string ad { get; set; }
        public string slogan { get; set; }
        public string aciklama { get; set; }
        public string tur { get; set; }
        public string surum { get; set; }
        public string tarih { get; set; }
        public string gereksinim { get; set; }
        public string exe { get; set; }            // zip icindeki exe'nin yolu
        public string parametreler { get; set; }
        public string url { get; set; }
        public string sha256 { get; set; }
        public long boyut { get; set; }            // indirilecek zip, bayt
        public long kuruluBoyut { get; set; }
        public string arkaplan { get; set; }
        public string kucukResim { get; set; }
        public List<string> goruntuler { get; set; }
        public List<Kontrol> kontroller { get; set; }
        public List<string> yenilikler { get; set; }
    }

    public class Kontrol
    {
        public string tus { get; set; }
        public string eylem { get; set; }
    }

    // ---- bilgisayardaki durum --------------------------------------------------

    public class KuruluOyun
    {
        public string surum { get; set; }
        public string klasor { get; set; }
        public string exe { get; set; }
        public string parametreler { get; set; }
        public double oynananSaniye { get; set; }
        public string sonOynama { get; set; }
    }

    public class Durum
    {
        public string kutuphane { get; set; }
        public Dictionary<string, KuruluOyun> kurulu { get; set; }
        // Kaldirilan oyunun oynama suresi kaybolmasin.
        public Dictionary<string, double> eskiSureler { get; set; }
        public bool kurulumSoruldu { get; set; }
        public bool oyunuGizle { get; set; }       // arkadaslar ne oynadigimi gormesin
        public bool oynaTemaRenginde { get; set; } // kapaliyken Oyna dugmesi yesil
        public string tema { get; set; }           // hazir tema adi ya da #RRGGBB, bossa ilk tema

        public Durum()
        {
            kurulu = new Dictionary<string, KuruluOyun>();
            eskiSureler = new Dictionary<string, double>();
        }
    }

    public class LauncherHatasi : Exception
    {
        public LauncherHatasi(string mesaj) : base(mesaj) { }
        public LauncherHatasi(string mesaj, Exception ic) : base(mesaj, ic) { }
    }

    public class Ilerleme
    {
        public string Asama;      // "indiriliyor", "dogrulaniyor", "kuruluyor"
        public long Yapilan;
        public long Toplam;
        public double Hiz;        // bayt/sn
    }

    public static class Yardimci
    {
        public static T JsonOku<T>(string metin)
        {
            return new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 }.Deserialize<T>(metin);
        }

        public static string JsonYaz(object nesne)
        {
            return new JavaScriptSerializer().Serialize(nesne);
        }

        // Yarim yazilmis dosya birakmamak icin once yanina yaz, sonra degistir.
        public static void GuvenliYaz(string yol, string metin)
        {
            string gecici = yol + ".yeni";
            File.WriteAllText(gecici, metin, new UTF8Encoding(false));
            if (File.Exists(yol)) File.Replace(gecici, yol, null);
            else File.Move(gecici, yol);
        }

        public static bool YeniMi(string uzak, string yerel)
        {
            Version a, b;
            if (Version.TryParse(uzak, out a) && Version.TryParse(yerel, out b)) return a > b;
            return !string.Equals(uzak, yerel, StringComparison.OrdinalIgnoreCase);
        }

        public static string Boyut(long bayt)
        {
            if (bayt >= 1024L * 1024 * 1024) return (bayt / 1073741824.0).ToString("0.0") + " GB";
            if (bayt >= 1024 * 1024) return (bayt / 1048576.0).ToString("0") + " MB";
            return Math.Max(1, bayt / 1024) + " KB";
        }

        // Kok klasorun disina cikan yollari reddeder (zip icindeki "..\" gibi).
        public static string IcYol(string kok, string goreli)
        {
            string tamKok = Path.GetFullPath(kok).TrimEnd('\\') + "\\";
            string tam;
            try { tam = Path.GetFullPath(Path.Combine(tamKok, goreli.Replace('/', '\\'))); }
            catch (Exception e) { throw new LauncherHatasi("Oyun paketinde geçersiz bir dosya yolu var.", e); }
            if (!tam.StartsWith(tamKok, StringComparison.OrdinalIgnoreCase))
                throw new LauncherHatasi("Oyun paketinde geçersiz bir dosya yolu var.");
            return tam;
        }

        public static bool GecerliId(string id)
        {
            return !string.IsNullOrEmpty(id) && id.Length <= 64 &&
                   id.All(c => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-');
        }

        // Yalniz https; http sadece kendi bilgisayarinda deneme yaparken.
        public static Uri GuvenliUri(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) ||
                !(u.Scheme == "https" || (u.Scheme == "http" && u.IsLoopback)))
                throw new LauncherHatasi("Güvenli olmayan indirme adresi engellendi.");
            return u;
        }
    }

    public class Cekirdek
    {
        public readonly string VeriKlasoru;
        public readonly string KatalogUrl;
        public Durum Durum { get; private set; }
        // Durum hem arayuzden hem indirme gorevinden degisir.
        readonly object kilit = new object();

        string DurumYolu { get { return Path.Combine(VeriKlasoru, "durum.json"); } }
        string KatalogYolu { get { return Path.Combine(VeriKlasoru, "katalog.json"); } }
        string IndirmeKlasoru { get { return Path.Combine(VeriKlasoru, "indirilenler"); } }

        public string Kutuphane
        {
            get
            {
                return string.IsNullOrEmpty(Durum.kutuphane)
                    ? Path.Combine(VeriKlasoru, "Oyunlar") : Durum.kutuphane;
            }
        }

        public Cekirdek(string veriKlasoru, string katalogUrl)
        {
            VeriKlasoru = Path.GetFullPath(veriKlasoru);
            KatalogUrl = katalogUrl;
            Directory.CreateDirectory(VeriKlasoru);
            DurumYukle();
        }

        void DurumYukle()
        {
            Durum = null;
            if (File.Exists(DurumYolu))
            {
                try { Durum = Yardimci.JsonOku<Durum>(File.ReadAllText(DurumYolu)); }
                catch (Exception)
                {
                    // Bozuk dosyayi atma, kenara koy.
                    try { File.Copy(DurumYolu, DurumYolu + ".bozuk", true); } catch (IOException) { }
                }
            }
            if (Durum == null) Durum = new Durum();
            if (Durum.kurulu == null) Durum.kurulu = new Dictionary<string, KuruluOyun>();
            if (Durum.eskiSureler == null) Durum.eskiSureler = new Dictionary<string, double>();
        }

        public void DurumKaydet()
        {
            lock (kilit) Yardimci.GuvenliYaz(DurumYolu, Yardimci.JsonYaz(Durum));
        }

        // ---- ag ----------------------------------------------------------------

        static HttpWebRequest Istek(string url)
        {
            var istek = (HttpWebRequest)WebRequest.Create(Yardimci.GuvenliUri(url));
            istek.UserAgent = "EndmgsLauncher";
            istek.Timeout = 15000;
            istek.ReadWriteTimeout = 30000;
            return istek;
        }

        static void YonlendirmeyiDenetle(HttpWebResponse yanit)
        {
            Yardimci.GuvenliUri(yanit.ResponseUri.AbsoluteUri);
        }

        static byte[] KucukIndir(string url, int enFazla)
        {
            var istek = Istek(url);
            istek.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            istek.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.Reload);
            using (var yanit = (HttpWebResponse)istek.GetResponse())
            {
                YonlendirmeyiDenetle(yanit);
                using (var akis = yanit.GetResponseStream())
                using (var bellek = new MemoryStream())
                {
                    var tampon = new byte[65536];
                    int n;
                    while ((n = akis.Read(tampon, 0, tampon.Length)) > 0)
                    {
                        bellek.Write(tampon, 0, n);
                        if (bellek.Length > enFazla) throw new LauncherHatasi("Sunucudan beklenenden büyük dosya geldi.");
                    }
                    return bellek.ToArray();
                }
            }
        }

        // ---- katalog -----------------------------------------------------------

        static Katalog KatalogCoz(string metin)
        {
            var k = Yardimci.JsonOku<Katalog>(metin);
            if (k == null || k.oyunlar == null) throw new LauncherHatasi("Oyun listesi okunamadı.");
            k.oyunlar = k.oyunlar.Where(o => o != null && Yardimci.GecerliId(o.id) && !string.IsNullOrEmpty(o.ad)).ToList();
            return k;
        }

        public Task<Katalog> KatalogIndir()
        {
            return Task.Run(() =>
            {
                string metin = Encoding.UTF8.GetString(KucukIndir(KatalogUrl, 4 * 1024 * 1024)).TrimStart('\uFEFF');
                var k = KatalogCoz(metin);
                try { Yardimci.GuvenliYaz(KatalogYolu, metin); } catch (IOException) { }
                return k;
            });
        }

        // Internet yokken son gorulen liste.
        public Katalog KayitliKatalog()
        {
            try { return File.Exists(KatalogYolu) ? KatalogCoz(File.ReadAllText(KatalogYolu)) : null; }
            catch (Exception) { return null; }
        }

        // Gorseller diske alinir; ikinci acilista ve internetsizken hazir olur.
        public Task<string> GorselGetir(string yol)
        {
            return Task.Run(() =>
            {
                if (string.IsNullOrEmpty(yol)) return null;
                try
                {
                    string url = new Uri(new Uri(KatalogUrl), yol).AbsoluteUri;
                    string klasor = Path.Combine(VeriKlasoru, "gorseller");
                    Directory.CreateDirectory(klasor);
                    string dosya = Path.Combine(klasor, Ozet(Encoding.UTF8.GetBytes(url)).Substring(0, 24) + ".img");
                    if (File.Exists(dosya)) return dosya;
                    byte[] veri = KucukIndir(url, 20 * 1024 * 1024);
                    string gecici = dosya + "." + Guid.NewGuid().ToString("N");
                    File.WriteAllBytes(gecici, veri);
                    try { File.Move(gecici, dosya); }
                    catch (IOException) { File.Delete(gecici); }
                    return dosya;
                }
                catch (Exception) { return null; }
            });
        }

        // ---- oyun durumu ---------------------------------------------------------

        public KuruluOyun Kurulu(string id)
        {
            KuruluOyun k;
            lock (kilit) if (!Durum.kurulu.TryGetValue(id, out k) || k == null) return null;
            try { return File.Exists(ExeYolu(k)) ? k : null; }
            catch (LauncherHatasi) { return null; }
        }

        static string ExeYolu(KuruluOyun k)
        {
            return Yardimci.IcYol(k.klasor, k.exe);
        }

        public double OynananSaniye(string id)
        {
            KuruluOyun k;
            double eski;
            lock (kilit)
            {
                if (Durum.kurulu.TryGetValue(id, out k) && k != null) return k.oynananSaniye;
                return Durum.eskiSureler.TryGetValue(id, out eski) ? eski : 0;
            }
        }

        // ---- indirme ve kurma ------------------------------------------------------

        static string Ozet(byte[] veri)
        {
            using (var sha = SHA256.Create()) return Hex(sha.ComputeHash(veri));
        }

        static string Hex(byte[] b)
        {
            return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
        }

        static string DosyaOzeti(string yol, IProgress<Ilerleme> ilerleme, CancellationToken iptal)
        {
            using (var sha = SHA256.Create())
            using (var d = File.OpenRead(yol))
            {
                var tampon = new byte[1 << 20];
                long okunan = 0;
                int n;
                while ((n = d.Read(tampon, 0, tampon.Length)) > 0)
                {
                    iptal.ThrowIfCancellationRequested();
                    sha.TransformBlock(tampon, 0, n, null, 0);
                    okunan += n;
                    if (ilerleme != null)
                        ilerleme.Report(new Ilerleme { Asama = "dogrulaniyor", Yapilan = okunan, Toplam = d.Length });
                }
                sha.TransformFinalBlock(new byte[0], 0, 0);
                return Hex(sha.Hash);
            }
        }

        // Yarida kalan indirme .part dosyasindan surer. Dosya sha256 tutmadan kullanilmaz.
        static void Indir(string url, string hedef, long boyut, string sha256,
                          IProgress<Ilerleme> ilerleme, CancellationToken iptal)
        {
            if (string.IsNullOrEmpty(sha256) || sha256.Length != 64)
                throw new LauncherHatasi("Bu sürümün doğrulama kodu eksik, indirme durduruldu.");

            string parca = hedef + ".part";
            long var_ = File.Exists(parca) ? new FileInfo(parca).Length : 0;
            if (boyut > 0 && var_ > boyut) { File.Delete(parca); var_ = 0; }

            if (boyut <= 0 || var_ < boyut)
            {
                var istek = Istek(url);
                if (var_ > 0) istek.AddRange(var_);
                using (iptal.Register(istek.Abort))
                {
                    try
                    {
                        using (var yanit = (HttpWebResponse)istek.GetResponse())
                        {
                            YonlendirmeyiDenetle(yanit);
                            bool devam = yanit.StatusCode == HttpStatusCode.PartialContent;
                            if (!devam) var_ = 0;
                            long toplam = boyut > 0 ? boyut : var_ + Math.Max(0, yanit.ContentLength);
                            using (var akis = yanit.GetResponseStream())
                            using (var dosya = new FileStream(parca, devam ? FileMode.Append : FileMode.Create))
                            {
                                var tampon = new byte[1 << 17];
                                long yazilan = var_, olcumBayt = var_;
                                double hiz = 0;
                                var saat = Stopwatch.StartNew();
                                int n;
                                while ((n = akis.Read(tampon, 0, tampon.Length)) > 0)
                                {
                                    iptal.ThrowIfCancellationRequested();
                                    dosya.Write(tampon, 0, n);
                                    yazilan += n;
                                    if (boyut > 0 && yazilan > boyut)
                                        throw new LauncherHatasi("İndirilen dosya beklenenden büyük.");
                                    if (saat.ElapsedMilliseconds >= 250)
                                    {
                                        double anlik = (yazilan - olcumBayt) / saat.Elapsed.TotalSeconds;
                                        hiz = hiz <= 0 ? anlik : hiz * 0.7 + anlik * 0.3;
                                        olcumBayt = yazilan;
                                        saat.Restart();
                                        ilerleme.Report(new Ilerleme { Asama = "indiriliyor", Yapilan = yazilan, Toplam = toplam, Hiz = hiz });
                                    }
                                }
                                if (boyut > 0 && yazilan < boyut)
                                    throw new LauncherHatasi("Bağlantı yarıda kesildi. Tekrar dene, kaldığı yerden sürer.");
                            }
                        }
                    }
                    catch (WebException e)
                    {
                        iptal.ThrowIfCancellationRequested();
                        var y = e.Response as HttpWebResponse;
                        if (y != null && y.StatusCode == HttpStatusCode.NotFound)
                            throw new LauncherHatasi("Dosya sunucuda bulunamadı. Daha sonra tekrar dene.", e);
                        throw new LauncherHatasi("İndirme kesildi. İnternetini kontrol edip tekrar dene, kaldığı yerden sürer.", e);
                    }
                    catch (IOException e)
                    {
                        iptal.ThrowIfCancellationRequested();
                        throw new LauncherHatasi("İndirme kesildi: " + e.Message, e);
                    }
                }
            }

            if (!string.Equals(DosyaOzeti(parca, ilerleme, iptal), sha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(parca);
                throw new LauncherHatasi("İndirilen dosya bozuk çıktı ve silindi. Tekrar dene.");
            }
            if (File.Exists(hedef)) File.Delete(hedef);
            File.Move(parca, hedef);
        }

        public Task Kur(Oyun oyun, IProgress<Ilerleme> ilerleme, CancellationToken iptal)
        {
            return Task.Run(() =>
            {
                if (string.IsNullOrEmpty(oyun.exe)) throw new LauncherHatasi("Bu oyunun paketi henüz hazır değil.");
                Directory.CreateDirectory(IndirmeKlasoru);
                Directory.CreateDirectory(Kutuphane);

                // Sha adin icinde: katalog degisirse eski yarim dosya yeni surume karismaz.
                string kisa = (oyun.sha256 ?? "").Length >= 12 ? oyun.sha256.Substring(0, 12) : "x";
                string zip = Yardimci.IcYol(IndirmeKlasoru, oyun.id + "-" + kisa + ".zip");

                YerVarMi(IndirmeKlasoru, oyun.boyut);
                Indir(oyun.url, zip, oyun.boyut, oyun.sha256, ilerleme, iptal);
                YerVarMi(Kutuphane, oyun.kuruluBoyut);

                // Guncelleme oyunu, oyunun bulundugu yerde yeniler.
                KuruluOyun eski;
                Durum.kurulu.TryGetValue(oyun.id, out eski);
                string hedef = eski != null && !string.IsNullOrEmpty(eski.klasor)
                    ? eski.klasor : Yardimci.IcYol(Kutuphane, oyun.id);
                string yeni = hedef + ".kuruluyor", yedek = hedef + ".eski";
                KlasorSil(yeni);

                try
                {
                    Ac(zip, yeni, ilerleme, iptal);
                    if (!File.Exists(Yardimci.IcYol(yeni, oyun.exe)))
                        throw new LauncherHatasi("Oyun paketinde çalıştırılacak dosya bulunamadı.");
                    iptal.ThrowIfCancellationRequested();

                    KlasorSil(yedek);
                    bool eskiVar = Directory.Exists(hedef);
                    try { if (eskiVar) Directory.Move(hedef, yedek); }
                    catch (IOException e) { throw new LauncherHatasi("Oyun dosyaları kullanımda. Oyunu kapatıp tekrar dene.", e); }
                    try { Directory.Move(yeni, hedef); }
                    catch (Exception)
                    {
                        if (eskiVar) Directory.Move(yedek, hedef);   // eski surum geri gelsin
                        throw;
                    }
                }
                catch (Exception) { try { KlasorSil(yeni); } catch (Exception) { } throw; }

                lock (kilit)
                {
                    Durum.kurulu[oyun.id] = new KuruluOyun
                    {
                        surum = oyun.surum,
                        klasor = hedef,
                        exe = oyun.exe,
                        parametreler = oyun.parametreler,
                        oynananSaniye = OynananSaniye(oyun.id),
                        sonOynama = eski != null ? eski.sonOynama : null
                    };
                    Durum.eskiSureler.Remove(oyun.id);
                    DurumKaydet();
                }

                try { KlasorSil(yedek); File.Delete(zip); } catch (Exception) { }
            });
        }

        static void Ac(string zip, string hedef, IProgress<Ilerleme> ilerleme, CancellationToken iptal)
        {
            Directory.CreateDirectory(hedef);
            using (var arsiv = ZipFile.OpenRead(zip))
            {
                long toplam = arsiv.Entries.Sum(e => e.Length), yazilan = 0, son = 0;
                var tampon = new byte[1 << 20];
                foreach (var giris in arsiv.Entries)
                {
                    string yol = Yardimci.IcYol(hedef, giris.FullName);
                    if (giris.FullName.EndsWith("/") || giris.FullName.EndsWith("\\")) { Directory.CreateDirectory(yol); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(yol));
                    using (var ic = giris.Open())
                    using (var dis = File.Create(yol))
                    {
                        int n;
                        while ((n = ic.Read(tampon, 0, tampon.Length)) > 0)
                        {
                            iptal.ThrowIfCancellationRequested();
                            dis.Write(tampon, 0, n);
                            yazilan += n;
                            if (yazilan - son > (4 << 20) || yazilan == toplam)
                            {
                                son = yazilan;
                                ilerleme.Report(new Ilerleme { Asama = "kuruluyor", Yapilan = yazilan, Toplam = toplam });
                            }
                        }
                    }
                }
            }
        }

        static void YerVarMi(string klasor, long gereken)
        {
            long bos;
            try { bos = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(klasor))).AvailableFreeSpace; }
            catch (Exception) { return; }   // ag surucusu gibi olculemeyen yerler
            if (gereken > 0 && bos < gereken + 50L * 1024 * 1024)
                throw new LauncherHatasi("Diskte yer yok. " + Yardimci.Boyut(gereken) + " gerekiyor, " + Yardimci.Boyut(bos) + " boş.");
        }

        static void KlasorSil(string yol)
        {
            if (Directory.Exists(yol)) Directory.Delete(yol, true);
        }

        public Task Kaldir(string id)
        {
            return Task.Run(() =>
            {
                KuruluOyun k;
                if (!Durum.kurulu.TryGetValue(id, out k)) return;
                // Yalniz launcher'in actigi, adi oyunun id'si olan klasor silinir.
                if (!string.Equals(Path.GetFileName(k.klasor.TrimEnd('\\')), id, StringComparison.OrdinalIgnoreCase))
                    throw new LauncherHatasi("Oyun klasörü beklenen yerde değil, silinmedi.");
                if (Directory.Exists(k.klasor))
                {
                    // Once adini degistir: oyun aciksa burada durur, yarim silinmis klasor kalmaz.
                    string cop = k.klasor + ".siliniyor";
                    KlasorSil(cop);
                    try { Directory.Move(k.klasor, cop); }
                    catch (IOException e) { throw new LauncherHatasi("Oyun dosyaları kullanımda. Oyunu kapatıp tekrar dene.", e); }
                    KlasorSil(cop);
                }
                lock (kilit)
                {
                    Durum.eskiSureler[id] = k.oynananSaniye;
                    Durum.kurulu.Remove(id);
                    DurumKaydet();
                }
            });
        }

        // ---- oynatma ----------------------------------------------------------------

        public Process Baslat(string id)
        {
            var k = Kurulu(id);
            if (k == null) throw new LauncherHatasi("Oyun dosyaları bulunamadı. Yeniden indirmen gerekiyor.");
            string exe = ExeYolu(k);
            try
            {
                var p = Process.Start(new ProcessStartInfo(exe, k.parametreler ?? "")
                {
                    WorkingDirectory = Path.GetDirectoryName(exe),
                    UseShellExecute = false
                });
                k.sonOynama = DateTime.Now.ToString("s");
                DurumKaydet();
                return p;
            }
            catch (System.ComponentModel.Win32Exception e)
            {
                throw new LauncherHatasi("Oyun başlatılamadı: " + e.Message, e);
            }
        }

        public void SureEkle(string id, double saniye)
        {
            KuruluOyun k;
            lock (kilit)
            {
                if (Durum.kurulu.TryGetValue(id, out k) && k != null) k.oynananSaniye += saniye;
                else Durum.eskiSureler[id] = OynananSaniye(id) + saniye;
                DurumKaydet();
            }
        }

        // ---- launcher'in kendini guncellemesi ------------------------------------------

        public Task<string> LauncherIndir(LauncherSurumu s, IProgress<Ilerleme> ilerleme)
        {
            return Task.Run(() =>
            {
                Directory.CreateDirectory(IndirmeKlasoru);
                string hedef = Path.Combine(IndirmeKlasoru, "EndmgsLauncher-yeni.exe");
                string parca = hedef + ".part";
                if (File.Exists(parca)) File.Delete(parca);
                Indir(s.url, hedef, s.boyut, s.sha256, ilerleme, CancellationToken.None);
                return hedef;
            });
        }
    }
}
